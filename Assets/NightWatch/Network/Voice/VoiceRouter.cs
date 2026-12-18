using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Voice
{
    public readonly struct VoiceFacts
    {
        public VoiceFacts(WorldVector position, bool downed = false) { Position = position; Downed = downed; }
        public WorldVector Position { get; }
        public bool Downed { get; }
    }

    /// <summary>Host-thread voice relay. Connection tokens and pose facts come from the host.</summary>
    public sealed class VoiceRouter
    {
        private const double PacketsPerSecond = 50;
        private const double Burst = 8;
        private readonly IMonotonicClock clock;
        private readonly Func<PlayerId, VoiceFacts?> facts;
        private readonly Action<ulong, VoicePacket> sendAudio;
        private readonly Action<ulong, VoiceRoster> sendRoster;
        private readonly Dictionary<ulong, Peer> connected = new Dictionary<ulong, Peer>();
        private readonly HashSet<ulong> usedConnections = new HashSet<ulong>();
        private readonly float near, far;
        private long revision;

        public VoiceRouter(IMonotonicClock clock, Func<PlayerId, VoiceFacts?> facts, Action<ulong, VoicePacket> sendAudio,
            Action<ulong, VoiceRoster> sendRoster, float near = VoiceSpatial.NearMetres, float far = VoiceSpatial.FarMetres)
        {
            VoiceSpatial.CheckRange(near, far);
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.facts = facts ?? throw new ArgumentNullException(nameof(facts));
            this.sendAudio = sendAudio ?? throw new ArgumentNullException(nameof(sendAudio));
            this.sendRoster = sendRoster ?? throw new ArgumentNullException(nameof(sendRoster));
            this.near = near;
            this.far = far;
        }

        public bool Join(ulong connection, PlayerId authenticatedPlayer)
        {
            if (!authenticatedPlayer.IsValid || connected.Count >= VoiceWire.MaxPeers || usedConnections.Contains(connection) ||
                IsConnected(authenticatedPlayer)) return false;
            usedConnections.Add(connection);
            connected.Add(connection, new Peer(authenticatedPlayer, ++revision, clock.Seconds));
            PublishRoster();
            return true;
        }

        public void Leave(ulong connection)
        {
            if (!connected.Remove(connection)) return;
            revision++;
            PublishRoster();
        }

        public bool SetMuted(ulong connection, PlayerId speaker, bool muted)
        {
            if (!connected.TryGetValue(connection, out var listener) || listener.Player.Equals(speaker)) return false;
            if (!muted) return listener.Muted.Remove(speaker);
            if (!IsConnected(speaker)) return false;
            if (listener.Muted.Count == VoiceWire.MaxPeers) listener.Muted.RemoveWhere(id => !IsConnected(id));
            return listener.Muted.Add(speaker);
        }

        public void Receive(ulong connection, byte[] bytes)
        {
            if (!connected.TryGetValue(connection, out var source) ||
                !VoiceWire.TryDecode(bytes, out var upload) || upload.Generation != 0 ||
                !upload.Sender.Equals(source.Player) || !source.Admit(upload.Sequence, clock.Seconds)) return;

            var from = facts(source.Player);
            if (!from.HasValue || from.Value.Downed) return;
            var relay = upload.Bind(source.Player, source.Generation);
            foreach (var entry in connected)
            {
                var listener = entry.Value;
                if (entry.Key == connection || listener.Muted.Contains(source.Player)) continue;
                var to = facts(listener.Player);
                if (!to.HasValue || to.Value.Downed) continue;
                if (VoiceSpatial.Evaluate(to.Value.Position, from.Value.Position, default, near, far).Gain > 0)
                    sendAudio(entry.Key, relay);
            }
        }

        private bool IsConnected(PlayerId player) => connected.Values.Any(peer => peer.Player.Equals(player));

        private void PublishRoster()
        {
            var roster = new VoiceRoster(revision, connected.Values.Select(peer => new VoicePresence(peer.Player, peer.Generation)));
            foreach (var entry in connected) sendRoster(entry.Key, roster);
        }

        private sealed class Peer
        {
            public Peer(PlayerId player, long generation, double seconds)
            { Player = player; Generation = generation; budgetTime = seconds; }

            public PlayerId Player { get; }
            public long Generation { get; }
            public HashSet<PlayerId> Muted { get; } = new HashSet<PlayerId>();
            private double budgetTime, tokens = Burst;
            private long highest;
            private ulong seen;

            public bool Admit(long sequence, double seconds)
            {
                long age = highest - sequence;
                if (age >= 64 || (age >= 0 && (seen & (1UL << (int)age)) != 0)) return false;

                tokens = Math.Min(Burst, tokens + (seconds - budgetTime) * PacketsPerSecond);
                budgetTime = seconds;
                if (tokens < 1) return false;
                tokens--;
                if (age < 0)
                {
                    seen = age <= -64 ? 1 : (seen << (int)-age) | 1UL;
                    highest = sequence;
                }
                else seen |= 1UL << (int)age;
                return true;
            }
        }
    }
}
