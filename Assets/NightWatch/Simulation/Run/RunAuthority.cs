using System;
using System.Collections.Generic;

namespace NightWatch.Simulation
{
    public enum RunPhase { Ready, Preparation, Defense, Resolution, Dawn, Terminal }
    public enum NightOutcome { None, NightCompleted, IntegrityDepleted, Interrupted, AllConnectedDown, Victory }

    /// <summary>B-local value projection; this is not Developer A's RunSnapshot contract.</summary>
    public readonly struct PhaseState
    {
        public RunPhase Phase { get; }
        public long PhaseEntryTick { get; }
        public long? DeadlineTick { get; }
        public long CurrentTick { get; }
        public int Integrity { get; }
        public NightOutcome Outcome { get; }

        internal PhaseState(RunPhase phase, long entryTick, long? deadlineTick,
            long currentTick, int integrity, NightOutcome outcome)
        {
            Phase = phase;
            PhaseEntryTick = entryTick;
            DeadlineTick = deadlineTick;
            CurrentTick = currentTick;
            Integrity = integrity;
            Outcome = outcome;
        }
    }

    public readonly struct DawnResult
    {
        public long Tick { get; }
        public int AllocationPlayers { get; }
        public int Integrity { get; }
        public string ContentVersion { get; }

        internal DawnResult(long tick, int integrity, string contentVersion, int allocationPlayers = 0)
        {
            Tick = tick; AllocationPlayers = allocationPlayers;
            Integrity = integrity;
            ContentVersion = contentVersion;
        }
    }

    public readonly struct TerminalResult
    {
        public long Tick { get; }
        public NightOutcome Outcome { get; }

        public string Reason { get; }
        public int CauseActor { get; }
        public long CauseObligationId { get; }
        internal TerminalResult(long tick, NightOutcome outcome, int causeActor = 0, long causeObligationId = 0, string reason = null)
        {
            Tick = tick;
            Outcome = outcome; Reason = reason;
            CauseActor = causeActor;
            CauseObligationId = causeObligationId;
        }
    }

    /// <summary>
    /// B-local reducer with opt-in MVP lifecycle. One host thread owns all calls.
    /// It deliberately does not implement or substitute for A's IRunAuthority.
    /// A future adapter must validate identities/readiness and order mutations before calling B.
    /// </summary>
    public sealed partial class RunAuthority
    {
        private readonly PhaseRules rules;
        private readonly List<DawnResult> dawnResults = new List<DawnResult>(1);
        private readonly List<TerminalResult> terminalResults = new List<TerminalResult>(1);
        private RunPhase phase;
        private NightOutcome outcome;
        private long phaseEntryTick;
        private long? deadlineTick;
        private long currentTick;
        private int integrity;

        public RunAuthority(PhaseRules rules)
        {
            this.rules = rules ?? throw new ArgumentNullException(nameof(rules));
            integrity = rules.InitialIntegrity;
        }

        public PhaseState State => new PhaseState(phase, phaseEntryTick, deadlineTick,
            currentTick, integrity, outcome);

        /// <summary>Fixture seam for an already validated 2–4-player start, not a roster manager.</summary>
        public bool TryStartReadyRoster(int readyPlayers, long tick)
        {
            ValidateTick(tick);
            if (phase == RunPhase.Ready && readyPlayers >= 2 && readyPlayers <= 4 &&
                tick > long.MaxValue - rules.MaximumNightTicks)
                throw new ArgumentOutOfRangeException(nameof(tick), "The complete night must fit in the logical clock.");

            AdvanceClock(tick);
            if (phase != RunPhase.Ready || readyPlayers < 2 || readyPlayers > 4 ||
                (stockRules != null && readyPlayers != (dawnRules == null ? economyPlayers : ConnectedPlayers)) || GameplaySuspended) return false;
            Enter(RunPhase.Preparation, tick, rules.PreparationTicks);
            return true;
        }

        /// <summary>Consumes A's future validated all-connected-ready signal during preparation.</summary>
        public bool TryEndPreparation(bool allConnectedPlayersReady, long tick)
        {
            AdvanceClock(tick);
            if (phase != RunPhase.Preparation || !allConnectedPlayersReady || GameplaySuspended) return false;
            Enter(RunPhase.Defense, tick, rules.DefenseTicks);
            return true;
        }

        /// <summary>Monotonic logical ticks; repeated ticks are harmless. No wall clock is read.</summary>
        public void Step(long tick)
        {
            AdvanceClock(tick);
            CancelRepairs(); // No fresh host facts means continuous eligibility cannot be confirmed.
            CancelInspections();
            CancelEconomy();
            CancelRevives();
        }

        private void AdvanceClock(long tick, bool deferFinalStrike = false, bool deferFinalPhase = false)
        {
            ValidateTick(tick);
            if (GameplaySuspended) return;
            // Merge phase and threat deadlines chronologically. Catch-up never applies later facts
            // retroactively. Only strikes at the exact facts tick may be deferred for local precedence.
            while (true)
            {
                var nextThreat = NextPhysicalThreat();
                var threatTick = nextThreat?.NextTick;
                var relocationTick = NextRelocationTick();
                if (relocationTick.HasValue && relocationTick.Value <= tick &&
                    (!threatTick.HasValue || relocationTick.Value <= threatTick.Value) &&
                    (!deadlineTick.HasValue || relocationTick.Value <= deadlineTick.Value))
                {
                    AdvanceEconomyClock(relocationTick.Value);
                    currentTick = relocationTick.Value;
                    RelocateDuePlayers(currentTick);
                    continue;
                }
                if (threatTick.HasValue && threatTick.Value <= tick &&
                    (!deadlineTick.HasValue || threatTick.Value <= deadlineTick.Value))
                {
                    if (deferFinalStrike && threatTick.Value == tick && nextThreat.Stage != ThreatStage.Indoor) break;
                    AdvanceEconomyClock(threatTick.Value);
                    currentTick = threatTick.Value;
                    ProcessPhysicalDeadline(threatTick.Value, nextThreat);
                    continue;
                }
                if (!deadlineTick.HasValue || tick < deadlineTick.Value ||
                    (deferFinalPhase && tick == deadlineTick.Value)) break;
                var boundary = deadlineTick.Value;
                AdvanceEconomyClock(boundary);
                currentTick = boundary;
                switch (phase)
                {
                    case RunPhase.Preparation:
                        Enter(RunPhase.Defense, boundary, rules.DefenseTicks);
                        break;
                    case RunPhase.Defense:
                        Enter(RunPhase.Resolution, boundary, rules.ResolutionTicks);
                        break;
                    case RunPhase.Resolution:
                        EnterDawn(boundary);
                        break;
                    case RunPhase.Dawn:
                        if (dawnRules == null) End(NightOutcome.NightCompleted, boundary);
                        else CompleteMvpNight(boundary);
                        break;
                }
            }
            AdvanceEconomyClock(tick);
            currentTick = tick;
        }

        /// <summary>
        /// B-local completion signal for a cleared resolution. An active Breaker blocks early dawn;
        /// full-duration admission guarantees its natural end no later than the resolution cap.
        /// </summary>
        public bool Resolve(long tick)
        {
            AdvanceClock(tick);
            if (phase != RunPhase.Resolution || HasActiveThreats() || GameplaySuspended) return false;
            EnterDawn(tick);
            return true;
        }

        /// <summary>Fixture integrity debit; not an accepted player command or breach implementation.</summary>
        public bool ApplyIntegrityLoss(int amount, long tick)
        {
            if (amount <= 0) throw new ArgumentOutOfRangeException(nameof(amount));
            AdvanceClock(tick, false, recoveryRules != null);
            if (!RepairPhase)
            {
                AdvanceClock(tick);
                return false;
            }
            integrity = amount >= integrity ? 0 : integrity - amount;
            if (integrity == 0) End(NightOutcome.IntegrityDepleted, tick);
            AdvanceClock(tick);
            return true;
        }

        /// <summary>Legacy fixture end signal. Lifecycle adapters should submit a reasoned roster decision.</summary>
        public bool Interrupt(long tick)
        {
            AdvanceClock(tick);
            if (phase == RunPhase.Terminal) return false;
            End(NightOutcome.Interrupted, tick);
            return true;
        }

        public DawnResult[] DrainDawnResults()
        {
            var results = dawnResults.ToArray();
            dawnResults.Clear();
            return results;
        }

        public TerminalResult[] DrainTerminalResults()
        {
            var results = terminalResults.ToArray();
            terminalResults.Clear();
            return results;
        }

        private void ValidateTick(long tick)
        {
            if (tick < 0 || tick < currentTick)
                throw new ArgumentOutOfRangeException(nameof(tick), "Logical ticks must be nonnegative and monotonic.");
            if (GameplaySuspended && tick != currentTick)
                throw new InvalidOperationException("A must pump roster decisions at the frozen logical tick until play resumes.");
        }

        private void Enter(RunPhase next, long tick, long duration)
        {
            phase = next;
            phaseEntryTick = tick;
            deadlineTick = tick + duration; // Start preflights the maximum cumulative deadline.
            if (next == RunPhase.Defense)
            {
                defenseDeadline = deadlineTick;
                resolutionDeadline = deadlineTick.Value + rules.ResolutionTicks;
            }
            if (next == RunPhase.Dawn)
            {
                lampAnchor = null;
                CancelRepairs();
                CancelInspections();
                CancelEconomy();
                CancelRevives();
            }
        }

        private void EnterDawn(long tick)
        {
            var outgoingIntegrity = integrity;
            Enter(RunPhase.Dawn, tick, rules.DawnTicks);
            if (dawnRules != null) RestoreMvpDawn();
            if (breakerRules != null) trace.Add(tick, RunTraceKind.DawnEntered, 0, breaker.Id,
                breaker.Target, entries[(int)breaker.Target].Segments, integrity);
            dawnResults.Add(new DawnResult(tick, outgoingIntegrity, rules.ContentVersion, dawnRules == null ? 0 : EligiblePlayers));
        }

        private void End(NightOutcome result, long tick, int causeActor = 0, long causeObligationId = 0, string reason = null)
        {
            if (phase == RunPhase.Terminal) return;
            phase = RunPhase.Terminal;
            phaseEntryTick = tick;
            deadlineTick = null;
            outcome = result;
            CancelRepairs();
            CancelInspections();
            CancelEconomy();
            CancelRevives();
            EndAllThreats(tick);
            lampAnchor = null;
            terminalResults.Add(new TerminalResult(tick, result, causeActor, causeObligationId, reason));
        }
    }
}
