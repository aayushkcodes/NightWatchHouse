using System;
using System.Collections.Generic;

namespace NightWatch.Simulation
{
    public sealed partial class RunAuthority
    {
        private readonly EntryState[] entries = { new EntryState(), new EntryState(), new EntryState(), new EntryState() };
        private readonly ActionChannel[] repairs = new ActionChannel[4];
        private readonly EntryId[] repairTargets = new EntryId[4];
        private readonly long[] latestRepairIds = new long[4];
        private readonly List<int> repairOrder = new List<int>(4);
        private readonly ActionRules actionRules;
        private int planks;

        /// <summary>Explicit fixture plank pool; Task 4 will own player inventory and stash integration.</summary>
        public RunAuthority(PhaseRules rules, ActionRules actions, int initialPlanks) : this(rules)
        {
            actionRules = actions ?? throw new ArgumentNullException(nameof(actions));
            if (actions.TickRate != rules.TickRate) throw new ArgumentException("Phase and action tick rates must match.", nameof(actions));
            if (initialPlanks < 0) throw new ArgumentOutOfRangeException(nameof(initialPlanks));
            planks = initialPlanks;
        }

        public int Planks => planks;
        private bool IsGameplayPhase => phase == RunPhase.Preparation || phase == RunPhase.Defense || phase == RunPhase.Resolution;
        private bool RepairPhase => IsGameplayPhase && !GameplaySuspended;

        public EntrySnapshot ReadEntry(EntryId entry)
        {
            EntryState.Validate(entry);
            return new EntrySnapshot(entries[(int)entry].Segments);
        }

        public ChannelState ReadRepair(int actor)
        {
            ValidateActor(actor);
            return repairs[actor - 1]?.Read(currentTick) ?? default;
        }

        /// <summary>Fixture entry debit only; no threat, breach or repair/strike precedence is implied.</summary>
        public bool TryRemoveEntrySegment(EntryId entry, long tick)
        {
            EntryState.Validate(entry);
            AdvanceClock(tick);
            var state = entries[(int)entry];
            if (!RepairPhase || state.Segments == 0) return false;
            state.Segments--;
            return true;
        }

        public bool TryStartRepair(int actor, long actionId, EntryId entry, long tick, RepairWorldFacts facts)
        {
            ValidateActor(actor);
            if (stockRules != null) RequireEconomyActor(actor);
            EntryState.Validate(entry);
            if (actionId <= 0) throw new ArgumentOutOfRangeException(nameof(actionId));
            ValidateRepairFacts(tick, facts);
            if (actionRules == null) throw new InvalidOperationException("Load action tuning before starting repairs.");
            if (tick > long.MaxValue - actionRules.RepairTicks) throw new ArgumentOutOfRangeException(nameof(tick));
            AdvanceClock(tick);
            var index = actor - 1;
            if (stockRules != null ? !TryRetireAction(actor, actionId) : actionId <= latestRepairIds[index]) return false;
            latestRepairIds[index] = actionId; // Rejected identities cannot be replayed later either.
            if (!RepairPhase || !ActorAvailable(index) || ReviveBusy(index) || repairs[index]?.Status == ChannelStatus.Running ||
                inspections[index]?.Status == ChannelStatus.Running || EconomyBusy(index) || !HasRepairPlank(actor) ||
                entries[(int)entry].Segments == EntryState.Capacity || !facts.Eligible(actor, entry)) return false;
            repairs[index] = new ActionChannel(actionId, tick, actionRules.RepairTicks);
            repairTargets[index] = entry;
            repairOrder.Remove(index);
            repairOrder.Add(index); // Deterministic B-local accepted-start order.
            return true;
        }

        public bool TryCancelRepair(int actor, long actionId, long tick)
        {
            ValidateActor(actor);
            if (actionId <= 0) throw new ArgumentOutOfRangeException(nameof(actionId));
            AdvanceClock(tick);
            var channel = repairs[actor - 1];
            if (channel == null || channel.ActionId != actionId || channel.Status != ChannelStatus.Running) return false;
            channel.Cancel();
            return true;
        }

        public void Step(long tick, RepairWorldFacts facts) => StepWithFacts(tick, facts, null);

        public void Step(long tick, RepairWorldFacts facts, EconomyWorldFacts economyFacts)
        {
            ValidateEconomyFacts(tick, economyFacts);
            StepWithFacts(tick, facts, economyFacts);
        }

        private void StepWithFacts(long tick, RepairWorldFacts facts, EconomyWorldFacts economyFacts, RecoveryWorldFacts recoveryFacts = null)
        {
            ValidateRepairFacts(tick, facts);
            AdvanceClock(tick, true);
            foreach (var index in repairOrder)
            {
                var channel = repairs[index];
                if (channel.Status != ChannelStatus.Running) continue;
                if (!RepairPhase || !ActorAvailable(index) || !facts.Eligible(index + 1, repairTargets[index]))
                {
                    channel.Cancel();
                    continue;
                }
                if (!channel.IsDue(tick)) continue;
                if (CompleteRepairTransaction(index + 1, entries[(int)repairTargets[index]]))
                {
                    channel.Complete();
                    if (breakerRules != null) trace.Add(tick, RunTraceKind.RepairCompleted, 0, breaker.Id,
                        repairTargets[index], entries[(int)repairTargets[index]].Segments, integrity);
                }
                else channel.Cancel();
            }
            CompleteInspections(tick, facts);
            CompleteEconomy(tick, economyFacts);
            CompleteRevives(tick, recoveryFacts);
            AdvanceClock(tick);
        }

        private void ValidateRepairFacts(long tick, RepairWorldFacts facts)
        {
            ValidateTick(tick);
            if (facts == null) throw new ArgumentNullException(nameof(facts));
            if (facts.Tick != tick) throw new ArgumentException("Repair facts must match the current logical tick.", nameof(facts));
        }

        private void CancelRepairs()
        {
            foreach (var channel in repairs) channel?.Cancel();
        }

        internal static void ValidateActor(int actor)
        {
            if (actor < 1 || actor > 4) throw new ArgumentOutOfRangeException(nameof(actor), "B-local actor slots are 1 through 4.");
        }
    }
}
