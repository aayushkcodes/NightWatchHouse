using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Fixtures;
using NightWatch.Network.Replication;
using NightWatch.Network.Voice;
using NUnit.Framework;

namespace NightWatch.Tests.EditMode.Network
{
    public sealed class ProximityVoiceTests
    {
        private static readonly PlayerId Speaker = HostCommandGateway.Player(10);
        private static readonly PlayerId Listener = HostCommandGateway.Player(20);
        private static readonly PlayerId Other = HostCommandGateway.Player(30);
        private static readonly WorldVector Right = new WorldVector(1, 0, 0);
        private const double Depth = .06;
        private SimulatedPlayTransport link;
        private Dictionary<PlayerId, VoiceFacts> facts;
        private List<(ulong Connection, VoicePacket Packet)> delivered;
        private Dictionary<ulong, VoiceRoster> rosters;
        private VoiceRouter router;
        private TestDevice device;
        private TestPlayback sink;
        private VoiceReceiver receiver;
        private VoiceCaptureController capture;
        private List<VoicePacket> captured;

        [SetUp]
        public void SetUp()
        {
            link = new SimulatedPlayTransport();
            delivered = new List<(ulong, VoicePacket)>();
            rosters = new Dictionary<ulong, VoiceRoster>();
            facts = new Dictionary<PlayerId, VoiceFacts>();
            SetPosition(Speaker, 0); SetPosition(Listener, 1); SetPosition(Other, 2);
            router = new VoiceRouter(link, ReadFacts,
                (connection, packet) => delivered.Add((connection, packet)),
                (connection, roster) => rosters[connection] = roster, 2, 12);
            device = new TestDevice();
            sink = new TestPlayback();
            receiver = new VoiceReceiver(Listener, link, device, sink, Mix, Depth);
            captured = new List<VoicePacket>();
            capture = new VoiceCaptureController(Speaker, link, device, captured.Add, device);
        }

        [Test]
        public void PacketRoundTripsPrivateBytesAndIgnoresSubsequentSourceMutation()
        {
            var bytes = new byte[] { 17, 54, 93 };
            var packet = new VoicePacket(VoiceWire.Version, Speaker, 0, 12, 456, bytes);
            bytes[0] = 99;
            Assert.That(VoiceWire.TryDecode(VoiceWire.Encode(packet), out var decoded), Is.True);
            Assert.That(decoded.Sender, Is.EqualTo(Speaker));
            Assert.That(decoded.Sequence, Is.EqualTo(12));
            Assert.That(decoded.TimestampMilliseconds, Is.EqualTo(456));
            Assert.That(decoded.Payload.ToArray(), Is.EqualTo(new byte[] { 17, 54, 93 }));
        }

        [Test]
        public void OversizeTruncatedTrailingAndWrongVersionPacketsAreDropped()
        {
            JoinPair();
            byte[] valid = Upload(Speaker, 1);
            byte[] wrongVersion = (byte[])valid.Clone();
            wrongVersion[4] = 99;
            byte[] emptyIdentity = (byte[])valid.Clone();
            emptyIdentity[6] = 0;
            foreach (byte[] malformed in new[] { new byte[2048], valid.Take(valid.Length - 1).ToArray(),
                valid.Concat(new byte[] { 8 }).ToArray(), wrongVersion, emptyIdentity })
                router.Receive(1, malformed);
            Assert.That(delivered, Is.Empty);
            router.Receive(1, valid);
            Assert.That(delivered.Count, Is.EqualTo(1));
        }

        [Test]
        public void SpoofedSenderAndClientSuppliedGenerationCannotRelay()
        {
            JoinPair();
            link.SendBytes(Upload(Listener, 1), bytes => router.Receive(1, bytes));
            link.SendBytes(VoiceWire.Encode(Packet(Speaker, 99, 1, 2)), bytes => router.Receive(1, bytes));
            link.Advance(.15);
            Assert.That(delivered, Is.Empty);
            link.SendBytes(Upload(Speaker, 1), bytes => router.Receive(1, bytes));
            link.Advance(.15);
            Assert.That(delivered.Single().Packet.Sender, Is.EqualTo(Speaker));
            Assert.That(delivered.Single().Packet.Generation, Is.GreaterThan(0));
        }

        [Test]
        public void OutOfRangeListenerGetsNothing()
        {
            JoinPair();
            SetPosition(Listener, 12);
            router.Receive(1, Upload(Speaker, 1));
            Assert.That(delivered, Is.Empty);
            SetPosition(Listener, 11.9f);
            router.Receive(1, Upload(Speaker, 2));
            Assert.That(delivered.Select(x => x.Connection), Is.EqualTo(new ulong[] { 2 }));
        }

        [Test]
        public void ListenerMuteIsDirectionalAndCannotBeSetForAnotherListener()
        {
            JoinPair();
            Assert.That(router.Join(3, Other), Is.True);
            Assert.That(router.SetMuted(99, Speaker, true), Is.False);
            link.SendBytes(VoiceWire.EncodeMute(Speaker, true), bytes =>
            {
                Assert.That(VoiceWire.TryDecodeMute(bytes, out var mute), Is.True);
                Assert.That(router.SetMuted(2, mute.Speaker, mute.Muted), Is.True);
            });
            link.Advance(.15);
            router.Receive(1, Upload(Speaker, 1));
            Assert.That(delivered.Select(x => x.Connection), Is.EqualTo(new ulong[] { 3 }));
            Assert.That(router.SetMuted(2, Speaker, false), Is.True);
            delivered.Clear();
            router.Receive(1, Upload(Speaker, 2));
            Assert.That(delivered.Select(x => x.Connection), Is.EquivalentTo(new ulong[] { 2, 3 }));
        }

        [TestCase(true)]
        [TestCase(false)]
        public void HostDownedInputsGateSpeechAndHearing(bool downedSpeaker)
        {
            JoinPair();
            SetPosition(downedSpeaker ? Speaker : Listener, 1, downed: true);
            router.Receive(1, Upload(Speaker, 1));
            Assert.That(delivered, Is.Empty);
        }

        [Test]
        public void FifthPlayerAndUnboundTokenCannotJoinVoice()
        {
            JoinPair();
            Assert.That(router.Join(3, Other), Is.True);
            Assert.That(router.Join(4, HostCommandGateway.Player(40)), Is.True);
            var fifth = HostCommandGateway.Player(50);
            Assert.That(router.Join(5, fifth), Is.False);
            link.SendBytes(Upload(fifth, 1), bytes => router.Receive(5, bytes));
            link.Advance(.15);
            Assert.That(delivered, Is.Empty);
            Assert.That(rosters.ContainsKey(5), Is.False);
        }

        [Test]
        public void ReconnectChangesGenerationAndCannotReviveAnOldConnection()
        {
            JoinPair();
            router.Receive(1, Upload(Speaker, 1));
            long old = delivered.Single().Packet.Generation;
            Assert.That(router.SetMuted(2, Speaker, true), Is.True);
            router.Leave(1);
            router.Receive(2, Upload(Listener, 1));
            Assert.That(delivered.Count, Is.EqualTo(1), "The reservation cannot receive voice");
            Assert.That(router.Join(1, Speaker), Is.False);
            Assert.That(router.Join(4, Speaker), Is.True);
            router.Receive(1, Upload(Speaker, 2));
            router.Receive(4, Upload(Speaker, 1));
            Assert.That(delivered.Count, Is.EqualTo(1), "The listener's mute survives the speaker's reconnect");
            Assert.That(router.SetMuted(2, Speaker, false), Is.True);
            router.Receive(4, Upload(Speaker, 2));
            Assert.That(delivered.Last().Packet.Generation, Is.GreaterThan(old));
        }

        [Test]
        public void HostAllowsReorderButDropsDuplicateAndThrottlesBurst()
        {
            JoinPair();
            router.Receive(1, Upload(Speaker, 2));
            router.Receive(1, Upload(Speaker, 1));
            router.Receive(1, Upload(Speaker, 2));
            Assert.That(delivered.Select(x => x.Packet.Sequence), Is.EqualTo(new long[] { 2, 1 }));
            for (int i = 3; i <= 100; i++) router.Receive(1, Upload(Speaker, i));
            Assert.That(delivered.Count, Is.EqualTo(8));
            link.Advance(.12);
            router.Receive(1, Upload(Speaker, 101));
            Assert.That(delivered.Count, Is.EqualTo(9));
        }

        [Test]
        public void CaptureRequiresPttAndStopsOnRelease()
        {
            capture.SetConnected(true);
            capture.Pump();
            Assert.That(captured, Is.Empty);
            capture.SetPtt(true);
            device.Data.Enqueue(9); capture.Pump();
            Assert.That(captured.Single().Payload.Span[0], Is.EqualTo(9));
            Assert.That(capture.IsCapturing, Is.True);
            capture.SetPtt(false); capture.Pump();
            Assert.That(capture.IsCapturing, Is.False);
            Assert.That(device.IsRecording, Is.False);
        }

        [Test]
        public void PttReleaseMidPacketDiscardsInFlightCapture()
        {
            ConnectAudioPath();
            capture = new VoiceCaptureController(Speaker, link, device, packet =>
                link.SendBytes(VoiceWire.Encode(packet), bytes => router.Receive(1, bytes)));
            capture.SetConnected(true); capture.SetPtt(true);
            device.Data.Enqueue(91);
            device.DuringRead = () => capture.SetPtt(false);
            capture.Pump();
            link.Advance(.3, receiver.Pump);
            Assert.That(delivered, Is.Empty);
            Assert.That(sink.Heard, Is.Empty);
            Assert.That(capture.MicLevel, Is.Zero);
            Assert.That(device.IsRecording, Is.False);
            device.DuringRead = null;
            device.Data.Enqueue(21);
            capture.SetPtt(true); capture.Pump();
            link.Advance(.3, receiver.Pump);
            Assert.That(sink.Heard, Is.EqualTo(new short[] { 21 }));
        }

        [Test]
        public void OpenMicMuteAndDisconnectStopCaptureImmediately()
        {
            capture.SetMode(VoiceMode.OpenMic); capture.SetConnected(true);
            device.Data.Enqueue(40); capture.Pump();
            Assert.That(capture.MicLevel, Is.GreaterThan(0));
            capture.SetLocalMuted(true);
            Assert.That(device.IsRecording, Is.False);
            Assert.That(capture.MicLevel, Is.Zero);
            device.Data.Enqueue(60); capture.Pump();
            Assert.That(captured.Count, Is.EqualTo(1));
            capture.SetLocalMuted(false);
            device.Data.Enqueue(61); capture.Pump();
            Assert.That(captured.Last().Payload.Span[0], Is.EqualTo(61));
            capture.SetConnected(false);
            Assert.That(device.IsRecording, Is.False);
        }

        [Test]
        public void NearMidAndFarGainAndPanAreDeterministic()
        {
            var near = VoiceSpatial.Evaluate(default, new WorldVector(2, 0, 0), Right, 2, 12);
            var mid = VoiceSpatial.Evaluate(default, new WorldVector(-7, 0, 0), Right, 2, 12, .5f);
            var far = VoiceSpatial.Evaluate(default, new WorldVector(12, 0, 0), Right, 2, 12);
            Assert.That(near.Gain, Is.EqualTo(1));
            Assert.That(near.Pan, Is.EqualTo(1));
            Assert.That(mid.Gain, Is.EqualTo(.25).Within(.00001));
            Assert.That(mid.Pan, Is.EqualTo(-1));
            Assert.That(mid.Direction.X, Is.EqualTo(-1));
            Assert.That(far.Gain, Is.Zero);
        }

        [Test]
        public void Stable150MillisecondRttKeepsPayloadBufferedUntilPlayout()
        {
            ConnectAudioPath();
            link.SendBytes(Upload(Speaker, 1, 31), packet => router.Receive(1, packet));
            link.Advance(.149, receiver.Pump);
            Assert.That(delivered, Has.Count.EqualTo(1));
            Assert.That(sink.Heard, Is.Empty);
            link.Advance(.059, receiver.Pump);
            Assert.That(sink.Heard, Is.Empty);
            link.Advance(.03, receiver.Pump);
            Assert.That(sink.Heard, Is.EqualTo(new short[] { 31 }));
        }

        [Test]
        public void PlayoutSortsReorderedPacketsAndConcealsAnObservedGap()
        {
            JoinPair(); receiver.ApplyRoster(rosters[2]);
            long generation = rosters[2].Peers.Single(p => p.Player.Equals(Speaker)).Generation;
            Receive(generation, 2, 22);
            Receive(generation, 1, 11);
            Receive(generation, 2, 92);
            Receive(generation, 4, 44);
            link.Advance(.12, receiver.Pump);
            Assert.That(sink.Heard, Is.EqualTo(new short[] { 11, 22, -1, 44 }));
            Receive(generation, 3, 33);
            link.Advance(.08, receiver.Pump);
            Assert.That(sink.Heard, Is.EqualTo(new short[] { 11, 22, -1, 44 }));
        }

        [Test]
        public void JitterLossAndDuplicationKeepPlayedSpeechMonotonic()
        {
            ConnectAudioPath();
            link.Loss = .28; link.Reorder = .35; link.Jitter = .025; link.Duplication = .45;
            for (int i = 1; i <= 48; i++)
            {
                link.SendBytes(Upload(Speaker, i, (byte)i), packet => router.Receive(1, packet));
                link.Advance(.027, receiver.Pump);
            }
            link.Advance(.6, receiver.Pump);
            Assert.That(link.Dropped, Is.GreaterThan(0));
            var speech = sink.Heard.Where(sample => sample > 0).ToArray();
            Assert.That(speech.Length, Is.GreaterThan(4));
            Assert.That(speech, Is.EqualTo(speech.Distinct().OrderBy(sample => sample)));
        }

        [Test]
        public void LocalListenerMuteFlushesQueuedSpeechAndUnmuteAllowsNewSpeech()
        {
            JoinPair(); receiver.ApplyRoster(rosters[2]);
            long generation = rosters[2].Peers.Single(p => p.Player.Equals(Speaker)).Generation;
            Receive(generation, 1, 13);
            receiver.SetMuted(Speaker, true);
            Receive(generation, 2, 14);
            link.Advance(.14, receiver.Pump);
            Assert.That(sink.Heard, Is.Empty);
            Assert.That(sink.Stopped, Does.Contain(Speaker));
            receiver.SetMuted(Speaker, false);
            Receive(generation, 3, 15);
            link.Advance(.14, receiver.Pump);
            Assert.That(sink.Heard, Is.EqualTo(new short[] { 15 }));
        }

        [Test]
        public void DelayedOldGenerationIsDroppedAfterSpeakerLeavesAndRejoins()
        {
            JoinPair(); receiver.ApplyRoster(rosters[2]);
            long old = rosters[2].Peers.Single(p => p.Player.Equals(Speaker)).Generation;
            Receive(old, 1, 13);
            link.SendBytes(VoiceWire.Encode(Packet(Speaker, old, 2, 31)), receiver.Receive, .22);
            router.Leave(1); receiver.ApplyRoster(rosters[2]);
            router.Join(4, Speaker); receiver.ApplyRoster(rosters[2]);
            long current = rosters[2].Peers.Single(p => p.Player.Equals(Speaker)).Generation;
            link.SendBytes(VoiceWire.Encode(Packet(Speaker, current, 1, 21)), receiver.Receive);
            link.Advance(.35, receiver.Pump);
            Assert.That(sink.Heard, Is.EqualTo(new short[] { 21 }));
            Assert.That(sink.Stopped, Does.Contain(Speaker));
        }

        [Test]
        public void BufferedVoiceCannotPlayAfterListenerMovesBeyondRange()
        {
            JoinPair(); receiver.ApplyRoster(rosters[2]);
            Receive(rosters[2].Peers.Single(p => p.Player.Equals(Speaker)).Generation, 1, 13);
            SetPosition(Listener, 15);
            link.Advance(.12, receiver.Pump);
            Assert.That(sink.Heard, Is.Empty);
            Assert.That(sink.Stopped, Does.Contain(Speaker));
        }

        [Test]
        public void FreshTalkAfterSilenceDoesNotConcealIntentionalGap()
        {
            JoinPair(); receiver.ApplyRoster(rosters[2]);
            long generation = rosters[2].Peers.Single(p => p.Player.Equals(Speaker)).Generation;
            Receive(generation, 1, 13);
            link.Advance(.4, receiver.Pump);
            Receive(generation, 3, 18);
            link.Advance(.12, receiver.Pump);
            Assert.That(sink.Heard, Is.EqualTo(new short[] { 13, 18 }));
        }

        [Test]
        public void PcmRingBoundsOldDataAndClearsToSilence()
        {
            var ring = new VoicePcmRing(3);
            ring.Write(new short[] { 1, 2, 3, 4 });
            var output = new float[5];
            ring.Read(output);
            Assert.That(output, Is.EqualTo(new float[] { 2f/32768, 3f/32768, 4f/32768, 0, 0 }));
            ring.Write(new short[] { 15 });
            ring.Clear(); ring.Read(output);
            Assert.That(output, Is.All.Zero);
        }

        [Test]
        public void VoiceTrafficDoesNotAlterGameplayFramesEventsDiagnosticsOrReplayInputs()
        {
            byte[] token = { 231, 199, 91, 213, 227, 151, 97, 141, 213, 113, 199, 231 };
            var silent = ObservePlay(false, token);
            var voiced = ObservePlay(true, token);
            Assert.That(voiced, Is.EqualTo(silent));
            Assert.That(voiced.Any(line => line.Contains(Convert.ToBase64String(token))), Is.False);
        }

        [Test]
        public void HostRelocationChangesRangeUsingAuthoritativePose()
        {
            var play = MakePlay(link, (_, __) => { }, out _);
            JoinPair();
            var rangeRouter = new VoiceRouter(link, player =>
            {
                ulong steam = player.Equals(Speaker) ? 10UL : 20UL;
                return new VoiceFacts(play.ReadPose(steam).Position);
            }, (id, packet) => delivered.Add((id, packet)), (_, __) => { }, 2, 12);
            rangeRouter.Join(1, Speaker); rangeRouter.Join(2, Listener);
            rangeRouter.Receive(1, Upload(Speaker, 1));
            Assert.That(delivered, Has.Count.EqualTo(1));
            Assert.That(play.TryRelocateHostPlayer(20, new WorldVector(13, 0, 0)), Is.True);
            Assert.That(play.TryRelocateHostPlayer(20, new WorldVector(99, 0, 0)), Is.False);
            rangeRouter.Receive(1, Upload(Speaker, 2));
            Assert.That(delivered, Has.Count.EqualTo(1));
        }

        [Test]
        public void RejoinedListenerGetsVoicePositionsWhileAnotherLeaseFreezesGameplay()
        {
            PlayClient returning = null;
            var play = MakePlay(link, (id, packet) =>
            {
                if (id == 4) returning.Receive(SpikeWire.Decode(SpikeWire.Encode(packet)));
            }, out var authority);
            Assert.That(play.Connect(3, 30, out _), Is.True);
            foreach (ulong id in new ulong[] { 1, 2, 3 })
            {
                play.SendFull(id);
                play.Receive(id, new SpikePacket { Kind = SpikeMessage.Ready, Ready = true });
            }
            link.Advance(.2, play.Advance);
            long before = authority.ReadSnapshot(Listener).SimulationTick;
            play.Disconnect(3); play.Disconnect(2);
            Assert.That(play.Connect(4, 20, out _), Is.True);
            returning = new PlayClient(Listener, link, _ => { });
            play.SendFull(4);
            Assert.That(play.Roster.Paused, Is.True);
            link.Advance(.2, play.Advance);
            Assert.That(returning.ReadSnapshot().SimulationTick, Is.EqualTo(before));
            Assert.That(returning.TryReadPose(Listener, out _), Is.True);
            Assert.That(returning.TryReadPose(Speaker, out _), Is.True);
            Assert.That(returning.TryReadPose(Other, out _), Is.False);
        }

#if UNITY_EDITOR
        [Test]
        public void ContractsAssemblyHasNoNetworkVoiceDependency()
        {
            var contracts = typeof(WorldFacts).Assembly;
            Assert.That(contracts, Is.Not.EqualTo(typeof(VoiceRouter).Assembly));
            Assert.That(contracts.GetReferencedAssemblies().Any(name => name.Name.StartsWith("NightWatch.", StringComparison.Ordinal)), Is.False);
            var simulation = AppDomain.CurrentDomain.GetAssemblies()
                .FirstOrDefault(assembly => assembly.GetName().Name == "NightWatch.Simulation");
            if (simulation != null)
                Assert.That(simulation.GetReferencedAssemblies().Any(name => name.Name.StartsWith("NightWatch.Network", StringComparison.Ordinal)), Is.False);
        }
#endif

        private string[] ObservePlay(bool withVoice, byte[] secret)
        {
            var simulated = new SimulatedPlayTransport();
            var trace = new List<string>();
            var host = MakePlay(simulated, (id, packet) =>
                trace.Add(id + "|" + packet.Kind + "|" + Convert.ToBase64String(SpikeWire.Encode(packet))), out var authority);
            host.AuthorityEvent += cue => trace.Add("cue|" + cue.Kind);
            host.MovementRejected += (id, reason) => trace.Add("motion|" + reason);
            host.SendFull(1); host.SendFull(2);
            var ready = new SpikePacket { Kind = SpikeMessage.Ready, Ready = true };
            host.Receive(1, ready); host.Receive(2, ready);
            simulated.Advance(.15, host.Advance);
            if (withVoice)
            {
                byte[] heard = null;
                var privateRouter = new VoiceRouter(simulated, ReadFacts, (_, packet) => heard = packet.Payload.ToArray(),
                    (_, __) => { }, 2, 12);
                privateRouter.Join(1, Speaker); privateRouter.Join(2, Listener);
                privateRouter.Receive(1, VoiceWire.Encode(new VoicePacket(VoiceWire.Version, Speaker, 0, 1, 25, secret)));
                Assert.That(heard, Is.EqualTo(secret), "Exercise actual voice relay in this comparison");
            }
            var command = new CommandEnvelope(ContractVersion.Current, host.Run, 0, 1, "Fixture.Echo",
                InitialAnchors.FrontDoor, new Dictionary<string, string>());
            host.Receive(1, new SpikePacket { Kind = SpikeMessage.Command, Command = command });
            simulated.Advance(.25, host.Advance);
            trace.AddRange(authority.AppliedIntents.Select(x => "replay|" + x.Player.Value + "|" + x.Command.Action));
            return trace.ToArray();
        }

        private static PlayHost MakePlay(SimulatedPlayTransport time, Action<ulong, SpikePacket> send,
            out FakeRunAuthority authority)
        {
            var run = new Guid("d81f6521-10f5-420a-8b1d-7a11cdfe1e01");
            authority = new FakeRunAuthority(run, 0);
            var play = new PlayHost(10, time, authority, run, 0, send, _ => default, p => Math.Abs(p.X) <= 15,
                (tick, poses) => new WorldFacts(tick, poses, new[] { new ReachFact(Speaker, InitialAnchors.FrontDoor, true, true) },
                    Array.Empty<ContactFact>()), (_, __) => true);
            play.Connect(1, 10, out _); play.Connect(2, 20, out _);
            return play;
        }

        private void JoinPair()
        {
            Assert.That(router.Join(1, Speaker), Is.True);
            Assert.That(router.Join(2, Listener), Is.True);
        }

        private void ConnectAudioPath()
        {
            router = new VoiceRouter(link, ReadFacts, (connection, packet) =>
            {
                delivered.Add((connection, packet));
                if (connection == 2) link.SendBytes(VoiceWire.Encode(packet), receiver.Receive);
            }, (connection, roster) =>
            {
                if (connection == 2)
                {
                    Assert.That(VoiceWire.TryDecodeRoster(VoiceWire.EncodeRoster(roster), out var read), Is.True);
                    receiver.ApplyRoster(read);
                }
            }, 2, 12);
            JoinPair();
        }

        private void SetPosition(PlayerId player, float x, bool downed = false) =>
            facts[player] = new VoiceFacts(new WorldVector(x, 0, 0), downed);
        private VoiceFacts? ReadFacts(PlayerId id) => facts.TryGetValue(id, out var value) ? value : (VoiceFacts?)null;
        private VoiceMix Mix(PlayerId speaker) => VoiceSpatial.Evaluate(facts[Listener].Position, facts[speaker].Position, Right, 2, 12);

        private void Receive(long generation, long sequence, byte value) =>
            receiver.Receive(VoiceWire.Encode(Packet(Speaker, generation, sequence, value)));
        private static byte[] Upload(PlayerId sender, long sequence, byte value = 12) =>
            VoiceWire.Encode(Packet(sender, 0, sequence, value));
        private static VoicePacket Packet(PlayerId sender, long generation, long sequence, byte value) =>
            new VoicePacket(VoiceWire.Version, sender, generation, sequence, sequence * 20, new[] { value });

        internal sealed class TestDevice : IVoiceCapture, IVoiceDecoder
        {
            public Queue<byte> Data { get; } = new Queue<byte>();
            public Action DuringRead { get; set; }
            public bool IsRecording { get; private set; }
            public int SampleRate => 16000;
            public bool TryStart() { IsRecording = true; return true; }
            public void Stop() => IsRecording = false;
            public void DiscardPending() => Data.Clear();
            public int Read(byte[] buffer)
            {
                if (!IsRecording || Data.Count == 0) return 0;
                buffer[0] = Data.Dequeue();
                DuringRead?.Invoke();
                return 1;
            }
            public int Decode(ReadOnlyMemory<byte> bytes, short[] output) { output[0] = bytes.Span[0]; return 1; }
            public int Conceal(int samples, short[] output) { output[0] = -1; return 1; }
        }

        internal sealed class TestPlayback : IVoicePlayback
        {
            public List<short> Heard { get; } = new List<short>();
            public HashSet<PlayerId> Stopped { get; } = new HashSet<PlayerId>();
            public void Write(PlayerId speaker, int sampleRate, ReadOnlySpan<short> samples) => Heard.AddRange(samples.ToArray());
            public void SetSpatial(PlayerId speaker, VoiceMix spatial) { }
            public void Stop(PlayerId speaker) => Stopped.Add(speaker);
        }
    }
}
