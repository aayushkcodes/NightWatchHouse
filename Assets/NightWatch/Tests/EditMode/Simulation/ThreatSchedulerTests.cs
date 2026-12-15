using System;
using System.IO;
using System.Linq;
using System.Text;
using NUnit.Framework;

namespace NightWatch.Simulation.Tests
{
    public sealed class ThreatSchedulerTests
    {
        private static T Load<T>(string json, Func<Stream, T> load)
        {
            using (var s = new MemoryStream(Encoding.UTF8.GetBytes(json)))
                return load(s);
        }

        internal static RouteLedger Ledger(bool blocked = false, long travel = 250, string channel = null)
        {
            var rows = Enumerable.Range(1, 4).SelectMany(a => Enum.GetValues(typeof(EntryId)).Cast<EntryId>().Select(e => new MeasuredRoute(a, e, "fixture-start-" + a, "fixture-socket-" + e, travel, 100, blocked, 3, new string ('a', 40), channel ?? ("fixture-lane-" + a)))).ToArray();
            return new RouteLedger("fixture-map", "fixture-route-v1", "synthetic-test-only", rows);
        }

        internal static RunAuthority Run(int players = 3, int night = 3, RouteLedger ledger = null, ulong seed = 1)
        {
            var phases = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"preparationSeconds\":120,\"defenseSeconds\":360,\"resolutionSeconds\":20,\"dawnSeconds\":20,\"initialIntegrity\":100}", PhaseRules.Load);
            var actions = Load("{\"contentVersion\":\"test\",\"tickRate\":25,\"repairSeconds\":6}", ActionRules.Load);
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
            var run = new RunAuthority(phases, actions, threats, stocks, recovery, dawn, scheduling, ledger ?? Ledger(), seed, players, night);
            run.TryStartReadyRoster(players, 0);
            run.TryEndPreparation(true, 0);
            return run;
        }

        private static RepairWorldFacts Facts(long tick, int actor, EntryId target) => new RepairWorldFacts(tick, new RepairActorFacts(actor, target, true, true, false, false));
        private static bool Command(RunAuthority run, int actor, long id, EconomyAction action, ResourceType type = ResourceType.Plank, int amount = 1, int slot = 0, long tick = 0, EntryId target = EntryId.Window)
        {
            var command = new EconomyCommand(actor, id, 1, action, type, amount, slot, target, 0);
            return run.TryEconomy(command, tick, new EconomyWorldFacts(tick, new EconomyActorFacts(command, true)));
        }

        [Test]
        public void CrawlerStartsOnNightTwo()
        {
            var one = Run(night: 1);
            Assert.That(one.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0), Is.False);
            var rejected = one.DrainScheduleDecisions();
            Assert.That(rejected, Has.Length.EqualTo(1));
            Assert.That(rejected.Last().Reason, Is.EqualTo(AdmissionReason.LockedContent));
            foreach (var target in new[]
            {
                EntryId.Vent,
                EntryId.CellarHatch
            }

            )
            {
                var run = Run(night: 2);
                Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, target, 0), Is.True);
                var threat = run.ReadThreats().Single();
                Assert.That(threat.Category, Is.EqualTo(ThreatCategory.Crawler));
                Assert.That(threat.AttackTick, Is.EqualTo(1500));
                Assert.That(threat.Target, Is.EqualTo(target));
                Assert.That(run.TryStartInspection(1, 1, target, 0, Facts(0, 1, target)), Is.True);
                run.Step(50, Facts(50, 1, target));
                var result = run.DrainInspectionResults(1).Single();
                Assert.That(result.Category, Is.EqualTo(ThreatCategory.Crawler));
                Assert.That(result.ObligationId, Is.EqualTo(threat.ObligationId));
                Assert.That(run.DrainInspectionResults(2), Is.Empty);
                run.Step(1650);
                Assert.That(run.ReadThreats().Single().Stage, Is.EqualTo(ThreatStage.Indoor));
                Assert.That(run.State.Integrity, Is.EqualTo(90));
            }
        }

        [Test]
        public void OneSecondOffsetStillConflicts()
        {
            var run = Run(ledger: Ledger(channel: "single-narrow-route"));
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.True);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 25), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.ResponderConflict));
        }

        [TestCase(2, 1)]
        [TestCase(3, 2)]
        [TestCase(4, 2)]
        public void NightThreeCapsByRoster(int players, int cap)
        {
            var run = Run(players);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.True);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 25), Is.EqualTo(cap == 2));
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.FrontDoor, 50), Is.False);
            Assert.That(run.ReadThreats().Count(t => t.Stage == ThreatStage.Warning), Is.EqualTo(cap));
        }

        [Test]
        public void RejectInfeasibleRouteOrSupply()
        {
            var blocked = Run(ledger: Ledger(blocked: true));
            Assert.That(blocked.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.False);
            var blockedDecisions = blocked.DrainScheduleDecisions();
            Assert.That(blockedDecisions, Has.Length.EqualTo(1));
            Assert.That(blockedDecisions.Last().Reason, Is.EqualTo(AdmissionReason.RouteUnavailable));
            var far = Run(ledger: Ledger(travel: 2000));
            Assert.That(far.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.False);
            Assert.That(far.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.WarningBudget));
            var missing = Run(ledger: new RouteLedger("map", "v", "test", new MeasuredRoute[0]));
            Assert.That(missing.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0), Is.False);
        }

        [Test]
        public void LampInspectionHasNoHazard()
        {
            var run = Run();
            Assert.That(run.TryPublishLampTell("fixture-lamp", EntryId.Window, 0), Is.True);
            Assert.That(run.TryStartLampInspection(1, 1, "fixture-lamp", 0, Facts(0, 1, EntryId.Window)), Is.True);
            run.Step(49, Facts(49, 1, EntryId.Window));
            Assert.That(run.DrainInspectionResults(1), Is.Empty);
            run.Step(50, Facts(50, 1, EntryId.Window));
            var result = run.DrainInspectionResults(1).Single();
            Assert.That(result.Category, Is.EqualTo(ThreatCategory.ElectricalDisturbance));
            Assert.That(result.ObligationId, Is.Zero);
            Assert.That(result.LampAnchor, Is.EqualTo("fixture-lamp"));
            Assert.That(run.ReadThreats(), Is.Empty);
            Assert.That(run.DrainThreatEvents(), Is.Empty);
            Assert.That(run.State.Integrity, Is.EqualTo(100));
            Assert.That(run.DrainInspectionResults(2), Is.Empty);
        }

        [Test]
        public void LateBreachFinishesWithinResolutionBudget()
        {
            var run = Run();
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 7725), Is.True);
            run.Step(9500);
            Assert.That(run.ReadThreats().Single().Stage, Is.EqualTo(ThreatStage.Ended));
            Assert.That(run.State.Phase, Is.EqualTo(RunPhase.Dawn));
            var late = Run();
            Assert.That(late.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 7726), Is.False);
            Assert.That(late.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.ResolutionBudget));
            Assert.That(late.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 9000), Is.False);
        }

        [Test]
        public void IndoorReservationsLastUntilResolutionAndCooldown()
        {
            var run = Run(2);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.True);
            run.Step(1275);
            Assert.That(run.ReadThreats().Single().Stage, Is.EqualTo(ThreatStage.Indoor));
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 1275), Is.False);
            run.Step(1775);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 1775), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.TargetCooldown));
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.FrontDoor, 1775), Is.True);
        }

        [Test]
        public void LampNeedsPublishedAnchorAndReplacementCancelsChannel()
        {
            var run = Run();
            Assert.That(run.TryStartLampInspection(1, 1, "absent-lamp", 0, Facts(0, 1, EntryId.Window)), Is.False);
            run.TryPublishLampTell("lamp-a", EntryId.Window, 0);
            Assert.That(run.TryStartLampInspection(1, 2, "lamp-b", 0, Facts(0, 1, EntryId.Window)), Is.False);
            Assert.That(run.TryStartLampInspection(1, 3, "lamp-a", 0, Facts(0, 1, EntryId.Window)), Is.True);
            run.TryPublishLampTell("lamp-b", EntryId.Window, 1);
            run.Step(50, Facts(50, 1, EntryId.Window));
            Assert.That(run.DrainInspectionResults(1), Is.Empty);
        }

        [Test]
        public void FullUnusableInventoryDefersCounterRetrieval()
        {
            var run = Run(2);
            for (int actor = 1; actor <= 2; actor++)
            {
                Assert.That(Command(run, actor, 1, EconomyAction.Withdraw, ResourceType.Battery, 2, 0), Is.True);
                Assert.That(Command(run, actor, 2, EconomyAction.Withdraw, ResourceType.Bandage, 2, 1), Is.True);
            }

            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.SupplyUnavailable));
        }

        [Test]
        public void IndependentCrawlerTrapContactAndPlayerHitsUseExactLiveIdentity()
        {
            var run = Run(4);
            Assert.That(Command(run, 1, 1, EconomyAction.Withdraw, ResourceType.Trap), Is.True);
            Assert.That(Command(run, 1, 2, EconomyAction.DeployTrap, ResourceType.Trap, target: EntryId.Vent), Is.True);
            var deploy = new EconomyCommand(1, 2, 1, EconomyAction.DeployTrap, ResourceType.Trap, 1, 0, EntryId.Vent, 0);
            run.Step(50, new RepairWorldFacts(50), new EconomyWorldFacts(50, new EconomyActorFacts(deploy, true)));
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 50), Is.True);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 75), Is.True);
            var threats = run.ReadThreats();
            var breaker = threats[0];
            var crawler = threats[1];
            Assert.That(crawler.ObligationId, Is.GreaterThan(breaker.ObligationId));
            run.Step(1350);
            Assert.That(run.TryPlayerContact(4, crawler.ObligationId, EntryId.Window, true, 1350), Is.False);
            Assert.That(run.TryPlayerContact(4, crawler.ObligationId, EntryId.Vent, true, 1350), Is.True);
            Assert.That(run.TryPlayerContact(4, crawler.ObligationId, EntryId.Vent, true, 1350), Is.False);
            Assert.That(run.TryTrapContact(breaker.ObligationId, EntryId.Vent, true, 1350), Is.False);
            Assert.That(run.TryTrapContact(crawler.ObligationId, EntryId.Vent, false, 1350), Is.False);
            Assert.That(run.TryTrapContact(crawler.ObligationId, EntryId.Vent, true, 1350), Is.True);
            Assert.That(run.TryTrapContact(crawler.ObligationId, EntryId.Vent, true, 1350), Is.False);
            Assert.That(run.ReadThreats()[0].Stage, Is.EqualTo(ThreatStage.Indoor));
            Assert.That(run.ReadThreats()[1].EndReason, Is.EqualTo(ThreatEndReason.Contained));
            Assert.That(run.State.Integrity, Is.EqualTo(80));
        }

        [Test]
        public void ExpiredResponderKeepsObligationAndFutureAdmissionUsesActiveResponder()
        {
            var run = Run(4);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0), Is.True);
            run.ApplyRoster(new RosterDecision(1, RosterDecisionKind.Reserve, 1, 1, new SafeReturnPoint("Window", 0, 0, 0)), 0);
            run.ApplyRoster(new RosterDecision(2, RosterDecisionKind.Expire, 1, 1), 0);
            Assert.That(run.ReadThreats().Single().Stage, Is.EqualTo(ThreatStage.Warning));
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 25), Is.True);
            Assert.That(run.ReadThreats()[1].Responder, Is.EqualTo(2));
        }

        [Test]
        public void EventTargetsAreAdmissionLimitsAndNightResetKeepsLifetimeIds()
        {
            var run = Run(2, 1);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.True);
            run.Step(2900);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.FrontDoor, 2900), Is.True);
            run.Step(5800);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 5800), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.EventTargetReached));
            var id = run.ReadThreats().Last().ObligationId;
            run.Step(10000);
            Assert.That(run.Night, Is.EqualTo(2));
            run.TryStartReadyRoster(2, 10000);
            run.TryEndPreparation(true, 10000);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.CellarHatch, 10000), Is.True);
            Assert.That(run.ReadThreats().Single().ObligationId, Is.GreaterThan(id));
            Assert.That(run.TryPlayerContact(1, id, EntryId.CellarHatch, true, 10000), Is.False);
        }

        [Test]
        public void SeededPlansRepeatAndRespectCountAndWarnings()
        {
            for (ulong seed = 0; seed < 200; seed++)
            {
                var a = Run(4, 3, seed: seed);
                var b = Run(4, 3, seed: seed);
                for (long tick = 0; tick < 9000; tick += 250)
                {
                    a.Step(tick);
                    b.Step(tick);
                    a.TryScheduleThreat(tick);
                    b.TryScheduleThreat(tick);
                }

                var x = a.DrainScheduleDecisions();
                var y = b.DrainScheduleDecisions();
                Assert.That(x.Select(d => d.Target + ":" + d.Reason + ":" + d.Tick), Is.EqualTo(y.Select(d => d.Target + ":" + d.Reason + ":" + d.Tick)));
                Assert.That(x.Count(d => d.Reason == AdmissionReason.Admitted), Is.LessThanOrEqualTo(8));
                Assert.That(a.ReadThreats().All(t => t.AttackTick - t.WarningTick == 1125), Is.True);
                Assert.That(x.Length, Is.GreaterThan(0));
            }
        }

        [Test]
        public void SchedulerPumpCannotAdvancePastUnprocessedFacts()
        {
            var run = Run();
            Assert.Throws<InvalidOperationException>(() => run.TryScheduleThreat(1));
            Assert.That(run.State.CurrentTick, Is.Zero);
            run.Step(1);
            Assert.DoesNotThrow(() => run.TryScheduleThreat(1));
        }

        [Test]
        public void DamagedTargetBudgetsEveryRequiredRepair()
        {
            var run = Run(ledger: Ledger(travel: 400));
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.WarningBudget));
        }

        [Test]
        public void SeedZeroHasPinnedTargetsAndAttemptTimes()
        {
            var run = Run(seed: 0);
            run.TryScheduleThreat(0);
            run.Step(849);
            run.TryScheduleThreat(849);
            var first = run.DrainScheduleDecisions();
            Assert.That(first, Has.Length.EqualTo(1));
            Assert.That(first[0].Target, Is.EqualTo(EntryId.CellarHatch));
            run.Step(850);
            run.TryScheduleThreat(850);
            var next = run.DrainScheduleDecisions();
            Assert.That(next, Has.Length.EqualTo(1));
            Assert.That(next[0].Tick, Is.EqualTo(850));
            Assert.That(next[0].Target, Is.EqualTo(EntryId.CellarHatch));
        }

        [Test]
        public void MissingStockCannotBeBorrowedFromReservedOrUnassignedInventory()
        {
            var rows = Ledger().Rows.Where(r => r.Actor == 2).ToArray();
            var run = Run(3, ledger: new RouteLedger("fixture-map", "v1", "synthetic-only", rows));
            Assert.That(Command(run, 1, 1, EconomyAction.Withdraw, ResourceType.Trap, 2), Is.True);
            Assert.That(Command(run, 3, 1, EconomyAction.Withdraw, ResourceType.Trap, 2), Is.True);
            run.ApplyRoster(new RosterDecision(1, RosterDecisionKind.Reserve, 1, 1, new SafeReturnPoint("Window", 0, 0, 0)), 0);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.SupplyUnavailable));
        }

        [Test]
        public void BusyResponderCannotDoubleBookInspectionOrRepairChannel()
        {
            var rows = Ledger().Rows.Where(r => r.Actor == 1).ToArray();
            var run = Run(3, ledger: new RouteLedger("fixture-map", "v1", "synthetic-only", rows));
            run.TryPublishLampTell("lamp-a", EntryId.Window, 0);
            Assert.That(run.TryStartLampInspection(1, 1, "lamp-a", 0, Facts(0, 1, EntryId.Window)), Is.True);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.ResponderConflict));
        }

        [Test]
        public void BlockedAndUnsampledRoutesRemainUnavailableAndLedgerIsDetached()
        {
            var row = new MeasuredRoute(1, EntryId.Window, "worst-supported-start", "window-trap-socket", 250, 100, false, 0, new string ('b', 40), "lane");
            var rows = new[]
            {
                row
            };
            var ledger = new RouteLedger("map-v1", "routes-v1", "test-fixture", rows);
            rows[0] = null;
            Assert.That(ledger.Rows[0], Is.SameAs(row));
            var run = Run(ledger: ledger);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.False);
            Assert.That(run.DrainScheduleDecisions().Last().Reason, Is.EqualTo(AdmissionReason.RouteUnavailable));
            Assert.Throws<ArgumentException>(() => new RouteLedger("", "v1", "test", new MeasuredRoute[0]));
            Assert.Throws<ArgumentException>(() => new RouteLedger("map", "v1", "test", new[] { row, row }));
        }

        [Test]
        public void TerminalEndsAllObligationsOnceAndNoLampCueSurvives()
        {
            var run = Run(4);
            run.TryPublishLampTell("lamp-a", EntryId.Window, 0);
            run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0);
            run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0);
            Assert.That(run.Interrupt(1), Is.True);
            Assert.That(run.Interrupt(1), Is.False);
            run.Step(9000);
            Assert.That(run.ReadThreats().All(t => t.EndReason == ThreatEndReason.RunEnded), Is.True);
            Assert.That(run.DrainThreatEvents().Count(e => e.Kind == ThreatEventKind.Ended), Is.EqualTo(2));
            Assert.That(run.ReadLampAnchor(), Is.Null);
            Assert.That(run.DrainTerminalResults(), Has.Length.EqualTo(1));
        }

        [Test]
        public void TiedRepairCompletesBeforeAllScheduledStrikesAndInspectionIsIndependent()
        {
            var run = Run(4);
            Command(run, 1, 1, EconomyAction.Withdraw);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Breaker, EntryId.Window, 0), Is.True);
            Assert.That(run.TryAdmitThreat(ThreatCategory.Crawler, EntryId.Vent, 0), Is.True);
            run.TryRemoveEntrySegment(EntryId.Window, 0);
            Assert.That(run.TryStartRepair(1, 2, EntryId.Window, 975, Facts(975, 1, EntryId.Window)), Is.True);
            Assert.That(run.TryStartInspection(2, 1, EntryId.Vent, 975, Facts(975, 2, EntryId.Vent)), Is.True);
            var facts = new RepairWorldFacts(1025, new RepairActorFacts(1, EntryId.Window, true, true, false, false), new RepairActorFacts(2, EntryId.Vent, true, true, false, false));
            run.Step(1025, facts);
            Assert.That(run.DrainInspectionResults(2).Single().Category, Is.EqualTo(ThreatCategory.Crawler));
            run.Step(1125, Facts(1125, 1, EntryId.Window));
            run.TryScheduleThreat(1125);
            Assert.That(run.ReadEntry(EntryId.Window).Segments, Is.EqualTo(2));
            Assert.That(run.ReadThreats().Take(2).All(t => t.Strikes == 1), Is.True);
            Assert.That(run.ReadEconomy(1).Inventory.Count(ResourceType.Plank), Is.Zero);
        }
    }
}
