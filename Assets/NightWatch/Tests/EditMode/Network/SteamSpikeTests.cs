using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Fixtures;
using NightWatch.Network.Roster;
using NightWatch.Network.Replication;
using NUnit.Framework;

namespace NightWatch.Tests.EditMode.Network
{
    public sealed class SteamSpikeTests
    {
        private sealed class Clock : IMonotonicClock { public double Now; public double Seconds => Now; }
        private Clock clock;
        private RosterService roster;
        private FakeRunAuthority authority;
        private HostCommandGateway gateway;
        private static readonly Guid Run = Guid.Parse("11111111-2222-3333-4444-555555555555");
        [SetUp] public void Setup()
        {
            clock = new Clock(); roster = new RosterService(10, clock);
            authority = new FakeRunAuthority(Run, 0); gateway = new HostCommandGateway(authority, roster, Run, 0);
        }
        private void Join(ulong id) { Assert.That(roster.Join(id, out var reason), Is.True, reason); gateway.ApplyRoster(id, true); gateway.SetHostPosition(id, new WorldVector(1, 0, 0)); }
        private void StartPair() { Join(10); Join(20); roster.SetReady(10, true); roster.SetReady(20, true); Assert.That(roster.Start(), Is.True); }
        private CommandEnvelope Command(long sequence = 1, int version = 1, Guid? run = null, long epoch = 0,
            string action = "Interact", LocationId? target = null, Dictionary<string, string> args = null) =>
            new CommandEnvelope(version, run ?? Run, epoch, sequence, action, target ?? InitialAnchors.FrontDoor, args ?? new Dictionary<string, string>());
        private void Step(long tick) => authority.Step(tick, new WorldFacts(tick, Array.Empty<PoseFact>(), Array.Empty<ReachFact>(), Array.Empty<ContactFact>()));
        [Test] public void StartRequiresTwoThroughFourAllReady()
        {
            Join(10); roster.SetReady(10, true); Assert.That(roster.Start(), Is.False);
            Join(20); Assert.That(roster.Start(), Is.False); roster.SetReady(20, true); Assert.That(roster.Start(), Is.True);
            Assert.That(roster.SetReady(20, false), Is.False); Assert.That(roster.Start(), Is.False);
        }
        [Test] public void FifthAndDuplicateRejectedWithoutConsumingSlot()
        {
            Join(10); Join(20); Join(30); Join(40);
            Assert.That(roster.Join(50, out var reason), Is.False); Assert.That(reason, Does.Contain("full"));
            Assert.That(roster.Join(20, out _), Is.False); Assert.That(roster.Slots.Count, Is.EqualTo(4));
        }
        [Test] public void FourCanStartOnlyWhenFourthReady()
        {
            foreach (ulong id in new ulong[] { 10, 20, 30, 40 }) { Join(id); if (id != 40) roster.SetReady(id, true); }
            Assert.That(roster.Start(), Is.False); roster.SetReady(40, true); Assert.That(roster.Start(), Is.True);
        }
        [Test] public void PregameDisconnectReleasesSlotAndDoesNotSpendBudget()
        { Join(10); Join(20); roster.Disconnect(20); clock.Now = 100; Assert.That(roster.GraceRemaining, Is.EqualTo(60)); Join(30); Assert.That(roster.Slots.Count, Is.EqualTo(2)); }
        [TestCase(30, true)] [TestCase(59.999, true)] [TestCase(60, false)] [TestCase(65, false)]
        public void RejoinUsesMonotonicReservationDeadline(double seconds, bool allowed)
        { StartPair(); roster.Disconnect(20); clock.Now = seconds; Assert.That(roster.Join(20, out _), Is.EqualTo(allowed)); }
        [Test] public void HealthyTimeDoesNotReplenishBudget()
        {
            StartPair(); roster.Disconnect(20); clock.Now = 30; Assert.That(roster.Join(20, out _), Is.True);
            clock.Now = 200; Assert.That(roster.GraceRemaining, Is.EqualTo(30));
            roster.Disconnect(20); clock.Now = 231; Assert.That(roster.GraceRemaining, Is.Zero);
            Assert.That(roster.Join(20, out _), Is.True);
        }
        [Test] public void ConcurrentDisconnectsShareWallTimeRatherThanSpendTwice()
        {
            Join(10); Join(20); Join(30); foreach (ulong id in new ulong[] { 10, 20, 30 }) roster.SetReady(id, true); roster.Start();
            roster.Disconnect(20); clock.Now = 10; roster.Disconnect(30); clock.Now = 30;
            Assert.That(roster.GraceRemaining, Is.EqualTo(30)); Assert.That(roster.Join(20, out _), Is.True);
            clock.Now = 60; Assert.That(roster.Join(30, out _), Is.True); Assert.That(roster.IsConnected(20), Is.True);
        }
        [Test] public void InterruptedRunRejectsReconnectAfterLeaseExpires()
        {
            StartPair(); roster.Disconnect(20); clock.Now = 60; roster.Tick();
            Assert.That(roster.Join(20, out _), Is.False); Assert.That(roster.Join(30, out _), Is.False);
        }
        [Test] public void PauseBelowTwoAndResumeWithSameReservedIdentity()
        { StartPair(); Assert.That(roster.Paused, Is.False); roster.Disconnect(20); Assert.That(roster.Paused, Is.True); clock.Now = 30; roster.Join(20, out _); Assert.That(roster.Paused, Is.False); }
        [Test] public void OriginalHostNeverChangesAndExitEndsSession()
        { StartPair(); roster.Disconnect(10); Assert.That(roster.Host, Is.EqualTo(10)); Assert.That(roster.EndReason, Does.Contain("Host exited")); Assert.That(roster.Join(10, out _), Is.False); Assert.That(gateway.Admit(20, Command()), Is.Not.EqualTo("Admitted")); }
        [Test] public void BackwardClockRejected()
        { StartPair(); clock.Now = 1; roster.Tick(); clock.Now = 0; Assert.Throws<InvalidOperationException>(() => roster.Tick()); }
        [Test] public void HostBindsIdentityAndSharesOrderWithRoster()
        {
            StartPair(); Assert.That(gateway.Admit(20, Command()), Is.EqualTo("Admitted")); Step(1);
            Assert.That(authority.AppliedIntents.Single().Player, Is.EqualTo(HostCommandGateway.Player(20)));
            Assert.That(authority.AppliedIntents.Single().AuthorityOrder, Is.EqualTo(3));
            Assert.That(authority.DrainEvents().Select(x => x.Sequence), Is.EqualTo(new long[] { 1, 2, 3 }));
        }
        [Test] public void DuplicateBeforeAfterTickAndAfterReconnectIsAppliedOnce()
        {
            StartPair(); gateway.Admit(20, Command()); long order = gateway.LastOrder;
            Assert.That(gateway.Admit(20, Command()), Does.StartWith("Duplicate")); Assert.That(gateway.LastOrder, Is.EqualTo(order)); Step(1);
            Assert.That(gateway.Admit(20, Command()), Does.StartWith("Duplicate"));
            roster.Disconnect(20); gateway.ApplyRoster(20, false); clock.Now = 30; roster.Join(20, out _); gateway.ApplyRoster(20, true);
            Assert.That(gateway.NextSequence(20), Is.EqualTo(2)); Assert.That(gateway.Admit(20, Command()), Does.StartWith("Duplicate"));
            Assert.That(gateway.Admit(20, Command(2)), Is.EqualTo("Admitted")); Step(2);
            Assert.That(authority.AppliedIntents.Count, Is.EqualTo(2)); Assert.That(gateway.LastOrder, Is.EqualTo(6));
        }
        [Test] public void GapDoesNotPoisonMissingSequenceAndPlayersAreIndependent()
        {
            StartPair(); Assert.That(gateway.Admit(20, Command(2)), Does.StartWith("Sequence gap"));
            Assert.That(gateway.Admit(10, Command()), Is.EqualTo("Admitted")); Assert.That(gateway.Admit(20, Command()), Is.EqualTo("Admitted")); Step(1);
            Assert.That(authority.AppliedIntents.Count, Is.EqualTo(2));
        }
        [TestCase(2, false, 0)] [TestCase(1, true, 0)] [TestCase(1, false, 1)]
        public void WrongStreamsCannotConsumeOrder(int version, bool wrongRun, long epoch)
        {
            StartPair(); Assert.That(gateway.Admit(20, Command(version: version, run: wrongRun ? Guid.NewGuid() : Run, epoch: epoch)), Does.StartWith("Wrong"));
            Assert.That(gateway.LastOrder, Is.EqualTo(2)); Assert.That(gateway.Admit(20, Command()), Is.EqualTo("Admitted"));
        }
        [Test] public void HostRangeRejectsAndLegitimateRetryWorks()
        {
            StartPair(); gateway.SetHostPosition(20, new WorldVector(10, 0, 0)); Assert.That(gateway.Admit(20, Command()), Does.StartWith("Outside"));
            gateway.SetHostPosition(20, new WorldVector(2, 0, 0)); Assert.That(gateway.Admit(20, Command()), Is.EqualTo("Admitted"));
        }
        [Test] public void RejoinCannotResetHostPositionToSpawnAndBypassRange()
        {
            StartPair(); gateway.SetHostPosition(20, new WorldVector(10, 0, 0)); roster.Disconnect(20); gateway.ApplyRoster(20, false);
            clock.Now = 30; Assert.That(roster.Join(20, out _), Is.True); gateway.ApplyRoster(20, true);
            gateway.SetInitialHostPosition(20, new WorldVector(1, 0, 0));
            Assert.That(gateway.Admit(20, Command()), Does.StartWith("Outside"));
            gateway.SetHostPosition(20, new WorldVector(1, 0, 0)); Assert.That(gateway.Admit(20, Command()), Is.EqualTo("Admitted"));
        }
        [Test] public void UnknownActionTargetArgumentsAndDisconnectedSendersDenied()
        {
            StartPair(); Assert.That(gateway.Admit(99, Command()), Does.Contain("not connected"));
            Assert.That(gateway.Admit(20, Command(action: "Repair")), Does.StartWith("Unknown"));
            Assert.That(gateway.Admit(20, Command(target: InitialAnchors.Window)), Does.StartWith("Unknown"));
            Assert.That(gateway.Admit(20, Command(args: new Dictionary<string, string> { ["steamId"] = "10" })), Does.StartWith("Unknown"));
            roster.Disconnect(20); Assert.That(gateway.Admit(10, Command()), Does.Contain("paused")); Assert.That(gateway.LastOrder, Is.EqualTo(2));
        }
        [Test] public void InteractionCannotStartBeforeAllReady()
        { Join(10); Join(20); Assert.That(gateway.Admit(20, Command()), Does.Contain("inactive")); }
        [Test] public void FullSnapshotCodecPreservesEveryFieldAndRecipientPrivacy()
        {
            var alice = HostCommandGateway.Player(10); var bob = HostCommandGateway.Player(20);
            var frame = new FixtureFrame(1, "Fixture.Test", 80, 91,
                new[] { new EntryState(InitialAnchors.FrontDoor, 12, "closed") }, new[] { new ItemStack("shared", 2) },
                new[] { new ThreatStatus(new ObligationId("one"), InitialAnchors.Window, "test", "seen", 100) },
                new Dictionary<PlayerId, PlayerView> { [alice] = new PlayerView(alice, new[] { new ItemStack("private-a", 3) }, 0.5f, true, "result-a"),
                    [bob] = new PlayerView(bob, new[] { new ItemStack("private-b", 4) }, 0.25f, false, "result-b") }, Array.Empty<FixtureCue>());
            var fake = new FakeRunAuthority(Run, 0, new[] { frame });
            fake.Step(1, new WorldFacts(1, Array.Empty<PoseFact>(), Array.Empty<ReachFact>(), Array.Empty<ContactFact>()));
            var packet = new SpikePacket { Kind = SpikeMessage.Snapshot, Snapshot = fake.ReadSnapshot(alice), NextSequence = 7, Started = true, Grace = 30 };
            var s = SpikeWire.Decode(SpikeWire.Encode(packet)).Snapshot;
            Assert.That(s.RunId, Is.EqualTo(Run)); Assert.That(s.Revision, Is.EqualTo(1)); Assert.That(s.SimulationTick, Is.EqualTo(1));
            Assert.That(s.Phase, Is.EqualTo("Fixture.Test")); Assert.That(s.DeadlineTick, Is.EqualTo(80)); Assert.That(s.Integrity, Is.EqualTo(91));
            Assert.That(s.Entries.Single().Status, Is.EqualTo("closed")); Assert.That(s.Stash.Single().Count, Is.EqualTo(2));
            Assert.That(s.Threats.Single().DeadlineTick, Is.EqualTo(100)); Assert.That(s.Private.Player, Is.EqualTo(alice));
            Assert.That(s.Private.Inventory.Single().Item, Is.EqualTo("private-a")); Assert.That(s.Private.Battery, Is.EqualTo(0.5f)); Assert.That(s.Private.FlashlightOn, Is.True);
            Assert.That(s.Private.PrivateResult, Is.EqualTo("result-a"));
            var replica = new SpikeRunClient(bob, _ => { }); Assert.That(replica.Apply(s), Is.False);
        }
        [Test] public void WireCommandAndEventRoundTripAndRejectTrailingTruncatedOversize()
        {
            var bytes = SpikeWire.Encode(new SpikePacket { Kind = SpikeMessage.Command, Command = Command(3) });
            Assert.That(SpikeWire.Decode(bytes).Command.Sequence, Is.EqualTo(3));
            Assert.Throws<InvalidDataException>(() => SpikeWire.Decode(bytes.Concat(new byte[] { 0 }).ToArray()));
            Assert.Throws<EndOfStreamException>(() => SpikeWire.Decode(bytes.Take(9).ToArray()));
            Assert.Throws<InvalidDataException>(() => SpikeWire.Decode(new byte[SpikeWire.MaxBytes + 1]));
            var e = new RunEvent(1, Run, 0, 7, 12, "Fixture.IntentAccepted", InitialAnchors.FrontDoor, 9);
            var decoded = SpikeWire.Decode(SpikeWire.Encode(new SpikePacket { Kind = SpikeMessage.Event, Event = e })).Event;
            Assert.That(decoded.Sequence, Is.EqualTo(7)); Assert.That(decoded.AuthorityOrder, Is.EqualTo(9)); Assert.That(decoded.Target, Is.EqualTo(e.Target));
        }
        [Test] public void ReplicaRequiresSnapshotThenOrderedEventsAndRejectsStaleStream()
        {
            Join(10); Step(1); var c = new SpikeRunClient(HostCommandGateway.Player(10), _ => { });
            var s = authority.ReadSnapshot(HostCommandGateway.Player(10)); Assert.That(c.Apply(s), Is.True);
            int delivered = 0; var token = c.Subscribe(_ => delivered++);
            RunEvent Event(long seq, Guid? run = null) => new RunEvent(1, run ?? Run, 0, seq, 1, "Fixture.Cue", default, null);
            Assert.That(c.Deliver(Event(1)), Is.False); Assert.Throws<InvalidOperationException>(() => c.Deliver(Event(3)));
            Assert.That(c.Deliver(Event(2, Guid.NewGuid())), Is.False); Assert.That(c.Deliver(Event(2)), Is.True);
            Assert.That(c.Apply(s), Is.False); token.Dispose(); c.Deliver(Event(3)); Assert.That(delivered, Is.EqualTo(1));
        }
    }
}
