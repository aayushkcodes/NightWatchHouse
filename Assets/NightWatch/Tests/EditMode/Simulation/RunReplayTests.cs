using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;
namespace NightWatch.Simulation.Tests
{
    public sealed class RunReplayTests
    {
        private static T Load<T>(string json, Func<Stream,T> load)
        { using (var stream = new MemoryStream(Encoding.UTF8.GetBytes(json))) return load(stream); }
        internal static ReplayConfiguration Config(int players = 3, int night = 3, RouteLedger ledger = null, ulong seed = 1, string build = null, string phaseVersion = "test", int repairSeconds = 6)
        {
            var phases = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}".Replace("test", phaseVersion), PhaseRules.Load);
            var actions = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"repairSeconds\":6}".Replace("6", repairSeconds.ToString(System.Globalization.CultureInfo.InvariantCulture)), ActionRules.Load);
            var threats = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"warningSeconds\":90,\"inspectionSeconds\":2,\"strikeIntervalSeconds\":3,\"maximumStrikes\":3,\"hazardSeconds\":20,\"breachIntegrityLoss\":10,\"urgentSeconds\":15}", BreakerRules.Load);
            var recovery = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"initialHealth\":2,\"hitImmunitySeconds\":3,\"reviveSeconds\":4,\"reviveHealth\":1,\"reviveImmunitySeconds\":5,\"relocationSeconds\":45}", RecoveryRules.Load);
            var rows = new StringBuilder();
            for (int p = 2; p <= 4; p++)
                for (int n = 1; n <= 3; n++)
                {
                    if (rows.Length > 0)
                        rows.Append(',');
                    rows.Append("{\"players\":" + p + ",\"night\":" + n + ",\"planks\":12,\"traps\":4,\"bandages\":4,\"batteries\":4}");
                }

            var stocks = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"channelSeconds\":2,\"batterySeconds\":360,\"plankCap\":4,\"otherCap\":2,\"allocations\":[" + rows + "]}", StockRules.Load);
            var dawn = Load("{\"contentVersion\":\"test\",\"nights\":3}", DawnRules.Load);
            var scheduling = Load("{\"contentVersion\":\"scheduler-test\",\"tickRate\":25,\"warningSeconds\":[90,60,45],\"cooldownSeconds\":30,\"detectionSeconds\":4,\"communicationSeconds\":2,\"safetySeconds\":5}", ThreatSchedulerRules.Load);
            return new ReplayConfiguration(phases, actions, threats, stocks, recovery, dawn, scheduling, ledger ?? ThreatSchedulerTests.Ledger(), seed, players, night, "fixture-difficulty", build ?? new string('b', 40));

        }
        internal static RunRecording Started(int players = 3, int night = 3)
        {
            var r = new RunRecording(Config(players, night));
            Assert.That(r.Submit(ReplayInput.Start(players, 0)), Is.True);
            Assert.That(r.Submit(ReplayInput.Ready(true, 0)), Is.True);
            return r;
        }
        [Test]
        public void RecordedContactReplaysExactly()
        {
            var r = Started();
            r.Submit(ReplayInput.Admit(ThreatCategory.Crawler, EntryId.Vent, 0));
            r.Submit(ReplayInput.Step(1275));
            Assert.That(r.Submit(ReplayInput.PlayerContact(1, 1, EntryId.Vent, true, 1275)), Is.True);
            var trace = r.Capture();
            var replay = RunReplay.Replay(trace, Config());
            Assert.That(replay.Authority.ReadHealth(1).Health, Is.EqualTo(1));
            Assert.That(replay.Capture().Frames, Is.EqualTo(trace.Frames));
            Assert.That(trace.Inputs.Count, Is.EqualTo(5));
            var changed = Started();
            changed.Submit(ReplayInput.Admit(ThreatCategory.Crawler, EntryId.Vent, 0));
            changed.Submit(ReplayInput.Step(1275));
            Assert.That(changed.Submit(ReplayInput.PlayerContact(1, 1, EntryId.Vent, false, 1275)), Is.False);
            Assert.That(changed.Authority.ReadHealth(1).Health, Is.EqualTo(2));
            Assert.That(changed.Capture().Frames.Last(), Is.Not.EqualTo(trace.Frames.Last()));
        }
        [Test]
        public void RosterAndDeferralsReplayExactly()
        {
            var r = Started();
            r.Submit(ReplayInput.Admit(ThreatCategory.Breaker, EntryId.Window, 0));
            r.Submit(ReplayInput.Admit(ThreatCategory.Breaker, EntryId.Window, 0));
            r.Submit(ReplayInput.Roster(new RosterDecision(1, RosterDecisionKind.Reserve, 3, 1, new SafeReturnPoint("safe", 1, 2, 3)), 0));
            r.Submit(ReplayInput.Roster(new RosterDecision(2, RosterDecisionKind.TechnicalPause), 0));
            r.Submit(ReplayInput.Step(0));
            r.Submit(ReplayInput.Roster(new RosterDecision(3, RosterDecisionKind.Resume, 3, 1), 0));
            r.Submit(ReplayInput.Roster(new RosterDecision(4, RosterDecisionKind.TechnicalResume), 0));
            var trace = r.Capture();
            Assert.That(r.Authority.DrainScheduleDecisions().Last().Reason, Is.Not.EqualTo(AdmissionReason.Admitted));
            Assert.That(RunReplay.Replay(trace, Config()).Capture().Frames, Is.EqualTo(trace.Frames));
            Assert.That(r.Capture().Frames, Is.EqualTo(trace.Frames));
        }
        [Test]
        public void RejectsContentVersionMismatchClearly()
        {
            var trace = Started().Capture();
            var mismatch = Config(ledger: new RouteLedger("changed-map", "changed-route", "synthetic", new MeasuredRoute[0]));
            var error = Assert.Throws<ArgumentException>(() => RunReplay.Replay(trace, mismatch));
            Assert.That(error.Message, Does.Contain("configuration"));
        }
        [Test]
        public void CaptureDoesNotDrainOrResequenceCues()
        {
            var r = Started();
            r.Submit(ReplayInput.Admit(ThreatCategory.Crawler, EntryId.Vent, 0));
            var one = r.Capture();
            var cues = r.Authority.DrainThreatEvents();
            Assert.That(cues.Length, Is.EqualTo(1));
            Assert.That(cues[0].Sequence, Is.EqualTo(1));
            r.Submit(ReplayInput.Step(1275));
            Assert.That(one.Inputs.Count, Is.EqualTo(3));
            Assert.That(r.Authority.DrainThreatEvents().First().Sequence, Is.EqualTo(2));
            Assert.That(RunReplay.Replay(r.Capture(), Config()).Authority.State.Integrity, Is.EqualTo(90));
        }

        [Test]
        public void PersistentTraceRoundTripKeepsFactsOrderAndAllOutputs()
        {
            var r = Started();
            var observations = new[] { new RepairActorFacts(1, EntryId.Window, true, true, false, false) };
            var facts = new RepairWorldFacts(0, observations);
            observations[0] = new RepairActorFacts(1, EntryId.Window, false, false, true, true);
            r.Submit(ReplayInput.PublishLamp("actual-lamp", EntryId.Window, 0));
            Assert.That(r.Submit(ReplayInput.InspectLamp(1, 1, "actual-lamp", 0, facts)), Is.True);
            r.Submit(ReplayInput.Step(50, new RepairWorldFacts(50, new RepairActorFacts(1, EntryId.Window, true, true, false, false))));
            r.Submit(ReplayInput.Schedule(50));
            using (var stream = new MemoryStream())
            {
                r.Capture().Write(stream);
                stream.Position = 0;
                var replay = RunReplay.Read(stream, Config());
                Assert.That(replay, Is.Not.Null);
                Assert.That(replay.Capture().Frames, Is.EqualTo(r.Capture().Frames));
                Assert.That(replay.Authority.DrainInspectionResults(1).Single().Category, Is.EqualTo(ThreatCategory.ElectricalDisturbance));
            }
        }
        [Test]
        public void RejectsUnsupportedOrTruncatedPersistentTrace()
        {
            using (var stream = new MemoryStream(new byte[] { 1, 2, 3 }))
                Assert.Throws<ArgumentException>(() => RunReplay.Read(stream, Config()));
        }

        [Test]
        public void ExecutingBuildMismatchDoesNotHideBehindSameRouteBuild()
        {
            var trace = Started().Capture();
            Assert.That(trace.Header.Build, Is.EqualTo(new string('b', 40)));
            Assert.That(trace.Header.RouteBuild, Is.EqualTo(new string('a', 40)));
            Assert.Throws<ArgumentException>(() => RunReplay.Replay(trace, Config(build: new string('c', 40))));
        }
        [Test]
        public void ArchiveRejectsUnsupportedSchemaAndChangedOutcomeDigest()
        {
            var trace = Started().Capture();
            using (var stream = new MemoryStream())
            {
                trace.Write(stream);
                var bytes = stream.ToArray(); bytes[4] = 2;
                var error = Assert.Throws<ArgumentException>(() => RunReplay.Read(new MemoryStream(bytes), Config()));
                Assert.That(error.Message, Does.Contain("schema"));
                bytes[4] = 1; bytes[bytes.Length - 1] ^= 1;
                error = Assert.Throws<ArgumentException>(() => RunReplay.Read(new MemoryStream(bytes), Config()));
                Assert.That(error.Message, Does.Contain("sequence"));
            }
        }
        [Test]
        public void RecordingLimitRejectsBeforeMutatingAuthority()
        {
            var r = new RunRecording(Config(), 2);
            r.Submit(ReplayInput.Start(3, 0)); r.Submit(ReplayInput.Ready(true, 0));
            Assert.Throws<InvalidOperationException>(() => r.Submit(ReplayInput.IntegrityLoss(100, 0)));
            Assert.That(r.Authority.State.Integrity, Is.EqualTo(100));
            Assert.That(r.Capture().Inputs.Count, Is.EqualTo(2));
        }

        private static RepairWorldFacts Reach(long tick, int actor, EntryId target) => new RepairWorldFacts(tick, new RepairActorFacts(actor, target, true, true, false, false));
        private static EconomyCommand Stock(RunRecording run, int actor, long id, EconomyAction action, ResourceType type, int amount, int slot, long tick, EntryId target = EntryId.Window, long drop = 0)
        {
            var command = new EconomyCommand(actor, id, 1, action, type, amount, slot, target, drop);
            Assert.That(run.Submit(ReplayInput.Economy(command, tick, new EconomyWorldFacts(tick, new EconomyActorFacts(command, true)))), Is.True);
            return command;
        }
        private static void RoundTrip(RunRecording run, ReplayConfiguration config)
        {
            var trace = run.Capture();
            Assert.That(RunReplay.Replay(trace, config).Capture().Frames, Is.EqualTo(trace.Frames));
            using (var stream = new MemoryStream())
            {
                trace.Write(stream); stream.Position = 0;
                Assert.That(RunReplay.Read(stream, config).Capture().Frames, Is.EqualTo(trace.Frames));
            }
        }
        [Test]
        public void AllEconomyRepairInspectionReviveAndTrapInputsUseActualRules()
        {
            var r = Started();
            Stock(r, 1, 1, EconomyAction.Withdraw, ResourceType.Plank, 1, 0, 0);
            Stock(r, 1, 2, EconomyAction.Withdraw, ResourceType.Trap, 1, 1, 0);
            Assert.That(r.Submit(ReplayInput.RemoveEntrySegment(EntryId.Window, 0)), Is.True);
            Assert.That(r.Submit(ReplayInput.StartRepair(1, 3, EntryId.Window, 0, Reach(0, 1, EntryId.Window))), Is.True);
            Assert.That(r.Submit(ReplayInput.CancelRepair(1, 3, 0)), Is.True);
            Assert.That(r.Authority.ReadEconomy(1).Inventory.Count(ResourceType.Plank), Is.EqualTo(1));
            Assert.That(r.Submit(ReplayInput.StartRepair(1, 4, EntryId.Window, 0, Reach(0, 1, EntryId.Window))), Is.True);
            r.Submit(ReplayInput.Step(150, Reach(150, 1, EntryId.Window)));
            Assert.That(r.Authority.ReadEntry(EntryId.Window).Segments, Is.EqualTo(3));
            Assert.That(r.Authority.ReadEconomy(1).Inventory.Count(ResourceType.Plank), Is.Zero);
            Stock(r, 1, 5, EconomyAction.Drop, ResourceType.Trap, 1, 1, 150);
            Stock(r, 2, 1, EconomyAction.Pickup, ResourceType.Trap, 1, 0, 150, drop: 1);
            Stock(r, 2, 2, EconomyAction.Deposit, ResourceType.Trap, 1, 0, 150);
            Assert.That(r.Authority.ReadPublicEconomy().Drops, Is.Empty);
            Stock(r, 1, 6, EconomyAction.Withdraw, ResourceType.Trap, 1, 1, 150);
            var deploy = Stock(r, 1, 7, EconomyAction.DeployTrap, ResourceType.Trap, 1, 1, 150, EntryId.Vent);
            r.Submit(ReplayInput.Step(200, new RepairWorldFacts(200), new EconomyWorldFacts(200, new EconomyActorFacts(deploy, true))));
            Assert.That(r.Authority.ReadPublicEconomy().Traps[(int)EntryId.Vent], Is.True);
            var recover = Stock(r, 1, 8, EconomyAction.RecoverTrap, ResourceType.Trap, 1, 1, 200, EntryId.Vent);
            r.Submit(ReplayInput.Step(250, new RepairWorldFacts(250), new EconomyWorldFacts(250, new EconomyActorFacts(recover, true))));
            Assert.That(r.Authority.ReadPublicEconomy().Traps[(int)EntryId.Vent], Is.False);
            Stock(r, 3, 1, EconomyAction.Withdraw, ResourceType.Battery, 1, 0, 250);
            Stock(r, 3, 2, EconomyAction.ToggleFlashlight, ResourceType.Battery, 1, 0, 250);
            r.Submit(ReplayInput.Step(300));
            Assert.That(r.Authority.ReadEconomy(3).Flashlight.RemainingTicks, Is.EqualTo(8950));
            var battery = Stock(r, 3, 3, EconomyAction.ReplaceBattery, ResourceType.Battery, 1, 0, 300);
            r.Submit(ReplayInput.Step(350, new RepairWorldFacts(350), new EconomyWorldFacts(350, new EconomyActorFacts(battery, true))));
            Assert.That(r.Authority.ReadEconomy(3).Flashlight.RemainingTicks, Is.EqualTo(9000));
            Assert.That(r.Submit(ReplayInput.Admit(ThreatCategory.Crawler, EntryId.Vent, 350)), Is.True);
            Assert.That(r.Submit(ReplayInput.StartInspection(1, 9, EntryId.Vent, 350, Reach(350, 1, EntryId.Vent))), Is.True);
            Assert.That(r.Submit(ReplayInput.CancelInspection(1, 9, 350)), Is.True);
            Assert.That(r.Submit(ReplayInput.StartInspection(1, 10, EntryId.Vent, 350, Reach(350, 1, EntryId.Vent))), Is.True);
            r.Submit(ReplayInput.Step(400, Reach(400, 1, EntryId.Vent)));
            Assert.That(r.Authority.DrainInspectionResults(1).Single().Category, Is.EqualTo(ThreatCategory.Crawler));
            r.Submit(ReplayInput.Step(1625));
            Assert.That(r.Submit(ReplayInput.PlayerContact(2, 1, EntryId.Vent, true, 1625)), Is.True);
            Assert.That(r.Submit(ReplayInput.PlayerContact(2, 1, EntryId.Vent, true, 1700)), Is.True);
            Stock(r, 1, 11, EconomyAction.Withdraw, ResourceType.Bandage, 1, 0, 1700);
            var revive = new RecoveryActorFacts(1, 12, 1, 2, true, true, false, false);
            Assert.That(r.Submit(ReplayInput.StartRevive(1, 12, 1, 2, 1700, new RecoveryWorldFacts(1700, revive))), Is.True);
            Assert.That(r.Submit(ReplayInput.CancelRevive(1, 12, 1700)), Is.True);
            revive = new RecoveryActorFacts(1, 13, 1, 2, true, true, false, false);
            Assert.That(r.Submit(ReplayInput.StartRevive(1, 13, 1, 2, 1700, new RecoveryWorldFacts(1700, revive))), Is.True);
            r.Submit(ReplayInput.Step(1800, new RepairWorldFacts(1800), new EconomyWorldFacts(1800), new RecoveryWorldFacts(1800, revive)));
            Assert.That(r.Authority.ReadHealth(2).Health, Is.EqualTo(1));
            Assert.That(r.Authority.ReadEconomy(1).Inventory.Count(ResourceType.Bandage), Is.Zero);
            deploy = Stock(r, 1, 14, EconomyAction.DeployTrap, ResourceType.Trap, 1, 1, 1800, EntryId.Vent);
            r.Submit(ReplayInput.Step(1850, new RepairWorldFacts(1850), new EconomyWorldFacts(1850, new EconomyActorFacts(deploy, true))));
            Assert.That(r.Submit(ReplayInput.TrapContact(1, EntryId.Vent, true, 1850)), Is.True);
            Assert.That(r.Submit(ReplayInput.TrapContact(1, EntryId.Vent, true, 1850)), Is.False);
            Assert.That(r.Authority.ReadThreats().Single().EndReason, Is.EqualTo(ThreatEndReason.Contained));
            Assert.That(r.Authority.ReadPublicEconomy().Traps[(int)EntryId.Vent], Is.False);
            RoundTrip(r, Config());
        }
        [Test]
        public void RejectedCommandsStillRetireIdsAndReplayFalseFacts()
        {
            var r = Started();
            var command = new EconomyCommand(1, 1, 1, EconomyAction.Withdraw, ResourceType.Plank, 1, 0, EntryId.Window, 0);
            Assert.That(r.Submit(ReplayInput.Economy(command, 25, new EconomyWorldFacts(25, new EconomyActorFacts(command, false)))), Is.False);
            Assert.That(r.Authority.State.CurrentTick, Is.EqualTo(25));
            Assert.That(r.Submit(ReplayInput.Economy(command, 25, new EconomyWorldFacts(25, new EconomyActorFacts(command, true)))), Is.False);
            Stock(r, 1, 2, EconomyAction.Withdraw, ResourceType.Plank, 1, 0, 25);
            Assert.That(r.Authority.ReadEconomy(1).Inventory.Count(ResourceType.Plank), Is.EqualTo(1));
            RoundTrip(r, Config());
        }
        [Test]
        public void RecordingRetainsCuesBeyondRingAndDoesNotConsumePrivateResults()
        {
            var r = Started();
            r.Submit(ReplayInput.PublishLamp("fixture-lamp", EntryId.Window, 0));
            for (var i = 0; i < 140; i++)
            {
                var tick = i * 50L;
                Assert.That(r.Submit(ReplayInput.InspectLamp(1, i + 1, "fixture-lamp", tick, Reach(tick, 1, EntryId.Window))), Is.True);
                r.Submit(ReplayInput.Step(tick + 50, Reach(tick + 50, 1, EntryId.Window)));
            }
            var trace = r.Capture();
            Assert.That(trace.Frames.SelectMany(f => f.Cues).Count(), Is.EqualTo(140));
            Assert.That(r.Authority.ReadTrace(1).Length, Is.EqualTo(128));
            Assert.That(r.Authority.DrainInspectionResults(1).Length, Is.EqualTo(140));
            Assert.That(r.Authority.DrainInspectionResults(2), Is.Empty);
            Assert.Throws<NotSupportedException>(() => ((System.Collections.Generic.IList<ReplayInput>)trace.Inputs).Clear());
            RoundTrip(r, Config());
        }
        [Test]
        public void RosterExpiryHostExitAndExplicitResolutionAreRecorded()
        {
            var r = Started();
            r.Submit(ReplayInput.Roster(new RosterDecision(1, RosterDecisionKind.Reserve, 3, 1, new SafeReturnPoint("safe", 1, 2, 3)), 0));
            r.Submit(ReplayInput.Roster(new RosterDecision(2, RosterDecisionKind.Expire, 3, 1), 0));
            Assert.That(r.Authority.EligiblePlayers, Is.EqualTo(2));
            Assert.That(r.Submit(ReplayInput.ScriptBreaker(EntryId.Window, 0)), Is.True);
            Assert.That(r.Submit(ReplayInput.ContainBreaker(1, true, 1275)), Is.False);
            r.Submit(ReplayInput.Step(9000));
            Assert.That(r.Submit(ReplayInput.Resolve(9000)), Is.True);
            r.Submit(ReplayInput.Roster(new RosterDecision(3, RosterDecisionKind.HostExited, reason: "HostExited"), 9000));
            Assert.That(r.Authority.State.Outcome, Is.EqualTo(NightOutcome.Interrupted));
            RoundTrip(r, Config());
            var interrupted = Started();
            Assert.That(interrupted.Submit(ReplayInput.Interrupt(0)), Is.True);
            RoundTrip(interrupted, Config());
        }

        [Test]
        public void ArchiveByteLimitNeverGrowsSinkPastLimit()
        {
            using (var stream = new MemoryStream())
            {
                Assert.Throws<ArgumentException>(() => Started().Capture().Write(stream, 32));
                Assert.That(stream.Length, Is.LessThanOrEqualTo(32));
                Assert.That(stream.CanWrite, Is.True);
            }
        }

        [Test]
        public void RejectsVersionAndUnversionedRuleValueChanges()
        {
            var trace = Started().Capture();
            var error = Assert.Throws<ArgumentException>(() => RunReplay.Replay(trace, Config(phaseVersion: "new-content")));
            Assert.That(error.Message, Does.Contain("content"));
            Assert.Throws<ArgumentException>(() => RunReplay.Replay(trace, Config(repairSeconds: 7)));
            using (var stream = new MemoryStream())
            {
                trace.Write(stream); stream.Position = 0;
                Assert.Throws<ArgumentException>(() => RunReplay.Read(stream, Config(phaseVersion: "new-content")));
            }
        }
        [TestCase(true, 2)] [TestCase(false, 1)]
        public void EqualTickRepairFactsKeepRepairBeforeStrikeOrdering(bool includeFacts, int segments)
        {
            var run = Started();
            Stock(run, 1, 1, EconomyAction.Withdraw, ResourceType.Plank, 1, 0, 0);
            run.Submit(ReplayInput.Admit(ThreatCategory.Breaker, EntryId.Window, 0));
            run.Submit(ReplayInput.RemoveEntrySegment(EntryId.Window, 975));
            Assert.That(run.Submit(ReplayInput.StartRepair(1, 2, EntryId.Window, 975, Reach(975, 1, EntryId.Window))), Is.True);
            run.Submit(includeFacts ? ReplayInput.Step(1125, Reach(1125, 1, EntryId.Window)) : ReplayInput.Step(1125));
            Assert.That(run.Authority.ReadEntry(EntryId.Window).Segments, Is.EqualTo(segments));
            Assert.That(run.Authority.ReadRepair(1).Status, Is.EqualTo(includeFacts ? ChannelStatus.Completed : ChannelStatus.Canceled));
            RoundTrip(run, Config());
        }
        [Test]
        public void TwoHundredSeedsProduceIdenticalIndependentArchives()
        {
            using (var aggregate = new MemoryStream())
            {
                for (ulong seed = 0; seed < 200; seed++)
                {
                    byte[] expected = null;
                    for (var attempt = 0; attempt < 2; attempt++)
                    {
                        var config = Config(seed: seed);
                        var run = new RunRecording(config);
                        run.Submit(ReplayInput.Start(3, 0)); run.Submit(ReplayInput.Ready(true, 0));
                        for (long tick = 0; tick <= 6000; tick += 500)
                        { run.Submit(ReplayInput.Step(tick)); run.Submit(ReplayInput.Schedule(tick)); }
                        using (var stream = new MemoryStream())
                        {
                            run.Capture().Write(stream);
                            var bytes = stream.ToArray();
                            if (attempt == 0) { expected = bytes; aggregate.Write(bytes, 0, bytes.Length); }
                            else Assert.That(bytes, Is.EqualTo(expected), "seed " + seed);
                            stream.Position = 0;
                            Assert.That(RunReplay.Read(stream, config).Capture().Frames, Is.EqualTo(run.Capture().Frames));
                        }
                    }
                }
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    TestContext.WriteLine("Replay 200-seed archive digest: " + BitConverter.ToString(sha.ComputeHash(aggregate.ToArray())).Replace("-", ""));
            }
        }
    }
}
