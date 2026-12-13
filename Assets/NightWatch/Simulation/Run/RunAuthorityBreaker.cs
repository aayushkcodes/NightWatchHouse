using System;
using System.Collections.Generic;

namespace NightWatch.Simulation
{
    public sealed partial class RunAuthority
    {
        private readonly BreakerRules breakerRules;
        private readonly ThreatObligation breaker = new ThreatObligation();
        private readonly List<ThreatEvent> threatEvents = new List<ThreatEvent>(8);
        private readonly ActionChannel[] inspections = new ActionChannel[4];
        private readonly long[] latestInspectionIds = new long[4];
        private readonly List<InspectionResult>[] inspectionResults =
        {
            new List<InspectionResult>(), new List<InspectionResult>(),
            new List<InspectionResult>(), new List<InspectionResult>()
        };
        private readonly RunTrace trace = new RunTrace();
        private long publicThreatSequence;
        private long? defenseDeadline;
        private long? resolutionDeadline;

        /// <summary>Opt-in single-Breaker fixture. Does not implement A's draft authority contract.</summary>
        public RunAuthority(PhaseRules rules, ActionRules actions, int initialPlanks, BreakerRules threats)
            : this(rules, actions, initialPlanks)
        {
            breakerRules = threats ?? throw new ArgumentNullException(nameof(threats));
            if (threats.TickRate != rules.TickRate)
                throw new ArgumentException("Phase and threat tick rates must match.", nameof(threats));
        }

        public BreakerSnapshot ReadBreaker() => new BreakerSnapshot(breaker);

        /// <summary>
        /// One forced encounter per configured night, not a scheduler. First strike is at warning expiry. Admission reserves
        /// the complete worst-case three-strike sequence and full indoor duration (SRS §3.1).
        /// </summary>
        public bool TryScriptBreaker(EntryId target, long tick)
        {
            EntryState.Validate(target);
            ValidateTick(tick);
            if (breakerRules == null) throw new InvalidOperationException("Load Breaker tuning before scripting an obligation.");
            AdvanceClock(tick);
            if (phase != RunPhase.Defense || GameplaySuspended || breaker.Stage != ThreatStage.None ||
                (target != EntryId.Window && target != EntryId.FrontDoor)) return false;
            long attackTick;
            long worstEnd;
            try
            {
                attackTick = checked(tick + breakerRules.WarningTicks);
                worstEnd = checked(attackTick + checked((breakerRules.MaximumStrikes - 1L) *
                    breakerRules.StrikeIntervalTicks) + breakerRules.HazardTicks);
            }
            catch (OverflowException) { return false; }
            if (attackTick >= defenseDeadline.Value || worstEnd > resolutionDeadline.Value) return false;
            if (breaker.Id == long.MaxValue) return false;
            breaker.Id++; // Lifetime ID survives nightly encounter resets.
            breaker.Target = target;
            breaker.Stage = ThreatStage.Warning;
            breaker.WarningTick = tick;
            breaker.AttackTick = attackTick;
            breaker.NextStrikeTick = attackTick;
            EmitThreat(ThreatEventKind.Warning, RunTraceKind.Warning, tick);
            return true;
        }

        public ThreatEvent[] DrainThreatEvents()
        {
            var output = threatEvents.ToArray();
            threatEvents.Clear();
            return output;
        }

        /// <summary>The adapter must derive actor from authenticated identity, never a client-selected slot.</summary>
        public InspectionResult[] DrainInspectionResults(int actor)
        {
            ValidateActor(actor);
            var output = inspectionResults[actor - 1].ToArray();
            inspectionResults[actor - 1].Clear();
            return output;
        }

        public RunTraceRecord[] ReadTrace(int actor)
        {
            ValidateActor(actor);
            return trace.Read(actor);
        }

        public ChannelState ReadInspection(int actor)
        {
            ValidateActor(actor);
            return inspections[actor - 1]?.Read(currentTick) ?? default;
        }

        /// <summary>Free inspection uses Module 2's channel and current host eligibility observations.</summary>
        public bool TryStartInspection(int actor, long actionId, EntryId target, long tick, RepairWorldFacts facts)
        {
            ValidateActor(actor);
            if (stockRules != null) RequireEconomyActor(actor);
            EntryState.Validate(target);
            if (actionId <= 0) throw new ArgumentOutOfRangeException(nameof(actionId));
            ValidateRepairFacts(tick, facts);
            if (breakerRules == null) throw new InvalidOperationException("Load Breaker tuning before inspecting.");
            if (tick > long.MaxValue - breakerRules.InspectionTicks) throw new ArgumentOutOfRangeException(nameof(tick));
            AdvanceClock(tick);
            var index = actor - 1;
            if (stockRules != null ? !TryRetireAction(actor, actionId) : actionId <= latestInspectionIds[index]) return false;
            latestInspectionIds[index] = actionId;
            if (breaker.Stage != ThreatStage.Warning || target != breaker.Target ||
                !ActorAvailable(index) || ReviveBusy(index) ||
                inspections[index]?.Status == ChannelStatus.Running || repairs[index]?.Status == ChannelStatus.Running || EconomyBusy(index) ||
                !facts.Eligible(actor, target)) return false;
            inspections[index] = new ActionChannel(actionId, tick, breakerRules.InspectionTicks);
            return true;
        }

        public bool TryCancelInspection(int actor, long actionId, long tick)
        {
            ValidateActor(actor);
            if (actionId <= 0) throw new ArgumentOutOfRangeException(nameof(actionId));
            AdvanceClock(tick);
            var channel = inspections[actor - 1];
            if (channel == null || channel.ActionId != actionId || channel.Status != ChannelStatus.Running) return false;
            channel.Cancel();
            return true;
        }

        /// <summary>
        /// Fixture signal from an explicitly host-validated containment contact for this obligation.
        /// It is not a player intent, trap placement, inventory debit or client boolean authority.
        /// </summary>
        public bool TryContainBreaker(long obligationId, bool hostValidated, long tick)
        {
            AdvanceClock(tick);
            if (stockRules != null || !hostValidated || breaker.Id != obligationId || breaker.Stage != ThreatStage.Indoor) return false;
            EndBreaker(ThreatEndReason.Contained, tick);
            return true;
        }

        private void CompleteInspections(long tick, RepairWorldFacts facts)
        {
            for (var i = 0; i < inspections.Length; i++)
            {
                var channel = inspections[i];
                if (channel?.Status != ChannelStatus.Running) continue;
                // A tell ceases to be inspectable at attack start, including a tied completion.
                if (breaker.Stage != ThreatStage.Warning || tick >= breaker.AttackTick ||
                    !ActorAvailable(i) ||
                    !RepairPhase || !facts.Eligible(i + 1, breaker.Target))
                {
                    channel.Cancel();
                    continue;
                }
                if (!channel.IsDue(tick)) continue;
                channel.Complete();
                var urgency = breaker.AttackTick - tick <= breakerRules.UrgentTicks
                    ? ThreatUrgency.Urgent : ThreatUrgency.Developing;
                inspectionResults[i].Add(new InspectionResult(tick, channel.ActionId, breaker, urgency));
                trace.Add(tick, RunTraceKind.InspectionCompleted, i + 1, breaker.Id,
                    breaker.Target, entries[(int)breaker.Target].Segments, integrity);
            }
        }

        private void CancelInspections()
        {
            foreach (var channel in inspections) channel?.Cancel();
        }

        private void ProcessBreakerDeadline(long tick)
        {
            if (breaker.Stage == ThreatStage.Indoor)
            {
                EndBreaker(ThreatEndReason.Expired, tick);
                return;
            }
            if (breaker.Stage == ThreatStage.Warning)
            {
                breaker.Stage = ThreatStage.Attack;
                CancelInspections();
                EmitThreat(ThreatEventKind.AttackStarted, RunTraceKind.AttackStarted, tick);
            }
            if (breaker.Stage != ThreatStage.Attack) return;
            var entry = entries[(int)breaker.Target];
            if (entry.Segments > 0) entry.Segments--;
            breaker.Strikes++;
            EmitThreat(ThreatEventKind.Strike, RunTraceKind.Strike, tick);
            if (entry.Segments == 0)
            {
                // Leaving Attack permanently is the breach latch; rebuilding cannot reset it.
                breaker.Stage = ThreatStage.Indoor;
                breaker.HazardDeadlineTick = checked(tick + breakerRules.HazardTicks);
                integrity = Math.Max(0, integrity - breakerRules.BreachIntegrityLoss);
                EmitThreat(ThreatEventKind.Breach, RunTraceKind.Breach, tick);
                if (integrity == 0) End(NightOutcome.IntegrityDepleted, tick, 0, breaker.Id);
            }
            else if (breaker.Strikes >= breakerRules.MaximumStrikes) EndBreaker(ThreatEndReason.Retreated, tick);
            else breaker.NextStrikeTick = checked(tick + breakerRules.StrikeIntervalTicks);
        }

        private void EndBreaker(ThreatEndReason reason, long tick)
        {
            if (!breaker.Active) return;
            breaker.Stage = ThreatStage.Ended;
            breaker.EndReason = reason;
            CancelInspections();
            EmitThreat(ThreatEventKind.Ended, RunTraceKind.ThreatEnded, tick);
        }

        private void EmitThreat(ThreatEventKind kind, RunTraceKind traceKind, long tick)
        {
            var segments = entries[(int)breaker.Target].Segments;
            trace.Add(tick, traceKind, 0, breaker.Id, breaker.Target, segments, integrity);
            threatEvents.Add(new ThreatEvent(++publicThreatSequence, tick, breaker, kind, segments, integrity));
        }
    }
}
