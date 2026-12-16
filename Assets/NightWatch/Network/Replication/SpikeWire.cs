using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Replication
{
    public enum SpikeMessage : byte { Ready = 1, Command = 2, Snapshot = 3, Event = 4, Receipt = 5, End = 6 }
    public sealed class SpikePacket
    {
        public SpikeMessage Kind;
        public bool Ready;
        public CommandEnvelope Command;
        public RunSnapshot Snapshot;
        public RunEvent Event;
        public long NextSequence;
        public bool Started, Paused;
        public double Grace;
        public RosterSlot[] Slots = Array.Empty<RosterSlot>();
        public string Text = "";
    }
    /// <summary>Explicit bounded binary codec. No reflection serializer or peer-supplied identity.</summary>
    public static class SpikeWire
    {
        public const int MaxBytes = 32768;
        private const int Magic = 0x4E574831;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        public static byte[] Encode(SpikePacket p)
        {
            using var stream = new MemoryStream(); using var w = new BinaryWriter(stream, Utf8);
            w.Write(Magic); w.Write((byte)p.Kind);
            switch (p.Kind)
            {
                case SpikeMessage.Ready: w.Write(p.Ready); break;
                case SpikeMessage.Command:
                    var c = p.Command; Header(w, c.Version, c.RunId, c.Epoch); w.Write(c.Sequence);
                    Text(w, c.Action); Text(w, c.Target.Value); Count(w, c.Args.Count);
                    foreach (var pair in c.Args) { Text(w, pair.Key); Text(w, pair.Value); } break;
                case SpikeMessage.Event:
                    var e = p.Event; Header(w, e.Version, e.RunId, e.Epoch); w.Write(e.Sequence); w.Write(e.SimulationTick);
                    Text(w, e.Kind); Text(w, e.Target.Value ?? ""); Optional(w, e.AuthorityOrder); break;
                case SpikeMessage.Snapshot:
                    WriteSnapshot(w, p.Snapshot); w.Write(p.NextSequence); w.Write(p.Started); w.Write(p.Paused); w.Write(p.Grace);
                    Count(w, p.Slots.Length);
                    foreach (var slot in p.Slots) { w.Write(slot.SteamId); w.Write(slot.Connected); w.Write(slot.Ready); w.Write(slot.Expired); }
                    break;
                case SpikeMessage.Receipt: case SpikeMessage.End: Text(w, p.Text); break;
                default: throw new InvalidDataException("Unknown packet kind");
            }
            w.Flush(); if (stream.Length > MaxBytes) throw new InvalidDataException("Packet too large");
            return stream.ToArray();
        }
        public static SpikePacket Decode(byte[] bytes)
        {
            if (bytes == null || bytes.Length > MaxBytes) throw new InvalidDataException("Packet too large");
            using var stream = new MemoryStream(bytes, false); using var r = new BinaryReader(stream, Utf8);
            if (r.ReadInt32() != Magic) throw new InvalidDataException("Wrong spike protocol");
            var p = new SpikePacket { Kind = (SpikeMessage)r.ReadByte() };
            switch (p.Kind)
            {
                case SpikeMessage.Ready: p.Ready = r.ReadBoolean(); break;
                case SpikeMessage.Command:
                    ReadHeader(r, out var v, out var run, out var epoch); long sequence = r.ReadInt64();
                    string action = Text(r), target = Text(r); int n = Count(r, 8); var args = new Dictionary<string, string>();
                    for (int i = 0; i < n; i++) args.Add(Text(r), Text(r));
                    p.Command = new CommandEnvelope(v, run, epoch, sequence, action, new LocationId(target), args); break;
                case SpikeMessage.Event:
                    ReadHeader(r, out v, out run, out epoch); sequence = r.ReadInt64(); long tick = r.ReadInt64();
                    string kind = Text(r); target = Text(r);
                    p.Event = new RunEvent(v, run, epoch, sequence, tick, kind, Location(target), Optional(r)); break;
                case SpikeMessage.Snapshot:
                    p.Snapshot = ReadSnapshot(r); p.NextSequence = r.ReadInt64(); p.Started = r.ReadBoolean(); p.Paused = r.ReadBoolean(); p.Grace = r.ReadDouble();
                    if (p.NextSequence < 1 || !double.IsFinite(p.Grace) || p.Grace < 0 || p.Grace > 60) throw new InvalidDataException("Invalid session state");
                    n = Count(r, 4); p.Slots = new RosterSlot[n];
                    for (int i = 0; i < n; i++) p.Slots[i] = new RosterSlot { SteamId = r.ReadUInt64(), Connected = r.ReadBoolean(), Ready = r.ReadBoolean(), Expired = r.ReadBoolean() };
                    break;
                case SpikeMessage.Receipt: case SpikeMessage.End: p.Text = Text(r); break;
                default: throw new InvalidDataException("Unknown packet kind");
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing packet bytes");
            return p;
        }
        private static void WriteSnapshot(BinaryWriter w, RunSnapshot s)
        {
            Header(w, s.Version, s.RunId, s.Epoch); w.Write(s.Revision); w.Write(s.SimulationTick); w.Write(s.LastEventSequence);
            Text(w, s.Phase); Optional(w, s.DeadlineTick); w.Write(s.Integrity);
            Count(w, s.Roster.Count); foreach (var x in s.Roster) { Text(w, x.Player.Value); w.Write(x.Connected); Text(w, x.Status); }
            Count(w, s.Entries.Count); foreach (var x in s.Entries) { Text(w, x.Location.Value); w.Write(x.Integrity); Text(w, x.Status); }
            Items(w, s.Stash);
            Count(w, s.Threats.Count); foreach (var x in s.Threats) { Text(w, x.Obligation.Value); Text(w, x.Target.Value); Text(w, x.Category); Text(w, x.Status); Optional(w, x.DeadlineTick); }
            w.Write(s.Private != null);
            if (s.Private != null) { Text(w, s.Private.Player.Value); Items(w, s.Private.Inventory); w.Write(s.Private.Battery); w.Write(s.Private.FlashlightOn); Text(w, s.Private.PrivateResult); }
        }
        private static RunSnapshot ReadSnapshot(BinaryReader r)
        {
            ReadHeader(r, out var v, out var run, out var epoch); long revision = r.ReadInt64(), tick = r.ReadInt64(), watermark = r.ReadInt64();
            if (revision < 0 || tick < 0 || watermark < 0) throw new InvalidDataException("Negative snapshot counters");
            string phase = Text(r); long? deadline = Optional(r); int integrity = r.ReadInt32();
            int n = Count(r, 4); var roster = new RosterMember[n];
            for (int i = 0; i < n; i++) roster[i] = new RosterMember(new PlayerId(Text(r)), r.ReadBoolean(), Text(r));
            n = Count(r, 128); var entries = new EntryState[n];
            for (int i = 0; i < n; i++) entries[i] = new EntryState(new LocationId(Text(r)), r.ReadInt32(), Text(r));
            var stash = Items(r); n = Count(r, 128); var threats = new ThreatStatus[n];
            for (int i = 0; i < n; i++) threats[i] = new ThreatStatus(new ObligationId(Text(r)), new LocationId(Text(r)), Text(r), Text(r), Optional(r));
            PlayerView view = null;
            if (r.ReadBoolean()) view = new PlayerView(new PlayerId(Text(r)), Items(r), r.ReadSingle(), r.ReadBoolean(), Text(r));
            return new RunSnapshot(v, run, epoch, revision, tick, watermark, phase, deadline, integrity, roster, entries, stash, threats, view);
        }
        private static void Header(BinaryWriter w, int v, Guid run, long epoch) { w.Write(v); w.Write(run.ToByteArray()); w.Write(epoch); }
        private static void ReadHeader(BinaryReader r, out int v, out Guid run, out long epoch)
        {
            v = r.ReadInt32(); var id = r.ReadBytes(16); if (id.Length != 16) throw new EndOfStreamException();
            run = new Guid(id); epoch = r.ReadInt64();
            if (v != ContractVersion.Current || run == Guid.Empty || epoch < 0) throw new InvalidDataException("Invalid contract stream");
        }
        private static LocationId Location(string value) => value.Length == 0 ? default : new LocationId(value);
        private static void Items(BinaryWriter w, IReadOnlyList<ItemStack> items) { Count(w, items.Count); foreach (var x in items) { Text(w, x.Item); w.Write(x.Count); } }
        private static ItemStack[] Items(BinaryReader r) { var a = new ItemStack[Count(r, 128)]; for (int i = 0; i < a.Length; i++) a[i] = new ItemStack(Text(r), r.ReadInt32()); return a; }
        private static void Optional(BinaryWriter w, long? n) { w.Write(n.HasValue); if (n.HasValue) w.Write(n.Value); }
        private static long? Optional(BinaryReader r) => r.ReadBoolean() ? r.ReadInt64() : (long?)null;
        private static void Count(BinaryWriter w, int n) { if (n < 0 || n > 128) throw new InvalidDataException("Collection limit"); w.Write(n); }
        private static int Count(BinaryReader r, int max) { int n = r.ReadInt32(); if (n < 0 || n > max) throw new InvalidDataException("Collection limit"); return n; }
        private static void Text(BinaryWriter w, string text)
        { var bytes = Utf8.GetBytes(text); if (bytes.Length > 256) throw new InvalidDataException("String limit"); w.Write((ushort)bytes.Length); w.Write(bytes); }
        private static string Text(BinaryReader r)
        { int n = r.ReadUInt16(); if (n > 256) throw new InvalidDataException("String limit"); var bytes = r.ReadBytes(n); if (bytes.Length != n) throw new EndOfStreamException(); return Utf8.GetString(bytes); }
    }
}
