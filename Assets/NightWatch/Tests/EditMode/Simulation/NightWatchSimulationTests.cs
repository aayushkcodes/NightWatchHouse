using System;
using System.IO;
using System.Text;
using NUnit.Framework;

namespace NightWatch.Simulation.Tests
{
    // Provisional B-local seam only. No Developer A contract is simulated here.
    public sealed class NightWatchSimulationTests
    {
        private const string FixtureJson = "{\"contentVersion\":\"module1-fixture-v1\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}";

        private static PhaseRules Rules(string json = FixtureJson)
        {
            using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return PhaseRules.Load(stream);
        }

        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void ReadyStartsPrepForTwoThroughFour(int readyPlayers)
        {
            var run = new RunAuthority(Rules());
            Assert.That(run.TryStartReadyRoster(readyPlayers, 100), Is.True);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Preparation));
            Assert.That(run.State.PhaseEntryTick, Is.EqualTo(100));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(3100));
            Assert.That(run.State.Integrity, Is.EqualTo(100));
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(5)]
        public void RosterOutsideTwoThroughFourCannotStart(int readyPlayers)
        {
            var run = new RunAuthority(Rules());
            Assert.That(run.TryStartReadyRoster(readyPlayers, 100), Is.False);
            run.Step(10000);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Ready));
            Assert.That(run.State.DeadlineTick, Is.Null);
            Assert.That(run.DrainTerminalResults(), Is.Empty);
        }

        [Test]
        public void PhaseBoundariesFollowTuning()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 100);
            run.Step(3099);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Preparation));
            run.Step(3100);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Defense));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(12100));
            run.Step(12099);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Defense));
            run.Step(12100);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Resolution));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(12600));
            run.Step(12599);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Resolution));
            run.Step(12600);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Dawn));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(13100));
            run.Step(13099);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Dawn));
            run.Step(13100);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Terminal));
            Assert.That(run.State.Outcome, Is.EqualTo(NightOutcome.NightCompleted));
            Assert.That(run.DrainTerminalResults().Length, Is.EqualTo(1));
        }

        [Test]
        public void TerminalRunCannotAdvance()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 100);
            Assert.That(run.ApplyIntegrityLoss(100, 200), Is.True);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Terminal));
            Assert.That(run.State.Outcome, Is.EqualTo(NightOutcome.IntegrityDepleted));
            var results = run.DrainTerminalResults();
            Assert.That(results.Length, Is.EqualTo(1));
            Assert.That(results[0].Tick, Is.EqualTo(200));
            Assert.That(results[0].Outcome, Is.EqualTo(NightOutcome.IntegrityDepleted));
            run.Step(99999);
            Assert.That(run.TryStartReadyRoster(4, 99999), Is.False);
            Assert.That(run.Resolve(99999), Is.False);
            Assert.That(run.ApplyIntegrityLoss(10, 99999), Is.False);
            Assert.That(run.Interrupt(99999), Is.False);
            Assert.That(run.State.PhaseEntryTick, Is.EqualTo(200));
            Assert.That(run.State.DeadlineTick, Is.Null);
            Assert.That(run.State.Integrity, Is.Zero);
            Assert.That(run.DrainTerminalResults(), Is.Empty);
            Assert.That(run.DrainDawnResults(), Is.Empty);
        }

        [Test]
        public void EarlyResolutionPublishesDawnResultOnce()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 0);
            run.ApplyIntegrityLoss(10, 3000);
            run.Step(12000);
            Assert.That(run.Resolve(12001), Is.True);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Dawn));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(12501));
            var results = run.DrainDawnResults();
            Assert.That(results.Length, Is.EqualTo(1));
            Assert.That(results[0].Tick, Is.EqualTo(12001));
            Assert.That(results[0].Integrity, Is.EqualTo(90));
            Assert.That(results[0].ContentVersion, Is.EqualTo("module1-fixture-v1"));
            Assert.That(run.Resolve(12001), Is.False);
            run.Step(12001);
            Assert.That(run.DrainDawnResults(), Is.Empty);
            Assert.That(run.DrainTerminalResults(), Is.Empty);
        }

        [Test]
        public void CannotResolveOrRestartDuringPreparation()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 0);
            Assert.That(run.Resolve(1), Is.False);
            Assert.That(run.TryStartReadyRoster(4, 2), Is.False);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Preparation));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(3000));
        }

        [Test]
        public void OnlyAuthorizedAllReadySignalEndsPreparationEarly()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 100);
            Assert.That(run.TryEndPreparation(false, 200), Is.False);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Preparation));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(3100));
            Assert.That(run.TryEndPreparation(true, 250), Is.True);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Defense));
            Assert.That(run.State.PhaseEntryTick, Is.EqualTo(250));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(9250));
            Assert.That(run.TryEndPreparation(true, 251), Is.False);
            Assert.That(run.State.DeadlineTick, Is.EqualTo(9250));
        }

        [Test]
        public void SkippedTicksPreserveScheduledBoundaryResults()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 100);
            run.Step(14000);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Terminal));
            Assert.That(run.State.PhaseEntryTick, Is.EqualTo(13100));
            Assert.That(run.DrainDawnResults()[0].Tick, Is.EqualTo(12600));
            var results = run.DrainTerminalResults();
            Assert.That(results.Length, Is.EqualTo(1));
            Assert.That(results[0].Tick, Is.EqualTo(13100));
            run.Step(14000);
            Assert.That(run.DrainDawnResults(), Is.Empty);
            Assert.That(run.DrainTerminalResults(), Is.Empty);
        }

        [Test]
        public void BackwardsTickIsRejectedWithoutStateMutation()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 100);
            run.Step(200);
            Assert.Throws<ArgumentOutOfRangeException>(() => run.Step(199));
            Assert.Throws<ArgumentOutOfRangeException>(() => run.ApplyIntegrityLoss(10, 199));
            Assert.That(run.State.CurrentTick, Is.EqualTo(200));
            Assert.That(run.State.Integrity, Is.EqualTo(100));
            Assert.That(run.State.DeadlineTick, Is.EqualTo(3100));
        }

        [Test]
        public void NegativeTickIsRejected()
        {
            var run = new RunAuthority(Rules());
            Assert.Throws<ArgumentOutOfRangeException>(() => run.TryStartReadyRoster(2, -1));
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Ready));
        }

        [Test]
        public void ExcessiveDamageClampsIntegrityAndEmitsOneLoss()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 0);
            run.ApplyIntegrityLoss(int.MaxValue, 1);
            Assert.That(run.State.Integrity, Is.Zero);
            Assert.That(run.DrainTerminalResults().Length, Is.EqualTo(1));
            Assert.That(run.ApplyIntegrityLoss(1, 1), Is.False);
            Assert.That(run.DrainTerminalResults(), Is.Empty);
        }

        [Test]
        public void InvalidDamageCannotAdvanceClockOrHealIntegrity()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 0);
            Assert.Throws<ArgumentOutOfRangeException>(() => run.ApplyIntegrityLoss(-10, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => run.ApplyIntegrityLoss(0, 1));
            Assert.That(run.State.CurrentTick, Is.Zero);
            Assert.That(run.State.Integrity, Is.EqualTo(100));
        }

        [Test]
        public void DawnCannotTakeGameplayDamage()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 0);
            run.Step(12500);
            Assert.That(run.ApplyIntegrityLoss(100, 12500), Is.False);
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Dawn));
            Assert.That(run.State.Integrity, Is.EqualTo(100));
        }

        [Test]
        public void InterruptionLatchesOneTerminalResult()
        {
            var run = new RunAuthority(Rules());
            run.TryStartReadyRoster(2, 0);
            Assert.That(run.Interrupt(50), Is.True);
            Assert.That(run.Interrupt(51), Is.False);
            var results = run.DrainTerminalResults();
            Assert.That(results.Length, Is.EqualTo(1));
            Assert.That(results[0].Outcome, Is.EqualTo(NightOutcome.Interrupted));
            Assert.That(results[0].Tick, Is.EqualTo(50));
            run.Step(20000);
            Assert.That(run.DrainDawnResults(), Is.Empty);
        }

        [Test]
        public void LoadedTuningChangesConsumerDeadlines()
        {
            var rules = Rules("{\"contentVersion\":\"custom-v1\",\"tickRate\":20,\"preparationSeconds\":1,\"defenseSeconds\":2,\"resolutionSeconds\":3,\"dawnSeconds\":4,\"initialIntegrity\":80}");
            var run = new RunAuthority(rules);
            run.TryStartReadyRoster(2, 100);
            Assert.That(run.State.DeadlineTick, Is.EqualTo(120));
            run.Step(120);
            Assert.That(run.State.DeadlineTick, Is.EqualTo(160));
            run.Step(160);
            Assert.That(run.State.DeadlineTick, Is.EqualTo(220));
            run.Step(220);
            Assert.That(run.State.DeadlineTick, Is.EqualTo(300));
            Assert.That(run.State.Integrity, Is.EqualTo(80));
            Assert.That(run.DrainDawnResults()[0].ContentVersion, Is.EqualTo("custom-v1"));
        }

        [TestCase("{\"contentVersion\":\"fixture\",\"tickRate\":0,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}")]
        [TestCase("{\"contentVersion\":\"fixture\",\"tickRate\":25,\"preparationSeconds\":-1,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}")]
        [TestCase("{\"contentVersion\":\"\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}")]
        [TestCase("{\"contentVersion\":\"fixture\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":0}")]
        public void InvalidTuningCannotStartAuthority(string json)
        {
            Assert.Throws<ArgumentException>(() => Rules(json));
        }

        [Test]
        public void DeadlineOverflowIsRejectedBeforeStartMutation()
        {
            var run = new RunAuthority(Rules());
            Assert.Throws<ArgumentOutOfRangeException>(() => run.TryStartReadyRoster(2, long.MaxValue - 100));
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Ready));
            Assert.That(run.State.CurrentTick, Is.Zero);
        }
    }
}
