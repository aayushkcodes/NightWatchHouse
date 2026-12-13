using System;
using System.Collections.Generic;

namespace NightWatch.Simulation
{
    public sealed partial class RunAuthority
    {
        private readonly RecoveryRules recoveryRules;
        private readonly HealthState[] health = new HealthState[4];
        private readonly ActionChannel[] revives = new ActionChannel[4];
        private readonly int[] reviveTargets = new int[4];
        private readonly long[] reviveEpochs = new long[4];
        private readonly List<int> reviveOrder = new List<int>(4);
        private readonly List<RecoveryEvent> recoveryEvents = new List<RecoveryEvent>();
        private long recoverySequence;

        /// <summary>Module 5 opt-in; fixed initial roster only. Leases/grace/dawn reset remain Module 6.</summary>
        public RunAuthority(PhaseRules phases, ActionRules actions, BreakerRules threats, StockRules stocks,
            RecoveryRules recovery, int players, int night) : this(phases, actions, threats, stocks, players, night)
        {
            recoveryRules = recovery ?? throw new ArgumentNullException(nameof(recovery));
            if (recovery.TickRate != phases.TickRate) throw new ArgumentException("Recovery and phase tick rates must match.", nameof(recovery));
            for (var i = 0; i < players; i++) health[i] = new HealthState { Health = recovery.InitialHealth };
        }

        private void RequireRecoveryActor(int actor)
        {
            RequireEconomyActor(actor);
            if (recoveryRules == null) throw new InvalidOperationException("Load recovery tuning before health actions.");
        }
        private bool ActorAvailable(int index) => !GameplaySuspended && (recoveryRules == null || (health[index]?.Connected == true && health[index].Health > 0));
        private bool ReviveBusy(int index) => revives[index]?.Status == ChannelStatus.Running;
        public HealthSnapshot ReadHealth(int actor) { RequireRecoveryActor(actor); return new HealthSnapshot(health[actor - 1]); }
        public ChannelState ReadRevive(int actor) { RequireRecoveryActor(actor); return revives[actor - 1]?.Read(currentTick) ?? default; }
        public RecoveryEvent[] DrainRecoveryEvents()
        { var output = recoveryEvents.ToArray(); recoveryEvents.Clear(); return output; }

        /// <summary>Host-only collision for this live indoor obligation/socket, never a player-submitted boolean.</summary>
        public bool TryPlayerContact(int actor, long obligationId, EntryId target, bool hostValidated, long tick)
        {
            RequireRecoveryActor(actor); EntryState.Validate(target); ValidateTick(tick);
            if (tick > long.MaxValue - Math.Max(recoveryRules.HitImmunityTicks, recoveryRules.RelocationTicks))
                throw new ArgumentOutOfRangeException(nameof(tick));
            AdvanceClock(tick, false, true);
            var state = health[actor - 1];
            var accepted = hostValidated && RepairPhase && ActorAvailable(actor - 1) && !state.AtSafeRecovery &&
                tick >= state.ImmunityUntilTick && breaker.Id == obligationId && breaker.Target == target && breaker.Stage == ThreatStage.Indoor;
            if (accepted)
            {
                state.Health--;
                state.ImmunityUntilTick = tick + recoveryRules.HitImmunityTicks;
                CancelActorChannels(actor - 1);
                EmitRecovery(tick, RecoveryEventKind.Hit, actor, 0, obligationId);
                if (state.Health == 0)
                {
                    state.DownedAtTick = tick;
                    state.RelocationTick = tick + recoveryRules.RelocationTicks;
                    flashlights[actor - 1].On = false;
                    EmitRecovery(tick, RecoveryEventKind.Downed, actor, 0, obligationId);
                    CheckAllConnectedDown(tick, actor, obligationId);
                }
            }
            AdvanceClock(tick);
            return accepted;
        }

        public bool TryStartRevive(int actor, long logicalId, long epoch, int target, long tick, RecoveryWorldFacts facts)
        {
            RequireRecoveryActor(actor); RequireRecoveryActor(target);
            if (logicalId <= 0 || epoch <= 0) throw new ArgumentOutOfRangeException(nameof(logicalId));
            ValidateRecoveryFacts(tick, facts);
            if (tick > long.MaxValue - Math.Max(recoveryRules.ReviveTicks, recoveryRules.ReviveImmunityTicks)) throw new ArgumentOutOfRangeException(nameof(tick));
            AdvanceClock(tick);
            if (!TryRetireAction(actor, logicalId)) return false;
            var i = actor - 1;
            if (!RepairPhase || actor == target || !ActorAvailable(i) || ActorBusy(i) || !CanRevive(target) ||
                inventories[i].Find(ResourceType.Bandage) < 0 || !facts.Eligible(actor, logicalId, epoch, target)) return false;
            revives[i] = new ActionChannel(logicalId, tick, recoveryRules.ReviveTicks);
            reviveTargets[i] = target; reviveEpochs[i] = epoch;
            reviveOrder.Remove(i); reviveOrder.Add(i);
            return true;
        }

        private bool CanRevive(int target) => health[target - 1].Connected && health[target - 1].Health == 0;

        public bool TryCancelRevive(int actor, long logicalId, long tick)
        {
            RequireRecoveryActor(actor);
            if (logicalId <= 0) throw new ArgumentOutOfRangeException(nameof(logicalId));
            AdvanceClock(tick);
            var channel = revives[actor - 1];
            if (channel?.Status != ChannelStatus.Running || channel.ActionId != logicalId) return false;
            channel.Cancel(); return true;
        }

        public void Step(long tick, RepairWorldFacts repairs, EconomyWorldFacts economy, RecoveryWorldFacts recovery)
        {
            ValidateRecoveryFacts(tick, recovery); ValidateEconomyFacts(tick, economy);
            StepWithFacts(tick, repairs, economy, recovery);
        }

        private void ValidateRecoveryFacts(long tick, RecoveryWorldFacts facts)
        {
            ValidateTick(tick);
            if (recoveryRules == null) throw new InvalidOperationException("Load recovery tuning before recovery observations.");
            if (facts == null) throw new ArgumentNullException(nameof(facts));
            if (facts.Tick != tick) throw new ArgumentException("Recovery facts must match the logical tick.", nameof(facts));
        }

        private void CompleteRevives(long tick, RecoveryWorldFacts facts)
        {
            foreach (var i in reviveOrder)
            {
                var channel = revives[i];
                if (channel.Status != ChannelStatus.Running) continue;
                var target = reviveTargets[i];
                var slot = inventories[i].Find(ResourceType.Bandage);
                if (!RepairPhase || !ActorAvailable(i) || !CanRevive(target) || slot < 0 || facts == null ||
                    !facts.Eligible(i + 1, channel.ActionId, reviveEpochs[i], target)) { channel.Cancel(); continue; }
                if (!channel.IsDue(tick)) continue;
                if (tick > long.MaxValue - recoveryRules.ReviveImmunityTicks) { channel.Cancel(); continue; }
                // Single host-thread transaction. The next contender sees an active target before spending.
                inventories[i].Remove(slot, 1);
                var state = health[target - 1];
                state.Health = recoveryRules.ReviveHealth;
                state.ImmunityUntilTick = tick + recoveryRules.ReviveImmunityTicks;
                state.DownedAtTick = null; state.RelocationTick = null; state.AtSafeRecovery = false;
                channel.Complete();
                EmitRecovery(tick, RecoveryEventKind.Revived, target, i + 1, 0);
            }
        }

        /// <summary>Fixture connectivity only, not A's roster/reconnect lifecycle or a grace clock.</summary>
        public void SetRecoveryConnected(int actor, bool connected, long tick)
        {
            RequireRecoveryActor(actor);
            if (dawnRules != null) throw new InvalidOperationException("Use ordered roster decisions for the MVP lifecycle.");
            AdvanceClock(tick, false, true);
            if (phase != RunPhase.Terminal)
            {
                var state = health[actor - 1];
                state.Connected = connected;
                if (!connected)
                {
                    CancelActorChannels(actor - 1);
                    CancelTargetRevives(actor);
                }
                CheckAllConnectedDown(tick, actor, 0);
            }
            AdvanceClock(tick);
        }

        private void CheckAllConnectedDown(long tick, int causeActor, long obligationId)
        {
            if (recoveryRules == null || !IsGameplayPhase) return;
            var connected = 0;
            for (var i = 0; i < economyPlayers; i++)
            {
                if (!health[i].Connected) continue;
                connected++;
                if (health[i].Health > 0) return;
            }
            if (connected > 0) End(NightOutcome.AllConnectedDown, tick, causeActor, obligationId);
        }

        private long? NextRelocationTick()
        {
            if (recoveryRules == null || !RepairPhase) return null;
            long? next = null;
            for (var i = 0; i < economyPlayers; i++)
            {
                var state = health[i];
                if (!state.Connected || !state.RelocationTick.HasValue) continue;
                var due = Math.Max(currentTick, state.RelocationTick.Value);
                if (!next.HasValue || due < next.Value) next = due;
            }
            return next;
        }

        private void RelocateDuePlayers(long tick)
        {
            for (var i = 0; i < economyPlayers; i++)
            {
                var state = health[i];
                if (!state.Connected || !state.RelocationTick.HasValue || state.RelocationTick.Value > tick) continue;
                state.AtSafeRecovery = true; state.RelocationTick = null;
                CancelTargetRevives(i + 1);
                EmitRecovery(tick, RecoveryEventKind.Relocated, i + 1, 0, 0);
            }
        }

        private void EmitRecovery(long tick, RecoveryEventKind kind, int actor, int rescuer, long obligationId) =>
            recoveryEvents.Add(new RecoveryEvent(++recoverySequence, tick, kind, actor, rescuer, health[actor - 1].Health, obligationId));
        private void CancelRevives() { foreach (var channel in revives) channel?.Cancel(); }
        private void CancelTargetRevives(int target)
        { for (var i = 0; i < revives.Length; i++) if (reviveTargets[i] == target) revives[i]?.Cancel(); }
        private void CancelActorChannels(int i)
        { repairs[i]?.Cancel(); inspections[i]?.Cancel(); economyChannels[i]?.Cancel(); revives[i]?.Cancel(); }
    }
}
