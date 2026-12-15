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
            new List<InspectionResult>(),
            new List<InspectionResult>(),
            new List<InspectionResult>(),
            new List<InspectionResult>()
        };
        private readonly RunTrace trace = new RunTrace();
        private long publicThreatSequence;
        private long? defenseDeadline;
        private long? resolutionDeadline;
        /// <summary>Opt-in single-Breaker fixture. Does not implement A's draft authority contract.</summary>
        public RunAuthority(PhaseRules rules, ActionRules actions, int initialPlanks, BreakerRules threats) : this(rules, actions, initialPlanks)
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
            if (scheduling != null)
                return TryAdmitThreat(ThreatCategory.Breaker, target, tick);
            ValidateTick(tick);
            if (breakerRules == null)
                throw new InvalidOperationException("Load Breaker tuning before scripting an obligation.");
            AdvanceClock(tick);
            if (phase != RunPhase.Defense || GameplaySuspended || breaker.Stage != ThreatStage.None || (target != EntryId.Window && target != EntryId.FrontDoor))
                return false;
            long attackTick;
            long worstEnd;
            try
            {
                attackTick = checked(tick + breakerRules.WarningTicks);
                worstEnd = checked(attackTick + checked((breakerRules.MaximumStrikes - 1L) * breakerRules.StrikeIntervalTicks) + breakerRules.HazardTicks);
            }
            catch (OverflowException)
            {
                return false;
            }

            if (attackTick >= defenseDeadline.Value || worstEnd > resolutionDeadline.Value)
                return false;
            if (breaker.Id == long.MaxValue)
                return false;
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
            if (stockRules != null)
                RequireEconomyActor(actor);
            EntryState.Validate(target);
            if (actionId <= 0)
                throw new ArgumentOutOfRangeException(nameof(actionId));
            ValidateRepairFacts(tick, facts);
            if (breakerRules == null)
                throw new InvalidOperationException("Load Breaker tuning before inspecting.");
            if (tick > long.MaxValue - breakerRules.InspectionTicks)
                throw new ArgumentOutOfRangeException(nameof(tick));
            AdvanceClock(tick);
            var index = actor - 1;
            if (stockRules != null ? !TryRetireAction(actor, actionId) : actionId <= latestInspectionIds[index])
                return false;
            latestInspectionIds[index] = actionId;
            var inspected = WarningAt(target);
            if (!RepairPhase || inspected == null || !ActorAvailable(index) || ReviveBusy(index) || inspections[index]?.Status == ChannelStatus.Running || repairs[index]?.Status == ChannelStatus.Running || EconomyBusy(index) || !facts.Eligible(actor, target))
                return false;
            inspections[index] = new ActionChannel(actionId, tick, breakerRules.InspectionTicks);
            inspectionObligations[index] = inspected.Id;
            inspectionTargets[index] = target;
            lampInspections[index] = false;
            return true;
        }

        public bool TryCancelInspection(int actor, long actionId, long tick)
        {
            ValidateActor(actor);
            if (actionId <= 0)
                throw new ArgumentOutOfRangeException(nameof(actionId));
            AdvanceClock(tick);
            var channel = inspections[actor - 1];
            if (channel == null || channel.ActionId != actionId || channel.Status != ChannelStatus.Running)
                return false;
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
            if (stockRules != null || !hostValidated || breaker.Id != obligationId || breaker.Stage != ThreatStage.Indoor)
                return false;
            EndBreaker(ThreatEndReason.Contained, tick);
            return true;
        }

        private void CompleteInspections(long tick, RepairWorldFacts facts)
        {
            for (var i = 0; i < inspections.Length; i++)
            {
                var channel = inspections[i];
                if (channel?.Status != ChannelStatus.Running)
                    continue;
                var value = lampInspections[i] ? null : FindThreat(inspectionObligations[i]);
                if (!ActorAvailable(i) || !RepairPhase || !facts.Eligible(i + 1, inspectionTargets[i]) || (!lampInspections[i] && (value == null || value.Stage != ThreatStage.Warning || tick >= value.AttackTick)) || (lampInspections[i] && WarningAt(inspectionTargets[i]) != null))
                {
                    channel.Cancel();
                    continue;
                }

                if (!channel.IsDue(tick))
                    continue;
                channel.Complete();
                if (lampInspections[i])
                    value = new ThreatObligation
                    {
                        Category = AmbientLampRules.Category,
                        Target = inspectionTargets[i]
                    };
                var urgency = !lampInspections[i] && value.AttackTick - tick <= breakerRules.UrgentTicks ? ThreatUrgency.Urgent : ThreatUrgency.Developing;
                inspectionResults[i].Add(new InspectionResult(tick, channel.ActionId, value, urgency, lampInspections[i] ? lampAnchor : null));
                trace.Add(tick, RunTraceKind.InspectionCompleted, i + 1, value.Id, value.Target, entries[(int)value.Target].Segments, integrity);
            }
        }

        private void CancelThreatInspections(long id)
        {
            for (var i = 0; i < inspections.Length; i++)
                if (!lampInspections[i] && inspectionObligations[i] == id)
                    inspections[i]?.Cancel();
        }

        private void CancelInspections()
        {
            foreach (var channel in inspections)
                channel?.Cancel();
        }

        private void ProcessPhysicalDeadline(long tick, ThreatObligation value)
        {
            if (value.Stage == ThreatStage.Indoor)
            {
                EndPhysicalThreat(ThreatEndReason.Expired, tick, value);
                return;
            }

            if (value.Stage == ThreatStage.Warning)
            {
                value.Stage = ThreatStage.Attack;
                CancelThreatInspections(value.Id);
                EmitThreat(ThreatEventKind.AttackStarted, RunTraceKind.AttackStarted, tick, value);
            }

            if (value.Stage != ThreatStage.Attack)
                return;
            var entry = entries[(int)value.Target];
            if (entry.Segments > 0)
                entry.Segments--;
            value.Strikes++;
            EmitThreat(ThreatEventKind.Strike, RunTraceKind.Strike, tick, value);
            if (entry.Segments == 0)
            {
                // Leaving Attack permanently is the breach latch; rebuilding cannot reset it.
                value.Stage = ThreatStage.Indoor;
                value.HazardDeadlineTick = checked(tick + breakerRules.HazardTicks);
                integrity = Math.Max(0, integrity - breakerRules.BreachIntegrityLoss);
                EmitThreat(ThreatEventKind.Breach, RunTraceKind.Breach, tick, value);
                if (integrity == 0)
                    End(NightOutcome.IntegrityDepleted, tick, 0, value.Id);
            }
            else if (value.Strikes >= breakerRules.MaximumStrikes)
                EndPhysicalThreat(ThreatEndReason.Retreated, tick, value);
            else
                value.NextStrikeTick = checked(tick + breakerRules.StrikeIntervalTicks);
        }

        private void EndBreaker(ThreatEndReason reason, long tick) => EndPhysicalThreat(reason, tick, breaker);
        private void EndPhysicalThreat(ThreatEndReason reason, long tick, ThreatObligation value)
        {
            if (value == null || !value.Active)
                return;
            value.Stage = ThreatStage.Ended;
            value.EndReason = reason;
            CancelThreatInspections(value.Id);
            if (scheduling != null && reason != ThreatEndReason.RunEnded)
                targetAvailableTick[(int)value.Target] = tick > long.MaxValue - scheduling.CooldownTicks ? long.MaxValue : tick + scheduling.CooldownTicks;
            EmitThreat(ThreatEventKind.Ended, RunTraceKind.ThreatEnded, tick, value);
        }

        private void EmitThreat(ThreatEventKind kind, RunTraceKind traceKind, long tick) => EmitThreat(kind, traceKind, tick, breaker);
        private void EmitThreat(ThreatEventKind kind, RunTraceKind traceKind, long tick, ThreatObligation value)
        {
            var segments = entries[(int)value.Target].Segments;
            trace.Add(tick, traceKind, 0, value.Id, value.Target, segments, integrity);
            threatEvents.Add(new ThreatEvent(++publicThreatSequence, tick, value, kind, segments, integrity));
        }
    }
}
