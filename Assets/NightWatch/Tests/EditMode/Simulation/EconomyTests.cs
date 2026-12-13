using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace NightWatch.Simulation.Tests
{
    public sealed class EconomyTests
    {
        private static T Load<T>(string json, Func<Stream, T> load)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) return load(stream);
        }

        private static StockRules Stocks() => Load(StockJson, StockRules.Load);
        private const string StockJson = "{\"contentVersion\":\"stock-fixture\",\"tickRate\":25,\"channelSeconds\":2,\"batterySeconds\":360,\"plankCap\":4,\"otherCap\":2,\"allocations\":[" +
            "{\"players\":2,\"night\":1,\"planks\":8,\"traps\":2,\"bandages\":3,\"batteries\":2}," +
            "{\"players\":2,\"night\":2,\"planks\":7,\"traps\":2,\"bandages\":3,\"batteries\":2}," +
            "{\"players\":2,\"night\":3,\"planks\":6,\"traps\":2,\"bandages\":3,\"batteries\":2}," +
            "{\"players\":3,\"night\":1,\"planks\":10,\"traps\":3,\"bandages\":4,\"batteries\":3}," +
            "{\"players\":3,\"night\":2,\"planks\":9,\"traps\":3,\"bandages\":4,\"batteries\":3}," +
            "{\"players\":3,\"night\":3,\"planks\":8,\"traps\":3,\"bandages\":4,\"batteries\":3}," +
            "{\"players\":4,\"night\":1,\"planks\":12,\"traps\":4,\"bandages\":5,\"batteries\":4}," +
            "{\"players\":4,\"night\":2,\"planks\":11,\"traps\":4,\"bandages\":5,\"batteries\":4}," +
            "{\"players\":4,\"night\":3,\"planks\":10,\"traps\":4,\"bandages\":5,\"batteries\":4}]}";

        private static RunAuthority Run(int players = 2, int night = 1, bool start = true)
        {
            var phases = Load("{\"contentVersion\":\"fixture\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}", PhaseRules.Load);
            var actions = Load("{\"contentVersion\":\"fixture\",\"tickRate\":25,\"repairSeconds\":6}", ActionRules.Load);
            var threats = Load("{\"contentVersion\":\"fixture\",\"tickRate\":25,\"warningSeconds\":90,\"inspectionSeconds\":2,\"strikeIntervalSeconds\":3,\"maximumStrikes\":3,\"hazardSeconds\":20,\"breachIntegrityLoss\":10,\"urgentSeconds\":15}", BreakerRules.Load);
            var run = new RunAuthority(phases, actions, threats, Stocks(), players, night);
            if (start) run.TryStartReadyRoster(players, 0);
            return run;
        }

        private static EconomyCommand Cmd(int actor, long id, EconomyAction action, ResourceType type = ResourceType.Plank,
            int amount = 1, int slot = 0, EntryId target = EntryId.Window, long drop = 0, long epoch = 1) =>
            new EconomyCommand(actor, id, epoch, action, type, amount, slot, target, drop);
        private static EconomyWorldFacts Facts(long tick, params EconomyCommand[] commands)
        {
            var actors = new EconomyActorFacts[commands.Length];
            for (var i = 0; i < commands.Length; i++) actors[i] = new EconomyActorFacts(commands[i], true);
            return new EconomyWorldFacts(tick, actors);
        }
        private static bool Do(RunAuthority run, EconomyCommand command, long tick = 0) =>
            run.TryEconomy(command, tick, Facts(tick, command));
        private static void Step(RunAuthority run, long tick, params EconomyCommand[] commands) =>
            run.Step(tick, new RepairWorldFacts(tick), Facts(tick, commands));
        private static int Count(RunAuthority run, int actor, ResourceType type) => run.ReadEconomy(actor).Inventory.Count(type);

        [Test]
        public void LastWithdrawalHasOneWinner()
        {
            var run = Run();
            Assert.That(Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Trap, 1)), Is.True);
            Assert.That(Do(run, Cmd(2, 1, EconomyAction.Withdraw, ResourceType.Trap, 2)), Is.False);
            Assert.That(Do(run, Cmd(2, 2, EconomyAction.Withdraw, ResourceType.Trap, 1)), Is.True);
            Assert.That(Do(run, Cmd(1, 2, EconomyAction.Withdraw, ResourceType.Trap, 1)), Is.False);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Trap), Is.Zero);
            Assert.That(Count(run, 1, ResourceType.Trap), Is.EqualTo(1));
            Assert.That(Count(run, 2, ResourceType.Trap), Is.EqualTo(1));
        }

        [TestCase(ResourceType.Plank, 4)]
        [TestCase(ResourceType.Trap, 2)]
        [TestCase(ResourceType.Bandage, 2)]
        [TestCase(ResourceType.Battery, 2)]
        public void InventoryEnforcesStackCaps(ResourceType type, int cap)
        {
            var run = Run(4);
            Assert.That(Do(run, Cmd(1, 1, EconomyAction.Withdraw, type, cap, 0)), Is.True);
            Assert.That(Do(run, Cmd(1, 2, EconomyAction.Withdraw, type, 1, 0)), Is.False);
            Assert.That(Do(run, Cmd(1, 3, EconomyAction.Withdraw, ResourceType.Plank, 1, 1)), Is.True);
            var before = run.ReadPublicEconomy().Stash.Count(ResourceType.Trap);
            Assert.That(Do(run, Cmd(1, 4, EconomyAction.Withdraw, ResourceType.Trap, 1, 1)), Is.False);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Trap), Is.EqualTo(before));
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.EqualTo(9000));
        }

        [Test]
        public void ReconnectDuplicateCannotTransferAgain()
        {
            var run = Run();
            Assert.That(Do(run, Cmd(1, 10, EconomyAction.Withdraw)), Is.True);
            Assert.That(Do(run, Cmd(1, 10, EconomyAction.Withdraw, epoch: 2)), Is.False);
            Assert.That(Do(run, Cmd(1, 9, EconomyAction.Deposit, epoch: 2)), Is.False);
            Assert.That(Count(run, 1, ResourceType.Plank), Is.EqualTo(1));
            Assert.That(Do(run, Cmd(1, 11, EconomyAction.Deposit, amount: 2)), Is.False);
            Assert.That(Do(run, Cmd(1, 11, EconomyAction.Deposit, epoch: 3)), Is.False);
            Assert.That(Do(run, Cmd(1, 12, EconomyAction.Deposit)), Is.True);
            Assert.That(Count(run, 1, ResourceType.Plank), Is.Zero);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.EqualTo(8));
        }

        [Test]
        public void DropsAreNumberedConservedAndPickedUpOnce()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, amount: 4));
            Assert.That(Do(run, Cmd(1, 2, EconomyAction.Drop, amount: 4)), Is.True);
            var dropped = run.ReadPublicEconomy().Drops[0];
            Assert.That(dropped.Id, Is.EqualTo(1));
            Assert.That(dropped.Stack.Count, Is.EqualTo(4));
            Assert.That(Count(run, 1, ResourceType.Plank), Is.Zero);
            Assert.That(Do(run, Cmd(2, 1, EconomyAction.Pickup, drop: 1)), Is.True);
            Assert.That(Do(run, Cmd(1, 3, EconomyAction.Pickup, drop: 1)), Is.False);
            Assert.That(Count(run, 2, ResourceType.Plank), Is.EqualTo(4));
            Do(run, Cmd(2, 2, EconomyAction.Drop, amount: 4));
            Assert.That(run.ReadPublicEconomy().Drops[0].Id, Is.EqualTo(2));
            Assert.That(Do(run, Cmd(1, 4, EconomyAction.Pickup, slot: 1, drop: 2)), Is.True);
            Assert.That(run.ReadPublicEconomy().Drops.Length, Is.Zero);
        }

        [Test]
        public void FullInventoryRejectsPickupWithoutRemovingDrop()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, amount: 4));
            Do(run, Cmd(1, 2, EconomyAction.Withdraw, ResourceType.Battery, 2, 1));
            Do(run, Cmd(2, 1, EconomyAction.Withdraw, ResourceType.Trap));
            Do(run, Cmd(2, 2, EconomyAction.Drop, ResourceType.Trap));
            Assert.That(Do(run, Cmd(1, 3, EconomyAction.Pickup, drop: 1)), Is.False);
            Assert.That(run.ReadPublicEconomy().Drops.Length, Is.EqualTo(1));
            Assert.That(Count(run, 1, ResourceType.Plank), Is.EqualTo(4));
        }

        [Test]
        public void TrapDeployAndRecoveryTakeTwoSecondsAndCancelWithoutSpend()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Trap));
            var deploy = Cmd(1, 2, EconomyAction.DeployTrap, ResourceType.Trap);
            Assert.That(Do(run, deploy), Is.True);
            Step(run, 49, deploy);
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.False);
            Assert.That(Count(run, 1, ResourceType.Trap), Is.EqualTo(1));
            Step(run, 50); // No held/reach facts cancels.
            Assert.That(Count(run, 1, ResourceType.Trap), Is.EqualTo(1));
            deploy = Cmd(1, 3, EconomyAction.DeployTrap, ResourceType.Trap);
            Assert.That(Do(run, deploy, 50), Is.True);
            Step(run, 100, deploy);
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.True);
            Assert.That(Count(run, 1, ResourceType.Trap), Is.Zero);
            Assert.That(Do(run, Cmd(2, 1, EconomyAction.DeployTrap, ResourceType.Trap), 100), Is.False);
            var recover = Cmd(2, 2, EconomyAction.RecoverTrap, ResourceType.Trap);
            Assert.That(Do(run, recover, 100), Is.True);
            Step(run, 149, recover);
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.True);
            Step(run, 150, recover);
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.False);
            Assert.That(Count(run, 2, ResourceType.Trap), Is.EqualTo(1));
        }

        [Test]
        public void ContestedSocketAndFullRecoveryRemainAtomic()
        {
            var run = Run(4);
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Trap));
            Do(run, Cmd(2, 1, EconomyAction.Withdraw, ResourceType.Trap));
            var one = Cmd(1, 2, EconomyAction.DeployTrap, ResourceType.Trap);
            var two = Cmd(2, 2, EconomyAction.DeployTrap, ResourceType.Trap);
            Do(run, two);
            Do(run, one);
            Step(run, 50, one, two);
            Assert.That(Count(run, 2, ResourceType.Trap), Is.Zero);
            Assert.That(Count(run, 1, ResourceType.Trap), Is.EqualTo(1));
            Do(run, Cmd(1, 3, EconomyAction.Withdraw, ResourceType.Plank, 4, 1), 50);
            Do(run, Cmd(1, 4, EconomyAction.Withdraw, ResourceType.Trap), 50);
            Assert.That(Do(run, Cmd(1, 5, EconomyAction.RecoverTrap, ResourceType.Trap), 50), Is.False);
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.True);
        }

        [Test]
        public void TrapContactConsumesOnceAndPreservesBreachCost()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Trap));
            var deploy = Cmd(1, 2, EconomyAction.DeployTrap, ResourceType.Trap);
            Do(run, deploy);
            Step(run, 50, deploy);
            run.TryEndPreparation(true, 50);
            run.TryScriptBreaker(EntryId.Window, 50);
            Assert.That(run.TryTrapContact(1, EntryId.Window, true, 50), Is.False);
            run.Step(2450);
            Assert.That(run.State.Integrity, Is.EqualTo(90));
            Assert.That(run.TryContainBreaker(1, true, 2450), Is.False);
            Assert.That(run.TryTrapContact(1, EntryId.FrontDoor, true, 2450), Is.False);
            Assert.That(run.TryTrapContact(1, EntryId.Window, false, 2450), Is.False);
            Assert.That(run.TryTrapContact(1, EntryId.Window, true, 2450), Is.True);
            Assert.That(run.TryTrapContact(1, EntryId.Window, true, 2450), Is.False);
            Assert.That(run.ReadBreaker().EndReason, Is.EqualTo(ThreatEndReason.Contained));
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.False);
            Assert.That(run.State.Integrity, Is.EqualTo(90));
        }

        [Test]
        public void FlashlightDrainsOnlyWhileOnAndReplacementSpendsAtTwoSeconds()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Battery));
            Do(run, Cmd(1, 2, EconomyAction.ToggleFlashlight));
            run.Step(2000);
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.EqualTo(7000));
            Do(run, Cmd(1, 3, EconomyAction.ToggleFlashlight), 2000);
            run.Step(3000);
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.EqualTo(7000));
            Do(run, Cmd(1, 4, EconomyAction.ToggleFlashlight), 3000);
            run.Step(9999);
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.EqualTo(1));
            run.Step(10000);
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.Zero);
            Assert.That(run.ReadEconomy(1).Flashlight.On, Is.False);
            Assert.That(Do(run, Cmd(1, 5, EconomyAction.ToggleFlashlight), 10000), Is.False);
            var replace = Cmd(1, 6, EconomyAction.ReplaceBattery, ResourceType.Battery);
            Assert.That(Do(run, replace, 10000), Is.True);
            Step(run, 10049, replace);
            Assert.That(Count(run, 1, ResourceType.Battery), Is.EqualTo(1));
            Step(run, 10050, replace);
            Assert.That(Count(run, 1, ResourceType.Battery), Is.Zero);
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.EqualTo(9000));
            Assert.That(run.ReadEconomy(1).Flashlight.On, Is.False);
        }

        [Test]
        public void ChannelExclusionAndRepairUseCarriedPlanks()
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            var held = new RepairWorldFacts(0, new RepairActorFacts(1, EntryId.Window, true, true, false, false));
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 0, held), Is.False);
            Do(run, Cmd(1, 2, EconomyAction.Withdraw));
            Do(run, Cmd(2, 1, EconomyAction.Withdraw));
            Do(run, Cmd(1, 3, EconomyAction.Withdraw, ResourceType.Battery, 1, 1));
            var replace = Cmd(1, 4, EconomyAction.ReplaceBattery, ResourceType.Battery, slot: 1);
            Assert.That(Do(run, replace), Is.True);
            Assert.That(run.TryStartRepair(1, 5, EntryId.Window, 0, held), Is.False);
            Step(run, 50); // Canceled battery preserves it.
            Assert.That(run.TryStartRepair(1, 6, EntryId.Window, 50,
                new RepairWorldFacts(50, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.True);
            Assert.That(Do(run, Cmd(1, 7, EconomyAction.ReplaceBattery, ResourceType.Battery, slot: 1), 50), Is.False);
            run.Step(200, new RepairWorldFacts(200, new RepairActorFacts(1, EntryId.Window, true, true, false, false)), new EconomyWorldFacts(200));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(3));
            Assert.That(Count(run, 1, ResourceType.Plank), Is.Zero);
            Assert.That(Count(run, 2, ResourceType.Plank), Is.EqualTo(1));
            Assert.That(Count(run, 1, ResourceType.Battery), Is.EqualTo(1));
            Assert.That(Do(run, Cmd(1, 6, EconomyAction.Withdraw, epoch: 2), 200), Is.False);
        }

        [Test]
        public void PrivateStateIsRecipientScopedAndSnapshotCannotMutateAuthority()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Plank, 4));
            Do(run, Cmd(1, 2, EconomyAction.ToggleFlashlight));
            var first = run.ReadEconomy(1);
            var second = run.ReadEconomy(2);
            Assert.That(first.Actor, Is.EqualTo(1));
            Assert.That(second.Actor, Is.EqualTo(2));
            Assert.That(first.Inventory.Count(ResourceType.Plank), Is.EqualTo(4));
            Assert.That(second.Inventory.Count(ResourceType.Plank), Is.Zero);
            Assert.That(first.Flashlight.On, Is.True);
            Assert.That(second.Flashlight.On, Is.False);
            var publicState = run.ReadPublicEconomy();
            publicState.Traps[0] = true;
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.False);
            Assert.Throws<ArgumentOutOfRangeException>(() => run.ReadEconomy(3));
        }

        [TestCase(2, 1, 8, 2, 3, 2)]
        [TestCase(2, 2, 7, 2, 3, 2)]
        [TestCase(2, 3, 6, 2, 3, 2)]
        [TestCase(3, 1, 10, 3, 4, 3)]
        [TestCase(3, 2, 9, 3, 4, 3)]
        [TestCase(3, 3, 8, 3, 4, 3)]
        [TestCase(4, 1, 12, 4, 5, 4)]
        [TestCase(4, 2, 11, 4, 5, 4)]
        [TestCase(4, 3, 10, 4, 5, 4)]
        public void AllSrsAllocationsInitializeExactly(int players, int night, int planks, int traps, int bandages, int batteries)
        {
            var run = Run(players, night);
            var stash = run.ReadPublicEconomy().Stash;
            Assert.That(stash.Count(ResourceType.Plank), Is.EqualTo(planks));
            Assert.That(stash.Count(ResourceType.Trap), Is.EqualTo(traps));
            Assert.That(stash.Count(ResourceType.Bandage), Is.EqualTo(bandages));
            Assert.That(stash.Count(ResourceType.Battery), Is.EqualTo(batteries));
            Assert.That(Count(run, 1, ResourceType.Plank), Is.Zero);
        }

        [Test]
        public void InvalidFactsAndTerminalPhaseCannotMutateStock()
        {
            var run = Run();
            var command = Cmd(1, 1, EconomyAction.Withdraw);
            Assert.Throws<ArgumentException>(() => run.TryEconomy(command, 0, Facts(1, command)));
            Assert.That(Do(run, command), Is.True);
            var denied = Cmd(1, 2, EconomyAction.Withdraw);
            Assert.That(run.TryEconomy(denied, 0, new EconomyWorldFacts(0)), Is.False);
            Assert.That(Do(run, denied), Is.False);
            run.Interrupt(1);
            Assert.That(Do(run, Cmd(1, 3, EconomyAction.Withdraw), 1), Is.False);
            Assert.That(Count(run, 1, ResourceType.Plank), Is.EqualTo(1));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void FactsCannotAuthorizeDifferentTransferContents(int change)
        {
            var run = Run();
            var observed = Cmd(1, 1, EconomyAction.Withdraw, amount: 1);
            var changed = change == 0 ? Cmd(1, 1, EconomyAction.Withdraw, amount: 4) :
                change == 1 ? Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Trap) :
                Cmd(1, 1, EconomyAction.Withdraw, epoch: 2);
            Assert.That(run.TryEconomy(changed, 0, Facts(0, observed)), Is.False);
            Assert.That(Count(run, 1, ResourceType.Plank), Is.Zero);
            Assert.That(run.ReadPublicEconomy().Stash.Count(ResourceType.Plank), Is.EqualTo(8));
            Assert.That(Do(run, observed), Is.False); // Rejected logical identity is retired.
        }

        [Test]
        public void StartCannotUseDifferentRosterThanStockAllocation()
        {
            var run = Run(start: false);
            Assert.That(run.TryStartReadyRoster(3, 0), Is.False);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Ready));
            Assert.That(run.TryStartReadyRoster(2, 0), Is.True);
        }

        [Test]
        public void InspectionExcludesEconomyAndSharesReconnectIdentity()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Battery));
            run.TryEndPreparation(true, 0);
            run.TryScriptBreaker(EntryId.Window, 0);
            Assert.That(run.TryStartInspection(1, 2, EntryId.Window, 0,
                new RepairWorldFacts(0, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.True);
            Assert.That(Do(run, Cmd(1, 3, EconomyAction.ReplaceBattery, ResourceType.Battery)), Is.False);
            run.Step(50, new RepairWorldFacts(50, new RepairActorFacts(1, EntryId.Window, true, true, false, false)));
            Assert.That(Do(run, Cmd(1, 2, EconomyAction.Withdraw, epoch: 2), 50), Is.False);
            var replace = Cmd(1, 4, EconomyAction.ReplaceBattery, ResourceType.Battery);
            Assert.That(Do(run, replace, 50), Is.True);
            Assert.That(run.TryStartInspection(1, 5, EntryId.Window, 50,
                new RepairWorldFacts(50, new RepairActorFacts(1, EntryId.Window, true, true, false, false))), Is.False);
            run.Step(100);
            Assert.That(Count(run, 1, ResourceType.Battery), Is.EqualTo(1));
            Assert.That(run.ReadEconomy(1).Channel.Status, Is.EqualTo(ChannelStatus.Canceled));
        }

        [Test]
        public void ExpiredContactDoesNotConsumeUntriggeredTrap()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Trap));
            var deploy = Cmd(1, 2, EconomyAction.DeployTrap, ResourceType.Trap);
            Do(run, deploy);
            Step(run, 50, deploy);
            run.TryEndPreparation(true, 50);
            run.TryScriptBreaker(EntryId.Window, 50);
            Assert.That(run.TryTrapContact(1, EntryId.Window, true, 2950), Is.False);
            Assert.That(run.ReadBreaker().EndReason, Is.EqualTo(ThreatEndReason.Expired));
            Assert.That(run.ReadPublicEconomy().Traps[0], Is.True);
            Assert.That(run.State.Integrity, Is.EqualTo(90));
        }

        [Test]
        public void RecoveryLosesToEarlierValidatedContactWithoutGrantingTrap()
        {
            var run = Run();
            Do(run, Cmd(1, 1, EconomyAction.Withdraw, ResourceType.Trap));
            var deploy = Cmd(1, 2, EconomyAction.DeployTrap, ResourceType.Trap);
            Do(run, deploy);
            Step(run, 50, deploy);
            run.TryEndPreparation(true, 50);
            run.TryScriptBreaker(EntryId.Window, 50);
            run.Step(2450);
            var recover = Cmd(2, 1, EconomyAction.RecoverTrap, ResourceType.Trap);
            Assert.That(Do(run, recover, 2450), Is.True);
            Assert.That(run.TryTrapContact(1, EntryId.Window, true, 2499), Is.True);
            Step(run, 2500, recover);
            Assert.That(Count(run, 2, ResourceType.Trap), Is.Zero);
            Assert.That(run.ReadEconomy(2).Channel.Status, Is.EqualTo(ChannelStatus.Canceled));
        }

        [Test]
        public void BatteryCatchupStopsAtDawnAndTerminalFreezesCharge()
        {
            var run = Run();
            run.Step(11990);
            Assert.That(Do(run, Cmd(1, 1, EconomyAction.ToggleFlashlight), 11990), Is.True);
            run.Step(13000);
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.EqualTo(8490)); // Dawn at 12500.
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Terminal));
            run.Step(14000);
            Assert.That(run.ReadEconomy(1).Flashlight.RemainingTicks, Is.EqualTo(8490));
        }

        [Test]
        public void InvalidStockDataCannotCreateAnAmbiguousAllocation()
        {
            Assert.Throws<ArgumentException>(() => Load(StockJson.Replace("\"players\":2,\"night\":2", "\"players\":2,\"night\":1"), StockRules.Load));
            Assert.Throws<ArgumentException>(() => Load(StockJson.Replace("\"batterySeconds\":360", "\"batterySeconds\":0"), StockRules.Load));
            Assert.Throws<ArgumentException>(() => Load(StockJson.Replace("\"planks\":8", "\"planks\":-1"), StockRules.Load));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void OutsideRosterActorCannotAdvanceClock(bool inspect)
        {
            var run = Run();
            var facts = new RepairWorldFacts(900, new RepairActorFacts(3, EntryId.Window, true, true, false, false));
            Assert.Throws<ArgumentOutOfRangeException>(() =>
            {
                if (inspect) run.TryStartInspection(3, 1, EntryId.Window, 900, facts);
                else run.TryStartRepair(3, 1, EntryId.Window, 900, facts);
            });
            Assert.That(run.State.CurrentTick, Is.Zero);
        }
    }
}
