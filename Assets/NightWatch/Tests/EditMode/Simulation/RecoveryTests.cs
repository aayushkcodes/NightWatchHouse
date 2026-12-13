using System;
using System.IO;
using System.Runtime.Serialization;
using System.Text;
using NUnit.Framework;

namespace NightWatch.Simulation.Tests
{
    public sealed class RecoveryTests
    {
        private static T Load<T>(string json, Func<Stream, T> load)
        { using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) return load(stream); }
        private const string RecoveryJson = "{\"contentVersion\":\"recovery-test\",\"tickRate\":25,\"initialHealth\":2,\"hitImmunitySeconds\":3,\"reviveSeconds\":4,\"reviveHealth\":1,\"reviveImmunitySeconds\":5,\"relocationSeconds\":45}";
        private static RunAuthority Run(int players = 3, int initialIntegrity = 100)
        {
            var phases = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":" + initialIntegrity + "}", PhaseRules.Load);
            var actions = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"repairSeconds\":6}", ActionRules.Load);
            var threats = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"warningSeconds\":1,\"inspectionSeconds\":2,\"strikeIntervalSeconds\":3,\"maximumStrikes\":3,\"hazardSeconds\":20,\"breachIntegrityLoss\":10,\"urgentSeconds\":1}", BreakerRules.Load);
            var rows = new StringBuilder();
            for (int p = 2; p <= 4; p++) for (int n = 1; n <= 3; n++)
            { if (rows.Length > 0) rows.Append(','); rows.Append("{\"players\":" + p + ",\"night\":" + n + ",\"planks\":8,\"traps\":4,\"bandages\":4,\"batteries\":4}"); }
            var stocks = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"channelSeconds\":2,\"batterySeconds\":360,\"plankCap\":4,\"otherCap\":2,\"allocations\":[" + rows + "]}", StockRules.Load);
            var run = new RunAuthority(phases, actions, threats, stocks, Load(RecoveryJson, RecoveryRules.Load), players, 1);
            run.TryStartReadyRoster(players, 0);
            for (int a = 1; a < players; a++) Give(run, a, ResourceType.Bandage);
            run.TryEndPreparation(true, 0);
            for (int i = 0; i < 3; i++) run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryScriptBreaker(EntryId.Window, 0);
            run.Step(25);
            return run;
        }
        private static bool Give(RunAuthority run, int actor, ResourceType type, long id = 1, long tick = 0, int slot = 0)
        {
            var cmd = new EconomyCommand(actor, id, 1, EconomyAction.Withdraw, type, 1, slot, EntryId.Window, 0);
            return run.TryEconomy(cmd, tick, new EconomyWorldFacts(tick, new EconomyActorFacts(cmd, true)));
        }
        private static bool Hit(RunAuthority run, int actor, long tick) => run.TryPlayerContact(actor, 1, EntryId.Window, true, tick);
        private static void Down(RunAuthority run, int actor = 3) { Hit(run, actor, 25); Hit(run, actor, 100); }
        private static RecoveryActorFacts Reach(int actor, int target = 3, long id = 2, bool moved = false, bool damaged = false) =>
            new RecoveryActorFacts(actor, id, 1, target, true, true, moved, damaged);
        private static RecoveryWorldFacts Facts(long tick, params RecoveryActorFacts[] facts) => new RecoveryWorldFacts(tick, facts);
        private static bool Start(RunAuthority run, int actor = 1, int target = 3, long id = 2, long tick = 100) =>
            run.TryStartRevive(actor, id, 1, target, tick, Facts(tick, Reach(actor, target, id)));
        private static void Step(RunAuthority run, long tick, params RecoveryActorFacts[] facts) =>
            run.Step(tick, new RepairWorldFacts(tick), new EconomyWorldFacts(tick), Facts(tick, facts));
        private static int Bandages(RunAuthority run, int actor) => run.ReadEconomy(actor).Inventory.Count(ResourceType.Bandage);

        [Test] public void RepeatedHitsRespectImmunity()
        {
            var run = Run(); Assert.That(run.ReadHealth(3).Health, Is.EqualTo(2));
            Assert.That(Hit(run, 3, 25), Is.True); Assert.That(run.ReadHealth(3).Health, Is.EqualTo(1));
            Assert.That(Hit(run, 3, 99), Is.False); Assert.That(Hit(run, 3, 100), Is.True);
            Assert.That(run.ReadHealth(3).Downed, Is.True); Assert.That(Hit(run, 3, 175), Is.False);
        }
        [Test] public void ReviveCompletesAtFourSeconds()
        {
            var run = Run(); Down(run); Assert.That(Start(run), Is.True);
            Step(run, 199, Reach(1)); Assert.That(run.ReadHealth(3).Downed, Is.True); Assert.That(Bandages(run, 1), Is.EqualTo(1));
            Step(run, 200, Reach(1)); Assert.That(run.ReadHealth(3).Health, Is.EqualTo(1)); Assert.That(Bandages(run, 1), Is.Zero);
            Assert.That(Hit(run, 3, 324), Is.False); Assert.That(Hit(run, 3, 325), Is.True);
            Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Completed));
        }
        [Test] public void TwoReviversSpendOneBandage()
        {
            var run = Run(); Down(run); Assert.That(Start(run, 2), Is.True); Assert.That(Start(run), Is.True);
            Step(run, 200, Reach(1), Reach(2)); Assert.That(Bandages(run, 2), Is.Zero); Assert.That(Bandages(run, 1), Is.EqualTo(1));
            Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Step(run, 200, Reach(1), Reach(2)); Assert.That(Bandages(run, 1) + Bandages(run, 2), Is.EqualTo(1));
        }
        [TestCase(true, false)] [TestCase(false, true)]
        public void CanceledRevivePreservesStock(bool moved, bool damaged)
        {
            var run = Run(); Down(run); Start(run); Step(run, 200, Reach(1, moved: moved, damaged: damaged));
            Assert.That(run.ReadHealth(3).Downed, Is.True); Assert.That(Bandages(run, 1), Is.EqualTo(1));
            Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Canceled));
        }
        [Test] public void MissingOrMismatchedFactsCannotCompleteRevive()
        {
            var run = Run(); Down(run); Start(run);
            Step(run, 200, Reach(1, id: 3)); Assert.That(Bandages(run, 1), Is.EqualTo(1)); Assert.That(run.ReadHealth(3).Downed, Is.True);
            Assert.That(Start(run, id: 3, tick: 200), Is.True); run.Step(300);
            Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Canceled)); Assert.That(Bandages(run, 1), Is.EqualTo(1));
        }
        [Test] public void DownedRelocatesAtFortyFiveSeconds()
        {
            var run = Run(); Down(run); run.DrainRecoveryEvents(); run.Step(1224);
            Assert.That(run.ReadHealth(3).AtSafeRecovery, Is.False); run.Step(1400);
            var events = run.DrainRecoveryEvents(); Assert.That(events.Length, Is.EqualTo(1));
            Assert.That(events[0].Kind, Is.EqualTo(RecoveryEventKind.Relocated)); Assert.That(events[0].Tick, Is.EqualTo(1225));
            Assert.That(events[0].Destination, Is.EqualTo("SafeRecovery")); Assert.That(run.ReadHealth(3).Downed, Is.True);
            run.Step(2000); Assert.That(run.DrainRecoveryEvents().Length, Is.Zero);
        }
        [Test] public void ReviveBeforeRelocationCancelsRelocationDeadline()
        {
            var run = Run(); Down(run); Assert.That(Start(run), Is.True); Step(run, 200, Reach(1)); run.DrainRecoveryEvents(); run.Step(1300);
            Assert.That(run.ReadHealth(3).AtSafeRecovery, Is.False); Assert.That(run.DrainRecoveryEvents().Length, Is.Zero);
        }
        [Test] public void DownedCannotUseItemsAndKeepsInventory()
        {
            var run = Run();
            var toggle = new EconomyCommand(1, 2, 1, EconomyAction.ToggleFlashlight, ResourceType.Bandage, 1, 0, EntryId.Window, 0);
            Assert.That(run.TryEconomy(toggle, 25, new EconomyWorldFacts(25, new EconomyActorFacts(toggle, true))), Is.True);
            Assert.That(run.ReadEconomy(1).Flashlight.On, Is.True); Assert.That(Give(run, 1, ResourceType.Plank, 3, 25, 1), Is.True);
            Hit(run, 1, 25); Hit(run, 3, 25); Hit(run, 1, 100); Hit(run, 3, 100);
            Assert.That(Bandages(run, 1), Is.EqualTo(1)); Assert.That(Give(run, 1, ResourceType.Plank, 4, 100, 1), Is.False);
            Assert.That(Start(run, actor: 1, target: 3, id: 5), Is.False);
            Assert.That(run.TryStartRepair(1, 6, EntryId.Window, 100, new RepairWorldFacts(100, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.False);
            Assert.That(run.ReadEconomy(1).Flashlight.On, Is.False);
        }
        [TestCase(false)] [TestCase(true)]
        public void ActualDamageCancelsExistingRepairAndItemChannels(bool itemChannel)
        {
            var run = Run(); Assert.That(Give(run, 1, itemChannel ? ResourceType.Battery : ResourceType.Plank, 2, 25, 1), Is.True);
            if (itemChannel)
            {
                var cmd = new EconomyCommand(1, 3, 1, EconomyAction.ReplaceBattery, ResourceType.Battery, 1, 1, EntryId.Window, 0);
                Assert.That(run.TryEconomy(cmd, 25, new EconomyWorldFacts(25, new EconomyActorFacts(cmd, true))), Is.True);
            }
            else Assert.That(run.TryStartRepair(1, 3, EntryId.Window, 25, new RepairWorldFacts(25, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.True);
            Assert.That(Hit(run, 1, 26), Is.True);
            Assert.That(itemChannel ? run.ReadEconomy(1).Channel.Status : run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.ReadEconomy(1).Inventory.Second.Count, Is.EqualTo(1));
        }
        [Test] public void ExplicitReviveCancelPreservesBandageAndRetiresIdentity()
        {
            var run = Run(); Down(run); Assert.That(Start(run), Is.True);
            Assert.That(run.TryCancelRevive(1, 99, 101), Is.False); Assert.That(run.TryCancelRevive(1, 2, 101), Is.True);
            Assert.That(run.TryCancelRevive(1, 2, 101), Is.False); Assert.That(Start(run, tick: 101), Is.False);
            Assert.That(Bandages(run, 1), Is.EqualTo(1)); Assert.That(run.ReadHealth(3).Downed, Is.True);
        }
        [Test] public void RelocationInvalidatesChannelAndSafeTargetCanBeRevivedAgain()
        {
            var run = Run(); Down(run); Assert.That(Start(run, tick: 1125), Is.True);
            Step(run, 1225, Reach(1)); Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.ReadHealth(3).AtSafeRecovery, Is.True); Assert.That(Bandages(run, 1), Is.EqualTo(1));
            Assert.That(Start(run, id: 3, tick: 1225), Is.True); Step(run, 1325, Reach(1, id: 3));
            Assert.That(run.ReadHealth(3).Health, Is.EqualTo(1)); Assert.That(Bandages(run, 1), Is.Zero);
        }
        [Test] public void DisconnectCancelsTargetRescueWithoutSpending()
        {
            var run = Run(); Down(run); Assert.That(Start(run), Is.True);
            run.SetRecoveryConnected(3, false, 101); Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(Start(run, id: 3, tick: 101), Is.False); Assert.That(Bandages(run, 1), Is.EqualTo(1));
            run.SetRecoveryConnected(3, true, 101); Assert.That(Start(run, id: 4, tick: 101), Is.True);
        }
        [Test] public void ActualDamageCancelsReviveButImmuneContactDoesNot()
        {
            var run = Run(); Down(run); Assert.That(Start(run), Is.True); Assert.That(Hit(run, 1, 101), Is.True);
            Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Canceled)); Assert.That(Bandages(run, 1), Is.EqualTo(1));
            Assert.That(Start(run, id: 3, tick: 101), Is.True); Assert.That(Hit(run, 1, 102), Is.False);
            Assert.That(run.ReadRevive(1).Status, Is.EqualTo(ChannelStatus.Running));
        }
        [Test] public void ReviveSharesActorBusyAndLogicalIdentityWithEconomy()
        {
            var run = Run(); Down(run); Start(run);
            Assert.That(Give(run, 1, ResourceType.Battery, 3, 100, 1), Is.False);
            Assert.That(run.TryStartRepair(1, 4, EntryId.Window, 100, new RepairWorldFacts(100, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.False);
            run.Step(101); Assert.That(Start(run, id: 3, tick: 101), Is.False); Assert.That(Start(run, id: 5, tick: 101), Is.True);
        }
        [Test] public void InvalidContactsCannotDamageOrAdvanceOutsideRoster()
        {
            var run = Run(); Assert.That(run.TryPlayerContact(3, 2, EntryId.Window, true, 25), Is.False);
            Assert.That(run.TryPlayerContact(3, 1, EntryId.FrontDoor, true, 25), Is.False);
            Assert.That(run.TryPlayerContact(3, 1, EntryId.Window, false, 25), Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => Hit(run, 4, 500)); Assert.That(run.State.CurrentTick, Is.EqualTo(25));
            Assert.That(Hit(run, 3, 525), Is.False); Assert.That(run.ReadHealth(3).Health, Is.EqualTo(2));
        }
        [Test] public void LossConditionsApplyOnce()
        {
            var run = Run(2); Hit(run, 1, 25); Hit(run, 2, 25); Hit(run, 1, 100); Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Defense));
            Hit(run, 2, 100); var results = run.DrainTerminalResults(); Assert.That(results.Length, Is.EqualTo(1));
            Assert.That(results[0].Outcome, Is.EqualTo(NightOutcome.AllConnectedDown)); Assert.That(results[0].CauseActor, Is.EqualTo(2));
            Assert.That(results[0].CauseObligationId, Is.EqualTo(1));
            run.Step(20000); Assert.That(run.DrainTerminalResults().Length, Is.Zero);
            var zero = Run(); zero.ApplyIntegrityLoss(100, 25); Assert.That(zero.DrainTerminalResults()[0].Outcome, Is.EqualTo(NightOutcome.IntegrityDepleted));
            zero.ApplyIntegrityLoss(100, 25); Assert.That(zero.DrainTerminalResults().Length, Is.Zero);
        }
        [Test] public void BreachIntegrityLossCarriesItsCausalObligation()
        {
            var run = Run(initialIntegrity: 10); var results = run.DrainTerminalResults();
            Assert.That(results.Length, Is.EqualTo(1)); Assert.That(results[0].Outcome, Is.EqualTo(NightOutcome.IntegrityDepleted));
            Assert.That(results[0].CauseObligationId, Is.EqualTo(1));
        }
        [Test] public void DisconnectedPlayersDoNotPreventWipeAndZeroConnectedIsNotWipe()
        {
            var run = Run(); Down(run); run.SetRecoveryConnected(1, false, 100); run.SetRecoveryConnected(2, false, 100);
            var results = run.DrainTerminalResults(); Assert.That(results.Length, Is.EqualTo(1)); Assert.That(results[0].Outcome, Is.EqualTo(NightOutcome.AllConnectedDown));
            var empty = Run(2); empty.SetRecoveryConnected(1, false, 25); empty.SetRecoveryConnected(2, false, 25);
            Assert.That(empty.State.Phase, Is.EqualTo(RunPhase.Defense)); Assert.That(Hit(empty, 2, 25), Is.False);
        }
        [Test] public void IntegrityLossAtDawnBoundaryBeatsAutomaticRescue()
        {
            var run = Run(); Assert.That(run.ApplyIntegrityLoss(100, 9500), Is.True);
            Assert.That(run.State.Outcome, Is.EqualTo(NightOutcome.IntegrityDepleted)); Assert.That(run.DrainDawnResults().Length, Is.Zero);
            Assert.That(run.DrainTerminalResults().Length, Is.EqualTo(1));
        }
        [Test] public void EarlierModuleConstructorKeepsItsDawnTieBehavior()
        {
            var phases = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}", PhaseRules.Load);
            var run = new RunAuthority(phases); run.TryStartReadyRoster(2, 0);
            Assert.That(run.ApplyIntegrityLoss(100, 12500), Is.False);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Dawn));
            Assert.That(run.State.Integrity, Is.EqualTo(100));
        }
        [Test] public void LastConnectedDownAtResolutionBoundaryLosesBeforeDawn()
        {
            var run = Run(2); Down(run, 2);
            run.SetRecoveryConnected(2, false, 100); run.SetRecoveryConnected(1, false, 100);
            run.SetRecoveryConnected(2, true, 9500);
            Assert.That(run.State.Outcome, Is.EqualTo(NightOutcome.AllConnectedDown));
            var results = run.DrainTerminalResults(); Assert.That(results.Length, Is.EqualTo(1));
            Assert.That(results[0].Tick, Is.EqualTo(9500)); Assert.That(run.DrainDawnResults().Length, Is.Zero);
        }
        [Test] public void RecoveryTuningRejectsMissingAndInvalidFields()
        {
            Assert.Throws<ArgumentException>(() => Load(RecoveryJson.Replace("\"initialHealth\":2", "\"initialHealth\":0"), RecoveryRules.Load));
            Assert.Throws<ArgumentException>(() => Load(RecoveryJson.Replace("\"reviveHealth\":1", "\"reviveHealth\":3"), RecoveryRules.Load));
            Assert.Throws<ArgumentException>(() => Load(RecoveryJson.Replace("\"hitImmunitySeconds\":3", "\"hitImmunitySeconds\":0"), RecoveryRules.Load));
            Assert.Throws<SerializationException>(() => Load(RecoveryJson.Replace(",\"reviveHealth\":1", ""), RecoveryRules.Load));
        }
    }
}
