using System;

namespace NightWatch.Simulation
{
    public sealed partial class RunAuthority
    {
        private readonly DawnRules dawnRules;
        private readonly RosterStatus[] roster = new RosterStatus[4];
        private readonly long[] reservations = new long[4];
        private readonly SafeReturnPoint[] safeReturns = new SafeReturnPoint[4];
        private readonly int[,] unfunded = new int[4, 4];
        private long rosterSequence;
        private bool technicalPause;
        private int night;
        private int rosterRevision;

        /// <summary>Module 6 opt-in. A supplies ordered real-time decisions, on one host thread.</summary>
        public RunAuthority(PhaseRules phases, ActionRules actions, BreakerRules threats, StockRules stocks,
            RecoveryRules recovery, DawnRules dawn, int players, int night) : this(phases, actions, threats, stocks, recovery, players, night)
        {
            dawnRules = dawn ?? throw new ArgumentNullException(nameof(dawn));
            this.night = night;
        }
        public int Night => dawnRules == null ? 1 : night;
        public int EligiblePlayers
        {
            get { var count = 0; for (var i = 0; i < economyPlayers; i++) if (roster[i] != RosterStatus.Expired) count++; return count; }
        }
        public int ConnectedPlayers
        {
            get { var count = 0; for (var i = 0; i < economyPlayers; i++) if (health[i]?.Connected == true) count++; return count; }
        }
        public int RosterRevision => rosterRevision;
        public bool GameplaySuspended => dawnRules != null && phase != RunPhase.Terminal &&
            (technicalPause || ConnectedPlayers < 2);
        public RosterSnapshot ReadRoster(int actor)
        {
            RequireLifecycle(); RequireRecoveryActor(actor); var i = actor - 1;
            return new RosterSnapshot(roster[i], reservations[i], safeReturns[i],
                new StockSnapshot(unfunded[i, 0], unfunded[i, 1], unfunded[i, 2], unfunded[i, 3]));
        }
        private void RequireLifecycle()
        { if (dawnRules == null) throw new InvalidOperationException("Load dawn tuning to opt into the MVP lifecycle."); }

        /// <summary>
        /// Strictly increasing A decision sequence; each reservation has a run-lifetime increasing ID.
        /// While frozen A pumps decisions at the unchanged logical tick. Future ticks are rejected.
        /// Decisions called before a tied gameplay step precede that phase boundary.
        /// </summary>
        public bool ApplyRoster(RosterDecision decision, long tick)
        {
            RequireLifecycle(); ValidateTick(tick);
            if (decision.Sequence <= 0 || decision.Kind < RosterDecisionKind.Reserve || decision.Kind > RosterDecisionKind.HostExited)
                throw new ArgumentException("Roster decision requires a positive sequence and known kind.", nameof(decision));
            var actorDecision = decision.Kind <= RosterDecisionKind.Expire;
            if (actorDecision)
            {
                RequireRecoveryActor(decision.Actor);
                if (decision.ReservationId <= 0 || (decision.Kind == RosterDecisionKind.Reserve && string.IsNullOrWhiteSpace(decision.SafeReturn.Location)))
                    throw new ArgumentException("Reservation identity and a verified safe return point are required.", nameof(decision));
            }
            if ((decision.Kind == RosterDecisionKind.Interrupted || decision.Kind == RosterDecisionKind.HostExited) && string.IsNullOrWhiteSpace(decision.Reason))
                throw new ArgumentException("Session endings require an explicit host reason.", nameof(decision));
            // Replays cannot advance the logical clock, even when their payload has a later tick.
            if (decision.Sequence <= rosterSequence || phase == RunPhase.Terminal) return false;
            AdvanceClock(tick, false, true);
            rosterSequence = decision.Sequence;
            if (phase == RunPhase.Terminal) return false;
            var i = decision.Actor - 1;
            switch (decision.Kind)
            {
                case RosterDecisionKind.Reserve:
                    if (roster[i] != RosterStatus.Connected || decision.ReservationId <= reservations[i]) return false;
                    roster[i] = RosterStatus.Reserved; reservations[i] = decision.ReservationId; safeReturns[i] = decision.SafeReturn;
                    health[i].Connected = false; CancelActorChannels(i); CancelTargetRevives(i + 1);
                    CheckAllConnectedDown(tick, i + 1, 0);
                    break;
                case RosterDecisionKind.Resume:
                    if (roster[i] != RosterStatus.Reserved || reservations[i] != decision.ReservationId) return false;
                    roster[i] = RosterStatus.Connected; health[i].Connected = true;
                    // Restored stock now belongs to the returned player. A later lease must not
                    // subtract the previous reservation's unvested funding after normal item use.
                    for (var type = 0; type < 4; type++) unfunded[i, type] = 0;
                    CheckAllConnectedDown(tick, i + 1, 0);
                    break;
                case RosterDecisionKind.Expire:
                    if (roster[i] != RosterStatus.Reserved || reservations[i] != decision.ReservationId) return false;
                    for (var type = 0; type < 4; type++)
                        stash[type] = checked(stash[type] + inventories[i].Read().Count((ResourceType)type) - unfunded[i, type]);
                    inventories[i] = new Inventory(); flashlights[i].On = false;
                    for (var type = 0; type < 4; type++) unfunded[i, type] = 0;
                    roster[i] = RosterStatus.Expired; rosterRevision++;
                    if (ConnectedPlayers < 2) End(NightOutcome.Interrupted, tick, reason: "InsufficientRoster");
                    else if (phase == RunPhase.Dawn && night < dawnRules.Nights) RebalancePendingAllocation(night + 1);
                    else if (phase == RunPhase.Ready && night > 1) RebalancePendingAllocation(night);
                    break;
                case RosterDecisionKind.TechnicalPause:
                    technicalPause = true;
                    CancelRepairs(); CancelInspections(); CancelEconomy(); CancelRevives();
                    break;
                case RosterDecisionKind.TechnicalResume:
                    technicalPause = false;
                    break;
                case RosterDecisionKind.Interrupted:
                case RosterDecisionKind.HostExited:
                    End(NightOutcome.Interrupted, tick, reason: decision.Reason);
                    break;
            }
            if (GameplaySuspended)
            { CancelRepairs(); CancelInspections(); CancelEconomy(); CancelRevives(); }
            return true;
        }

        private void RestoreMvpDawn()
        {
            integrity = rules.InitialIntegrity;
            foreach (var entry in entries) entry.Segments = EntryState.Capacity;
            Array.Clear(traps, 0, traps.Length); drops.Clear();
            for (var i = 0; i < economyPlayers; i++)
            {
                if (roster[i] != RosterStatus.Connected) continue;
                inventories[i] = new Inventory();
                flashlights[i] = new FlashlightState(stockRules.BatteryTicks);
                var state = health[i]; state.Health = recoveryRules.InitialHealth;
                state.DownedAtTick = null; state.RelocationTick = null; state.AtSafeRecovery = false; state.ImmunityUntilTick = 0;
            }
            if (night < dawnRules.Nights) RebalancePendingAllocation(night + 1);
            else
            {
                Array.Clear(stash, 0, stash.Length);
                // No next allocation after the final night; reservation returns are not a supply grant.
                for (var i = 0; i < economyPlayers; i++) for (var t = 0; t < 4; t++)
                    unfunded[i, t] = inventories[i].Read().Count((ResourceType)t);
            }
        }

        // Pending-owner policy: preserved reservation stock debits the next allocation first.
        // Stable actor order funds overlapping reserves. Overhang survives resume, but is retired
        // on expiry. During Dawn, expiry updates the pending roster allocation atomically.
        private void RebalancePendingAllocation(int allocationNight)
        {
            var allocation = stockRules.Allocation(EligiblePlayers, allocationNight);
            for (var type = 0; type < 4; type++)
            {
                var remaining = allocation.Count((ResourceType)type);
                for (var i = 0; i < economyPlayers; i++)
                {
                    var held = inventories[i].Read().Count((ResourceType)type);
                    var funded = Math.Min(remaining, held);
                    unfunded[i, type] = roster[i] == RosterStatus.Reserved ? held - funded : 0; remaining -= funded;
                }
                stash[type] = remaining;
            }
        }

        private void CompleteMvpNight(long tick)
        {
            if (night == dawnRules.Nights) { End(NightOutcome.Victory, tick); return; }
            night++;
            ResetScheduledNight();
            phase = RunPhase.Ready; phaseEntryTick = tick; deadlineTick = null;
            defenseDeadline = null; resolutionDeadline = null;
            // Keep ID and event/action latches; only encounter state is reset.
            breaker.Stage = ThreatStage.None; breaker.Strikes = 0; breaker.HazardDeadlineTick = null;
            breaker.EndReason = ThreatEndReason.None;
        }
    }
}
