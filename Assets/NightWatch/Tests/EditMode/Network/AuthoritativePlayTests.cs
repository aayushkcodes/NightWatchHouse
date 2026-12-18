using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Fixtures;
using NightWatch.Network.Replication;
using NightWatch.Network.Roster;
using NUnit.Framework;

namespace NightWatch.Tests.EditMode.Network
{
    public sealed class AuthoritativePlayTests
    {
        private static readonly Guid Run = new Guid("7528422e-f787-40ce-8cfc-abcc9694d658");
        private static readonly LocationId Stash = InitialAnchors.BasementStash;
        private static readonly PlayerId Alice = HostCommandGateway.Player(10);
        private static readonly PlayerId Bob = HostCommandGateway.Player(20);
        private SimulatedPlayTransport link;
        private PlayHost host;
        private Scenario authority;
        private Dictionary<ulong, PlayClient> clients;
        private Dictionary<ulong, List<ActionFeedback>> feedback;
        private bool dropCue, dropFirstHostSnapshot, dropNextSync, muteCues;
        private bool authorityFeedbackPublishedDuringStep;
        private int syncRequests;
        private bool inReach, visible, inBounds;

        [SetUp]
        public void SetUp()
        {
            link = new SimulatedPlayTransport();
            dropCue = dropFirstHostSnapshot = dropNextSync = muteCues = authorityFeedbackPublishedDuringStep = false;
            syncRequests = 0;
            authority = new Scenario();
            clients = new Dictionary<ulong, PlayClient>();
            feedback = new Dictionary<ulong, List<ActionFeedback>>();
            inReach = visible = inBounds = true;
            host = new PlayHost(10, link, authority, Run, 2, Emit,
                _ => default, point => inBounds && Math.Abs(point.X) <= 1,
                (tick, poses) => new WorldFacts(tick, poses,
                    poses.Select(p => new ReachFact(p.Player, Stash, inReach, visible)).ToArray(), Array.Empty<ContactFact>()),
                (player, command) => command.Target.Equals(Stash) &&
                    (command.Action == "Take" || command.Action == "Hold") && command.Args.Count == 0);
            authority.Report = host.ReportAction;
        }

        [Test]
        public void ContestedLastItemIsAdmittedInHostArrivalOrderAt150MillisecondsRtt()
        {
            StartPair();
            double sent = link.Seconds;
            Send(2, Cmd(1));
            Send(1, Cmd(1));
            Advance(.149);
            Assert.That(feedback[2], Is.Empty);
            Advance(.12);
            Assert.That(link.Seconds - sent, Is.GreaterThanOrEqualTo(.15));
            Assert.That(authority.Applied.Select(x => x.Player), Is.EqualTo(new[] { Bob, Alice }));
            Assert.That(authority.Applied.Select(x => x.AuthorityOrder), Is.EqualTo(new long[] { 3, 4 }));
            Assert.That(feedback[2].Last().State, Is.EqualTo(PlayActionState.Succeeded));
            Assert.That(feedback[1].Last().Reason, Is.EqualTo(PlayReason.NoStock));
            Assert.That(clients[2].ReadSnapshot().Private.Inventory.Single().Count, Is.EqualTo(1));
            Assert.That(clients[1].ReadSnapshot().Private.Inventory, Is.Empty);
            Assert.That(clients[1].ReadSnapshot().Stash, Is.Empty);
        }

        [Test]
        public void DuplicateCommandsBeforeAndAfterTickDoNotApplyTwice()
        {
            StartPair();
            link.Duplication = 1;
            Send(2, Cmd(1)); Advance(.18);
            Send(2, Cmd(1)); Advance(.18);
            Assert.That(authority.Applied.Count, Is.EqualTo(1));
            Assert.That(feedback[2].Count(x => x.State == PlayActionState.Succeeded), Is.EqualTo(1));
            Assert.That(host.NextSequence(20), Is.EqualTo(2));
        }

        [Test]
        public void OutOfOrderCommandCanBeRetriedAfterMissingSequence()
        {
            StartPair();
            Send(2, Cmd(1), .13);
            Send(2, Cmd(2), .03);
            Advance(.35);
            Assert.That(feedback[2].Any(x => x.CommandSequence == 2 && x.Reason == PlayReason.SequenceGap), Is.True);
            Assert.That(authority.Applied.Select(x => x.Command.Sequence), Is.EqualTo(new long[] { 1 }));
            Send(2, Cmd(2)); Advance(.2);
            Assert.That(authority.Applied.Select(x => x.Command.Sequence), Is.EqualTo(new long[] { 1, 2 }));
        }

        [TestCase(2, false, 2)]
        [TestCase(1, true, 2)]
        [TestCase(1, false, 1)]
        public void WrongCommandStreamCannotConsumeSequence(int version, bool anotherRun, long epoch)
        {
            StartPair();
            Send(2, new CommandEnvelope(version, anotherRun ? Guid.NewGuid() : Run, epoch, 1, "Take", Stash,
                new Dictionary<string, string>()));
            Advance(.18);
            Assert.That(feedback[2].Last().Reason, Is.EqualTo(PlayReason.WrongStream));
            Assert.That(feedback[2].Last().CommandVersion, Is.EqualTo(version));
            Assert.That(feedback[2].Last().CommandEpoch, Is.EqualTo(epoch));
            Assert.That(feedback[2].Last().CommandRun == Run, Is.EqualTo(!anotherRun));
            Assert.That(host.NextSequence(20), Is.EqualTo(1));
        }

        [TestCase(false, true, PlayReason.OutOfReach)]
        [TestCase(true, false, PlayReason.Obstructed)]
        public void HostReachAndSightGateAdmission(bool reach, bool sight, PlayReason reason)
        {
            StartPair();
            inReach = reach; visible = sight;
            Send(2, Cmd(1)); Advance(.18);
            Assert.That(feedback[2].Last().Reason, Is.EqualTo(reason));
            Assert.That(authority.Applied, Is.Empty);
            inReach = visible = true;
            Send(2, Cmd(1)); Advance(.18);
            Assert.That(authority.Applied.Count, Is.EqualTo(1));
        }

        [Test]
        public void SenderClaimsCannotBeSmuggledThroughActionArguments()
        {
            StartPair();
            Send(2, Cmd(1, "Take", new Dictionary<string, string> { ["player"] = Alice.Value }));
            Advance(.18);
            Assert.That(feedback[2].Last().Reason, Is.EqualTo(PlayReason.InvalidAction));
            Assert.That(authority.Applied, Is.Empty);
        }

        [Test]
        public void DelayedPacketsAndDisconnectCallbackFromOldConnectionCannotTouchRejoinedPlayer()
        {
            StartPair();
            Send(2, Cmd(1)); Advance(.22);
            Send(2, Cmd(2), .35);
            host.Disconnect(2);
            Connect(3, 20);
            host.Disconnect(2);
            Advance(.09);
            clients[3].SendAction(Cmd(2)); Advance(.55);
            Assert.That(host.NextSequence(20), Is.EqualTo(3));
            Assert.That(authority.Applied.Select(x => x.Command.Sequence), Is.EqualTo(new long[] { 1, 2 }));
            Assert.That(clients[3].ReadSnapshot().Private.Inventory.Single().Count, Is.EqualTo(1));
            Assert.That(authority.Applied.Last().AuthorityOrder, Is.EqualTo(6));
        }

        [Test]
        public void DisconnectDuringActionPreservesStockAndRecoversOnlyOwnersCancellation()
        {
            StartPair();
            Send(2, Cmd(1, "Hold")); Advance(.23);
            Assert.That(feedback[2].Last().State, Is.EqualTo(PlayActionState.InProgress));
            host.Disconnect(2);
            Advance(.3);
            Connect(3, 20); Advance(.25);
            Assert.That(feedback[3].Any(x => x.CommandSequence == 1 && x.State == PlayActionState.Cancelled &&
                x.Reason == PlayReason.Disconnected), Is.True);
            Assert.That(feedback[1], Is.Empty);
            Assert.That(clients[3].ReadSnapshot().Stash.Single().Count, Is.EqualTo(1));
            Assert.That(authority.ActiveHolds, Is.Empty);
        }

        [Test]
        public void CancellationCanOnlyReferenceTheSendersOwnActiveSequence()
        {
            StartPair();
            Send(2, Cmd(1, "Hold")); Advance(.21);
            Send(1, Cancel(1, 1)); Advance(.21);
            Assert.That(feedback[1].Last().Reason, Is.EqualTo(PlayReason.NoActiveAction));
            Assert.That(authority.ActiveHolds, Does.ContainKey(Bob));
            inReach = visible = false;
            Send(2, Cancel(2, 1)); Advance(.21);
            Assert.That(feedback[2].Any(x => x.CommandSequence == 1 && x.State == PlayActionState.Cancelled), Is.True);
            Assert.That(feedback[2].Any(x => x.CommandSequence == 2 && x.State == PlayActionState.Succeeded), Is.True);
            Assert.That(authority.ActiveHolds, Is.Empty);
        }

        [Test]
        public void CancellationAfterCompletionCannotReplaceSuccess()
        {
            StartPair();
            Send(2, Cmd(1)); Advance(.22);
            Send(2, Cancel(2, 1)); Advance(.22);
            Assert.That(feedback[2].Last(x => x.CommandSequence == 1).State, Is.EqualTo(PlayActionState.Succeeded));
            Assert.That(feedback[2].Last().Reason, Is.EqualTo(PlayReason.NoActiveAction));
            Assert.That(authority.Applied.Count, Is.EqualTo(1));
        }

        [Test]
        public void AuthorityFeedbackIsPublishedAfterStepReturns()
        {
            StartPair();
            Send(2, Cmd(1)); Advance(.22);
            Assert.That(feedback[2].Any(x => x.State == PlayActionState.Succeeded), Is.True);
            Assert.That(authorityFeedbackPublishedDuringStep, Is.False);
        }

        [Test]
        public void PausedRosterDropsPoseAndLatePoseCannotBringItBack()
        {
            StartPair();
            Assert.That(clients[1].TryReadPose(Bob, out _), Is.True);
            host.Disconnect(2); Advance(.24);
            Assert.That(clients[1].ReadSnapshot().Roster.Single(x => x.Player.Equals(Bob)).Connected, Is.False);
            var late = new SpikePacket { Kind = SpikeMessage.Poses, Run = Run, Epoch = 2, Cursor = 123,
                HostSeconds = link.Seconds, Poses = new[] { new PoseFact(Bob, default, new WorldVector(0, 0, 1)) } };
            clients[1].Receive(SpikeWire.Decode(SpikeWire.Encode(late)));
            Assert.That(clients[1].TryReadPose(Bob, out _), Is.False);
        }

        [Test]
        public void RecipientSnapshotStripsIncorrectPrivateOwnerBeforeEncoding()
        {
            StartPair();
            Assert.That(clients[1].ReadSnapshot().Private.Battery, Is.EqualTo(.25f));
            Assert.That(clients[2].ReadSnapshot().Private.Battery, Is.EqualTo(.75f));
            authority.WrongPrivateForAlice = true;
            Advance(.25);
            Assert.That(clients[1].ReadSnapshot().Private, Is.Null);
            Assert.That(clients[2].ReadSnapshot().Private.PrivateResult, Is.EqualTo("bob"));
        }

        [Test]
        public void LostInitialSnapshotIsRequestedAgain()
        {
            dropFirstHostSnapshot = true;
            Connect(2, 20); Advance(.65);
            Assert.That(clients[2].ReadSnapshot().Private.Player, Is.EqualTo(Bob));
            Assert.That(syncRequests, Is.GreaterThan(0));
        }

        [Test]
        public void MissingTailCueIsDetectedByHeartbeatAndReplayRetriedAfterRequestLoss()
        {
            StartPair();
            var seen = new List<string>();
            using var subscription = clients[1].Subscribe(e => seen.Add(e.Kind));
            dropCue = dropNextSync = true;
            authority.Cues.Enqueue("Fixture.Tail");
            Advance(.9);
            Assert.That(syncRequests, Is.GreaterThanOrEqualTo(2));
            Assert.That(seen, Is.EqualTo(new[] { "Fixture.Tail" }));
        }

        [Test]
        public void GapReplayDeliversOrderedUniqueCuesUnderJitterAndReordering()
        {
            StartPair();
            var seen = new List<string>();
            using var subscription = clients[1].Subscribe(e => seen.Add(e.Kind));
            link.Jitter = .04; link.Reorder = .45; link.Duplication = .6;
            dropCue = true;
            authority.Cues.Enqueue("Fixture.First"); authority.Cues.Enqueue("Fixture.Second");
            Advance(2);
            Assert.That(seen, Is.EqualTo(new[] { "Fixture.First", "Fixture.Second" }));
            Assert.That(syncRequests, Is.GreaterThan(0));
        }

        [Test]
        public void HistoryOverrunRecoversWithFullSnapshotAndNextLiveCue()
        {
            StartPair();
            var seen = new List<string>();
            using var subscription = clients[1].Subscribe(e => seen.Add(e.Kind));
            muteCues = true;
            for (int index = 0; index < 140; index++) authority.Cues.Enqueue("Fixture.Old");
            Advance(.045);
            muteCues = false;
            Advance(.65);
            Assert.That(clients[1].ReadSnapshot().LastEventSequence, Is.GreaterThanOrEqualTo(140));
            Assert.That(seen, Is.Empty);
            authority.Cues.Enqueue("Fixture.Live"); Advance(.23);
            Assert.That(seen, Is.EqualTo(new[] { "Fixture.Live" }));
        }

        [Test]
        public void OlderSnapshotCannotRewindReplica()
        {
            StartPair();
            var baseline = clients[2].ReadSnapshot();
            Advance(.3);
            var latest = clients[2].ReadSnapshot();
            clients[2].Receive(new SpikePacket { Kind = SpikeMessage.PlaySnapshot, Snapshot = baseline, Full = true, NextSequence = 1 });
            Assert.That(latest.Revision, Is.GreaterThan(baseline.Revision));
            Assert.That(clients[2].ReadSnapshot(), Is.SameAs(latest));
        }

        [Test]
        public void ForgedMovementMagnitudeAndBoundsAreLoggedWithoutMovingPlayer()
        {
            StartPair();
            var log = new List<(ulong SteamId, PlayReason Reason)>();
            host.MovementRejected += (steamId, reason) => log.Add((steamId, reason));
            host.Receive(2, Motion(1, new WorldVector(90, 0, 0)));
            inBounds = false;
            host.Receive(2, Motion(2, new WorldVector(1, 0, 0)));
            Advance(.07);
            Assert.That(host.ReadPose(20).Position.X, Is.Zero);
            Assert.That(host.LastMovementRejection(20), Is.EqualTo(PlayReason.OutOfBounds));
            inBounds = true;
            host.Receive(2, Motion(3, new WorldVector(90, 0, 0)));
            Assert.That(host.LastMovementRejection(20), Is.EqualTo(PlayReason.InvalidMovement));
            Assert.That(log, Is.EqualTo(new[] { (20UL, PlayReason.InvalidMovement), (20UL, PlayReason.OutOfBounds),
                (20UL, PlayReason.InvalidMovement) }));
        }

        [Test]
        public void StaleAndWrongStreamMotionCannotReplaceLatestInput()
        {
            StartPair();
            host.Receive(2, Motion(2, new WorldVector(1, 0, 0)));
            host.Receive(2, Motion(1, new WorldVector(-1, 0, 0)));
            Assert.That(host.LastMovementRejection(20), Is.EqualTo(PlayReason.StaleMovement));
            var wrong = Motion(3, new WorldVector(-1, 0, 0));
            wrong.Epoch = 1;
            host.Receive(2, wrong);
            Assert.That(host.LastMovementRejection(20), Is.EqualTo(PlayReason.WrongStream));
            Advance(.08);
            Assert.That(host.ReadPose(20).Position.X, Is.GreaterThan(0));
        }

        [Test]
        public void InputBurstCannotBypassFixedStepAccelerationOrSpeed()
        {
            StartPair();
            var initial = host.ReadPose(20).Position.X;
            for (long seq = 1; seq <= 30; seq++) host.Receive(2, Motion(seq, new WorldVector(1, 0, 0)));
            Assert.That(host.ReadPose(20).Position.X, Is.EqualTo(initial));
            Advance(.04);
            float firstDelta = host.ReadPose(20).Position.X - initial;
            Assert.That(firstDelta, Is.GreaterThan(0).And.LessThan(.04f));
            for (long seq = 31; seq <= 100; seq++) host.Receive(2, Motion(seq, new WorldVector(1, 0, 0)));
            Advance(.16);
            Assert.That(host.ReadPose(20).Position.X, Is.LessThan(.6f));
        }

        [Test]
        public void ClientPumpsInputAt25HzAndReceivesCorrectedPosesAcrossLoss()
        {
            StartPair();
            clients[2].SetMovement(new WorldVector(1, 0, 0));
            double start = link.Seconds;
            Advance(.12);
            Assert.That(Math.Abs(link.Seconds - start - .12), Is.LessThan(.00001));
            Assert.That(host.ReadPose(20).Position.X, Is.GreaterThan(0).And.LessThan(.2f));
            link.Loss = .35; link.Jitter = .02; link.Reorder = .25;
            Advance(.65);
            Assert.That(link.Dropped, Is.GreaterThan(0));
            Assert.That(clients[2].TryReadPose(Bob, out var corrected), Is.True);
            Assert.That(corrected.X, Is.InRange(.05f, 1.01f));
            Assert.That(host.ReadPose(20).Position.X, Is.LessThanOrEqualTo(1));
        }

        [Test]
        public void ClientInputKeeps25HzCadenceAt60FramesPerSecond()
        {
            StartPair();
            var motion = new List<SpikePacket>();
            var client = new PlayClient(Bob, link, packet => motion.Add(packet));
            var session = clients[2].Session;
            client.Receive(new SpikePacket { Kind = SpikeMessage.PlaySnapshot, Snapshot = session.Snapshot,
                Full = true, Started = true, NextSequence = session.NextSequence });
            client.SetMovement(new WorldVector(1, 0, 0));
            for (int frame = 0; frame < 60; frame++)
            {
                client.Pump();
                link.Advance(1d / 60);
            }
            Assert.That(motion.Count, Is.EqualTo(25));
            Assert.That(motion.Select(x => x.Cursor), Is.EqualTo(Enumerable.Range(1, 25).Select(x => (long)x)));
        }

        [Test]
        public void PoseBufferInterpolates100MillisecondsBehindAndLimitsExtrapolation()
        {
            var buffer = new PlayPoseBuffer();
            buffer.Add(1, 1, default);
            buffer.Add(2, 1.1, new WorldVector(1, 0, 0));
            Assert.That(buffer.TrySample(1.15, out var midpoint), Is.True);
            Assert.That(midpoint.X, Is.EqualTo(.5).Within(.001));
            buffer.TrySample(2, out var late);
            Assert.That(late.X, Is.EqualTo(1.5).Within(.001));
        }

        [Test]
        public void LargeCorrectionSnapsAndLatePoseCannotUndoIt()
        {
            var buffer = new PlayPoseBuffer();
            buffer.Add(2, 1.1, default);
            buffer.Add(4, 1.2, new WorldVector(5, 0, 0));
            buffer.Add(3, 1.15, new WorldVector(1, 0, 0));
            buffer.TrySample(1.2, out var corrected);
            Assert.That(corrected.X, Is.EqualTo(5));
        }

        [Test]
        public void SharedGraceEndsWhileIndependentLeaseStillAllowsRejoin()
        {
            var roster = new RosterService(10, link);
            foreach (ulong id in new ulong[] { 10, 20, 30 })
            {
                roster.Join(id, out _); roster.SetReady(id, true);
            }
            Assert.That(roster.Start(), Is.True);
            roster.Disconnect(20); Assert.That(roster.Paused, Is.True);
            link.Advance(40); Assert.That(roster.Join(20, out _), Is.True);
            roster.Disconnect(30);
            link.Advance(25);
            Assert.That(roster.GraceRemaining, Is.Zero);
            Assert.That(roster.Paused, Is.False);
            Assert.That(roster.Join(30, out _), Is.True);
        }

        [Test]
        public void BelowMinimumRemainsSuspendedUntilOriginalLeaseExpires()
        {
            var roster = new RosterService(10, link);
            roster.Join(10, out _); roster.Join(20, out _);
            roster.SetReady(10, true); roster.SetReady(20, true); roster.Start();
            roster.Disconnect(20);
            link.Advance(59.999); roster.Tick();
            Assert.That(roster.Paused, Is.True);
            Assert.That(roster.EndReason, Is.Null);
            link.Advance(.002); roster.Tick();
            Assert.That(roster.EndReason, Does.Contain("interrupted"));
            Assert.That(roster.Join(20, out _), Is.False);
        }

        private void StartPair()
        {
            Connect(1, 10); Connect(2, 20);
            host.Receive(1, new SpikePacket { Kind = SpikeMessage.Ready, Ready = true });
            host.Receive(2, new SpikePacket { Kind = SpikeMessage.Ready, Ready = true });
            Advance(.45);
            syncRequests = 0;
        }

        private void Connect(ulong connection, ulong steam)
        {
            Assert.That(host.Connect(connection, steam, out var reason), Is.True, reason);
            var client = new PlayClient(HostCommandGateway.Player(steam), link, packet =>
            {
                if (packet.Kind == SpikeMessage.Sync)
                {
                    syncRequests++;
                    if (dropNextSync) { dropNextSync = false; return; }
                }
                link.Send(packet, received => host.Receive(connection, received));
            });
            clients.Add(connection, client);
            feedback.Add(connection, new List<ActionFeedback>());
            client.ActionChanged += feedback[connection].Add;
            host.SendFull(connection);
        }

        private void Emit(ulong connection, SpikePacket packet)
        {
            if (packet.Feedback?.AuthorityOrder != null && authority.IsStepping)
                authorityFeedbackPublishedDuringStep = true;
            if (!clients.TryGetValue(connection, out var client)) return;
            if (connection == 2 && packet.Kind == SpikeMessage.PlaySnapshot && dropFirstHostSnapshot)
            { dropFirstHostSnapshot = false; return; }
            if (connection == 1 && packet.Kind == SpikeMessage.PlayEvent && packet.Event.Kind.StartsWith("Fixture.", StringComparison.Ordinal))
            {
                if (muteCues) return;
                if (dropCue) { dropCue = false; return; }
            }
            link.Send(packet, client.Receive);
        }

        private void Advance(double seconds) => link.Advance(seconds, () =>
        {
            host.Advance();
            foreach (var client in clients.Values) client.Pump();
        });

        private static CommandEnvelope Cmd(long sequence, string action = "Take", Dictionary<string, string> args = null) =>
            new CommandEnvelope(ContractVersion.Current, Run, 2, sequence, action, Stash, args ?? new Dictionary<string, string>());

        private static CommandEnvelope Cancel(long sequence, long original) =>
            Cmd(sequence, "Cancel", new Dictionary<string, string> { ["sequence"] = original.ToString(System.Globalization.CultureInfo.InvariantCulture) });

        private void Send(ulong connection, CommandEnvelope command, double? delay = null)
        {
            if (delay == null) clients[connection].SendAction(command);
            else link.Send(new SpikePacket { Kind = SpikeMessage.Command, Command = command },
                packet => host.Receive(connection, packet), delay);
        }

        private static SpikePacket Motion(long sequence, WorldVector input) => new SpikePacket
        {
            Kind = SpikeMessage.Motion, Run = Run, Epoch = 2, Cursor = sequence, Input = input
        };

        // Test-owned outcomes for contention and channels. The existing fake applies host order.
        private sealed class Scenario : IRunAuthority
        {
            private readonly FakeRunAuthority fake = new FakeRunAuthority(Run, 2);
            private readonly Queue<RosterEvent> roster = new Queue<RosterEvent>();
            private readonly Dictionary<PlayerId, int> inventory = new Dictionary<PlayerId, int>();
            private int stock = 1, applied;
            private long cueSequence;
            private readonly List<RunEvent> cues = new List<RunEvent>();
            public Queue<string> Cues { get; } = new Queue<string>();
            public IReadOnlyList<AcceptedIntent> Applied => fake.AppliedIntents;
            public Dictionary<PlayerId, long> ActiveHolds { get; } = new Dictionary<PlayerId, long>();
            public Action<long, PlayActionState, PlayReason> Report { get; set; }
            public bool WrongPrivateForAlice { get; set; }
            public bool IsStepping { get; private set; }

            public void Enqueue(AcceptedIntent intent) => fake.Enqueue(intent);
            public void ApplyRoster(RosterEvent change) { fake.ApplyRoster(change); roster.Enqueue(change); }
            public void Step(long tick, WorldFacts facts)
            {
                IsStepping = true;
                fake.Step(tick, facts);
                var appliedIntents = Applied;
                while (applied < appliedIntents.Count)
                {
                    var item = appliedIntents[applied++];
                    ApplyRosterBefore(item.AuthorityOrder);
                    switch (item.Command.Action)
                    {
                        case "Take":
                            if (stock == 0) { Report(item.AuthorityOrder, PlayActionState.Rejected, PlayReason.NoStock); break; }
                            stock--; inventory[item.Player] = 1;
                            Report(item.AuthorityOrder, PlayActionState.Succeeded, PlayReason.None);
                            break;
                        case "Hold":
                            ActiveHolds.Add(item.Player, item.AuthorityOrder);
                            Report(item.AuthorityOrder, PlayActionState.InProgress, PlayReason.None);
                            break;
                        case "Cancel":
                            Report(ActiveHolds[item.Player], PlayActionState.Cancelled, PlayReason.Requested);
                            ActiveHolds.Remove(item.Player);
                            Report(item.AuthorityOrder, PlayActionState.Succeeded, PlayReason.None);
                            break;
                    }
                }
                ApplyRosterBefore(long.MaxValue);
                while (Cues.Count > 0)
                    cues.Add(new RunEvent(ContractVersion.Current, Run, 2, ++cueSequence, tick, Cues.Dequeue(), Stash, null));
                IsStepping = false;
            }
            private void ApplyRosterBefore(long order)
            {
                while (roster.Count > 0 && roster.Peek().AuthorityOrder < order)
                {
                    var change = roster.Dequeue();
                    if (!change.Connected && ActiveHolds.TryGetValue(change.Player, out long action))
                    {
                        ActiveHolds.Remove(change.Player);
                        Report(action, PlayActionState.Cancelled, PlayReason.Disconnected);
                    }
                }
            }
            public RunSnapshot ReadSnapshot(PlayerId player)
            {
                var state = fake.ReadSnapshot(player);
                if (WrongPrivateForAlice && player.Equals(Alice)) player = Bob;
                var ownItems = inventory.ContainsKey(player) ? new[] { new ItemStack("Fixture.Item", 1) } : Array.Empty<ItemStack>();
                var own = new PlayerView(player, ownItems, player.Equals(Alice) ? .25f : .75f, false, player.Equals(Alice) ? "alice" : "bob");
                return new RunSnapshot(state.Version, state.RunId, state.Epoch, state.Revision,
                    state.SimulationTick, cueSequence, state.Phase, state.DeadlineTick, state.Integrity,
                    state.Roster, state.Entries, stock == 0 ? Array.Empty<ItemStack>() : new[] { new ItemStack("Fixture.Item", stock) }, state.Threats, own);
            }
            public IReadOnlyList<RunEvent> DrainEvents()
            {
                fake.DrainEvents();
                var result = cues.ToArray(); cues.Clear(); return result;
            }
        }
    }
}
