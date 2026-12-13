using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Fixtures;
using NUnit.Framework;
namespace NightWatch.Tests.EditMode.Fixtures
{
    public sealed class CommandOrderingTests
    {
        private static readonly Guid Run = new Guid("12345678-1234-1234-1234-123456789abc");
        private static readonly PlayerId Alice = new PlayerId("alice");
        private static readonly PlayerId Bob = new PlayerId("bob");
        private static CommandEnvelope Command(long sequence, int version = ContractVersion.Current,
            Guid? run = null, long epoch = 0) => new CommandEnvelope(version, run ?? Run, epoch,
                sequence, "Fixture.Ping", InitialAnchors.Window, new Dictionary<string, string>());
        private static WorldFacts Facts(long tick) => new WorldFacts(tick,
            Array.Empty<PoseFact>(), Array.Empty<ReachFact>(), Array.Empty<ContactFact>());
        private static AcceptedIntent Intent(PlayerId player, long sequence, long order) =>
            new AcceptedIntent(player, order, Command(sequence));
        [Test]
        public void DuplicateBeforeAndAfterStepIsAppliedExactlyOnce()
        {
            IRunAuthority authority = new FakeRunAuthority(Run, 0);
            authority.Enqueue(Intent(Alice, 1, 1));
            authority.Enqueue(Intent(Alice, 1, 2));
            authority.Step(1, Facts(1));
            authority.Enqueue(Intent(Alice, 1, 2));
            authority.Step(2, Facts(2));
            Assert.That(((FakeRunAuthority)authority).AppliedIntents.Count, Is.EqualTo(1));
            Assert.That(authority.DrainEvents().Count, Is.EqualTo(1));
            Assert.That(authority.DrainEvents(), Is.Empty);
        }
        [Test]
        public void ClientSequenceGapRejectsWithoutPoisoningRetry()
        {
            var authority = new FakeRunAuthority(Run, 0);
            Assert.Throws<InvalidOperationException>(() => authority.Enqueue(Intent(Alice, 2, 1)));
            Assert.That(authority.LastAdmissionOrder, Is.Zero);
            authority.Enqueue(Intent(Alice, 1, 1));
            authority.Enqueue(Intent(Alice, 2, 2));
            authority.Step(1, Facts(1));
            Assert.That(authority.AppliedIntents.Select(i => i.Command.Sequence), Is.EqualTo(new long[] { 1, 2 }));
        }
        [Test]
        public void GlobalOrderGapAndReversalRejectWithoutConsumingClientSequence()
        {
            var authority = new FakeRunAuthority(Run, 0);
            Assert.Throws<InvalidOperationException>(() => authority.Enqueue(Intent(Alice, 1, 2)));
            authority.Enqueue(Intent(Alice, 1, 1));
            Assert.Throws<InvalidOperationException>(() => authority.Enqueue(Intent(Bob, 1, 1)));
            authority.Enqueue(Intent(Bob, 1, 2));
            authority.Step(1, Facts(1));
            Assert.That(authority.AppliedIntents.Select(i => i.Player), Is.EqualTo(new[] { Alice, Bob }));
        }
        [Test]
        public void IndependentPlayersMayUseSameSequenceInHostOrder()
        {
            var authority = new FakeRunAuthority(Run, 0);
            authority.Enqueue(Intent(Bob, 1, 1));
            authority.Enqueue(Intent(Alice, 1, 2));
            authority.Enqueue(Intent(Bob, 2, 3));
            authority.Step(1, Facts(1));
            Assert.That(authority.AppliedIntents.Select(i => i.AuthorityOrder), Is.EqualTo(new long[] { 1, 2, 3 }));
        }
        [TestCase(2, false, 0)]
        [TestCase(1, true, 0)]
        [TestCase(1, false, 1)]
        public void WrongVersionRunOrEpochCannotMutateOrConsumeOrder(int version, bool wrongRun, long epoch)
        {
            var authority = new FakeRunAuthority(Run, 0);
            var command = Command(1, version, wrongRun ? new Guid("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa") : Run, epoch);
            Assert.Throws<ArgumentException>(() => authority.Enqueue(new AcceptedIntent(Alice, 1, command)));
            Assert.That(authority.LastAdmissionOrder, Is.Zero);
            authority.Enqueue(Intent(Alice, 1, 1));
            authority.Step(1, Facts(1));
            Assert.That(authority.AppliedIntents.Count, Is.EqualTo(1));
        }
        [Test]
        public void RosterAndCommandsShareOrderAndReconnectDoesNotResetSequence()
        {
            var authority = new FakeRunAuthority(Run, 0);
            authority.ApplyRoster(new RosterEvent(1, Run, 0, 1, Alice, true));
            authority.Enqueue(Intent(Alice, 1, 2));
            authority.ApplyRoster(new RosterEvent(1, Run, 0, 3, Alice, false));
            authority.ApplyRoster(new RosterEvent(1, Run, 0, 4, Alice, true));
            authority.Enqueue(Intent(Alice, 1, 5)); // retry remains duplicate after reconnect
            authority.Enqueue(Intent(Alice, 2, 5));
            authority.Step(1, Facts(1));
            Assert.That(authority.DrainEvents().Select(e => e.AuthorityOrder), Is.EqualTo(new long?[] { 1, 2, 3, 4, 5 }));
            Assert.That(authority.ReadSnapshot(Alice).Roster.Single().Connected, Is.True);
            Assert.That(authority.AppliedIntents.Count, Is.EqualTo(2));
        }
        [Test]
        public void StaleRosterEpochAndOrderGapLeaveRosterUntouched()
        {
            var authority = new FakeRunAuthority(Run, 0);
            Assert.Throws<ArgumentException>(() => authority.ApplyRoster(new RosterEvent(1, Run, 1, 1, Alice, true)));
            Assert.Throws<InvalidOperationException>(() => authority.ApplyRoster(new RosterEvent(1, Run, 0, 2, Alice, true)));
            authority.Step(1, Facts(1));
            Assert.That(authority.ReadSnapshot(Alice).Roster, Is.Empty);
            Assert.That(authority.LastAdmissionOrder, Is.Zero);
        }
        [Test]
        public void InvalidTickAndFactsDoNotConsumePendingWork()
        {
            var authority = new FakeRunAuthority(Run, 0);
            authority.Enqueue(Intent(Alice, 1, 1));
            Assert.Throws<InvalidOperationException>(() => authority.Step(2, Facts(2)));
            Assert.Throws<ArgumentException>(() => authority.Step(1, Facts(2)));
            Assert.That(authority.ReadSnapshot(Alice).Revision, Is.Zero);
            authority.Step(1, Facts(1));
            Assert.Throws<InvalidOperationException>(() => authority.Step(1, Facts(1)));
            Assert.That(authority.AppliedIntents.Count, Is.EqualTo(1));
        }
        [Test]
        public void SharedDispatcherFansOutOnceAndSubscriptionCanBeDisposed()
        {
            var authority = new FakeRunAuthority(Run, 0);
            var session = new FixtureSession(authority);
            IRunClient alice = session.CreateClient(Alice), bob = session.CreateClient(Bob);
            var a = new List<RunEvent>(); var b = new List<RunEvent>();
            var subscription = alice.Subscribe(a.Add);
            using (bob.Subscribe(b.Add))
            {
                alice.SendAction(Command(1)); alice.SendAction(Command(1));
                session.Step(1, Facts(1));
                subscription.Dispose(); subscription.Dispose();
                bob.SendAction(Command(1));
                session.Step(2, Facts(2));
            }
            Assert.That(a.Count, Is.EqualTo(1));
            Assert.That(b.Select(e => e.Sequence), Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(authority.DrainEvents(), Is.Empty);
            Assert.That(alice.ReadSnapshot().LastEventSequence, Is.EqualTo(2));
        }
        [Test]
        public void ClientSurfaceRejectsGapsAndAllowsMissingCommandThenRetry()
        {
            var session = new FixtureSession(new FakeRunAuthority(Run, 0));
            IRunClient client = session.CreateClient(Alice);
            Assert.Throws<InvalidOperationException>(() => client.SendAction(Command(2)));
            client.SendAction(Command(1)); client.SendAction(Command(2));
            session.Step(1, Facts(1));
            Assert.That(session.Authority.AppliedIntents.Count, Is.EqualTo(2));
        }
        [Test]
        public void ScriptedViewsAreDeterministicMonotonicAndRecipientFiltered()
        {
            var view = new PlayerView(Alice, new[] { new ItemStack("Fixture.Item", 2) }, 7, false, "Fixture.Private");
            var frame = new FixtureFrame(1, "Fixture.Warning", 10, 42,
                new[] { new EntryState(InitialAnchors.Window, 2, "Fixture.Entry") },
                new[] { new ItemStack("Fixture.Shared", 3) },
                new[] { new ThreatStatus(new ObligationId("fixture-1"), InitialAnchors.Window, "Fixture.Category", "Fixture.Status", 10) },
                new Dictionary<PlayerId, PlayerView> { [Alice] = view },
                new[] { new FixtureCue("Fixture.Cue", InitialAnchors.Window) });
            var first = new FakeRunAuthority(Run, 0, new[] { frame });
            var replay = new FakeRunAuthority(Run, 0, new[] { frame });
            foreach (var authority in new[] { first, replay })
            {
                authority.Enqueue(Intent(Alice, 1, 1)); authority.Step(1, Facts(1));
            }
            var old = first.ReadSnapshot(Alice);
            Assert.That(old.Phase, Is.EqualTo("Fixture.Warning"));
            Assert.That(old.Integrity, Is.EqualTo(42));
            Assert.That(old.Entries.Single().Location, Is.EqualTo(InitialAnchors.Window));
            Assert.That(old.Stash.Single().Count, Is.EqualTo(3));
            Assert.That(old.Threats.Single().Obligation.Value, Is.EqualTo("fixture-1"));
            Assert.That(old.Private.Player, Is.EqualTo(Alice));
            Assert.That(first.ReadSnapshot(Bob).Private, Is.Null);
            Assert.That(first.DrainEvents().Select(e => e.Kind), Is.EqualTo(replay.DrainEvents().Select(e => e.Kind)));
            first.Step(2, Facts(2));
            var next = first.ReadSnapshot(Alice);
            Assert.That(next.Revision, Is.GreaterThan(old.Revision));
            Assert.That(next.SimulationTick, Is.GreaterThan(old.SimulationTick));
            Assert.That(next.LastEventSequence, Is.EqualTo(2));
            Assert.That(old.Revision, Is.EqualTo(1)); // old view does not mutate
            Assert.That(first.DrainEvents(), Is.Empty); // scripted cue fires once
        }
    }
}
