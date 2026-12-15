using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Security.Cryptography;
namespace NightWatch.Simulation
{
    /// <summary>Host-internal schema 1 binary archive. Explicit scalars only; no arbitrary objects or voice.</summary>
    internal static class ReplayArchive
    {
        private const int Magic = 0x4E575250;
        private const int MaxInputs = 200000;
        private const long MaxBytes = 256L * 1024 * 1024;
        private const int MaxStringBytes = 4096;
        private static readonly Encoding Utf8 = new UTF8Encoding(false, true);
        private static void Put(BinaryWriter w, int value) => w.Write(value);
        private static void Put(BinaryWriter w, long value) => w.Write(value);
        private static void Put(BinaryWriter w, ulong value) => w.Write(value);
        private static void Put(BinaryWriter w, bool value) => w.Write(value);
        private static void Put(BinaryWriter w, double value) => w.Write(value);
        private static void Put(BinaryWriter w, long? value) { w.Write(value.HasValue); if (value.HasValue) w.Write(value.Value); }
        private static void Put(BinaryWriter w, string value)
        {
            if (value == null) { w.Write(-1); return; }
            var data = Utf8.GetBytes(value);
            if (data.Length > MaxStringBytes) throw new ArgumentException("Replay string exceeds archive limit.");
            w.Write(data.Length); w.Write(data);
        }
        private static string Text(BinaryReader r)
        {
            var count = r.ReadInt32();
            if (count == -1) return null;
            if (count < 0 || count > MaxStringBytes) throw new ArgumentException("Invalid replay string length.");
            var bytes = r.ReadBytes(count); if (bytes.Length != count) throw new EndOfStreamException();
            return Utf8.GetString(bytes);
        }
        private static int Count(BinaryReader r, int max)
        { var count = r.ReadInt32(); if (count < 0 || count > max) throw new ArgumentException("Invalid replay record count."); return count; }
        private static void Header(BinaryWriter w, ReplayHeader h)
        {
            w.Write(Magic); w.Write(h.SchemaVersion); Put(w, h.RandomVersion); w.Write(h.Seed); w.Write(h.InitialNight);
            Put(w, h.Build); Put(w, h.RouteBuild); Put(w, h.MapVersion); Put(w, h.RouteVersion); Put(w, h.Difficulty);
            w.Write(h.Roster.Count); foreach (var actor in h.Roster) w.Write(actor);
            w.Write(h.ConfigVersions.Count); foreach (var v in h.ConfigVersions) Put(w, v);
            Put(w, h.ConfigurationFingerprint);
        }
        private static void Match(bool matches)
        { if (!matches) throw new ArgumentException("Replay configuration mismatch: schema/seed/build/map/route/difficulty/roster/content differs."); }
        private static void Header(BinaryReader r, ReplayHeader h)
        {
            Match(r.ReadInt32() == Magic); Match(r.ReadInt32() == h.SchemaVersion); Match(Text(r) == h.RandomVersion);
            Match(r.ReadUInt64() == h.Seed); Match(r.ReadInt32() == h.InitialNight);
            Match(Text(r) == h.Build); Match(Text(r) == h.RouteBuild); Match(Text(r) == h.MapVersion); Match(Text(r) == h.RouteVersion); Match(Text(r) == h.Difficulty);
            Match(Count(r, 4) == h.Roster.Count); foreach (var actor in h.Roster) Match(r.ReadInt32() == actor);
            Match(Count(r, 7) == h.ConfigVersions.Count); foreach (var v in h.ConfigVersions) Match(Text(r) == v);
            Match(Text(r) == h.ConfigurationFingerprint);
        }
        internal static void Write(RecordedRun trace, Stream stream, long maxBytes)
        {
            if (stream == null || !stream.CanWrite || !stream.CanSeek) throw new ArgumentException("Replay archive requires a writable seekable stream.");
            if (trace.Inputs.Count > MaxInputs) throw new ArgumentException("Replay exceeds archive ingress limit.");
            if (maxBytes <= 0 || maxBytes > MaxBytes) throw new ArgumentOutOfRangeException(nameof(maxBytes));
            using (var bounded = new BoundedWriteStream(stream, maxBytes))
            using (var w = new BinaryWriter(bounded, Utf8, true))
            {
                Header(w, trace.Header); w.Write(trace.Inputs.Count);
                for (var i = 0; i < trace.Inputs.Count; i++) { Input(w, trace.Inputs[i]); Put(w, Digest(trace.Frames[i])); }
                w.Flush();
            }
        }
        // Check BEFORE every write. Failure leaves at most maxBytes of partial output; the caller discards it.
        // The destination remains open so the host can remove its temporary file after any I/O failure.
        private sealed class BoundedWriteStream : Stream
        {
            private readonly Stream destination;
            private readonly long limit;
            private long written;
            internal BoundedWriteStream(Stream destination, long limit) { this.destination = destination; this.limit = limit; }
            public override bool CanRead => false;
            public override bool CanSeek => false;
            public override bool CanWrite => true;
            public override long Length => written;
            public override long Position { get => written; set => throw new NotSupportedException(); }
            public override void Flush() => destination.Flush();
            public override void Write(byte[] buffer, int offset, int count)
            {
                if (count > limit - written) throw new ArgumentException("Replay exceeds archive byte limit before write.");
                destination.Write(buffer, offset, count); written += count;
            }
            public override void WriteByte(byte value)
            {
                if (written == limit) throw new ArgumentException("Replay exceeds archive byte limit before write.");
                destination.WriteByte(value); written++;
            }
            public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
        }
        internal static RunRecording Read(Stream stream, ReplayConfiguration config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (stream == null || !stream.CanRead || !stream.CanSeek || stream.Length - stream.Position > MaxBytes)
                throw new ArgumentException("Replay archive requires a readable seekable stream within the byte limit.");
            try
            {
                using (var r = new BinaryReader(stream, Utf8, true))
                {
                    Header(r, config.Header); var count = Count(r, MaxInputs); var run = new RunRecording(config);
                    for (var i = 0; i < count; i++)
                    {
                        run.Submit(Input(r));
                        if (Text(r) != Digest(run.FrameAt(i))) throw new ArgumentException("Replay diverged at ingress sequence " + (i + 1) + ".");
                    }
                    if (stream.Position != stream.Length) throw new ArgumentException("Replay archive contains trailing data.");
                    return run;
                }
            }
            catch (EndOfStreamException e) { throw new ArgumentException("Replay archive is truncated.", e); }
            catch (DecoderFallbackException e) { throw new ArgumentException("Replay archive has invalid UTF-8.", e); }
        }
        private static string Digest(ReplayFrame frame)
        {
            using (var data = new MemoryStream()) using (var w = new BinaryWriter(data, Utf8, true)) using (var sha = SHA256.Create())
            { Frame(w, frame); w.Flush(); return BitConverter.ToString(sha.ComputeHash(data.ToArray())).Replace("-", ""); }
        }
        private static void Input(BinaryWriter w, ReplayInput input)
        {
            w.Write((int)input.Kind); w.Write(input.Tick);
            w.Write(input.Actor); w.Write(input.Count); w.Write(input.Id); w.Write(input.Epoch); w.Write((int)input.Target);
            w.Write(input.Flag); w.Write((int)input.Category); Put(w, input.Anchor);
            if (input.Kind == ReplayInputKind.Economy) Command(w, input.Command);
            if (input.Kind == ReplayInputKind.Roster)
            {
                var d = input.Decision; w.Write(d.Sequence); w.Write((int)d.Kind); w.Write(d.Actor); w.Write(d.ReservationId);
                Put(w, d.SafeReturn.Location); w.Write(d.SafeReturn.X); w.Write(d.SafeReturn.Y); w.Write(d.SafeReturn.Z); Put(w, d.Reason);
            }
            w.Write(input.Repairs != null);
            if (input.Repairs != null)
            {
                w.Write(input.Repairs.Tick); var rows = input.Repairs.CopyObservations(); w.Write(rows.Length);
                foreach (var row in rows) { w.Write(row.Actor); w.Write((int)row.Target); w.Write(row.InReach); w.Write(row.Held); w.Write(row.Moved); w.Write(row.Damaged); }
            }
            w.Write(input.EconomyFacts != null);
            if (input.EconomyFacts != null)
            {
                w.Write(input.EconomyFacts.Tick); var rows = input.EconomyFacts.CopyObservations(); w.Write(rows.Length);
                foreach (var row in rows) { Command(w, row.Command); w.Write(row.IsEligible); }
            }
            w.Write(input.Recovery != null);
            if (input.Recovery != null)
            {
                w.Write(input.Recovery.Tick); var rows = input.Recovery.CopyObservations(); w.Write(rows.Length);
                foreach (var row in rows) { w.Write(row.Actor); w.Write(row.LogicalId); w.Write(row.Epoch); w.Write(row.Target); w.Write(row.InReach); w.Write(row.Held); w.Write(row.Moved); w.Write(row.Damaged); }
            }
        }
        private static void Command(BinaryWriter w, EconomyCommand c)
        { w.Write(c.Actor); w.Write(c.LogicalId); w.Write(c.Epoch); w.Write((int)c.Action); w.Write((int)c.Type); w.Write(c.Amount); w.Write(c.Slot); w.Write((int)c.Target); w.Write(c.DropId); }
        private static EconomyCommand Command(BinaryReader r) => new EconomyCommand(r.ReadInt32(), r.ReadInt64(), r.ReadInt64(), (EconomyAction)r.ReadInt32(), (ResourceType)r.ReadInt32(), r.ReadInt32(), r.ReadInt32(), (EntryId)r.ReadInt32(), r.ReadInt64());
        private static ReplayInput Input(BinaryReader r)
        {
            var kind = (ReplayInputKind)r.ReadInt32(); var tick = r.ReadInt64();
            var actor = r.ReadInt32(); var count = r.ReadInt32(); var id = r.ReadInt64(); var epoch = r.ReadInt64(); var target = (EntryId)r.ReadInt32();
            var flag = r.ReadBoolean(); var category = (ThreatCategory)r.ReadInt32(); var anchor = Text(r);
            EconomyCommand command = default; RosterDecision decision = default;
            if (kind == ReplayInputKind.Economy) command = Command(r);
            if (kind == ReplayInputKind.Roster)
            {
                var sequence = r.ReadInt64(); var decisionKind = (RosterDecisionKind)r.ReadInt32(); var who = r.ReadInt32(); var reservation = r.ReadInt64();
                var location = Text(r); var x = r.ReadDouble(); var y = r.ReadDouble(); var z = r.ReadDouble(); var reason = Text(r);
                decision = new RosterDecision(sequence, decisionKind, who, reservation, location == null ? default : new SafeReturnPoint(location, x, y, z), reason);
            }
            RepairWorldFacts repairs = null; EconomyWorldFacts economy = null; RecoveryWorldFacts recovery = null;
            if (r.ReadBoolean())
            {
                var at = r.ReadInt64(); var rows = new RepairActorFacts[Count(r, 4)];
                for (var i = 0; i < rows.Length; i++) rows[i] = new RepairActorFacts(r.ReadInt32(), (EntryId)r.ReadInt32(), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean());
                repairs = new RepairWorldFacts(at, rows);
            }
            if (r.ReadBoolean())
            {
                var at = r.ReadInt64(); var rows = new EconomyActorFacts[Count(r, 4)];
                for (var i = 0; i < rows.Length; i++) rows[i] = new EconomyActorFacts(Command(r), r.ReadBoolean());
                economy = new EconomyWorldFacts(at, rows);
            }
            if (r.ReadBoolean())
            {
                var at = r.ReadInt64(); var rows = new RecoveryActorFacts[Count(r, 4)];
                for (var i = 0; i < rows.Length; i++) rows[i] = new RecoveryActorFacts(r.ReadInt32(), r.ReadInt64(), r.ReadInt64(), r.ReadInt32(), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean(), r.ReadBoolean());
                recovery = new RecoveryWorldFacts(at, rows);
            }
            switch (kind)
            {
                case ReplayInputKind.Start: return ReplayInput.Start(count, tick);
                case ReplayInputKind.Ready: return ReplayInput.Ready(flag, tick);
                case ReplayInputKind.Step: return ReplayInput.Step(tick);
                case ReplayInputKind.RepairStep: return ReplayInput.Step(tick, repairs);
                case ReplayInputKind.EconomyStep: return ReplayInput.Step(tick, repairs, economy);
                case ReplayInputKind.RecoveryStep: return ReplayInput.Step(tick, repairs, economy, recovery);
                case ReplayInputKind.Schedule: return ReplayInput.Schedule(tick);
                case ReplayInputKind.Admit: return ReplayInput.Admit(category, target, tick);
                case ReplayInputKind.Roster: return ReplayInput.Roster(decision, tick);
                case ReplayInputKind.Economy: return ReplayInput.Economy(command, tick, economy);
                case ReplayInputKind.StartRepair: return ReplayInput.StartRepair(actor, id, target, tick, repairs);
                case ReplayInputKind.CancelRepair: return ReplayInput.CancelRepair(actor, id, tick);
                case ReplayInputKind.StartInspection: return ReplayInput.StartInspection(actor, id, target, tick, repairs);
                case ReplayInputKind.CancelInspection: return ReplayInput.CancelInspection(actor, id, tick);
                case ReplayInputKind.PublishLamp: return ReplayInput.PublishLamp(anchor, target, tick);
                case ReplayInputKind.InspectLamp: return ReplayInput.InspectLamp(actor, id, anchor, tick, repairs);
                case ReplayInputKind.PlayerContact: return ReplayInput.PlayerContact(actor, id, target, flag, tick);
                case ReplayInputKind.TrapContact: return ReplayInput.TrapContact(id, target, flag, tick);
                case ReplayInputKind.StartRevive: return ReplayInput.StartRevive(actor, id, epoch, count, tick, recovery);
                case ReplayInputKind.CancelRevive: return ReplayInput.CancelRevive(actor, id, tick);
                case ReplayInputKind.Resolve: return ReplayInput.Resolve(tick);
                case ReplayInputKind.IntegrityLoss: return ReplayInput.IntegrityLoss(count, tick);
                case ReplayInputKind.RemoveEntrySegment: return ReplayInput.RemoveEntrySegment(target, tick);
                case ReplayInputKind.Interrupt: return ReplayInput.Interrupt(tick);
                case ReplayInputKind.ScriptBreaker: return ReplayInput.ScriptBreaker(target, tick);
                case ReplayInputKind.ContainBreaker: return ReplayInput.ContainBreaker(id, flag, tick);
                default: throw new ArgumentException("Replay contains an unsupported ingress kind.");
            }
        }
        private static void Put(BinaryWriter w, RunPhase value) => w.Write((int)value);
        private static void Put(BinaryWriter w, NightOutcome value) => w.Write((int)value);
        private static void Put(BinaryWriter w, PhaseState value) { Put(w, value.Phase); Put(w, value.PhaseEntryTick); Put(w, value.DeadlineTick); Put(w, value.CurrentTick); Put(w, value.Integrity); Put(w, value.Outcome); }
        private static void Put(BinaryWriter w, StockSnapshot value) { for (var t = 0; t < 4; t++) w.Write(value.Count((ResourceType)t)); }
        private static void Put(BinaryWriter w, ResourceType value) => w.Write((int)value);
        private static void Put(BinaryWriter w, StackSnapshot value) { Put(w, value.Type); Put(w, value.Count); }
        private static void Put(BinaryWriter w, DropSnapshot value) { Put(w, value.Id); Put(w, value.Stack); }
        private static void Put(BinaryWriter w, EntrySnapshot value) { Put(w, value.Segments); }
        private static void Put(BinaryWriter w, RosterStatus value) => w.Write((int)value);
        private static void Put(BinaryWriter w, SafeReturnPoint value) { Put(w, value.Location); Put(w, value.X); Put(w, value.Y); Put(w, value.Z); }
        private static void Put(BinaryWriter w, RosterSnapshot value) { Put(w, value.Status); Put(w, value.ReservationId); Put(w, value.SafeReturn); Put(w, value.UnfundedStock); }
        private static void Put(BinaryWriter w, HealthSnapshot value) { Put(w, value.Health); Put(w, value.Connected); Put(w, value.AtSafeRecovery); Put(w, value.ImmunityUntilTick); Put(w, value.DownedAtTick); }
        private static void Put(BinaryWriter w, InventorySnapshot value) { Put(w, value.First); Put(w, value.Second); }
        private static void Put(BinaryWriter w, FlashlightSnapshot value) { Put(w, value.RemainingTicks); Put(w, value.On); }
        private static void Put(BinaryWriter w, ChannelStatus value) => w.Write((int)value);
        private static void Put(BinaryWriter w, ChannelState value) { Put(w, value.ActionId); Put(w, value.Status); Put(w, value.ElapsedTicks); }
        private static void Put(BinaryWriter w, EconomySnapshot value) { Put(w, value.Actor); Put(w, value.Inventory); Put(w, value.Flashlight); Put(w, value.Channel); }
        private static void Put(BinaryWriter w, ReplayActorSnapshot value) { Put(w, value.Roster); Put(w, value.Health); Put(w, value.Economy); Put(w, value.Repair); Put(w, value.Inspection); Put(w, value.Revive); }
        private static void Put(BinaryWriter w, ThreatCategory value) => w.Write((int)value);
        private static void Put(BinaryWriter w, EntryId value) => w.Write((int)value);
        private static void Put(BinaryWriter w, ThreatStage value) => w.Write((int)value);
        private static void Put(BinaryWriter w, ThreatEndReason value) => w.Write((int)value);
        private static void Put(BinaryWriter w, ThreatSnapshot value) { Put(w, value.ObligationId); Put(w, value.Category); Put(w, value.Target); Put(w, value.Stage); Put(w, value.WarningTick); Put(w, value.AttackTick); Put(w, value.Strikes); Put(w, value.HazardDeadlineTick); Put(w, value.EndReason); Put(w, value.Responder); }
        private static void Put(BinaryWriter w, RunTraceKind value) => w.Write((int)value);
        private static void Put(BinaryWriter w, RunTraceRecord value) { Put(w, value.Sequence); Put(w, value.Tick); Put(w, value.Kind); Put(w, value.Recipient); Put(w, value.ObligationId); Put(w, value.Target); Put(w, value.Segments); Put(w, value.Integrity); }
        private static void Put(BinaryWriter w, ThreatEventKind value) => w.Write((int)value);
        private static void Put(BinaryWriter w, ThreatEvent value) { Put(w, value.Sequence); Put(w, value.Tick); Put(w, value.ObligationId); Put(w, value.Kind); Put(w, value.Category); Put(w, value.Target); Put(w, value.Segments); Put(w, value.Integrity); Put(w, value.EndReason); }
        private static void Put(BinaryWriter w, RecoveryEventKind value) => w.Write((int)value);
        private static void Put(BinaryWriter w, RecoveryEvent value) { Put(w, value.Sequence); Put(w, value.Tick); Put(w, value.Kind); Put(w, value.Actor); Put(w, value.Rescuer); Put(w, value.Health); Put(w, value.ObligationId); }
        private static void Put(BinaryWriter w, AdmissionReason value) => w.Write((int)value);
        private static void Put(BinaryWriter w, ScheduleDecision value) { Put(w, value.Sequence); Put(w, value.Tick); Put(w, value.Target); Put(w, value.Category); Put(w, value.Reason); Put(w, value.ObligationId); Put(w, value.Responder); Put(w, value.ResponseBudgetTicks); Put(w, value.RosterRevision); }
        private static void Put(BinaryWriter w, DawnResult value) { Put(w, value.Tick); Put(w, value.AllocationPlayers); Put(w, value.Integrity); Put(w, value.ContentVersion); }
        private static void Put(BinaryWriter w, TerminalResult value) { Put(w, value.Tick); Put(w, value.Outcome); Put(w, value.Reason); Put(w, value.CauseActor); Put(w, value.CauseObligationId); }
        private static void Put(BinaryWriter w, ThreatUrgency value) => w.Write((int)value);
        private static void Put(BinaryWriter w, InspectionResult value) { Put(w, value.Tick); Put(w, value.ActionId); Put(w, value.ObligationId); Put(w, value.Category); Put(w, value.Target); Put(w, value.Urgency); Put(w, value.LampAnchor); }
        private static void Frame(BinaryWriter w, ReplayFrame value) { Put(w, value.Sequence); Put(w, value.Accepted); Put(w, value.State); Put(w, value.Night); Put(w, value.EligiblePlayers); Put(w, value.ConnectedPlayers); Put(w, value.RosterRevision); Put(w, value.Suspended); Put(w, value.LampAnchor); Put(w, value.Stash); w.Write(value.Traps.Count); foreach (var item in value.Traps) Put(w, item); w.Write(value.Drops.Count); foreach (var item in value.Drops) Put(w, item); w.Write(value.Entries.Count); foreach (var item in value.Entries) Put(w, item); w.Write(value.Actors.Count); foreach (var item in value.Actors) Put(w, item); w.Write(value.Threats.Count); foreach (var item in value.Threats) Put(w, item); w.Write(value.Cues.Count); foreach (var item in value.Cues) Put(w, item); w.Write(value.ThreatEvents.Count); foreach (var item in value.ThreatEvents) Put(w, item); w.Write(value.RecoveryEvents.Count); foreach (var item in value.RecoveryEvents) Put(w, item); w.Write(value.Decisions.Count); foreach (var item in value.Decisions) Put(w, item); w.Write(value.Dawns.Count); foreach (var item in value.Dawns) Put(w, item); w.Write(value.Terminals.Count); foreach (var item in value.Terminals) Put(w, item); w.Write(value.Inspections.Count); foreach (var item in value.Inspections) Put(w, item); }
    }
}
