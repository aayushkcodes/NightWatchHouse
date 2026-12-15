using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;

namespace NightWatch.Simulation
{
    /// <summary>Immutable Module 7 construction inputs. Versions and all rule/route values bind replay compatibility.</summary>
    public sealed class ReplayConfiguration
    {
        private readonly PhaseRules phases;
        private readonly ActionRules actions;
        private readonly BreakerRules threats;
        private readonly StockRules stocks;
        private readonly RecoveryRules recovery;
        private readonly DawnRules dawn;
        private readonly ThreatSchedulerRules scheduler;
        private readonly RouteLedger routes;
        public ReplayHeader Header { get; }
        public ReplayConfiguration(PhaseRules p, ActionRules a, BreakerRules t, StockRules s, RecoveryRules r,
            DawnRules d, ThreatSchedulerRules scheduler, RouteLedger routes, ulong seed, int players, int night, string difficulty, string executingBuild)
        {
            phases = p ?? throw new ArgumentNullException(nameof(p));
            actions = a ?? throw new ArgumentNullException(nameof(a));
            threats = t ?? throw new ArgumentNullException(nameof(t));
            stocks = s ?? throw new ArgumentNullException(nameof(s));
            recovery = r ?? throw new ArgumentNullException(nameof(r));
            dawn = d ?? throw new ArgumentNullException(nameof(d));
            this.scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            this.routes = routes ?? throw new ArgumentNullException(nameof(routes));
            if (players < 2 || players > 4 || night < 1 || night > d.Nights || string.IsNullOrWhiteSpace(difficulty))
                throw new ArgumentException("Replay requires an initial MVP roster, night and difficulty.");
            if (string.IsNullOrWhiteSpace(executingBuild) || executingBuild.Length != 40 || !executingBuild.All(Uri.IsHexDigit))
                throw new ArgumentException("Replay requires the executing build's full 40-hex SHA.", nameof(executingBuild));
            executingBuild = executingBuild.ToLowerInvariant();
            var versions = new[] { p.ContentVersion, a.ContentVersion, t.ContentVersion, s.ContentVersion,
                r.ContentVersion, d.ContentVersion, scheduler.ContentVersion };
            var signature = new StringBuilder();
            Action<object> add = value => { var text = Convert.ToString(value, CultureInfo.InvariantCulture) ?? ""; signature.Append(text.Length).Append(':').Append(text); };
            foreach (var v in versions) add(v);
            add(executingBuild); add(seed); add(players); add(night); add(difficulty); add(routes.MapVersion); add(routes.RouteVersion); add(routes.BuildSha); add(routes.Provenance);
            add(p.TickRate); add(p.InitialIntegrity); add(p.PreparationTicks); add(p.DefenseTicks); add(p.ResolutionTicks); add(p.DawnTicks);
            add(a.TickRate); add(a.RepairTicks);
            add(t.TickRate); add(t.WarningTicks); add(t.InspectionTicks); add(t.StrikeIntervalTicks); add(t.MaximumStrikes); add(t.HazardTicks); add(t.BreachIntegrityLoss); add(t.UrgentTicks);
            add(s.TickRate); add(s.ChannelTicks); add(s.BatteryTicks);
            for (var type = 0; type < 4; type++) add(s.Cap((ResourceType)type));
            for (var count = 2; count <= 4; count++) for (var n = 1; n <= 3; n++) for (var type = 0; type < 4; type++) add(s.Allocation(count, n).Count((ResourceType)type));
            add(r.TickRate); add(r.InitialHealth); add(r.HitImmunityTicks); add(r.ReviveTicks); add(r.ReviveHealth); add(r.ReviveImmunityTicks); add(r.RelocationTicks); add(d.Nights);
            add(scheduler.TickRate); add(scheduler.CooldownTicks); add(scheduler.DetectionTicks); add(scheduler.CommunicationTicks); add(scheduler.SafetyTicks);
            for (var n = 1; n <= 3; n++) { add(scheduler.WarningTicks(n)); for (var count = 2; count <= 4; count++) { add(scheduler.Capacity(n, count)); add(scheduler.EventTarget(n, count)); } }
            foreach (var row in routes.Rows.OrderBy(row => row.Actor).ThenBy(row => row.Target))
            { add(row.Actor); add(row.Target); add(row.StartClass); add(row.TargetSocket); add(row.RouteTicks); add(row.StashRoundTripTicks); add(row.Blocked); add(row.SampleCount); add(row.BuildSha); add(row.ChannelGroup); }
            string digest;
            using (var sha = SHA256.Create()) digest = BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(signature.ToString()))).Replace("-", "");
            Header = new ReplayHeader(seed, players, night, difficulty, routes, versions, digest, executingBuild);
        }
        internal RunAuthority Create() => new RunAuthority(phases, actions, threats, stocks, recovery, dawn,
            scheduler, routes, Header.Seed, Header.Roster.Count, Header.InitialNight);
    }

    public sealed class ReplayHeader
    {
        public const int CurrentSchema = 1;
        public int SchemaVersion => CurrentSchema;
        public string RandomVersion => "SplitMix64-v1";
        public ulong Seed { get; }
        public int InitialNight { get; }
        public string Build { get; }
        public string RouteBuild { get; }
        public string MapVersion { get; }
        public string RouteVersion { get; }
        public string Difficulty { get; }
        public IReadOnlyList<int> Roster { get; }
        /// <summary>Phase, action, physical threat, stock, recovery, dawn, scheduler versions in that order.</summary>
        public IReadOnlyList<string> ConfigVersions { get; }
        public string ConfigurationFingerprint { get; }
        internal ReplayHeader(ulong seed, int players, int night, string difficulty, RouteLedger routes, string[] versions, string digest, string executingBuild)
        {
            Seed = seed; InitialNight = night; Difficulty = difficulty; Build = executingBuild; RouteBuild = routes.BuildSha;
            MapVersion = routes.MapVersion; RouteVersion = routes.RouteVersion;
            ConfigVersions = Array.AsReadOnly((string[])versions.Clone());
            Roster = Array.AsReadOnly(Enumerable.Range(1, players).ToArray()); ConfigurationFingerprint = digest;
        }
    }

    public enum ReplayInputKind
    {
        Start, Ready, Step, RepairStep, EconomyStep, RecoveryStep, Schedule, Admit, Roster,
        Economy, StartRepair, CancelRepair, StartInspection, CancelInspection, PublishLamp, InspectLamp,
        PlayerContact, TrapContact, StartRevive, CancelRevive, Resolve, IntegrityLoss, RemoveEntrySegment, Interrupt, ScriptBreaker, ContainBreaker
    }
    /// <summary>Typed trusted B ingress. Facts are already immutable detached batches. No delegates, voice or transport payloads.</summary>
    public sealed class ReplayInput
    {
        public ReplayInputKind Kind { get; }
        public long Tick { get; }
        public int Actor { get; private set; }
        public int Count { get; private set; }
        public long Id { get; private set; }
        public long Epoch { get; private set; }
        public EntryId Target { get; private set; }
        public bool Flag { get; private set; }
        public ThreatCategory Category { get; private set; }
        public string Anchor { get; private set; }
        public EconomyCommand Command { get; private set; }
        public RosterDecision Decision { get; private set; }
        public RepairWorldFacts Repairs { get; private set; }
        public EconomyWorldFacts EconomyFacts { get; private set; }
        public RecoveryWorldFacts Recovery { get; private set; }
        private ReplayInput(ReplayInputKind kind, long tick) { if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick)); Kind = kind; Tick = tick; }
        public static ReplayInput Start(int players, long tick) => new ReplayInput(ReplayInputKind.Start, tick) { Count = players };
        public static ReplayInput Ready(bool ready, long tick) => new ReplayInput(ReplayInputKind.Ready, tick) { Flag = ready };
        public static ReplayInput Step(long tick) => new ReplayInput(ReplayInputKind.Step, tick);
        public static ReplayInput Step(long tick, RepairWorldFacts repairs) => new ReplayInput(ReplayInputKind.RepairStep, tick) { Repairs = repairs };
        public static ReplayInput Step(long tick, RepairWorldFacts repairs, EconomyWorldFacts economy) => new ReplayInput(ReplayInputKind.EconomyStep, tick) { Repairs = repairs, EconomyFacts = economy };
        public static ReplayInput Step(long tick, RepairWorldFacts repairs, EconomyWorldFacts economy, RecoveryWorldFacts recovery) => new ReplayInput(ReplayInputKind.RecoveryStep, tick) { Repairs = repairs, EconomyFacts = economy, Recovery = recovery };
        public static ReplayInput Schedule(long tick) => new ReplayInput(ReplayInputKind.Schedule, tick);
        public static ReplayInput Admit(ThreatCategory category, EntryId target, long tick) => new ReplayInput(ReplayInputKind.Admit, tick) { Category = category, Target = target };
        public static ReplayInput Roster(RosterDecision decision, long tick) => new ReplayInput(ReplayInputKind.Roster, tick) { Decision = decision };
        public static ReplayInput Economy(EconomyCommand command, long tick, EconomyWorldFacts facts) => new ReplayInput(ReplayInputKind.Economy, tick) { Command = command, EconomyFacts = facts };
        public static ReplayInput StartRepair(int actor, long id, EntryId target, long tick, RepairWorldFacts facts) => new ReplayInput(ReplayInputKind.StartRepair, tick) { Actor = actor, Id = id, Target = target, Repairs = facts };
        public static ReplayInput CancelRepair(int actor, long id, long tick) => new ReplayInput(ReplayInputKind.CancelRepair, tick) { Actor = actor, Id = id };
        public static ReplayInput StartInspection(int actor, long id, EntryId target, long tick, RepairWorldFacts facts) => new ReplayInput(ReplayInputKind.StartInspection, tick) { Actor = actor, Id = id, Target = target, Repairs = facts };
        public static ReplayInput CancelInspection(int actor, long id, long tick) => new ReplayInput(ReplayInputKind.CancelInspection, tick) { Actor = actor, Id = id };
        public static ReplayInput PublishLamp(string anchor, EntryId reachAnchor, long tick) => new ReplayInput(ReplayInputKind.PublishLamp, tick) { Anchor = anchor, Target = reachAnchor };
        public static ReplayInput InspectLamp(int actor, long id, string anchor, long tick, RepairWorldFacts facts) => new ReplayInput(ReplayInputKind.InspectLamp, tick) { Actor = actor, Id = id, Anchor = anchor, Repairs = facts };
        public static ReplayInput PlayerContact(int actor, long id, EntryId target, bool validated, long tick) => new ReplayInput(ReplayInputKind.PlayerContact, tick) { Actor = actor, Id = id, Target = target, Flag = validated };
        public static ReplayInput TrapContact(long id, EntryId target, bool validated, long tick) => new ReplayInput(ReplayInputKind.TrapContact, tick) { Id = id, Target = target, Flag = validated };
        public static ReplayInput StartRevive(int actor, long id, long epoch, int target, long tick, RecoveryWorldFacts facts) => new ReplayInput(ReplayInputKind.StartRevive, tick) { Actor = actor, Id = id, Epoch = epoch, Count = target, Recovery = facts };
        public static ReplayInput CancelRevive(int actor, long id, long tick) => new ReplayInput(ReplayInputKind.CancelRevive, tick) { Actor = actor, Id = id };
        public static ReplayInput Resolve(long tick) => new ReplayInput(ReplayInputKind.Resolve, tick);
        public static ReplayInput IntegrityLoss(int amount, long tick) => new ReplayInput(ReplayInputKind.IntegrityLoss, tick) { Count = amount };
        public static ReplayInput RemoveEntrySegment(EntryId target, long tick) => new ReplayInput(ReplayInputKind.RemoveEntrySegment, tick) { Target = target };
        public static ReplayInput Interrupt(long tick) => new ReplayInput(ReplayInputKind.Interrupt, tick);
        public static ReplayInput ScriptBreaker(EntryId target, long tick) => new ReplayInput(ReplayInputKind.ScriptBreaker, tick) { Target = target };
        public static ReplayInput ContainBreaker(long id, bool validated, long tick) => new ReplayInput(ReplayInputKind.ContainBreaker, tick) { Id = id, Flag = validated };
        internal bool Apply(RunAuthority run)
        {
            switch (Kind)
            {
                case ReplayInputKind.Start: return run.TryStartReadyRoster(Count, Tick);
                case ReplayInputKind.Ready: return run.TryEndPreparation(Flag, Tick);
                case ReplayInputKind.Step: run.Step(Tick); return true;
                case ReplayInputKind.RepairStep: run.Step(Tick, Repairs); return true;
                case ReplayInputKind.EconomyStep: run.Step(Tick, Repairs, EconomyFacts); return true;
                case ReplayInputKind.RecoveryStep: run.Step(Tick, Repairs, EconomyFacts, Recovery); return true;
                case ReplayInputKind.Schedule: return run.TryScheduleThreat(Tick);
                case ReplayInputKind.Admit: return run.TryAdmitThreat(Category, Target, Tick);
                case ReplayInputKind.Roster: return run.ApplyRoster(Decision, Tick);
                case ReplayInputKind.Economy: return run.TryEconomy(Command, Tick, EconomyFacts);
                case ReplayInputKind.StartRepair: return run.TryStartRepair(Actor, Id, Target, Tick, Repairs);
                case ReplayInputKind.CancelRepair: return run.TryCancelRepair(Actor, Id, Tick);
                case ReplayInputKind.StartInspection: return run.TryStartInspection(Actor, Id, Target, Tick, Repairs);
                case ReplayInputKind.CancelInspection: return run.TryCancelInspection(Actor, Id, Tick);
                case ReplayInputKind.PublishLamp: return run.TryPublishLampTell(Anchor, Target, Tick);
                case ReplayInputKind.InspectLamp: return run.TryStartLampInspection(Actor, Id, Anchor, Tick, Repairs);
                case ReplayInputKind.PlayerContact: return run.TryPlayerContact(Actor, Id, Target, Flag, Tick);
                case ReplayInputKind.TrapContact: return run.TryTrapContact(Id, Target, Flag, Tick);
                case ReplayInputKind.StartRevive: return run.TryStartRevive(Actor, Id, Epoch, Count, Tick, Recovery);
                case ReplayInputKind.CancelRevive: return run.TryCancelRevive(Actor, Id, Tick);
                case ReplayInputKind.Resolve: return run.Resolve(Tick);
                case ReplayInputKind.IntegrityLoss: return run.ApplyIntegrityLoss(Count, Tick);
                case ReplayInputKind.RemoveEntrySegment: return run.TryRemoveEntrySegment(Target, Tick);
                case ReplayInputKind.Interrupt: return run.Interrupt(Tick);
                case ReplayInputKind.ScriptBreaker: return run.TryScriptBreaker(Target, Tick);
                case ReplayInputKind.ContainBreaker: return run.TryContainBreaker(Id, Flag, Tick);
                default: throw new ArgumentException("Unsupported replay input.");
            }
        }
    }

    public readonly struct ReplayActorSnapshot
    {
        public RosterSnapshot Roster { get; }
        public HealthSnapshot Health { get; }
        public EconomySnapshot Economy { get; }
        public ChannelState Repair { get; }
        public ChannelState Inspection { get; }
        public ChannelState Revive { get; }
        internal ReplayActorSnapshot(RunAuthority run, int actor)
        { Roster = run.ReadRoster(actor); Health = run.ReadHealth(actor); Economy = run.ReadEconomy(actor); Repair = run.ReadRepair(actor); Inspection = run.ReadInspection(actor); Revive = run.ReadRevive(actor); }
    }

    /// <summary>Detached per-ingress observation, including newly emitted private host diagnostics. Never broadcast this object.</summary>
    public sealed class ReplayFrame : IEquatable<ReplayFrame>
    {
        public long Sequence { get; }
        public bool Accepted { get; }
        public PhaseState State { get; }
        public int Night { get; }
        public int EligiblePlayers { get; }
        public int ConnectedPlayers { get; }
        public int RosterRevision { get; }
        public bool Suspended { get; }
        public string LampAnchor { get; }
        public StockSnapshot Stash { get; }
        public IReadOnlyList<bool> Traps { get; }
        public IReadOnlyList<DropSnapshot> Drops { get; }
        public IReadOnlyList<EntrySnapshot> Entries { get; }
        public IReadOnlyList<ReplayActorSnapshot> Actors { get; }
        public IReadOnlyList<ThreatSnapshot> Threats { get; }
        public IReadOnlyList<RunTraceRecord> Cues { get; }
        public IReadOnlyList<ThreatEvent> ThreatEvents { get; }
        public IReadOnlyList<RecoveryEvent> RecoveryEvents { get; }
        public IReadOnlyList<ScheduleDecision> Decisions { get; }
        public IReadOnlyList<DawnResult> Dawns { get; }
        public IReadOnlyList<TerminalResult> Terminals { get; }
        public IReadOnlyList<InspectionResult> Inspections { get; }
        internal ReplayFrame(RunAuthority run, int players, long sequence, bool accepted,
            RunTraceRecord[] cues, ThreatEvent[] threats, RecoveryEvent[] recovery, ScheduleDecision[] decisions,
            DawnResult[] dawns, TerminalResult[] terminals, InspectionResult[] inspections)
        {
            Sequence = sequence; Accepted = accepted; State = run.State; Night = run.Night;
            EligiblePlayers = run.EligiblePlayers; ConnectedPlayers = run.ConnectedPlayers; RosterRevision = run.RosterRevision;
            Suspended = run.GameplaySuspended; LampAnchor = run.ReadLampAnchor();
            var economy = run.ReadPublicEconomy(); Stash = economy.Stash;
            Traps = Array.AsReadOnly(economy.Traps); Drops = Array.AsReadOnly(economy.Drops);
            Entries = Array.AsReadOnly(Enum.GetValues(typeof(EntryId)).Cast<EntryId>().Select(run.ReadEntry).ToArray());
            Actors = Array.AsReadOnly(Enumerable.Range(1, players).Select(actor => new ReplayActorSnapshot(run, actor)).ToArray());
            Threats = Array.AsReadOnly(run.ReadThreats()); Cues = Array.AsReadOnly(cues); ThreatEvents = Array.AsReadOnly(threats);
            RecoveryEvents = Array.AsReadOnly(recovery); Decisions = Array.AsReadOnly(decisions); Dawns = Array.AsReadOnly(dawns);
            Terminals = Array.AsReadOnly(terminals); Inspections = Array.AsReadOnly(inspections);
        }
        public bool Equals(ReplayFrame other) => other != null && Sequence == other.Sequence && Accepted == other.Accepted &&
            State.Equals(other.State) && Night == other.Night && EligiblePlayers == other.EligiblePlayers && ConnectedPlayers == other.ConnectedPlayers &&
            RosterRevision == other.RosterRevision && Suspended == other.Suspended && LampAnchor == other.LampAnchor && Stash.Equals(other.Stash) &&
            Traps.SequenceEqual(other.Traps) && Drops.SequenceEqual(other.Drops) && Entries.SequenceEqual(other.Entries) && Actors.SequenceEqual(other.Actors) &&
            Threats.SequenceEqual(other.Threats) && Cues.SequenceEqual(other.Cues) && ThreatEvents.SequenceEqual(other.ThreatEvents) &&
            RecoveryEvents.SequenceEqual(other.RecoveryEvents) && Decisions.SequenceEqual(other.Decisions) && Dawns.SequenceEqual(other.Dawns) &&
            Terminals.SequenceEqual(other.Terminals) && Inspections.SequenceEqual(other.Inspections);
        public override bool Equals(object obj) => Equals(obj as ReplayFrame);
        public override int GetHashCode() => Sequence.GetHashCode();
    }

    public sealed class RecordedRun
    {
        public void Write(Stream stream, long maxBytes = 256L * 1024 * 1024) => ReplayArchive.Write(this, stream, maxBytes);
        public ReplayHeader Header { get; }
        public IReadOnlyList<ReplayInput> Inputs { get; }
        public IReadOnlyList<ReplayFrame> Frames { get; }
        internal RecordedRun(ReplayHeader header, ReplayInput[] inputs, ReplayFrame[] frames)
        { Header = header; Inputs = Array.AsReadOnly(inputs); Frames = Array.AsReadOnly(frames); }
    }

    /// <summary>Opt-in single-host-thread in-memory diagnostic capture. Submit every mutation here; Authority is for reads/drains only.</summary>
    public sealed class RunRecording
    {
        private readonly ReplayConfiguration config;
        private readonly List<ReplayInput> inputs = new List<ReplayInput>();
        private readonly List<ReplayFrame> frames = new List<ReplayFrame>();
        private readonly int maxIngress;
        public RunAuthority Authority { get; }
        public RunRecording(ReplayConfiguration config, int maxIngress = 200000)
        {
            this.config = config ?? throw new ArgumentNullException(nameof(config));
            if (maxIngress <= 0 || maxIngress > 200000) throw new ArgumentOutOfRangeException(nameof(maxIngress));
            this.maxIngress = maxIngress; Authority = config.Create();
        }
        public bool Submit(ReplayInput input)
        {
            if (input == null) throw new ArgumentNullException(nameof(input));
            if (inputs.Count >= maxIngress) throw new InvalidOperationException("Replay ingress limit reached before mutation. Close this diagnostic run.");
            var frame = Authority.ApplyRecorded(input, inputs.Count + 1, config.Header.Roster.Count);
            inputs.Add(input); frames.Add(frame); return frame.Accepted;
        }
        internal ReplayFrame FrameAt(int index) => frames[index];
        public RecordedRun Capture() => new RecordedRun(config.Header, inputs.ToArray(), frames.ToArray());
    }
    public static class RunReplay
    {
        public static RunRecording Read(Stream stream, ReplayConfiguration config) => ReplayArchive.Read(stream, config);
        public static RunRecording Replay(RecordedRun trace, ReplayConfiguration config)
        {
            if (trace == null || config == null) throw new ArgumentNullException(trace == null ? nameof(trace) : nameof(config));
            if (trace.Header.SchemaVersion != config.Header.SchemaVersion || trace.Header.RandomVersion != config.Header.RandomVersion ||
                trace.Header.ConfigurationFingerprint != config.Header.ConfigurationFingerprint)
                throw new ArgumentException("Replay configuration mismatch: schema, seed, build/map/routes, difficulty, roster or content/rule values differ.");
            var run = new RunRecording(config);
            for (var i = 0; i < trace.Inputs.Count; i++)
            {
                run.Submit(trace.Inputs[i]);
                if (!run.FrameAt(i).Equals(trace.Frames[i]))
                    throw new InvalidOperationException("Replay diverged at ingress sequence " + (i + 1) + " (" + trace.Inputs[i].Kind + ").");
            }
            return run;
        }
    }
}
