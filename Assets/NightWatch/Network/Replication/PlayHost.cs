using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Replication
{
    /// <summary>Run-scoped dispatcher. Call from the original host's serialized network/update thread.</summary>
    public sealed class PlayHost
    {
        private const int HistoryLimit = 128;
        internal const int FeedbackLimit = 16;
        internal const double StepSeconds = 1.0 / ContractVersion.SimulationHz;
        private const double InputTimeout = .2;
        private const float MaxSpeed = 3;
        private const float Acceleration = 12;
        private readonly IMonotonicClock clock;
        private readonly IRunAuthority authority;
        private readonly Action<ulong, SpikePacket> send;
        private readonly Func<PlayerId, WorldVector> spawn;
        private readonly Func<WorldVector, bool> inBounds;
        private readonly Func<long, IReadOnlyList<PoseFact>, WorldFacts> capture;
        private readonly Func<PlayerId, CommandEnvelope, bool> allowAction;
        private readonly Dictionary<ulong, Peer> connections = new Dictionary<ulong, Peer>();
        private readonly HashSet<ulong> boundConnections = new HashSet<ulong>();
        private readonly Dictionary<ulong, Peer> players = new Dictionary<ulong, Peer>();
        private readonly Dictionary<long, (Peer Peer, Pending Action)> pending = new Dictionary<long, (Peer, Pending)>();
        private readonly List<(long Order, PlayActionState State, PlayReason Reason)> stepFeedback =
            new List<(long, PlayActionState, PlayReason)>();
        private bool stepping;
        private long admission, tick, revision, poseSequence, lastAuthorityEvent;
        private double nextStep, nextSnapshot;

        public PlayHost(ulong originalHost, IMonotonicClock clock, IRunAuthority authority, Guid run, long epoch,
            Action<ulong, SpikePacket> send, Func<PlayerId, WorldVector> spawn, Func<WorldVector, bool> inBounds,
            Func<long, IReadOnlyList<PoseFact>, WorldFacts> capture, Func<PlayerId, CommandEnvelope, bool> allowAction)
        {
            if (run == Guid.Empty || epoch < 0) throw new ArgumentException("Invalid run stream.");
            Roster = new RosterService(originalHost, clock);
            this.clock = clock;
            this.authority = authority ?? throw new ArgumentNullException(nameof(authority));
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            this.spawn = spawn ?? throw new ArgumentNullException(nameof(spawn));
            this.inBounds = inBounds ?? throw new ArgumentNullException(nameof(inBounds));
            this.capture = capture ?? throw new ArgumentNullException(nameof(capture));
            this.allowAction = allowAction ?? throw new ArgumentNullException(nameof(allowAction));
            Run = run;
            Epoch = epoch;
            nextStep = clock.Seconds + StepSeconds;
        }

        public Guid Run { get; }
        public long Epoch { get; }
        public RosterService Roster { get; }
        public event Action<ulong, PlayReason> MovementRejected;
        public event Action<RunEvent> AuthorityEvent;

        // Connection is an opaque token from NGO approval. Steam identity is obtained from the transport.
        public bool Connect(ulong connection, ulong authenticatedSteamId, out string reason)
        {
            if (boundConnections.Contains(connection))
            {
                reason = "Connection token already used";
                return false;
            }
            if (!Roster.Join(authenticatedSteamId, out reason)) return false;
            if (!players.TryGetValue(authenticatedSteamId, out var peer))
            {
                var player = HostCommandGateway.Player(authenticatedSteamId);
                var start = spawn(player);
                if (!inBounds(start)) throw new InvalidOperationException("Host spawn is outside the map.");
                peer = new Peer(authenticatedSteamId, player, start);
                players.Add(authenticatedSteamId, peer);
            }

            authority.ApplyRoster(new RosterEvent(ContractVersion.Current, Run, Epoch, ++admission, peer.Player, true));
            peer.Connection = connection;
            peer.Online = true;
            peer.MoveSequence = 0;
            peer.SyncAfter = 0;
            connections.Add(connection, peer);
            boundConnections.Add(connection);
            return true;
        }

        public void Disconnect(ulong connection)
        {
            if (!connections.TryGetValue(connection, out var peer)) return;
            connections.Remove(connection);
            peer.Online = false;
            peer.Initialized = false;
            peer.Input = peer.Velocity = default;
            peer.InputUntil = 0;
            var steamId = peer.SteamId;
            Roster.Disconnect(steamId);
            authority.ApplyRoster(new RosterEvent(ContractVersion.Current, Run, Epoch, ++admission, peer.Player, false));
            if (!Roster.Started) players.Remove(steamId);
        }

        public long NextSequence(ulong steamId) => players.TryGetValue(steamId, out var peer) ? peer.CommandSequence + 1 : 1;
        public PoseFact ReadPose(ulong steamId) => players[steamId].Pose;

        /// <summary>Host-only correction for a trusted, in-bounds relocation.</summary>
        public bool TryRelocateHostPlayer(ulong steamId, WorldVector position)
        {
            if (!players.TryGetValue(steamId, out var peer) || !peer.Online || !inBounds(position)) return false;
            peer.Position = position;
            peer.Input = peer.Velocity = default;
            peer.InputUntil = 0;
            return true;
        }
        public PlayReason LastMovementRejection(ulong steamId) => players[steamId].MovementReason;

        public void Receive(ulong connection, SpikePacket packet)
        {
            if (!connections.TryGetValue(connection, out var peer)) return;
            Roster.Tick();
            if (Roster.EndReason != null) return;
            switch (packet.Kind)
            {
                case SpikeMessage.Ready:
                    Roster.SetReady(peer.SteamId, packet.Ready);
                    break;
                case SpikeMessage.Command:
                    if (peer.Initialized) Admit(peer, packet.Command);
                    break;
                case SpikeMessage.Motion:
                    if (peer.Initialized) AcceptMotion(peer, packet);
                    break;
                case SpikeMessage.Sync:
                    Recover(peer, packet);
                    break;
            }
        }

        public void Advance()
        {
            Roster.Tick();
            if (Roster.EndReason != null) return;
            var now = clock.Seconds;
            if (Roster.CanStart && Roster.Start()) nextStep = now + StepSeconds;
            bool frozen = !Roster.Started || Roster.Paused;
            if (frozen)
            {
                nextStep = now + StepSeconds;
                foreach (var peer in connections.Values)
                {
                    peer.Input = peer.Velocity = default;
                    peer.InputUntil = 0;
                }
            }
            // Avoid a catch-up burst following a long editor/app stall.
            if (now - nextStep > 4 * StepSeconds) nextStep = now;

            while (now >= nextStep)
            {
                double stepTime = nextStep;
                nextStep += StepSeconds;
                foreach (var peer in connections.Values) Move(peer, stepTime);
                tick++;
                StepAuthority();
                PublishAuthorityEvents();
                PublishPoses(stepTime);
            }

            if (now >= nextSnapshot)
            {
                nextSnapshot = now + .1;
                foreach (var peer in connections.Values.Where(x => x.Initialized).ToArray())
                    SendSnapshot(peer, false);
                // Ready and rejoining listeners still need current spatial anchors during a frozen tick.
                if (frozen) PublishPoses(now);
            }
        }

        private void PublishPoses(double hostSeconds)
        {
            var packet = new SpikePacket { Kind = SpikeMessage.Poses, Run = Run, Epoch = Epoch,
                Cursor = ++poseSequence, HostSeconds = hostSeconds, Poses = OnlinePoses() };
            foreach (var peer in connections.Values.Where(x => x.Initialized).ToArray())
                send(peer.Connection, packet);
        }

        public void SendFull(ulong connection)
        {
            Roster.Tick();
            if (!connections.TryGetValue(connection, out var peer) || Roster.EndReason != null) return;
            peer.Initialized = true;
            SendSnapshot(peer, true);
        }

        private void Recover(Peer peer, SpikePacket request)
        {
            double now = clock.Seconds;
            if (now < peer.SyncAfter) return;
            peer.SyncAfter = now + .1;
            if (!peer.Initialized || request.Full)
            {
                // Full requests have no run yet. The authenticated connection determines the recipient.
                if (request.Full) SendFull(peer.Connection);
                return;
            }
            if (!Current(request.Run, request.Epoch) || request.Cursor < 0 || request.Cursor > peer.EventSequence) return;
            if (peer.History.Count > 0 && request.Cursor < peer.History.Peek().Event.Sequence - 1)
            {
                SendSnapshot(peer, true);
                return;
            }
            foreach (var packet in peer.History.Where(x => x.Event.Sequence > request.Cursor).ToArray())
                send(peer.Connection, packet);
        }

        private void SendSnapshot(Peer peer, bool full)
        {
            var source = authority.ReadSnapshot(peer.Player);
            if (source.Version != ContractVersion.Current || !Current(source.RunId, source.Epoch) ||
                source.SimulationTick != tick) throw new InvalidOperationException("Authority snapshot is outside the current host tick.");
            var slots = Roster.Slots.ToArray();
            var publicRoster = slots.Select(slot =>
            {
                var player = HostCommandGateway.Player(slot.SteamId);
                var member = source.Roster.FirstOrDefault(x => x.Player.Equals(player));
                string status = slot.Expired ? "Network.Expired" : !slot.Connected ? "Network.Reserved" :
                    Roster.Started && member != null ? member.Status : slot.Ready ? "Network.Ready" : "Network.Waiting";
                return new RosterMember(player, slot.Connected, status);
            }).ToArray();
            var own = source.Private != null && source.Private.Player.Equals(peer.Player) ? source.Private : null;
            var snapshot = new RunSnapshot(source.Version, Run, Epoch, ++revision, tick, peer.EventSequence,
                source.Phase, source.DeadlineTick, source.Integrity, publicRoster, source.Entries, source.Stash, source.Threats, own);
            send(peer.Connection, new SpikePacket { Kind = SpikeMessage.PlaySnapshot, Full = full, Snapshot = snapshot,
                Slots = slots, NextSequence = peer.CommandSequence + 1, Started = Roster.Started, Paused = Roster.Paused,
                Grace = Roster.GraceRemaining, RecentFeedback = full ? peer.Recent.Values.Select(x => x.Feedback)
                    .OrderBy(x => x.Revision).ToArray() : Array.Empty<ActionFeedback>() });
        }

        private void Admit(Peer peer, CommandEnvelope command)
        {
            if (command == null) return;
            if (command.Version != ContractVersion.Current || !Current(command.RunId, command.Epoch))
            {
                Reject(peer, command, PlayReason.WrongStream);
                return;
            }
            if (command.Sequence <= peer.CommandSequence)
            {
                // Only replay a receipt that already exists. A duplicate never produces a new admission or cue.
                if (peer.Recent.TryGetValue(command.Sequence, out var prior)) send(peer.Connection, prior);
                return;
            }
            if (command.Sequence != peer.CommandSequence + 1) { Reject(peer, command, PlayReason.SequenceGap); return; }
            if (!Roster.Started || Roster.Paused) { Reject(peer, command, PlayReason.RunInactive); return; }
            if (command.Action != "Cancel" && peer.Pending.Count >= FeedbackLimit / 2)
            { Reject(peer, command, PlayReason.Busy); return; }

            Pending cancelling = null;
            if (command.Action == "Cancel")
            {
                if (command.Args.Count != 1 || !command.Args.TryGetValue("sequence", out var text) ||
                    !long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long original) || original < 1)
                { Reject(peer, command, PlayReason.InvalidAction); return; }
                if (!peer.Pending.TryGetValue(original, out cancelling) || cancelling.Cancels != null ||
                    cancelling.CancelPending || !cancelling.Command.Target.Equals(command.Target))
                { Reject(peer, command, PlayReason.NoActiveAction); return; }
            }
            else
            {
                if (!allowAction(peer.Player, command)) { Reject(peer, command, PlayReason.InvalidAction); return; }
                var reach = Facts(tick).Reach.FirstOrDefault(x => x.Player.Equals(peer.Player) && x.Target.Equals(command.Target));
                if (reach == null || !reach.WithinReach) { Reject(peer, command, PlayReason.OutOfReach); return; }
                if (!reach.HasLineOfSight) { Reject(peer, command, PlayReason.Obstructed); return; }
            }

            var action = new Pending(admission + 1, command, cancelling);
            authority.Enqueue(new AcceptedIntent(peer.Player, action.Order, command));
            admission = action.Order;
            peer.CommandSequence = command.Sequence;
            peer.Pending.Add(command.Sequence, action);
            pending.Add(action.Order, (peer, action));
            if (cancelling != null) cancelling.CancelPending = true;
            Publish(peer, "Network.Action.Admitted", command.Target, action.Order, command, PlayActionState.Admitted);
        }

        private void Reject(Peer peer, CommandEnvelope command, PlayReason reason) =>
            Publish(peer, "Network.Action.Rejected", default, null, command, PlayActionState.Rejected, reason,
                remember: reason != PlayReason.WrongStream && reason != PlayReason.SequenceGap);

        /// <summary>Routes authority-owned execution feedback to the connection that owns the original admission.</summary>
        public void ReportAction(long authorityOrder, PlayActionState state, PlayReason reason)
        {
            if (stepping) stepFeedback.Add((authorityOrder, state, reason));
            else PublishActionResult(authorityOrder, state, reason);
        }

        private void StepAuthority()
        {
            var facts = Facts(tick);
            stepping = true;
            try { authority.Step(tick, facts); }
            finally { stepping = false; }
            foreach (var update in stepFeedback) PublishActionResult(update.Order, update.State, update.Reason);
            stepFeedback.Clear();
        }

        private void PublishActionResult(long authorityOrder, PlayActionState state, PlayReason reason)
        {
            if (!pending.TryGetValue(authorityOrder, out var entry) ||
                state < PlayActionState.InProgress || state > PlayActionState.Cancelled) return;
            if (state == PlayActionState.InProgress && entry.Action.InProgress) return;
            if (state == PlayActionState.InProgress) entry.Action.InProgress = true;
            else
            {
                pending.Remove(authorityOrder);
                entry.Peer.Pending.Remove(entry.Action.Command.Sequence);
                if (entry.Action.Cancels != null) entry.Action.Cancels.CancelPending = false;
            }
            Publish(entry.Peer, "Network.Action." + state, entry.Action.Command.Target, authorityOrder,
                entry.Action.Command, state, reason);
        }

        private void PublishAuthorityEvents()
        {
            foreach (var cue in authority.DrainEvents())
            {
                if (cue.Version != ContractVersion.Current || !Current(cue.RunId, cue.Epoch) ||
                    cue.Sequence <= lastAuthorityEvent || cue.SimulationTick != tick) continue;
                lastAuthorityEvent = cue.Sequence;
                AuthorityEvent?.Invoke(cue);
                if (cue.Kind == "Fixture.IntentAccepted" || cue.Kind == "Fixture.RosterApplied") continue;
                foreach (var peer in connections.Values.Where(x => x.Initialized).ToArray())
                    Publish(peer, cue.Kind, cue.Target);
            }
        }

        private void Publish(Peer peer, string kind, LocationId target, long? order = null, CommandEnvelope command = null,
            PlayActionState state = default, PlayReason reason = PlayReason.None, bool remember = true)
        {
            var cue = new RunEvent(ContractVersion.Current, Run, Epoch, ++peer.EventSequence, tick, kind, target, order);
            var packet = new SpikePacket { Kind = SpikeMessage.PlayEvent, Event = cue };
            if (command != null)
            {
                packet.Feedback = new ActionFeedback(cue.Sequence, command.Version, command.RunId, command.Epoch,
                    command.Sequence, order, target, state, reason);
                if (remember)
                {
                    peer.Recent[command.Sequence] = packet;
                    if (peer.Recent.Count > FeedbackLimit)
                    {
                        long oldest = peer.Recent.Where(x => !peer.Pending.ContainsKey(x.Key))
                            .OrderBy(x => x.Value.Event.Sequence).First().Key;
                        peer.Recent.Remove(oldest);
                    }
                }
            }
            peer.History.Enqueue(packet);
            if (peer.History.Count > HistoryLimit) peer.History.Dequeue();
            if (peer.Online && peer.Initialized) send(peer.Connection, packet);
        }

        private void AcceptMotion(Peer peer, SpikePacket packet)
        {
            if (!Current(packet.Run, packet.Epoch)) { RejectMovement(peer, PlayReason.WrongStream); return; }
            if (!Roster.Started || Roster.Paused) { RejectMovement(peer, PlayReason.RunInactive); return; }
            if (packet.Cursor <= peer.MoveSequence) { RejectMovement(peer, PlayReason.StaleMovement); return; }
            var input = packet.Input;
            float magnitudeSquared = PlayPoseBuffer.LengthSquared(input);
            if (input.Y != 0 || magnitudeSquared > 1.00001f)
            { RejectMovement(peer, PlayReason.InvalidMovement); return; }
            peer.MoveSequence = packet.Cursor;
            peer.Input = magnitudeSquared <= 1 ? input : PlayPoseBuffer.Scale(input, 1 / (float)Math.Sqrt(magnitudeSquared));
            peer.InputUntil = clock.Seconds + InputTimeout;
        }

        private void Move(Peer peer, double stepTime)
        {
            var input = stepTime < peer.InputUntil ? peer.Input : default;
            var velocity = PlayPoseBuffer.Scale(input, MaxSpeed);
            var change = PlayPoseBuffer.Subtract(velocity, peer.Velocity);
            float magnitude = (float)Math.Sqrt(PlayPoseBuffer.LengthSquared(change));
            float maxChange = Acceleration * (float)StepSeconds;
            if (magnitude > maxChange) change = PlayPoseBuffer.Scale(change, maxChange / magnitude);
            peer.Velocity = PlayPoseBuffer.Add(peer.Velocity, change);
            float speedSquared = PlayPoseBuffer.LengthSquared(peer.Velocity);
            if (speedSquared == 0) return;
            var position = PlayPoseBuffer.Add(peer.Position, PlayPoseBuffer.Scale(peer.Velocity, (float)StepSeconds));
            if (!inBounds(position))
            {
                if (peer.MovementReason != PlayReason.OutOfBounds) RejectMovement(peer, PlayReason.OutOfBounds);
                peer.Velocity = default;
                return;
            }
            peer.Position = position;
            if (peer.MovementReason == PlayReason.OutOfBounds) peer.MovementReason = PlayReason.None;
            float speed = (float)Math.Sqrt(speedSquared);
            if (speed > .001f) peer.Forward = PlayPoseBuffer.Scale(peer.Velocity, 1 / speed);
        }

        private void RejectMovement(Peer peer, PlayReason reason)
        {
            peer.MovementReason = reason;
            MovementRejected?.Invoke(peer.SteamId, reason);
        }

        private bool Current(Guid run, long epoch) => run == Run && epoch == Epoch;

        private PoseFact[] OnlinePoses() => connections.Values.OrderBy(x => x.SteamId).Select(x => x.Pose).ToArray();

        private WorldFacts Facts(long factTick)
        {
            var poses = OnlinePoses();
            var facts = capture(factTick, poses);
            if (facts == null || facts.SimulationTick != factTick)
                throw new InvalidOperationException("Host world facts require the requested tick.");
            return new WorldFacts(factTick, poses, facts.Reach, facts.Contacts);
        }

        private sealed class Peer
        {
            public Peer(ulong steamId, PlayerId player, WorldVector position)
            {
                SteamId = steamId;
                Player = player;
                Position = position;
            }

            public ulong SteamId { get; }
            public PlayerId Player { get; }
            public ulong Connection;
            public bool Online, Initialized;
            public long CommandSequence, EventSequence, MoveSequence;
            public double InputUntil, SyncAfter;
            public PlayReason MovementReason;
            public WorldVector Position, Input, Velocity;
            public WorldVector Forward = new WorldVector(0, 0, 1);
            public readonly Dictionary<long, Pending> Pending = new Dictionary<long, Pending>();
            public readonly Dictionary<long, SpikePacket> Recent = new Dictionary<long, SpikePacket>();
            public readonly Queue<SpikePacket> History = new Queue<SpikePacket>();
            public PoseFact Pose => new PoseFact(Player, Position, Forward);
        }

        private sealed class Pending
        {
            public Pending(long order, CommandEnvelope command, Pending cancels)
            {
                Order = order;
                Command = command;
                Cancels = cancels;
            }
            public long Order { get; }
            public CommandEnvelope Command { get; }
            public Pending Cancels { get; }
            public bool InProgress, CancelPending;
        }
    }
}
