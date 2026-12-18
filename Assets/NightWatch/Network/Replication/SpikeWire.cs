using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Replication
{
    public enum SpikeMessage : byte
    {
        Ready = 1, Command, Snapshot, Event, Receipt, End,
        PlaySnapshot, PlayEvent, Motion, Poses, Sync
    }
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
        public bool Full;
        public Guid Run;
        public long Epoch, Cursor;
        public double HostSeconds;
        public WorldVector Input;
        public PoseFact[] Poses = Array.Empty<PoseFact>();
        public ActionFeedback Feedback;
        public ActionFeedback[] RecentFeedback = Array.Empty<ActionFeedback>();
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
                case SpikeMessage.PlayEvent:
                    WriteEvent(w, p.Event);
                    if (p.Kind == SpikeMessage.PlayEvent)
                    {
                        w.Write(p.Feedback != null);
                        if (p.Feedback != null) WriteFeedback(w, p.Feedback);
                    }
                    break;
                case SpikeMessage.Snapshot:
                case SpikeMessage.PlaySnapshot:
                    WriteSnapshot(w, p.Snapshot); w.Write(p.NextSequence); w.Write(p.Started); w.Write(p.Paused); w.Write(p.Grace);
                    Count(w, p.Slots.Length);
                    foreach (var slot in p.Slots) { w.Write(slot.SteamId); w.Write(slot.Connected); w.Write(slot.Ready); w.Write(slot.Expired); }
                    if (p.Kind == SpikeMessage.PlaySnapshot)
                    {
                        w.Write(p.Full); Count(w, p.RecentFeedback.Length);
                        foreach (var feedback in p.RecentFeedback) WriteFeedback(w, feedback);
                    }
                    break;
                case SpikeMessage.Motion:
                    WritePlayHeader(w, p); Vector(w, p.Input);
                    break;
                case SpikeMessage.Poses:
                    WritePlayHeader(w, p); w.Write(p.HostSeconds); Count(w, p.Poses.Length);
                    foreach (var pose in p.Poses) { Text(w, pose.Player.Value); Vector(w, pose.Position); Vector(w, pose.Forward); }
                    break;
                case SpikeMessage.Sync:
                    w.Write(p.Full);
                    if (!p.Full) WritePlayHeader(w, p);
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
                    ReadHeader(r, out var v, out var run, out var epoch, checkVersion: false);
                    long sequence = r.ReadInt64();
                    string action = Text(r), target = Text(r); int n = Count(r, 8); var args = new Dictionary<string, string>();
                    for (int i = 0; i < n; i++) args.Add(Text(r), Text(r));
                    p.Command = new CommandEnvelope(v, run, epoch, sequence, action, new LocationId(target), args); break;
                case SpikeMessage.Event:
                case SpikeMessage.PlayEvent:
                    p.Event = ReadEvent(r);
                    if (p.Kind == SpikeMessage.PlayEvent && r.ReadBoolean())
                    {
                        p.Feedback = ReadFeedback(r);
                        if (p.Feedback.Revision != p.Event.Sequence || p.Feedback.AuthorityOrder != p.Event.AuthorityOrder ||
                            !p.Feedback.Target.Equals(p.Event.Target)) throw new InvalidDataException("Mismatched action feedback");
                    }
                    break;
                case SpikeMessage.Snapshot:
                case SpikeMessage.PlaySnapshot:
                    p.Snapshot = ReadSnapshot(r); p.NextSequence = r.ReadInt64(); p.Started = r.ReadBoolean(); p.Paused = r.ReadBoolean(); p.Grace = r.ReadDouble();
                    if (p.NextSequence < 1 || !double.IsFinite(p.Grace) || p.Grace < 0 || p.Grace > 60) throw new InvalidDataException("Invalid session state");
                    n = Count(r, 4); p.Slots = new RosterSlot[n];
                    for (int i = 0; i < n; i++) p.Slots[i] = new RosterSlot { SteamId = r.ReadUInt64(), Connected = r.ReadBoolean(), Ready = r.ReadBoolean(), Expired = r.ReadBoolean() };
                    if (p.Kind == SpikeMessage.PlaySnapshot)
                    {
                        p.Full = r.ReadBoolean();
                        p.RecentFeedback = new ActionFeedback[Count(r, p.Full ? PlayHost.FeedbackLimit : 0)];
                        for (int i = 0; i < p.RecentFeedback.Length; i++)
                        {
                            var feedback = ReadFeedback(r);
                            if (feedback.Revision > p.Snapshot.LastEventSequence) throw new InvalidDataException("Feedback exceeds checkpoint");
                            p.RecentFeedback[i] = feedback;
                        }
                    }
                    break;
                case SpikeMessage.Motion:
                    ReadPlayHeader(r, p, 1); p.Input = Vector(r);
                    break;
                case SpikeMessage.Poses:
                    ReadPlayHeader(r, p, 1); p.HostSeconds = r.ReadDouble();
                    if (!double.IsFinite(p.HostSeconds) || p.HostSeconds < 0) throw new InvalidDataException("Invalid pose clock");
                    p.Poses = new PoseFact[Count(r, 4)];
                    var players = new HashSet<PlayerId>();
                    for (int i = 0; i < p.Poses.Length; i++)
                    {
                        var player = new PlayerId(Text(r));
                        if (!players.Add(player)) throw new InvalidDataException("Duplicate pose sender");
                        p.Poses[i] = new PoseFact(player, Vector(r), Vector(r));
                    }
                    break;
                case SpikeMessage.Sync:
                    p.Full = r.ReadBoolean();
                    if (!p.Full) ReadPlayHeader(r, p, 0);
                    break;
                case SpikeMessage.Receipt: case SpikeMessage.End: p.Text = Text(r); break;
                default: throw new InvalidDataException("Unknown packet kind");
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing packet bytes");
            return p;
        }
        private static void WriteEvent(BinaryWriter w, RunEvent cue)
        {
            Header(w, cue.Version, cue.RunId, cue.Epoch);
            w.Write(cue.Sequence); w.Write(cue.SimulationTick); Text(w, cue.Kind);
            Text(w, cue.Target.Value ?? ""); Optional(w, cue.AuthorityOrder);
        }

        private static RunEvent ReadEvent(BinaryReader r)
        {
            ReadHeader(r, out var version, out var run, out var epoch);
            long sequence = r.ReadInt64(), tick = r.ReadInt64();
            if (sequence < 1 || tick < 0) throw new InvalidDataException("Invalid event counters");
            return new RunEvent(version, run, epoch, sequence, tick, Text(r), Location(Text(r)), Optional(r));
        }

        private static void WriteFeedback(BinaryWriter w, ActionFeedback feedback)
        {
            w.Write(feedback.Revision);
            Header(w, feedback.CommandVersion, feedback.CommandRun, feedback.CommandEpoch);
            w.Write(feedback.CommandSequence); Optional(w, feedback.AuthorityOrder);
            Text(w, feedback.Target.Value ?? ""); w.Write((byte)feedback.State); w.Write((byte)feedback.Reason);
        }

        private static ActionFeedback ReadFeedback(BinaryReader r)
        {
            long revision = r.ReadInt64();
            ReadHeader(r, out var version, out var run, out var epoch, checkVersion: false);
            long sequence = r.ReadInt64();
            long? order = Optional(r);
            var target = Location(Text(r));
            var state = (PlayActionState)r.ReadByte();
            var reason = (PlayReason)r.ReadByte();
            if (revision < 1 || sequence < 1 || order < 1 ||
                !Enum.IsDefined(typeof(PlayActionState), state) || !Enum.IsDefined(typeof(PlayReason), reason))
                throw new InvalidDataException("Invalid action feedback");
            return new ActionFeedback(revision, version, run, epoch, sequence, order, target, state, reason);
        }

        private static void WritePlayHeader(BinaryWriter w, SpikePacket p)
        {
            Header(w, ContractVersion.Current, p.Run, p.Epoch);
            w.Write(p.Cursor);
        }

        private static void ReadPlayHeader(BinaryReader r, SpikePacket p, long minimum)
        {
            ReadHeader(r, out _, out p.Run, out p.Epoch);
            p.Cursor = r.ReadInt64();
            if (p.Cursor < minimum) throw new InvalidDataException("Invalid stream sequence");
        }

        private static void Vector(BinaryWriter w, WorldVector value)
        { w.Write(value.X); w.Write(value.Y); w.Write(value.Z); }
        private static WorldVector Vector(BinaryReader r) => new WorldVector(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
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
        private static void ReadHeader(BinaryReader r, out int v, out Guid run, out long epoch, bool checkVersion = true)
        {
            v = r.ReadInt32(); var id = r.ReadBytes(16); if (id.Length != 16) throw new EndOfStreamException();
            run = new Guid(id); epoch = r.ReadInt64();
            if (v < 1 || (checkVersion && v != ContractVersion.Current) || run == Guid.Empty || epoch < 0)
                throw new InvalidDataException("Invalid contract stream");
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
