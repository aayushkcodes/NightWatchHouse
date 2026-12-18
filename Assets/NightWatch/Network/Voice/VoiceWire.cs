using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NightWatch.Contracts;

namespace NightWatch.Network.Voice
{
    public static class VoiceWire
    {
        public const int Version = 1;
        public const int MaxPayload = 1024;
        public const int MaxBytes = 1120;
        public const int MaxPeers = 4;
        private const uint Magic = 0x3156574e;
        private const int MaxIdBytes = 64;
        private const byte Data = 1, Presence = 2, Mute = 3;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);

        public static byte[] Encode(VoicePacket packet) => Write(Data, writer =>
        {
            if (packet.Version != Version || packet.Generation < 0 || packet.Sequence < 1 || packet.TimestampMilliseconds < 0)
                throw new ArgumentException("Invalid voice header.");
            WriteId(writer, packet.Sender);
            writer.Write(packet.Generation);
            writer.Write(packet.Sequence);
            writer.Write(packet.TimestampMilliseconds);
            writer.Write((ushort)packet.Payload.Length);
            writer.Write(packet.Payload.Span);
        });

        public static bool TryDecode(byte[] bytes, out VoicePacket packet) => TryRead(bytes, Data, reader =>
        {
            var sender = ReadId(reader);
            long generation = reader.ReadInt64(), sequence = reader.ReadInt64(), timestamp = reader.ReadInt64();
            int length = reader.ReadUInt16();
            if (generation < 0 || sequence < 1 || timestamp < 0 || length < 1 || length > MaxPayload ||
                reader.BaseStream.Length - reader.BaseStream.Position != length) return null;
            return new VoicePacket(Version, sender, generation, sequence, timestamp, reader.ReadBytes(length).AsSpan());
        }, out packet);

        public static byte[] EncodeRoster(VoiceRoster roster) => Write(Presence, writer =>
        {
            if (roster.Revision < 1 || roster.Peers.Count > MaxPeers) throw new ArgumentException("Invalid voice roster.");
            writer.Write(roster.Revision);
            writer.Write((byte)roster.Peers.Count);
            foreach (var member in roster.Peers)
            {
                WriteId(writer, member.Player);
                writer.Write(member.Generation);
            }
        });

        public static bool TryDecodeRoster(byte[] bytes, out VoiceRoster roster) => TryRead(bytes, Presence, reader =>
        {
            long revision = reader.ReadInt64();
            int count = reader.ReadByte();
            if (revision < 1 || count > MaxPeers) return null;
            var peers = new VoicePresence[count];
            var seen = new HashSet<PlayerId>();
            for (int i = 0; i < count; i++)
            {
                var player = ReadId(reader);
                long generation = reader.ReadInt64();
                if (generation < 1 || !seen.Add(player)) return null;
                peers[i] = new VoicePresence(player, generation);
            }
            return new VoiceRoster(revision, peers);
        }, out roster);

        public static byte[] EncodeMute(PlayerId speaker, bool muted) => Write(Mute, writer =>
        {
            WriteId(writer, speaker);
            writer.Write((byte)(muted ? 1 : 0));
        });

        public static bool TryDecodeMute(byte[] bytes, out VoiceMute mute) => TryRead(bytes, Mute, reader =>
        {
            var speaker = ReadId(reader);
            int value = reader.ReadByte();
            return value <= 1 ? new VoiceMute(speaker, value == 1) : null;
        }, out mute);

        private static byte[] Write(byte kind, Action<BinaryWriter> body)
        {
            using var stream = new MemoryStream();
            using var writer = new BinaryWriter(stream, Utf8);
            writer.Write(Magic);
            writer.Write((byte)Version);
            writer.Write(kind);
            body(writer);
            writer.Flush();
            return stream.ToArray();
        }

        private static bool TryRead<T>(byte[] bytes, byte kind, Func<BinaryReader, T> body, out T result) where T : class
        {
            result = null;
            if (bytes == null || bytes.Length < 6 || bytes.Length > MaxBytes) return false;
            using var stream = new MemoryStream(bytes, writable: false);
            using var reader = new BinaryReader(stream, Utf8);
            try
            {
                if (reader.ReadUInt32() != Magic || reader.ReadByte() != Version || reader.ReadByte() != kind) return false;
                T value = body(reader);
                if (value == null || stream.Position != stream.Length) return false;
                result = value;
                return true;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidDataException || ex is ArgumentException)
            {
                return false;
            }
        }

        private static void WriteId(BinaryWriter writer, PlayerId player)
        {
            if (!player.IsValid) throw new ArgumentException("Voice player is missing.");
            byte[] bytes = Utf8.GetBytes(player.Value);
            if (bytes.Length > MaxIdBytes) throw new ArgumentException("Voice player exceeds limit.");
            writer.Write((byte)bytes.Length);
            writer.Write(bytes);
        }

        private static PlayerId ReadId(BinaryReader reader)
        {
            int count = reader.ReadByte();
            if (count < 1 || count > MaxIdBytes) throw new InvalidDataException("Voice player length.");
            byte[] bytes = reader.ReadBytes(count);
            if (bytes.Length != count) throw new EndOfStreamException();
            return new PlayerId(Utf8.GetString(bytes));
        }
    }
}
