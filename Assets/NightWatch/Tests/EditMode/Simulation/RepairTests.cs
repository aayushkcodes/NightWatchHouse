using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace NightWatch.Simulation.Tests
{
    public sealed class RepairTests
    {
        private static T Load<T>(string json, Func<Stream, T> load)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) return load(stream);
        }

        private static ActionRules Actions(int tickRate = 25, int seconds = 6) => Load(
            "{\"contentVersion\":\"repair-fixture\",\"tickRate\":" + tickRate + ",\"repairSeconds\":" + seconds + "}", ActionRules.Load);

        private static RunAuthority Run(int planks = 2)
        {
            var phases = Load("{\"contentVersion\":\"phase-fixture\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}", PhaseRules.Load);
            var run = new RunAuthority(phases, Actions(), planks);
            run.TryStartReadyRoster(2, 0);
            return run;
        }

        private static RepairActorFacts Actor(int actor = 1, bool reach = true, bool held = true,
            bool moving = false, bool damaged = false, EntryId target = EntryId.Window) =>
            new RepairActorFacts(actor, target, reach, held, moving, damaged);

        private static RepairWorldFacts Facts(long tick, params RepairActorFacts[] actors) =>
            new RepairWorldFacts(tick, actors.Length == 0 ? new[] { Actor() } : actors);

        [Test]
        public void RepairSpendsOnceAtSixSeconds()
        {
            var run = Run();
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(3));
            run.TryRemoveEntrySegment(EntryId.Window, 10);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 10, Facts(10)), Is.True);
            run.Step(159, Facts(159));
            Assert.That(run.Planks, Is.EqualTo(2));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(2));
            run.Step(160, Facts(160));
            Assert.That(run.Planks, Is.EqualTo(1));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(3));
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Completed));
            run.TryRemoveEntrySegment(EntryId.Window, 160);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 160, Facts(160)), Is.False);
            run.Step(310, Facts(310));
            Assert.That(run.Planks, Is.EqualTo(1));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(2));
        }

        [TestCase(false, true, false, false)]
        [TestCase(true, false, false, false)]
        [TestCase(true, true, true, false)]
        [TestCase(true, true, false, true)]
        public void CanceledRepairSpendsNothing(bool reach, bool held, bool moving, bool damaged)
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            run.Step(150, Facts(150, Actor(reach: reach, held: held, moving: moving, damaged: damaged)));
            Assert.That(run.Planks, Is.EqualTo(2));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(2));
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.ReadRepair(1).ElapsedTicks, Is.Zero);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 150, Facts(150)), Is.False);
            Assert.That(run.TryStartRepair(1, 2, EntryId.Window, 150, Facts(150)), Is.True);
            run.Step(299, Facts(299));
            Assert.That(run.Planks, Is.EqualTo(2));
            run.Step(300, Facts(300));
            Assert.That(run.Planks, Is.EqualTo(1));
        }

        [Test]
        public void FullEntryCannotSpendPlank()
        {
            var run = Run();
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0)), Is.False);
            run.Step(150, Facts(150));
            Assert.That(run.Planks, Is.EqualTo(2));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(3));
        }

        [TestCase(1)]
        [TestCase(2)]
        public void CompetingCompletionsRespectHostStartOrder(int firstActor)
        {
            var run = Run(1);
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            var facts = Facts(0, Actor(1), Actor(2));
            run.TryStartRepair(firstActor, 1, EntryId.Window, 0, facts);
            run.TryStartRepair(3 - firstActor, 1, EntryId.Window, 0, facts);
            run.Step(150, Facts(150, Actor(1), Actor(2)));
            Assert.That(run.Planks, Is.Zero);
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(3));
            Assert.That(run.ReadRepair(firstActor).Status, Is.EqualTo(ChannelStatus.Completed));
            Assert.That(run.ReadRepair(3 - firstActor).Status, Is.EqualTo(ChannelStatus.Canceled));
        }

        [Test]
        public void StaleCancellationCannotCancelNewChannel()
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            Assert.That(run.TryCancelRepair(1, 1, 50), Is.True);
            run.TryStartRepair(1, 2, EntryId.Window, 50, Facts(50));
            Assert.That(run.TryCancelRepair(1, 1, 100), Is.False);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 100, Facts(100)), Is.False);
            run.Step(200, Facts(200));
            Assert.That(run.Planks, Is.EqualTo(1));
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Completed));
        }

        [TestCase(12500)]
        [TestCase(20000)]
        public void JumpIntoInvalidPhaseCancelsWithoutSpending(long tick)
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            run.Step(tick, Facts(tick));
            Assert.That(run.Planks, Is.EqualTo(2));
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
        }

        [Test]
        public void TerminalMutationCancelsChannelImmediately()
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            run.Interrupt(1);
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.Planks, Is.EqualTo(2));
        }

        [Test]
        public void MissingOrChangedTargetFactsCancelChannel()
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            run.Step(150, Facts(150, Actor(target: EntryId.FrontDoor)));
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            run.TryStartRepair(1, 2, EntryId.Window, 150, Facts(150));
            run.Step(300, Facts(300, Actor(2)));
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.Planks, Is.EqualTo(2));
        }

        [Test]
        public void PhaseOnlyStepCannotCompleteWithoutFreshFacts()
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            run.Step(150);
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.Planks, Is.EqualTo(2));
        }

        [Test]
        public void InvalidClockOrFactsCannotMutateLifecycle()
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 10);
            Assert.Throws<ArgumentOutOfRangeException>(() => run.TryStartRepair(1, 1, EntryId.Window, 9, Facts(9)));
            Assert.Throws<ArgumentException>(() => run.TryStartRepair(1, 1, EntryId.Window, 10, Facts(11)));
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 10, Facts(10)), Is.True);
            Assert.Throws<ArgumentException>(() => run.Step(160, Facts(159)));
            Assert.That(run.State.CurrentTick, Is.EqualTo(10));
            run.Step(160, Facts(160));
            Assert.That(run.Planks, Is.EqualTo(1));
        }

        [Test]
        public void NoStockCannotStartOrSpend()
        {
            var run = Run(0);
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0)), Is.False);
            run.Step(150, Facts(150));
            Assert.That(run.Planks, Is.Zero);
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(2));
        }

        [Test]
        public void LoadedDurationControlsCompletion()
        {
            var phases = Load("{\"contentVersion\":\"custom\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}", PhaseRules.Load);
            var run = new RunAuthority(phases, Actions(seconds: 2), 1);
            run.TryStartReadyRoster(2, 0);
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            run.Step(49, Facts(49));
            Assert.That(run.Planks, Is.EqualTo(1));
            run.Step(50, Facts(50));
            Assert.That(run.Planks, Is.Zero);
            Assert.Throws<ArgumentException>(() => new RunAuthority(phases, Actions(20), 1));
            Assert.Throws<ArgumentException>(() => Actions(seconds: 0));
        }

        [Test]
        public void UnrelatedHouseDamageAndEntryDebitPreserveRepair()
        {
            var run = Run();
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0));
            run.ApplyIntegrityLoss(10, 50);
            run.TryRemoveEntrySegment(EntryId.FrontDoor, 100);
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Running));
            run.Step(150, Facts(150));
            Assert.That(run.ReadRepair(1).Status, Is.EqualTo(ChannelStatus.Completed));
            Assert.That(run.Planks, Is.EqualTo(1));
            Assert.That(run.State.Integrity, Is.EqualTo(90));
            Assert.That(run.ReadEntry(EntryId.FrontDoor).Segments, Is.EqualTo(2));
        }

        [Test]
        public void RejectedStartIdentityCannotBeReplayedWhenEntryBecomesDamaged()
        {
            var run = Run();
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0)), Is.False);
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0)), Is.False);
            Assert.That(run.TryStartRepair(1, 2, EntryId.Window, 0, Facts(0)), Is.True);
            run.Step(150, Facts(150));
            Assert.That(run.Planks, Is.EqualTo(1));
        }

        [Test]
        public void CompletionOverflowCannotConsumeLifecycleIdentity()
        {
            var run = Run();
            Assert.Throws<ArgumentOutOfRangeException>(() => run.TryStartRepair(1, 1,
                EntryId.Window, long.MaxValue - 100, Facts(long.MaxValue - 100)));
            Assert.That(run.State.CurrentTick, Is.Zero);
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 0, Facts(0)), Is.True);
        }

        [TestCase(EntryId.Window)]
        [TestCase(EntryId.FrontDoor)]
        [TestCase(EntryId.Vent)]
        [TestCase(EntryId.CellarHatch)]
        public void EntryBoundsAndRepairApplyToEveryAnchor(EntryId entry)
        {
            var run = Run();
            Assert.That(run.ReadEntry(entry).Segments, Is.EqualTo(3));
            for (var i = 0; i < 3; i++) Assert.That(run.TryRemoveEntrySegment(entry, 0), Is.True);
            Assert.That(run.TryRemoveEntrySegment(entry, 0), Is.False);
            Assert.That(run.ReadEntry(entry).Segments, Is.Zero);
            run.TryStartRepair(1, 1, entry, 0, Facts(0, Actor(target: entry)));
            run.Step(150, Facts(150, Actor(target: entry)));
            Assert.That(run.ReadEntry(entry).Segments, Is.EqualTo(1));
            Assert.That(run.Planks, Is.EqualTo(1));
        }
    }
}
