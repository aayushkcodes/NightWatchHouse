using System;
using System.Collections.Generic;

namespace NightWatch.Simulation
{
    public sealed partial class RunAuthority
    {
        private readonly ThreatSchedulerRules scheduling;
        private readonly RouteLedger routeLedger;
        private readonly ThreatRandom threatRandom;
        private readonly List<ThreatObligation> scheduledThreats = new List<ThreatObligation>(8);
        private readonly List<ScheduleDecision> scheduleDecisions = new List<ScheduleDecision>();
        private readonly long[] targetAvailableTick = new long[4];
        private long nextThreatId;
        private long scheduleSequence;
        private long nextCandidateTick;
        private int admittedThisNight;
        private string lampAnchor;
        private EntryId lampReachAnchor;
        private readonly long[] inspectionObligations = new long[4];
        private readonly EntryId[] inspectionTargets = new EntryId[4];
        private readonly bool[] lampInspections = new bool[4];
        public RunAuthority(PhaseRules phases, ActionRules actions, BreakerRules threats, StockRules stocks,
            RecoveryRules recovery, DawnRules dawn, ThreatSchedulerRules scheduler, RouteLedger routes,
            ulong seed, int players, int night) : this(phases, actions, threats, stocks, recovery, dawn, players, night)
        {
            scheduling = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
            routeLedger = routes ?? throw new ArgumentNullException(nameof(routes));
            if (scheduler.TickRate != phases.TickRate)
                throw new ArgumentException("Scheduler tick rate must match the authority.");
            threatRandom = new ThreatRandom(seed);
        }

        public RouteLedger Routes => routeLedger;

        public ThreatSnapshot[] ReadThreats()
        {
            var result = new ThreatSnapshot[scheduledThreats.Count];
            for (var i = 0; i < result.Length; i++)
                result[i] = new ThreatSnapshot(scheduledThreats[i]);
            return result;
        }

        public ScheduleDecision[] DrainScheduleDecisions()
        {
            var result = scheduleDecisions.ToArray();
            scheduleDecisions.Clear();
            return result;
        }

        /// <summary>Optional host pump. Seed selects target and next attempt time; actual outcomes depend on ordered ingress.</summary>
        public bool TryScheduleThreat(long tick)
        {
            RequireScheduling();
            ValidateTick(tick);
            if (tick != currentTick)
                throw new InvalidOperationException("Pump scheduling only after gameplay facts and contacts at the current tick.");
            if (GameplaySuspended || phase != RunPhase.Defense || tick < nextCandidateTick || admittedThisNight >= scheduling.EventTarget(Night, EligiblePlayers))
                return false;
            var target = (EntryId)threatRandom.Below(Night == 1 ? 2 : 4);
            nextCandidateTick = tick > long.MaxValue - 45L * rules.TickRate ? long.MaxValue : tick + (30L + threatRandom.Below(16)) * rules.TickRate;
            return TryAdmitThreat(target == EntryId.Window || target == EntryId.FrontDoor ? ThreatCategory.Breaker : ThreatCategory.Crawler, target, tick);
        }

        public bool TryAdmitThreat(ThreatCategory category, EntryId target, long tick)
        {
            RequireScheduling();
            EntryState.Validate(target);
            if (category != ThreatCategory.Breaker && category != ThreatCategory.Crawler)
                throw new ArgumentOutOfRangeException(nameof(category));
            AdvanceClock(tick);
            AdmissionReason reason;
            if (GameplaySuspended)
                reason = AdmissionReason.Suspended;
            else if (phase != RunPhase.Defense)
                reason = AdmissionReason.DefenseEnded;
            else if ((category == ThreatCategory.Crawler && !CrawlerRules.Eligible(Night, target)) || (category == ThreatCategory.Breaker && target != EntryId.Window && target != EntryId.FrontDoor))
                reason = AdmissionReason.LockedContent;
            else if (admittedThisNight >= scheduling.EventTarget(Night, EligiblePlayers))
                reason = AdmissionReason.EventTargetReached;
            else if (tick < targetAvailableTick[(int)target])
                reason = AdmissionReason.TargetCooldown;
            else
                return TryBudgetAdmission(category, target, tick);
            RecordAdmission(tick, target, category, reason);
            return false;
        }

        private bool TryBudgetAdmission(ThreatCategory category, EntryId target, long tick)
        {
            var active = 0;
            foreach (var t in scheduledThreats)
            {
                if (!t.Active)
                    continue;
                active++;
                if (t.Target == target)
                {
                    RecordAdmission(tick, target, category, AdmissionReason.TargetCooldown);
                    return false;
                }
            }

            if (active >= scheduling.Capacity(Night, EligiblePlayers))
            {
                RecordAdmission(tick, target, category, AdmissionReason.Capacity);
                return false;
            }

            var warning = scheduling.WarningTicks(Night);
            long attack, worstEnd;
            try
            {
                attack = checked(tick + warning);
                worstEnd = checked(attack + (breakerRules.MaximumStrikes - 1L) * breakerRules.StrikeIntervalTicks + breakerRules.HazardTicks);
            }
            catch (OverflowException)
            {
                RecordAdmission(tick, target, category, AdmissionReason.ResolutionBudget);
                return false;
            }

            if (attack >= defenseDeadline.Value || worstEnd > resolutionDeadline.Value || nextThreatId == long.MaxValue)
            {
                RecordAdmission(tick, target, category, AdmissionReason.ResolutionBudget);
                return false;
            }

            var reason = AdmissionReason.RouteUnavailable;
            for (var i = 0; i < economyPlayers; i++)
            {
                // Inactive/reserved inventory is never counter supply; channels and assigned responders are exclusive.
                if (!ActorAvailable(i))
                    continue;
                var row = routeLedger.Find(i + 1, target);
                if (row == null || row.Blocked || row.SampleCount == 0)
                    continue;
                if (ActorBusy(i) || ReservationConflict(i + 1, row.ChannelGroup))
                {
                    reason = AdmissionReason.ResponderConflict;
                    continue;
                }

                var planksNeeded = Math.Max(1, EntryState.Capacity + 1 - entries[(int)target].Segments);
                var trapsNeeded = category == ThreatCategory.Crawler && !traps[(int)target] ? 1 : 0;
                long budget;
                try
                {
                    budget = checked(scheduling.DetectionTicks + breakerRules.InspectionTicks + scheduling.CommunicationTicks + row.RouteTicks + row.StashRoundTripTicks + (trapsNeeded > 0 ? stockRules.ChannelTicks : 0) + checked(actionRules.RepairTicks * planksNeeded) + scheduling.SafetyTicks);
                }
                catch (OverflowException)
                {
                    reason = AdmissionReason.WarningBudget;
                    continue;
                }

                if (budget > warning)
                {
                    reason = AdmissionReason.WarningBudget;
                    continue;
                }

                if (AvailableCounter(i, ResourceType.Plank) < planksNeeded || AvailableCounter(i, ResourceType.Trap) < trapsNeeded || !CanCarryCounter(i, planksNeeded, trapsNeeded))
                {
                    reason = AdmissionReason.SupplyUnavailable;
                    continue;
                }

                var t = new ThreatObligation
                {
                    Id = ++nextThreatId,
                    Category = category,
                    Target = target,
                    Stage = ThreatStage.Warning,
                    WarningTick = tick,
                    AttackTick = attack,
                    NextStrikeTick = attack,
                    Responder = i + 1,
                    ChannelGroup = row.ChannelGroup,
                    ReservedPlanks = planksNeeded,
                    ReservedTraps = trapsNeeded
                };
                scheduledThreats.Add(t);
                admittedThisNight++;
                EmitThreat(ThreatEventKind.Warning, RunTraceKind.Warning, tick, t);
                RecordAdmission(tick, target, category, AdmissionReason.Admitted, t.Id, i + 1, budget);
                return true;
            }

            RecordAdmission(tick, target, category, reason);
            return false;
        }

        private bool ReservationConflict(int actor, string group)
        {
            foreach (var t in scheduledThreats)
                if (t.Active && (t.Responder == actor || t.ChannelGroup == group))
                    return true;
            return false;
        }

        private int AvailableCounter(int actorIndex, ResourceType type)
        {
            var count = stash[(int)type] + inventories[actorIndex].Read().Count(type);
            foreach (var t in scheduledThreats)
                if (t.Active)
                    count -= type == ResourceType.Plank ? t.ReservedPlanks : t.ReservedTraps;
            return Math.Max(0, count);
        }

        private bool CanCarryCounter(int actorIndex, int planksNeeded, int trapsNeeded)
        {
            var inventory = inventories[actorIndex].Read();
            var planks = Math.Max(planksNeeded, inventory.Count(ResourceType.Plank));
            var trapCount = Math.Max(trapsNeeded, inventory.Count(ResourceType.Trap));
            var slots = (planks + stockRules.Cap(ResourceType.Plank) - 1) / stockRules.Cap(ResourceType.Plank) + (trapCount + stockRules.Cap(ResourceType.Trap) - 1) / stockRules.Cap(ResourceType.Trap);
            if (inventory.First.Count > 0 && inventory.First.Type != ResourceType.Plank && inventory.First.Type != ResourceType.Trap)
                slots++;
            if (inventory.Second.Count > 0 && inventory.Second.Type != ResourceType.Plank && inventory.Second.Type != ResourceType.Trap)
                slots++;
            return slots <= 2;
        }

        private void RecordAdmission(long tick, EntryId target, ThreatCategory category, AdmissionReason reason, long id = 0, int responder = 0, long budget = 0) => scheduleDecisions.Add(new ScheduleDecision(++scheduleSequence, tick, target, category, reason, id, responder, budget, RosterRevision));
        private void RequireScheduling()
        {
            if (scheduling == null)
                throw new InvalidOperationException("Load scheduling tuning and an explicit route ledger first.");
        }

        private ThreatObligation FindThreat(long id)
        {
            if (scheduling == null)
                return breaker.Id == id ? breaker : null;
            foreach (var t in scheduledThreats)
                if (t.Id == id)
                    return t;
            return null;
        }

        private ThreatObligation WarningAt(EntryId target)
        {
            if (scheduling == null)
                return breaker.Stage == ThreatStage.Warning && breaker.Target == target ? breaker : null;
            foreach (var t in scheduledThreats)
                if (t.Stage == ThreatStage.Warning && t.Target == target)
                    return t;
            return null;
        }

        private ThreatObligation NextPhysicalThreat()
        {
            if (scheduling == null)
                return breaker;
            ThreatObligation next = null;
            foreach (var t in scheduledThreats)
                if (t.NextTick.HasValue && (next == null || t.NextTick.Value < next.NextTick.Value))
                    next = t;
            return next;
        }

        private bool HasActiveThreats()
        {
            if (breaker.Active)
                return true;
            foreach (var t in scheduledThreats)
                if (t.Active)
                    return true;
            return false;
        }

        private bool LiveIndoor(long id, EntryId target)
        {
            var t = FindThreat(id);
            return t != null && t.Target == target && t.Stage == ThreatStage.Indoor;
        }

        private void EndAllThreats(long tick)
        {
            EndBreaker(ThreatEndReason.RunEnded, tick);
            foreach (var t in scheduledThreats)
                EndPhysicalThreat(ThreatEndReason.RunEnded, tick, t);
        }

        private void ResetScheduledNight()
        {
            scheduledThreats.Clear();
            lampAnchor = null;
            admittedThisNight = 0;
            nextCandidateTick = 0;
            Array.Clear(targetAvailableTick, 0, 4);
        }

        /// <summary>Trusted host world input: C's actual lamp anchor mapped to B-local reach facts. No client intent.</summary>
        public bool TryPublishLampTell(string anchor, EntryId reachAnchor, long tick)
        {
            RequireScheduling();
            EntryState.Validate(reachAnchor);
            if (string.IsNullOrWhiteSpace(anchor))
                throw new ArgumentException("A real host-observed lamp anchor is required.", nameof(anchor));
            AdvanceClock(tick);
            if (!RepairPhase || phase == RunPhase.Resolution)
                return false;
            for (var i = 0; i < inspections.Length; i++)
                if (lampInspections[i])
                    inspections[i]?.Cancel();
            lampAnchor = anchor;
            lampReachAnchor = reachAnchor;
            return true;
        }

        public string ReadLampAnchor() => lampAnchor;
        public bool TryStartLampInspection(int actor, long actionId, string anchor, long tick, RepairWorldFacts facts)
        {
            var target = lampReachAnchor;
            RequireScheduling();
            RequireEconomyActor(actor);
            EntryState.Validate(target);
            if (actionId <= 0)
                throw new ArgumentOutOfRangeException(nameof(actionId));
            ValidateRepairFacts(tick, facts);
            if (tick > long.MaxValue - breakerRules.InspectionTicks)
                throw new ArgumentOutOfRangeException(nameof(tick));
            AdvanceClock(tick);
            var i = actor - 1;
            if (!TryRetireAction(actor, actionId) || lampAnchor == null || anchor != lampAnchor || !RepairPhase || !ActorAvailable(i) || ActorBusy(i) || WarningAt(target) != null || !facts.Eligible(actor, target))
                return false;
            inspections[i] = new ActionChannel(actionId, tick, breakerRules.InspectionTicks);
            inspectionTargets[i] = target;
            inspectionObligations[i] = 0;
            lampInspections[i] = true;
            return true;
        }
    }
}
