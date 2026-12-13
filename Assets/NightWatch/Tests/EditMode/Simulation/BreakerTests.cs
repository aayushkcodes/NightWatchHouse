using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace NightWatch.Simulation.Tests
{
    public sealed class BreakerTests
    {
        // Slice-local precedence fixtures, not an approved cross-team production policy.
        private const string ThreatJson = "{\"contentVersion\":\"breaker-fixture\",\"tickRate\":25,\"warningSeconds\":90,\"inspectionSeconds\":2,\"strikeIntervalSeconds\":3,\"maximumStrikes\":3,\"hazardSeconds\":20,\"breachIntegrityLoss\":10,\"urgentSeconds\":15}";
        private static T Load<T>(string json, Func<Stream, T> load)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) return load(stream);
        }

        private static RunAuthority Run(string threats = ThreatJson)
        {
            var phases = Load("{\"contentVersion\":\"fixture\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}", PhaseRules.Load);
            var actions = Load("{\"contentVersion\":\"fixture\",\"tickRate\":25,\"repairSeconds\":6}", ActionRules.Load);
            var run = new RunAuthority(phases, actions, 2, Load(threats, BreakerRules.Load));
            run.TryStartReadyRoster(2, 0);
            run.Step(3000);
            return run;
        }

        private static RepairWorldFacts Facts(long tick, int actor = 1, EntryId target = EntryId.Window,
            bool held = true) => new RepairWorldFacts(tick, new RepairActorFacts(actor, target, true, held, false, false));

        [TestCase(EntryId.Window)]
        [TestCase(EntryId.FrontDoor)]
        public void InspectNamesBreakerTargetWithoutExtendingWarning(EntryId target)
        {
            var run = Run();
            Assert.That(run.TryScriptBreaker(target, 3000), Is.True);
            Assert.That(run.TryStartInspection(1, 1, target, 3010, Facts(3010, target: target)), Is.True);
            run.Step(3059, Facts(3059, target: target));
            Assert.That(run.DrainInspectionResults(1), Is.Empty);
            run.Step(3060, Facts(3060, target: target));
            var result = run.DrainInspectionResults(1).Single();
            Assert.That(result.Category, Is.EqualTo(ThreatCategory.Breaker));
            Assert.That(result.Target, Is.EqualTo(target));
            Assert.That(result.Urgency, Is.EqualTo(ThreatUrgency.Developing));
            Assert.That(result.Tick, Is.EqualTo(3060));
            Assert.That(run.ReadBreaker().AttackTick, Is.EqualTo(5250));
            Assert.That(run.Planks, Is.EqualTo(2));
            Assert.That(run.DrainInspectionResults(2), Is.Empty);
            Assert.That(run.DrainInspectionResults(1), Is.Empty);
            Assert.That(run.DrainThreatEvents().Select(e => e.Kind), Is.EqualTo(new[] { ThreatEventKind.Warning }));
            Assert.That(run.ReadTrace(2).Any(e => e.Kind == RunTraceKind.InspectionCompleted), Is.False);
            Assert.That(run.ReadTrace(1).Count(e => e.Kind == RunTraceKind.InspectionCompleted), Is.EqualTo(1));
        }

        [Test]
        public void RepairAndStrikeResolveInSliceLocalProvisionalOrder()
        {
            var run = Run();
            run.TryScriptBreaker(EntryId.Window, 3000);
            run.TryRemoveEntrySegment(EntryId.Window, 3000);
            run.TryRemoveEntrySegment(EntryId.Window, 3000);
            run.TryStartRepair(1, 1, EntryId.Window, 5100, Facts(5100));
            run.Step(5250, Facts(5250));
            Assert.That(run.Planks, Is.EqualTo(1));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(1));
            Assert.That(run.State.Integrity, Is.EqualTo(100));
            Assert.That(run.ReadTrace(1).Where(e => e.Tick == 5250).Select(e => e.Kind),
                Is.EqualTo(new[] { RunTraceKind.RepairCompleted, RunTraceKind.AttackStarted, RunTraceKind.Strike }));
        }

        [Test]
        public void RepairDuringRecoveryPreventsBreachAndThirdStrikeRetreats()
        {
            var run = Run();
            run.TryScriptBreaker(EntryId.Window, 3000);
            run.Step(5250);
            run.TryStartRepair(1, 1, EntryId.Window, 5250, Facts(5250));
            run.Step(5325, Facts(5325));
            run.Step(5400, Facts(5400));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(1));
            Assert.That(run.State.Integrity, Is.EqualTo(100));
            Assert.That(run.Planks, Is.EqualTo(1));
            Assert.That(run.ReadBreaker().EndReason, Is.EqualTo(ThreatEndReason.Retreated));
            var events = run.DrainThreatEvents();
            Assert.That(events.Where(e => e.Kind == ThreatEventKind.Strike).Select(e => e.Tick), Is.EqualTo(new long[] { 5250, 5325, 5400 }));
            Assert.That(events.Any(e => e.Kind == ThreatEventKind.Breach), Is.False);
            Assert.That(events.Last().Kind, Is.EqualTo(ThreatEventKind.Ended));
            run.Step(6000);
            Assert.That(run.DrainThreatEvents(), Is.Empty);
        }

        [Test]
        public void BreachCostsTenOnceAndRebuildingDoesNotEraseHazard()
        {
            var run = Run();
            run.TryScriptBreaker(EntryId.Window, 3000);
            run.Step(5400);
            Assert.That(run.State.Integrity, Is.EqualTo(90));
            Assert.That(run.ReadBreaker().Stage, Is.EqualTo(ThreatStage.Indoor));
            Assert.That(run.ReadBreaker().HazardDeadlineTick, Is.EqualTo(5900));
            run.TryStartRepair(1, 1, EntryId.Window, 5400, Facts(5400));
            run.Step(5550, Facts(5550));
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(1));
            Assert.That(run.ReadBreaker().Stage, Is.EqualTo(ThreatStage.Indoor));
            run.Step(5899);
            Assert.That(run.ReadBreaker().Stage, Is.EqualTo(ThreatStage.Indoor));
            run.Step(5900);
            run.Step(6000);
            Assert.That(run.ReadBreaker().EndReason, Is.EqualTo(ThreatEndReason.Expired));
            Assert.That(run.State.Integrity, Is.EqualTo(90));
            var events = run.DrainThreatEvents();
            Assert.That(events.Count(e => e.Kind == ThreatEventKind.Breach), Is.EqualTo(1));
            Assert.That(events.Count(e => e.Kind == ThreatEventKind.Ended), Is.EqualTo(1));
            Assert.That(events.Select(e => e.Tick), Is.Ordered);
            Assert.That(events.Select(e => e.Sequence), Is.Ordered);
            Assert.That(events.Select(e => e.Sequence), Is.Unique);
        }

        [Test]
        public void DefenseDeadlineBlocksNewAttackAndFullHazardBudgetIsRequired()
        {
            var run = Run();
            Assert.That(run.TryScriptBreaker(EntryId.Window, 9750), Is.False); // first strike would be 12000
            run.Step(12500);
            Assert.That(run.DrainThreatEvents(), Is.Empty);
            var tooLate = Run();
            Assert.That(tooLate.TryScriptBreaker(EntryId.Window, 9601), Is.False); // last strike 12001 + 500
            var exact = Run();
            Assert.That(exact.TryScriptBreaker(EntryId.Window, 9600), Is.True);
            exact.Step(12500);
            Assert.That(exact.ReadBreaker().HazardDeadlineTick, Is.EqualTo(12500));
            Assert.That(exact.DrainThreatEvents().Last().Tick, Is.EqualTo(12500));
            Assert.That(exact.State.Phase, Is.EqualTo(RunPhase.Dawn));
            Assert.That(exact.DrainDawnResults().Single().Integrity, Is.EqualTo(90));
            Assert.That(exact.ReadTrace(1).Where(e => e.Tick == 12500).Select(e => e.Kind),
                Is.EqualTo(new[] { RunTraceKind.ThreatEnded, RunTraceKind.DawnEntered }));
            var defenseEnd = Run();
            Assert.That(defenseEnd.TryScriptBreaker(EntryId.Window, 12000), Is.False);
        }

        [Test]
        public void CatchUpStrikesPrecedeLaterRepairFactsAndExpiryPrecedesDawn()
        {
            var run = Run();
            run.TryScriptBreaker(EntryId.Window, 3000);
            run.TryRemoveEntrySegment(EntryId.Window, 3000);
            run.TryRemoveEntrySegment(EntryId.Window, 3000);
            run.TryStartRepair(1, 1, EntryId.Window, 5100, Facts(5100));
            run.Step(5500, Facts(5500));
            Assert.That(run.State.Integrity, Is.EqualTo(90)); // later facts cannot prevent the 5250 breach
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(1));
            Assert.That(run.ReadBreaker().HazardDeadlineTick, Is.EqualTo(5750));
            var trace = run.ReadTrace(1);
            Assert.That(trace.First(e => e.Kind == RunTraceKind.Breach).Tick, Is.EqualTo(5250));
            Assert.That(trace.First(e => e.Kind == RunTraceKind.RepairCompleted).Tick, Is.EqualTo(5500));
            run.Step(13000);
            var tail = run.ReadTrace(1);
            Assert.That(tail.First(e => e.Kind == RunTraceKind.ThreatEnded).Tick, Is.EqualTo(5750));
            Assert.That(tail.First(e => e.Kind == RunTraceKind.DawnEntered).Tick, Is.EqualTo(12500));
            Assert.That(tail.Select(e => e.Tick), Is.Ordered);
        }

        [Test]
        public void InspectionCannotShareActorChannelAndExpiresWithTell()
        {
            var run = Run();
            run.TryScriptBreaker(EntryId.Window, 3000);
            run.TryRemoveEntrySegment(EntryId.Window, 3000);
            Assert.That(run.TryStartInspection(1, 1, EntryId.Window, 3000, Facts(3000)), Is.True);
            Assert.That(run.TryStartRepair(1, 1, EntryId.Window, 3000, Facts(3000)), Is.False);
            run.Step(3050, Facts(3050, held: false));
            Assert.That(run.ReadInspection(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.DrainInspectionResults(1), Is.Empty);
            Assert.That(run.TryStartRepair(1, 2, EntryId.Window, 3050, Facts(3050)), Is.True);
            Assert.That(run.TryStartInspection(1, 2, EntryId.Window, 3050, Facts(3050)), Is.False);
            run.TryCancelRepair(1, 2, 3050);
            Assert.That(run.TryStartInspection(1, 3, EntryId.Window, 5200, Facts(5200)), Is.True);
            run.Step(5250, Facts(5250));
            Assert.That(run.DrainInspectionResults(1), Is.Empty);
            Assert.That(run.ReadInspection(1).Status, Is.EqualTo(ChannelStatus.Canceled));
            Assert.That(run.TryStartInspection(1, 4, EntryId.Window, 5250, Facts(5250)), Is.False);
        }

        [Test]
        public void ContainmentRequiresCurrentObligationAndValidatedHostSignal()
        {
            var run = Run();
            run.TryScriptBreaker(EntryId.Window, 3000);
            var id = run.ReadBreaker().ObligationId;
            Assert.That(run.TryContainBreaker(id, true, 3000), Is.False);
            run.Step(5400);
            Assert.That(run.TryContainBreaker(id + 1, true, 5400), Is.False);
            Assert.That(run.TryContainBreaker(id, false, 5400), Is.False);
            Assert.That(run.TryContainBreaker(id, true, 5401), Is.True);
            Assert.That(run.TryContainBreaker(id, true, 5401), Is.False);
            run.Step(5900);
            Assert.That(run.ReadBreaker().EndReason, Is.EqualTo(ThreatEndReason.Contained));
            Assert.That(run.DrainThreatEvents().Count(e => e.Kind == ThreatEventKind.Ended), Is.EqualTo(1));
            Assert.That(run.State.Integrity, Is.EqualTo(90));
        }

        [Test]
        public void ActiveObligationCannotResolveEarlyOrRestartAfterEnding()
        {
            var run = Run();
            run.TryScriptBreaker(EntryId.Window, 9600);
            run.Step(12000);
            Assert.That(run.Resolve(12000), Is.False);
            Assert.That(run.TryScriptBreaker(EntryId.FrontDoor, 12000), Is.False);
            run.Interrupt(12001);
            Assert.That(run.ReadBreaker().EndReason, Is.EqualTo(ThreatEndReason.RunEnded));
            run.Step(13000);
            Assert.That(run.DrainThreatEvents().Count(e => e.Kind == ThreatEventKind.Ended), Is.EqualTo(1));
        }

        [TestCase(EntryId.Vent)]
        [TestCase(EntryId.CellarHatch)]
        public void BreakerRejectsCrawlerTargets(EntryId target)
        {
            var run = Run();
            Assert.That(run.TryScriptBreaker(target, 3000), Is.False);
            Assert.That(run.ReadBreaker().Stage, Is.EqualTo(ThreatStage.None));
            Assert.That(run.DrainThreatEvents(), Is.Empty);
        }

        [Test]
        public void CustomWarningTuningChangesAttackAndUrgencyWithoutInspectionExtension()
        {
            var run = Run(ThreatJson.Replace("\"warningSeconds\":90", "\"warningSeconds\":4"));
            run.TryScriptBreaker(EntryId.Window, 3000);
            run.TryStartInspection(1, 1, EntryId.Window, 3000, Facts(3000));
            run.Step(3050, Facts(3050));
            Assert.That(run.DrainInspectionResults(1).Single().Urgency, Is.EqualTo(ThreatUrgency.Urgent));
            run.Step(3100);
            Assert.That(run.DrainThreatEvents().Last().Kind, Is.EqualTo(ThreatEventKind.Strike));
        }

        [Test]
        public void InvalidThreatTuningAndClockInputsDoNotMutateRun()
        {
            Assert.Throws<ArgumentException>(() => Run(ThreatJson.Replace("\"maximumStrikes\":3", "\"maximumStrikes\":4")));
            Assert.Throws<ArgumentException>(() => Run(ThreatJson.Replace("\"hazardSeconds\":20", "\"hazardSeconds\":21")));
            Assert.Throws<ArgumentException>(() => Run(ThreatJson.Replace("\"tickRate\":25", "\"tickRate\":20")));
            var run = Run();
            Assert.Throws<ArgumentOutOfRangeException>(() => run.TryScriptBreaker(EntryId.Window, 2999));
            Assert.That(run.ReadBreaker().Stage, Is.EqualTo(ThreatStage.None));
            run.TryScriptBreaker(EntryId.Window, 3000);
            Assert.Throws<ArgumentException>(() => run.TryStartInspection(1, 1, EntryId.Window, 3010, Facts(3009)));
            Assert.That(run.State.CurrentTick, Is.EqualTo(3000));
            Assert.That(run.ReadInspection(1).Status, Is.EqualTo(ChannelStatus.None));
        }
    }
}
