using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace NightWatch.Simulation.Tests
{
    public sealed class RosterDawnTests
    {
        private static T Load<T>(string json, Func<Stream, T> load)
        { using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) return load(stream); }
        private static RunAuthority Run(int players = 3, int night = 1, int nextPlanks = 8)
        {
            var phases = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}", PhaseRules.Load);
            var actions = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"repairSeconds\":6}", ActionRules.Load);
            var threats = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"warningSeconds\":1,\"inspectionSeconds\":2,\"strikeIntervalSeconds\":3,\"maximumStrikes\":3,\"hazardSeconds\":20,\"breachIntegrityLoss\":10,\"urgentSeconds\":1}", BreakerRules.Load);
            var recovery = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"initialHealth\":2,\"hitImmunitySeconds\":3,\"reviveSeconds\":4,\"reviveHealth\":1,\"reviveImmunitySeconds\":5,\"relocationSeconds\":45}", RecoveryRules.Load);
            var rows = new StringBuilder();
            for (int p = 2; p <= 4; p++) for (int n = 1; n <= 3; n++)
            { if (rows.Length > 0) rows.Append(','); rows.Append("{\"players\":" + p + ",\"night\":" + n + ",\"planks\":" + (n == 1 ? 8 : nextPlanks) + ",\"traps\":" + p + ",\"bandages\":4,\"batteries\":4}"); }
            var stocks = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"channelSeconds\":2,\"batterySeconds\":360,\"plankCap\":4,\"otherCap\":2,\"allocations\":[" + rows + "]}", StockRules.Load);
            var dawn = Load("{\"contentVersion\":\"mvp-test\",\"nights\":3}", DawnRules.Load);
            var run = new RunAuthority(phases, actions, threats, stocks, recovery, dawn, players, night);
            Assert.That(run.TryStartReadyRoster(players, 0), Is.True);
            return run;
        }
        private static bool Command(RunAuthority run, int actor, long id, EconomyAction action, ResourceType type = ResourceType.Plank, int amount = 1, int slot = 0, long tick = 0, long drop = 0)
        {
            var c = new EconomyCommand(actor, id, 1, action, type, amount, slot, EntryId.Window, drop);
            return run.TryEconomy(c, tick, new EconomyWorldFacts(tick, new EconomyActorFacts(c, true)));
        }
        private static RosterDecision D(long seq, RosterDecisionKind kind, int actor = 0, long lease = 0, string reason = null) =>
            new RosterDecision(seq, kind, actor, lease, new SafeReturnPoint("Window", 1, 2, 3), reason);
        private static void Indoor(RunAuthority run)
        {
            run.TryEndPreparation(true, 0);
            for (int i = 0; i < 3; i++) run.TryRemoveEntrySegment(EntryId.Window, 0);
            Assert.That(run.TryScriptBreaker(EntryId.Window, 0), Is.True); run.Step(25);
        }
        private static void Dawn(RunAuthority run, long tick = 9500)
        { run.Step(tick); Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Dawn)); }
        [Test] public void ResumeRestoresStateWithoutItems()
        {
            var run = Run(); Command(run, 3, 1, EconomyAction.Withdraw, amount: 4); Command(run, 3, 2, EconomyAction.ToggleFlashlight);
            Indoor(run); Assert.That(run.TryPlayerContact(3, 1, EntryId.Window, true, 25), Is.True);
            var charge = run.ReadEconomy(3).Flashlight.RemainingTicks;
            Assert.That(run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 10), 25), Is.True);
            run.Step(100); Assert.That(Command(run, 3, 3, EconomyAction.Deposit, amount: 4, tick: 100), Is.False);
            Assert.That(run.ReadEconomy(3).Flashlight.RemainingTicks, Is.EqualTo(charge));
            Assert.That(run.ApplyRoster(D(2, RosterDecisionKind.Resume, 3, 10), 100), Is.True);
            Assert.That(run.ReadHealth(3).Health, Is.EqualTo(1)); Assert.That(run.ReadEconomy(3).Inventory.First.Count, Is.EqualTo(4));
            Assert.That(run.ReadEconomy(3).Flashlight.On, Is.True); Assert.That(run.ReadRoster(3).SafeReturn.X, Is.EqualTo(1));
            Assert.That(run.ApplyRoster(D(3, RosterDecisionKind.Resume, 3, 10), 100), Is.False);
            Assert.That(Command(run, 3, 3, EconomyAction.Deposit, amount: 4, tick: 100), Is.False);
        }
        [Test] public void DuplicateLeaseExpiryReturnsStockOnceAndPreservesThreat()
        {
            var run = Run(4); Command(run, 2, 1, EconomyAction.Withdraw, amount: 4); Indoor(run);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 2, 1), 25);
            Assert.That(run.ApplyRoster(D(2, RosterDecisionKind.Expire, 2, 1), 25), Is.True);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.EqualTo(8));
            Assert.That(run.ApplyRoster(D(2, RosterDecisionKind.Expire, 2, 1), 25), Is.False);
            Assert.That(run.ApplyRoster(D(3, RosterDecisionKind.Expire, 2, 1), 25), Is.False);
            Assert.That(run.ApplyRoster(D(4, RosterDecisionKind.Resume, 2, 1), 25), Is.False);
            Assert.That(run.ReadBreaker().Stage, Is.EqualTo(ThreatStage.Indoor)); Assert.That(run.EligiblePlayers, Is.EqualTo(3));
            Assert.That(run.RosterRevision, Is.EqualTo(1)); Assert.That(Command(run, 4, 1, EconomyAction.Withdraw, tick: 25), Is.True);
            Assert.That(Command(run, 2, 2, EconomyAction.Withdraw, tick: 25), Is.False);
        }
        [Test] public void OldLeaseCannotExpireASecondReservation()
        {
            var run = Run(); run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 10), 0);
            run.ApplyRoster(D(2, RosterDecisionKind.Resume, 3, 10), 0); run.ApplyRoster(D(3, RosterDecisionKind.Reserve, 3, 11), 0);
            Assert.That(run.ApplyRoster(D(4, RosterDecisionKind.Expire, 3, 10), 0), Is.False);
            Assert.That(run.ReadRoster(3).Status, Is.EqualTo(RosterStatus.Reserved));
        }
        [Test] public void SuspendFreezesGameDeadlinesAndCancelsChannelsWithoutSpend()
        {
            var run = Run(); Command(run, 1, 1, EconomyAction.Withdraw); Indoor(run);
            Assert.That(run.TryStartRepair(1, 2, EntryId.Window, 25, new RepairWorldFacts(25, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.True);
            run.ApplyRoster(D(1, RosterDecisionKind.TechnicalPause), 25);
            Assert.That(run.GameplaySuspended, Is.True); Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.Throws<InvalidOperationException>(() => run.Step(26));
            Assert.That(run.State.CurrentTick, Is.EqualTo(25)); Assert.That(run.ReadBreaker().HazardDeadlineTick, Is.EqualTo(525));
            Assert.That(Command(run, 1, 3, EconomyAction.Deposit, tick: 25), Is.False);
            Assert.That(run.TryPlayerContact(1, 1, EntryId.Window, true, 25), Is.False);
            Assert.That(run.ApplyIntegrityLoss(100, 25), Is.False);
            run.ApplyRoster(D(2, RosterDecisionKind.TechnicalResume), 25);
            Assert.That(Command(run, 1, 3, EconomyAction.Deposit, tick: 25), Is.False);
            Assert.That(Command(run, 1, 4, EconomyAction.Deposit, tick: 25), Is.True);
        }
        [Test] public void BelowTwoSuspendsUntilHostDecisionAndExpiryCanInterrupt()
        {
            var run = Run(2); Indoor(run); run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 2, 1), 25);
            Assert.That(run.GameplaySuspended, Is.True); run.ApplyRoster(D(2, RosterDecisionKind.TechnicalResume), 25);
            Assert.That(run.GameplaySuspended, Is.True); Assert.That(run.DrainTerminalResults().Length, Is.Zero);
            run.ApplyRoster(D(3, RosterDecisionKind.Expire, 2, 1), 25);
            Assert.That(run.State.Outcome, Is.EqualTo(NightOutcome.Interrupted));
            Assert.That(run.DrainTerminalResults()[0].Reason, Is.EqualTo("InsufficientRoster"));
        }
        [TestCase(RosterDecisionKind.Interrupted, "LeaseDeadline")]
        [TestCase(RosterDecisionKind.HostExited, "HostClosed")]
        public void InterruptionPreservesReason(RosterDecisionKind kind, string reason)
        {
            var run = Run(); Assert.That(run.ApplyRoster(D(1, kind, reason: reason), 0), Is.True);
            var result = run.DrainTerminalResults(); Assert.That(result.Length, Is.EqualTo(1)); Assert.That(result[0].Reason, Is.EqualTo(reason));
            Assert.That(run.ApplyRoster(D(2, kind, reason: "later"), 0), Is.False); Assert.That(run.DrainTerminalResults().Length, Is.Zero);
        }
        [TestCase(false)] [TestCase(true)]
        public void ExpiryAtDawnConservesStock(bool expiryFirst)
        {
            var run = Run(); Command(run, 3, 1, EconomyAction.Withdraw, amount: 4); run.TryEndPreparation(true, 0);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 0);
            if (expiryFirst) run.ApplyRoster(D(2, RosterDecisionKind.Expire, 3, 1), 9500);
            Dawn(run);
            if (!expiryFirst) run.ApplyRoster(D(2, RosterDecisionKind.Expire, 3, 1), 9500);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.EqualTo(8));
            Assert.That(run.ReadEconomy(3).Inventory.First.Count, Is.Zero);
            Assert.That(run.ApplyRoster(D(3, RosterDecisionKind.Expire, 3, 1), 9500), Is.False);
        }
        [Test] public void ReservedOverhangCannotReintroduceOutgoingSuppliesAtExpiry()
        {
            var run = Run(nextPlanks: 2); Command(run, 3, 1, EconomyAction.Withdraw, amount: 4); run.TryEndPreparation(true, 0);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 0); Dawn(run);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.Zero);
            Assert.That(run.ReadRoster(3).UnfundedStock.Count(ResourceType.Plank), Is.EqualTo(2));
            Assert.That(run.ReadEconomy(3).Inventory.First.Count, Is.EqualTo(4));
            run.ApplyRoster(D(2, RosterDecisionKind.Expire, 3, 1), 9500);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.EqualTo(2));
        }
        [Test] public void ReservedReturnAcrossDawnRetainsExactStateAndDebitsAllocation()
        {
            var run = Run(nextPlanks: 2); Command(run, 3, 1, EconomyAction.Withdraw, amount: 4); Command(run, 3, 2, EconomyAction.ToggleFlashlight);
            Indoor(run); run.TryPlayerContact(3, 1, EntryId.Window, true, 25);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 25); var charge = run.ReadEconomy(3).Flashlight.RemainingTicks; Dawn(run);
            run.ApplyRoster(D(2, RosterDecisionKind.Resume, 3, 1), 9500);
            Assert.That(run.ReadHealth(3).Health, Is.EqualTo(1)); Assert.That(run.ReadEconomy(3).Flashlight.RemainingTicks, Is.EqualTo(charge));
            Assert.That(run.ReadEconomy(3).Inventory.First.Count, Is.EqualTo(4)); Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.Zero);
        }
        [Test] public void DawnRestoresActivePlayersAndReplacesAllStock()
        {
            var run = Run(4); Command(run, 1, 1, EconomyAction.Withdraw, ResourceType.Trap);
            Command(run, 1, 2, EconomyAction.DeployTrap, ResourceType.Trap);
            var deploy = new EconomyCommand(1, 2, 1, EconomyAction.DeployTrap, ResourceType.Trap, 1, 0, EntryId.Window, 0);
            run.Step(50, new RepairWorldFacts(50), new EconomyWorldFacts(50, new EconomyActorFacts(deploy, true)));
            Command(run, 2, 1, EconomyAction.Withdraw, tick: 50); Command(run, 2, 2, EconomyAction.Drop, tick: 50);
            Assert.That(Command(run, 4, 1, EconomyAction.ToggleFlashlight, tick: 50), Is.True);
            run.TryEndPreparation(true, 50); run.ApplyIntegrityLoss(10, 50); run.TryRemoveEntrySegment(EntryId.FrontDoor, 50);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 50); run.ApplyRoster(D(2, RosterDecisionKind.Expire, 3, 1), 50);
            Dawn(run, 9550);
            Assert.That(run.State.Integrity, Is.EqualTo(100)); Assert.That(run.ReadEntry(EntryId.FrontDoor).Segments, Is.EqualTo(3));
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.False); Assert.That(run.ReadPublicEconomy().Drops.Length, Is.Zero);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Trap), Is.EqualTo(3));
            Assert.That(run.ReadEconomy(2).Inventory.First.Count, Is.Zero); Assert.That(run.ReadHealth(4).Health, Is.EqualTo(2));
            Assert.That(run.ReadEconomy(4).Flashlight.RemainingTicks, Is.EqualTo(9000)); Assert.That(run.ReadEconomy(4).Flashlight.On, Is.False);
            Assert.That(run.DrainDawnResults()[0].AllocationPlayers, Is.EqualTo(3));
        }
        [Test] public void NightThreeCompletionWinsOnceAndNextNightGetsFreshBreakerIdentity()
        {
            var run = Run(); Indoor(run); Dawn(run); run.Step(10000);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Ready)); Assert.That(run.Night, Is.EqualTo(2));
            Assert.That(run.TryStartReadyRoster(3, 10000), Is.True); Assert.That(run.TryEndPreparation(true, 10000), Is.True);
            for (int i = 0; i < 3; i++) run.TryRemoveEntrySegment(EntryId.Window, 10000);
            Assert.That(run.TryScriptBreaker(EntryId.Window, 10000), Is.True); run.Step(10025);
            Assert.That(run.ReadBreaker().ObligationId, Is.EqualTo(2));
            Assert.That(run.TryPlayerContact(1, 1, EntryId.Window, true, 10025), Is.False);
            Dawn(run, 19500); run.Step(20000); Assert.That(run.Night, Is.EqualTo(3));
            run.TryStartReadyRoster(3, 20000); run.TryEndPreparation(true, 20000); Dawn(run, 29500); run.Step(30000);
            var result = run.DrainTerminalResults(); Assert.That(result.Length, Is.EqualTo(1)); Assert.That(result[0].Outcome, Is.EqualTo(NightOutcome.Victory));
            run.Step(40000); Assert.That(run.DrainTerminalResults().Length, Is.Zero);
        }

        [Test] public void ReturnedOverhangCanBeSpentBeforeASecondReservationExpires()
        {
            var run = Run(nextPlanks: 2); Command(run, 3, 1, EconomyAction.Withdraw, amount: 4); run.TryEndPreparation(true, 0);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 0); Dawn(run);
            run.ApplyRoster(D(2, RosterDecisionKind.Resume, 3, 1), 9500); run.Step(10000); run.TryStartReadyRoster(3, 10000);
            Assert.That(Command(run, 3, 2, EconomyAction.Deposit, amount: 4, tick: 10000), Is.True);
            run.ApplyRoster(D(3, RosterDecisionKind.Reserve, 3, 2), 10000);
            run.ApplyRoster(D(4, RosterDecisionKind.Expire, 3, 2), 10000);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.EqualTo(4));
        }
        [Test] public void NextReadyRequiresOnlyConnectedPlayersWhileReservationPersists()
        {
            var run = Run(); run.TryEndPreparation(true, 0); run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 0);
            Dawn(run); run.Step(10000);
            Assert.That(run.EligiblePlayers, Is.EqualTo(3)); Assert.That(run.ConnectedPlayers, Is.EqualTo(2));
            Assert.That(run.TryStartReadyRoster(3, 10000), Is.False);
            Assert.That(run.TryStartReadyRoster(2, 10000), Is.True);
        }
        [Test] public void DawnReportsOutgoingIntegrityWhileRestoringTheHouse()
        {
            var run = Run(); Indoor(run); Dawn(run);
            Assert.That(run.State.Integrity, Is.EqualTo(100)); Assert.That(run.DrainDawnResults()[0].Integrity, Is.EqualTo(90));
        }
        [Test] public void ExpiryOnEitherSideOfDawnUsesTheReducedPendingAllocation()
        {
            foreach (var expiryFirst in new[] { true, false })
            {
                var run = Run(); run.TryEndPreparation(true, 0); run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 0);
                if (expiryFirst) run.ApplyRoster(D(2, RosterDecisionKind.Expire, 3, 1), 9500);
                Dawn(run);
                if (!expiryFirst) run.ApplyRoster(D(2, RosterDecisionKind.Expire, 3, 1), 9500);
                Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Trap), Is.EqualTo(2));
            }
        }
        [Test] public void ZeroConnectedSuspendsWithoutVacuousGameplayWipe()
        {
            var run = Run(2); Indoor(run); run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 1, 1), 25);
            run.ApplyRoster(D(2, RosterDecisionKind.Reserve, 2, 1), 25);
            Assert.That(run.ConnectedPlayers, Is.Zero); Assert.That(run.GameplaySuspended, Is.True);
            Assert.That(run.DrainTerminalResults().Length, Is.Zero);
        }
        [Test] public void ConnectedOnlyWipePrecedesSuspension()
        {
            var run = Run(); Indoor(run);
            run.TryPlayerContact(3, 1, EntryId.Window, true, 25); run.TryPlayerContact(3, 1, EntryId.Window, true, 100);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 1, 1), 100);
            run.ApplyRoster(D(2, RosterDecisionKind.Reserve, 2, 1), 100);
            Assert.That(run.State.Outcome, Is.EqualTo(NightOutcome.AllConnectedDown));
            Assert.That(run.DrainTerminalResults().Length, Is.EqualTo(1));
        }
        [Test] public void HostGraceDecisionsCanResumeTwoSurvivorsWithoutResettingThreat()
        {
            var run = Run(4); Indoor(run); run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 25);
            run.ApplyRoster(D(2, RosterDecisionKind.TechnicalPause), 25);
            run.ApplyRoster(D(3, RosterDecisionKind.Reserve, 4, 1), 25);
            run.ApplyRoster(D(4, RosterDecisionKind.TechnicalResume), 25); run.Step(100);
            Assert.That(run.GameplaySuspended, Is.False); Assert.That(run.ReadBreaker().HazardDeadlineTick, Is.EqualTo(525));
            run.ApplyRoster(D(5, RosterDecisionKind.Resume, 3, 1), 100);
            Assert.That(run.ReadBreaker().ObligationId, Is.EqualTo(1));
            Assert.That(run.ApplyRoster(D(2, RosterDecisionKind.TechnicalPause), 1000), Is.False);
            Assert.That(run.State.CurrentTick, Is.EqualTo(100));
        }
        [Test] public void DownedReservedActorAndActiveActorDawnRecoveryHaveSeparateOwnership()
        {
            var run = Run(); Indoor(run);
            run.TryPlayerContact(2, 1, EntryId.Window, true, 25); run.TryPlayerContact(3, 1, EntryId.Window, true, 25);
            run.TryPlayerContact(2, 1, EntryId.Window, true, 100); run.TryPlayerContact(3, 1, EntryId.Window, true, 100);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 100); Dawn(run);
            Assert.That(run.ReadHealth(2).Health, Is.EqualTo(2)); Assert.That(run.ReadHealth(2).DownedAtTick.HasValue, Is.False);
            Assert.That(run.ReadHealth(2).AtSafeRecovery, Is.False); Assert.That(run.ReadHealth(3).Health, Is.Zero);
        }

        [Test] public void ExpiryDuringNextReadyRebalancesThePendingNightAllocation()
        {
            var run = Run(); run.TryEndPreparation(true, 0); run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 3, 1), 0);
            Dawn(run); run.Step(10000); run.ApplyRoster(D(2, RosterDecisionKind.Expire, 3, 1), 10000);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Trap), Is.EqualTo(2));
            Assert.That(run.TryStartReadyRoster(2, 10000), Is.True);
        }
        [Test] public void BelowTwoImmediatelyCancelsUnaffectedPlayerChannel()
        {
            var run = Run(2); Command(run, 1, 1, EconomyAction.Withdraw); run.TryRemoveEntrySegment(EntryId.Window, 0);
            Assert.That(run.TryStartRepair(1, 2, EntryId.Window, 0, new RepairWorldFacts(0, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.True);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 2, 1), 0);
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.ReadEconomy(1).Inventory.First.Count, Is.EqualTo(1));
        }
        [Test] public void PreviousNightActionAndDropIdsCannotBeReused()
        {
            var run = Run(); Command(run, 1, 1, EconomyAction.Withdraw); Command(run, 1, 2, EconomyAction.Drop);
            run.TryEndPreparation(true, 0); Dawn(run); run.Step(10000); run.TryStartReadyRoster(3, 10000);
            Assert.That(Command(run, 1, 2, EconomyAction.Withdraw, tick: 10000), Is.False);
            Assert.That(Command(run, 1, 3, EconomyAction.Withdraw, tick: 10000), Is.True);
            Assert.That(Command(run, 1, 4, EconomyAction.Drop, tick: 10000), Is.True);
            Assert.That(run.ReadPublicEconomy().Drops[0].Id, Is.EqualTo(2));
            Assert.That(Command(run, 2, 1, EconomyAction.Pickup, tick: 10000, drop: 1), Is.False);
            Assert.That(Command(run, 2, 2, EconomyAction.Pickup, tick: 10000, drop: 2), Is.True);
        }

        [Test] public void PendingRebalanceCannotReattachDebtToReturnedPlayer()
        {
            var run = Run(4, nextPlanks: 2); Command(run, 2, 1, EconomyAction.Withdraw, amount: 4); run.TryEndPreparation(true, 0);
            run.ApplyRoster(D(1, RosterDecisionKind.Reserve, 2, 1), 0); run.ApplyRoster(D(2, RosterDecisionKind.Reserve, 3, 1), 0);
            Dawn(run); run.ApplyRoster(D(3, RosterDecisionKind.Resume, 2, 1), 9500); run.ApplyRoster(D(4, RosterDecisionKind.Expire, 3, 1), 9500);
            run.Step(10000); run.TryStartReadyRoster(3, 10000);
            Command(run, 2, 2, EconomyAction.Deposit, amount: 4, tick: 10000);
            run.ApplyRoster(D(5, RosterDecisionKind.Reserve, 2, 2), 10000); run.ApplyRoster(D(6, RosterDecisionKind.Expire, 2, 2), 10000);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.EqualTo(4));
        }
    }
}
