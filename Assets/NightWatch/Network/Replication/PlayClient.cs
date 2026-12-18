using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Replication
{
    /// <summary>Recipient replica. The transport must only pass messages from the authenticated original host.</summary>
    public sealed class PlayClient : IRunClient
    {
        private readonly PlayerId player;
        private readonly IMonotonicClock clock;
        private readonly Action<SpikePacket> send;
        private readonly Dictionary<PlayerId, PlayPoseBuffer> poses = new Dictionary<PlayerId, PlayPoseBuffer>();
        private readonly Dictionary<PlayerId, WorldVector> facing = new Dictionary<PlayerId, WorldVector>();
        private readonly Dictionary<(int Version, Guid Run, long Epoch, long Sequence), long> feedbackRevisions =
            new Dictionary<(int, Guid, long, long), long>();
        private Action<RunEvent> listeners;
        private long cursor, desiredCursor, moveSequence, poseSequence;
        private double nextSync, nextMotion, lastPoseTime = -1, clockOffset = double.PositiveInfinity;
        private bool movementEnabled;
        private WorldVector input;

        public PlayClient(PlayerId player, IMonotonicClock clock, Action<SpikePacket> send)
        {
            if (!player.IsValid) throw new ArgumentException("Recipient is required.", nameof(player));
            this.player = player;
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.send = send ?? throw new ArgumentNullException(nameof(send));
        }

        public SpikePacket Session { get; private set; }
        public event Action<ActionFeedback> ActionChanged;
        public RunSnapshot ReadSnapshot() => Session?.Snapshot;

        public void SendAction(CommandEnvelope command)
        {
            if (Session == null) throw new InvalidOperationException("A full host snapshot is required before sending actions.");
            send(new SpikePacket { Kind = SpikeMessage.Command, Command = command ?? throw new ArgumentNullException(nameof(command)) });
        }

        public IDisposable Subscribe(Action<RunEvent> onEvent)
        {
            if (onEvent == null) throw new ArgumentNullException(nameof(onEvent));
            listeners += onEvent;
            return new Subscription(() => listeners -= onEvent);
        }

        public void SetMovement(WorldVector direction)
        {
            input = direction;
            movementEnabled = true;
        }

        public bool TryReadPose(PlayerId target, out WorldVector position)
        {
            position = default;
            return poses.TryGetValue(target, out var buffer) && buffer.TrySample(clock.Seconds - clockOffset, out position);
        }

        public bool TryReadPlayerPose(PlayerId target, out PoseFact pose)
        {
            pose = null;
            if (!TryReadPose(target, out var position)) return false;
            pose = new PoseFact(target, position, facing[target]);
            return true;
        }

        public void Pump()
        {
            double now = clock.Seconds;
            if ((Session == null || cursor < desiredCursor) && now >= nextSync)
            {
                nextSync = now + .25;
                send(new SpikePacket { Kind = SpikeMessage.Sync, Full = Session == null,
                    Run = Session?.Snapshot.RunId ?? Guid.Empty, Epoch = Session?.Snapshot.Epoch ?? 0, Cursor = cursor });
            }
            if (Session == null || !Session.Started || Session.Paused || !movementEnabled)
            {
                nextMotion = now;
                return;
            }
            if (now + .000001 < nextMotion) return;
            nextMotion += PlayHost.StepSeconds;
            if (nextMotion <= now) nextMotion = now + PlayHost.StepSeconds;
            send(new SpikePacket { Kind = SpikeMessage.Motion, Run = Session.Snapshot.RunId,
                Epoch = Session.Snapshot.Epoch, Cursor = ++moveSequence, Input = input });
        }

        public void Receive(SpikePacket packet)
        {
            switch (packet.Kind)
            {
                case SpikeMessage.PlaySnapshot: ApplySnapshot(packet); break;
                case SpikeMessage.PlayEvent: ApplyEvent(packet); break;
                case SpikeMessage.Poses: ApplyPoses(packet); break;
            }
        }

        private void ApplySnapshot(SpikePacket packet)
        {
            var next = packet.Snapshot;
            var previous = ReadSnapshot();
            if (next == null || next.Version != ContractVersion.Current ||
                (next.Private != null && !next.Private.Player.Equals(player))) return;
            if (previous == null && !packet.Full) return;
            if (previous != null && (!Current(next.RunId, next.Epoch) ||
                next.Revision <= previous.Revision || next.SimulationTick < previous.SimulationTick ||
                next.LastEventSequence < previous.LastEventSequence)) return;

            Session = packet;
            foreach (var departed in poses.Keys.Where(id => !IsConnected(id)).ToArray())
                RemovePose(departed);
            desiredCursor = Math.Max(desiredCursor, next.LastEventSequence);
            // Only an explicit checkpoint replaces the cue cursor. Regular snapshots advertise missing cues.
            if (packet.Full)
            {
                cursor = Math.Max(cursor, next.LastEventSequence);
                foreach (var update in packet.RecentFeedback) ApplyFeedback(update);
            }
        }

        private void ApplyEvent(SpikePacket packet)
        {
            var cue = packet.Event;
            if (cue == null || cue.Version != ContractVersion.Current ||
                !Current(cue.RunId, cue.Epoch) || cue.Sequence <= cursor) return;
            desiredCursor = Math.Max(desiredCursor, cue.Sequence);
            if (cue.Sequence != cursor + 1) return;
            cursor = cue.Sequence;
            if (packet.Feedback != null) ApplyFeedback(packet.Feedback);
            listeners?.Invoke(cue);
        }

        private void ApplyFeedback(ActionFeedback feedback)
        {
            var key = (feedback.CommandVersion, feedback.CommandRun, feedback.CommandEpoch, feedback.CommandSequence);
            if (feedbackRevisions.TryGetValue(key, out long revision) && revision >= feedback.Revision) return;
            feedbackRevisions[key] = feedback.Revision;
            if (feedbackRevisions.Count > 128)
                feedbackRevisions.Remove(feedbackRevisions.OrderBy(pair => pair.Value).First().Key);
            ActionChanged?.Invoke(feedback);
        }

        private void ApplyPoses(SpikePacket packet)
        {
            if (!Current(packet.Run, packet.Epoch) || packet.Cursor <= poseSequence || packet.HostSeconds <= lastPoseTime) return;
            poseSequence = packet.Cursor;
            lastPoseTime = packet.HostSeconds;
            clockOffset = Math.Min(clockOffset, clock.Seconds - lastPoseTime);
            foreach (var departed in poses.Keys.Where(id => !packet.Poses.Any(pose => pose.Player.Equals(id))).ToArray())
                RemovePose(departed);
            foreach (var pose in packet.Poses)
            {
                if (!IsConnected(pose.Player)) continue;
                if (!poses.TryGetValue(pose.Player, out var buffer))
                {
                    buffer = new PlayPoseBuffer();
                    poses.Add(pose.Player, buffer);
                }
                buffer.Add(poseSequence, lastPoseTime, pose.Position);
                facing[pose.Player] = pose.Forward;
            }
        }

        private bool IsConnected(PlayerId id) => Session.Snapshot.Roster.Any(member => id.Equals(member.Player) && member.Connected);

        private void RemovePose(PlayerId id)
        {
            poses.Remove(id);
            facing.Remove(id);
        }

        private bool Current(Guid run, long epoch) => Session != null &&
            Session.Snapshot.RunId == run && Session.Snapshot.Epoch == epoch;

        private sealed class Subscription : IDisposable
        {
            private Action dispose;
            public Subscription(Action dispose) => this.dispose = dispose;
            public void Dispose() { dispose?.Invoke(); dispose = null; }
        }
    }
}
