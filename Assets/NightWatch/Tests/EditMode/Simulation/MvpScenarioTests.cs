using System.Linq;
using NUnit.Framework;
namespace NightWatch.Simulation.Tests
{
    public sealed class MvpScenarioTests
    {
        [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void CompleteMvpAtEachRoster(int players)
        {
            var run = RunReplayTests.Started(players, 1);
            long tick = 0;
            while (run.Authority.State.Phase != RunPhase.Terminal)
            {
                tick += 25;
                run.Submit(ReplayInput.Step(tick));
                if (run.Authority.State.Phase == RunPhase.Defense) run.Submit(ReplayInput.Schedule(tick));
                if (run.Authority.State.Phase == RunPhase.Ready)
                {
                    Assert.That(run.Submit(ReplayInput.Start(players, tick)), Is.True);
                    Assert.That(run.Submit(ReplayInput.Ready(true, tick)), Is.True);
                }
                Assert.That(tick, Is.LessThanOrEqualTo(30000));
            }
            Assert.That(run.Authority.State.Outcome, Is.EqualTo(NightOutcome.Victory));
            var trace = run.Capture();
            Assert.That(trace.Frames.SelectMany(f => f.Dawns).Count(), Is.EqualTo(3));
            Assert.That(trace.Frames.SelectMany(f => f.ThreatEvents).Count(e => e.Kind == ThreatEventKind.Warning), Is.GreaterThanOrEqualTo(6));
            Assert.That(trace.Frames.SelectMany(f => f.Decisions).Any(d => d.Reason != AdmissionReason.Admitted), Is.True);
            Assert.That(RunReplay.Replay(trace, RunReplayTests.Config(players, 1)).Capture().Frames, Is.EqualTo(trace.Frames));
        }
        private static RunRecording Wipe(int players, bool lastContact)
        {
            var run = RunReplayTests.Started(players);
            Assert.That(run.Submit(ReplayInput.Admit(ThreatCategory.Crawler, EntryId.Vent, 0)), Is.True);
            run.Submit(ReplayInput.Step(1275));
            for (int actor = 1; actor <= players; actor++) run.Submit(ReplayInput.PlayerContact(actor, 1, EntryId.Vent, true, 1275));
            for (int actor = 1; actor <= players; actor++) run.Submit(ReplayInput.PlayerContact(actor, 1, EntryId.Vent, actor != players || lastContact, 1350));
            return run;
        }
        [TestCase(2)] [TestCase(3)] [TestCase(4)]
        public void LossAndChangedContactAtEachRoster(int players)
        {
            var loss = Wipe(players, true);
            Assert.That(loss.Authority.State.Outcome, Is.EqualTo(NightOutcome.AllConnectedDown));
            var terminal = loss.Capture().Frames.Last().Terminals.Single();
            Assert.That(terminal.CauseActor, Is.EqualTo(players));
            Assert.That(terminal.CauseObligationId, Is.EqualTo(1));
            Assert.That(RunReplay.Replay(loss.Capture(), RunReplayTests.Config(players)).Authority.State.Outcome, Is.EqualTo(NightOutcome.AllConnectedDown));
            var changed = Wipe(players, false);
            Assert.That(changed.Authority.State.Outcome, Is.EqualTo(NightOutcome.None));
            Assert.That(changed.Authority.ReadHealth(players).Health, Is.EqualTo(1));
            Assert.That(RunReplay.Replay(changed.Capture(), RunReplayTests.Config(players)).Authority.State.Phase, Is.EqualTo(RunPhase.Defense));
            var integrity = RunReplayTests.Started(players);
            integrity.Submit(ReplayInput.IntegrityLoss(100, 0));
            Assert.That(integrity.Authority.State.Outcome, Is.EqualTo(NightOutcome.IntegrityDepleted));
            Assert.That(RunReplay.Replay(integrity.Capture(), RunReplayTests.Config(players)).Authority.State.Integrity, Is.Zero);
        }
    }
}
