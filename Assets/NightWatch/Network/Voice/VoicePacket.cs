using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;

namespace NightWatch.Network.Voice
{
    /// <summary>Transient audio. Generation zero is an upload. The host stamps every relay.</summary>
    public sealed class VoicePacket
    {
        private readonly byte[] payload;

        public VoicePacket(int version, PlayerId sender, long generation, long sequence, long timestampMilliseconds,
            ReadOnlySpan<byte> payload)
            : this(version, sender, generation, sequence, timestampMilliseconds, CopyPayload(payload)) { }

        private VoicePacket(int version, PlayerId sender, long generation, long sequence, long timestampMilliseconds,
            byte[] payload)
        {
            Version = version;
            Sender = sender;
            Generation = generation;
            Sequence = sequence;
            TimestampMilliseconds = timestampMilliseconds;
            this.payload = payload;
        }

        public int Version { get; }
        public PlayerId Sender { get; }
        public long Generation { get; }
        public long Sequence { get; }
        public long TimestampMilliseconds { get; }
        public ReadOnlyMemory<byte> Payload => payload;

        internal VoicePacket Bind(PlayerId player, long generation) =>
            new VoicePacket(VoiceWire.Version, player, generation, Sequence, TimestampMilliseconds, payload);

        private static byte[] CopyPayload(ReadOnlySpan<byte> bytes)
        {
            if (bytes.Length < 1 || bytes.Length > VoiceWire.MaxPayload) throw new ArgumentException("Voice payload size.");
            return bytes.ToArray();
        }
    }

    public readonly struct VoicePresence
    {
        public VoicePresence(PlayerId player, long generation) { Player = player; Generation = generation; }
        public PlayerId Player { get; }
        public long Generation { get; }
    }

    public sealed class VoiceRoster
    {
        public VoiceRoster(long revision, IEnumerable<VoicePresence> peers)
        {
            Revision = revision;
            Peers = Array.AsReadOnly(peers.ToArray());
        }
        public long Revision { get; }
        public IReadOnlyList<VoicePresence> Peers { get; }
    }

    public sealed class VoiceMute
    {
        public VoiceMute(PlayerId speaker, bool muted) { Speaker = speaker; Muted = muted; }
        public PlayerId Speaker { get; }
        public bool Muted { get; }
    }
}
