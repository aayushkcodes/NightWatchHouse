using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Fixtures;
using NightWatch.Network.Replication;
using NightWatch.Network.Roster;
using NightWatch.Network.Steam;
using NightWatch.Network.Voice;
using Steamworks;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NightWatch.Bootstrap
{
    /// <summary>Disposable developer harness. Composes fixtures, never Simulation/World/Presentation.</summary>
    public sealed class NetSpikeHarness : MonoBehaviour
    {
        private const string Channel = "NightWatch.Play.1";
        private readonly Queue<string> lines = new Queue<string>();
        private readonly Dictionary<ulong, ulong> approvedVoiceIds = new Dictionary<ulong, ulong>();
        private readonly HashSet<PlayerId> mutedSpeakers = new HashSet<PlayerId>();
        private SteamRuntime steam;
        private SteamLobbyService lobby;
        private NetworkManager manager;
        private SteamSocketsTransport transport;
        private PlayHost playHost;
        private PlayClient client;
        private SteamVoiceDevice voiceDevice;
        private HarnessVoiceSession voice;
        private SpikePacket view;
        private CommandEnvelope pending;
        private ulong localSteam;
        private double endingAt;
        private string lobbyText = "";
        private string status = "Initializing";
        private bool failed, ending, hostWasLost, fixtureSightBlocked;
        private bool openMic, micMuted;
        private bool voiceFocused = true;
        private Vector2 scroll;
        private void Start()
        {
            try
            {
                Application.runInBackground = true;
                steam = new SteamRuntime();
                // In the Editor use project root; in a player use the executable's directory.
                string root = Application.isEditor ? Directory.GetCurrentDirectory() : Path.GetDirectoryName(Application.dataPath);
                Directory.SetCurrentDirectory(root);
                steam.Initialize(root); localSteam = SteamUser.GetSteamID().m_SteamID;
                voiceDevice = new SteamVoiceDevice();
                if (FindFirstObjectByType<AudioListener>() == null) gameObject.AddComponent<AudioListener>();
                lobby = new SteamLobbyService(); lobby.Log += Log;
                lobby.Connected += hosting => TryAction(() => BeginNetwork(hosting));
                lobby.HostLost += reason =>
                {
                    StopVoice(); hostWasLost = true; status = reason; Log(reason);
                    if (manager != null) manager.Shutdown();
                };
                var go = new GameObject("NetSpike Network");
                transport = go.AddComponent<SteamSocketsTransport>();
                manager = go.AddComponent<NetworkManager>();
                manager.NetworkConfig = new NetworkConfig { NetworkTransport = transport, ConnectionApproval = true,
                    EnableSceneManagement = false, TickRate = 25, ClientConnectionBufferTimeout = 15 };
                manager.ConnectionApprovalCallback += Approve;
                manager.OnClientConnectedCallback += OnConnected;
                manager.OnClientDisconnectCallback += OnDisconnected;
                status = "Steam ready: " + localSteam; Log(status);
                string[] args = Environment.GetCommandLineArgs();
                if (SteamLobbyService.TryLaunchLobby(args, out ulong coldLobby)) lobby.Join(coldLobby);
                else
                {
                    SteamApps.GetLaunchCommandLine(out string launch, 4096);
                    if (SteamLobbyService.TryLaunchLobby(launch.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries), out coldLobby)) lobby.Join(coldLobby);
                }
            }
            catch (Exception ex) { failed = true; status = "Startup failed: " + ex.Message; Log(status); }
        }
        private void BeginNetwork(bool hosting)
        {
            if (manager.IsListening || manager.ShutdownInProgress) { Log("Wait for network shutdown before joining"); return; }
            StopVoice();
            approvedVoiceIds.Clear();
            hostWasLost = false; ending = false; view = null; pending = null; fixtureSightBlocked = false;
            client = new PlayClient(HostCommandGateway.Player(localSteam), new StopwatchClock(), SendServer);
            client.Subscribe(e => Log($"EVENT {e.Sequence} tick={e.SimulationTick} {e.Kind}"));
            client.ActionChanged += update => Log($"ACTION {update.CommandSequence} order={update.AuthorityOrder} {update.State} {update.Reason}");
            if (hosting)
            {
                var run = Guid.NewGuid();
                playHost = new PlayHost(localSteam, new StopwatchClock(), new HarnessAuthority(run), run, 0, Send,
                    _ => new WorldVector(1, 0, 0), InFixtureBounds, CaptureFixtureFacts,
                    (_, command) => command.Action == "Interact" && command.Target.Equals(InitialAnchors.FrontDoor) && command.Args.Count == 0);
                playHost.MovementRejected += (steamId, reason) => Log($"MOVEMENT {steamId} {reason}");
                playHost.AuthorityEvent += cue =>
                {
                    if (cue.Kind == "Fixture.IntentAccepted" && cue.AuthorityOrder.HasValue)
                        playHost.ReportAction(cue.AuthorityOrder.Value, PlayActionState.Succeeded, PlayReason.None);
                };
                if (!playHost.Connect(NetworkManager.ServerClientId, localSteam, out var reason))
                    throw new InvalidOperationException(reason);
                transport.AllowPeer = id => lobby.IsMember(id) &&
                    SteamFriends.GetFriendRelationship(new CSteamID(id)) == EFriendRelationship.k_EFriendRelationshipFriend;
                if (!manager.StartHost()) { lobby.MarkEnded(); lobby.Leave(); throw new InvalidOperationException("NGO StartHost failed"); }
            }
            else
            {
                playHost = null;
                transport.TargetSteamId = lobby.OriginalHost;
                if (!manager.StartClient()) { lobby.Leave(); throw new InvalidOperationException("NGO StartClient failed"); }
            }
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Channel, Receive);
            Func<PlayerId, VoiceFacts?> hostFacts = hosting ? new Func<PlayerId, VoiceFacts?>(HostVoiceFacts) : null;
            voice = new HarnessVoiceSession(manager, HostCommandGateway.Player(localSteam), voiceDevice,
                transform, mutedSpeakers, RenderedVoiceMix, hostFacts);
            voice.Capture.SetMode(openMic ? VoiceMode.OpenMic : VoiceMode.PushToTalk);
            voice.Capture.SetLocalMuted(micMuted);
            if (hosting) voice.Join(NetworkManager.ServerClientId, HostCommandGateway.Player(localSteam));
            status = hosting ? "Hosting; waiting for ready players" : "Connecting to original host " + lobby.OriginalHost;
            Log(status);
        }
        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            ulong id = request.ClientNetworkId;
            if (id == NetworkManager.ServerClientId)
            { response.Approved = true; response.CreatePlayerObject = false; response.Pending = false; return; }
            ulong steamId = manager.GetTransportIdFromClientId(id);
            string reason = "Not an authenticated member of this lobby";
            bool allowed = !ending && steamId != ulong.MaxValue && lobby.IsMember(steamId) &&
                playHost.Connect(id, steamId, out reason);
            response.Approved = allowed; response.CreatePlayerObject = false; response.Pending = false;
            response.Reason = allowed ? "" : reason;
            if (allowed) approvedVoiceIds[id] = steamId;
            else transport.SetRemoteCloseReason(steamId, reason);
            Log("Approval " + steamId + ": " + (allowed ? "accepted" : reason));
        }

        private void OnConnected(ulong id)
        {
            Log("NGO connected " + id);
            if (!manager.IsServer) return;
            playHost?.SendFull(id);
            if (approvedVoiceIds.TryGetValue(id, out ulong steamId))
            {
                approvedVoiceIds.Remove(id);
                voice?.Join(id, HostCommandGateway.Player(steamId));
            }
        }

        private void OnDisconnected(ulong id)
        {
            approvedVoiceIds.Remove(id);
            if (playHost != null && id != NetworkManager.ServerClientId && !ending)
            {
                playHost.Disconnect(id);
                voice?.Leave(id);
                Log("Shared grace remaining " + playHost.Roster.GraceRemaining.ToString("F1"));
            }
            else if (playHost == null)
            {
                StopVoice();
                string reason = manager.DisconnectReason;
                if (string.IsNullOrWhiteSpace(reason)) reason = transport.LastDisconnectReason;
                status = hostWasLost ? status : "Disconnected: " + (string.IsNullOrWhiteSpace(reason) ? "host unavailable or connection lost; use Reconnect" : reason);
                Log(status); view = null; client = null;
            }
            else if (id == NetworkManager.ServerClientId) StopVoice();
        }

        private void Update()
        {
            if (failed || steam == null || !steam.Initialized) return;
            try
            {
                steam.Pump();
                if (manager == null) return;
                if (!ending && manager.IsConnectedClient) client?.Pump();
                if (voice == null) voiceDevice?.DiscardPending();
                else voice.Pump(!ending && manager.IsConnectedClient && view != null && view.Started);
                if (!manager.IsServer || playHost == null) return;
                if (ending)
                {
                    if (Time.realtimeSinceStartupAsDouble >= endingAt)
                    {
                        manager.Shutdown(); lobby.Leave(); playHost = null; client = null; view = null;
                    }
                    return;
                }
                playHost.Advance();
                if (playHost.Roster.EndReason != null) EndHost(playHost.Roster.EndReason);
            }
            catch (Exception ex) { Log("Harness error: " + ex.Message); EndHost("Host harness error; session ended"); }
        }
        private void Receive(ulong sender, FastBufferReader reader)
        {
            try
            {
                reader.ReadValueSafe(out int length);
                if (length < 1 || length > SpikeWire.MaxBytes || reader.Length - reader.Position != length) throw new InvalidDataException("Invalid wire length");
                var bytes = new byte[length]; reader.ReadBytesSafe(ref bytes, length);
                Handle(sender, SpikeWire.Decode(bytes));
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is InvalidOperationException || ex is OverflowException)
            { Log("Rejected malformed message from " + sender + ": " + ex.Message); }
        }
        private void Handle(ulong sender, SpikePacket packet)
        {
            if (manager.IsServer)
            {
                if (!ending) playHost?.Receive(sender, packet);
            }
            else if (sender == NetworkManager.ServerClientId) Apply(packet);
        }

        private void Apply(SpikePacket packet)
        {
            if (packet.Kind == SpikeMessage.End)
            {
                StopVoice(); hostWasLost = true; status = packet.Text; Log(status); view = null; client = null;
                if (!manager.IsServer) manager.Shutdown();
                return;
            }
            if (client == null) return;
            client.Receive(packet);
            if (packet.Kind != SpikeMessage.PlaySnapshot || !ReferenceEquals(client.Session, packet)) return;
            bool initial = view == null;
            view = client.Session;
            if (pending != null && view.NextSequence > pending.Sequence) pending = null;
            status = view.Paused ? "Paused for reconnect" : view.Started ? "Run active" : "Ready roster: 2 to 4 players";
            if (initial) Log($"FULL SNAPSHOT run={view.Snapshot.RunId} revision={view.Snapshot.Revision} tick={view.Snapshot.SimulationTick} watermark={view.Snapshot.LastEventSequence} nextSeq={view.NextSequence}");
        }

        private void SendServer(SpikePacket packet)
        {
            if (!manager.IsListening || !manager.IsConnectedClient) { Log("Not connected"); return; }
            if (manager.IsServer) Handle(NetworkManager.ServerClientId, packet); else Send(NetworkManager.ServerClientId, packet);
        }
        private void Send(ulong id, SpikePacket packet)
        {
            if (manager.IsServer && id == NetworkManager.ServerClientId) { Apply(packet); return; }
            var bytes = SpikeWire.Encode(packet);
            using var writer = new FastBufferWriter(bytes.Length + 4, Allocator.Temp);
            writer.WriteValueSafe(bytes.Length); writer.WriteBytesSafe(bytes);
            var delivery = packet.Kind == SpikeMessage.Motion || packet.Kind == SpikeMessage.Poses
                ? NetworkDelivery.Unreliable : NetworkDelivery.ReliableFragmentedSequenced;
            manager.CustomMessagingManager.SendNamedMessage(Channel, id, writer, delivery);
        }
        private void Broadcast(SpikePacket packet)
        { foreach (ulong id in manager.ConnectedClientsIds.ToArray()) Send(id, packet); }
        private void Interact()
        {
            if (view == null) return;
            if (pending == null) pending = new CommandEnvelope(ContractVersion.Current, view.Snapshot.RunId, view.Snapshot.Epoch,
                view.NextSequence, "Interact", InitialAnchors.FrontDoor, new Dictionary<string, string>());
            client.SendAction(pending);
        }
        private static bool InFixtureBounds(WorldVector point) =>
            point.Y == 0 && Math.Abs(point.X) <= 12 && Math.Abs(point.Z) <= 12;

        private VoiceFacts? HostVoiceFacts(PlayerId player)
        {
            foreach (var slot in playHost.Roster.Slots)
            {
                if (slot.Connected && HostCommandGateway.Player(slot.SteamId).Equals(player))
                    return new VoiceFacts(playHost.ReadPose(slot.SteamId).Position);
            }
            return null;
        }

        private VoiceMix RenderedVoiceMix(PlayerId speaker)
        {
            if (client == null || !client.TryReadPlayerPose(HostCommandGateway.Player(localSteam), out var listener) ||
                !client.TryReadPlayerPose(speaker, out var source)) return default;
            var right = new WorldVector(listener.Forward.Z, 0, -listener.Forward.X);
            return VoiceSpatial.Evaluate(listener.Position, source.Position, right);
        }

        private void SetVoiceFixtureRange(ulong speaker, bool near)
        {
            playHost.TryRelocateHostPlayer(localSteam, new WorldVector(near ? 0 : -10, 0, 0));
            playHost.TryRelocateHostPlayer(speaker, new WorldVector(near ? 1 : 10, 0, 0));
        }

        private WorldFacts CaptureFixtureFacts(long tick, IReadOnlyList<PoseFact> poses)
        {
            var reach = poses.Select(pose => new ReachFact(pose.Player, InitialAnchors.FrontDoor,
                pose.Position.X * pose.Position.X + pose.Position.Z * pose.Position.Z <= 4, !fixtureSightBlocked)).ToArray();
            return new WorldFacts(tick, poses, reach, Array.Empty<ContactFact>());
        }

        private void EndHost(string reason)
        {
            if (manager == null || !manager.IsServer || ending) return;
            ending = true; StopVoice(); playHost?.Roster.End(reason); lobby.MarkEnded();
            Broadcast(new SpikePacket { Kind = SpikeMessage.End, Text = reason });
            status = reason; endingAt = Time.realtimeSinceStartupAsDouble + 0.5;
        }
        private void Log(string text)
        {
            string line = DateTime.Now.ToString("HH:mm:ss") + " " + text;
            lines.Enqueue(line); while (lines.Count > 160) lines.Dequeue(); Debug.Log("[NetSpike] " + line);
        }
        private void OnGUI()
        {
            float scale = Mathf.Max(0.4f, Mathf.Min(Screen.width / 1100f, Screen.height / 800f));
            GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1));
            GUILayout.BeginArea(new Rect(16, 16, 1060, 760), GUI.skin.box);
            GUILayout.Label("NIGHT WATCH HOUSE / AUTHORITATIVE PLAY / App 480");
            GUILayout.Label(status); GUILayout.Label("Front door fixture · move beyond 2 m to test reach");
            GUI.enabled = !failed && lobby != null && manager != null && !ending;
            GUILayout.BeginHorizontal();
            bool available = GUI.enabled;
            GUI.enabled = available && !lobby.Busy && !lobby.Lobby.IsValid() && !manager.IsListening && !manager.ShutdownInProgress;
            if (GUILayout.Button("Host", GUILayout.Height(34))) TryAction(() => { lobby.Host(); status = "Creating friends-only lobby..."; });
            GUI.enabled = available && lobby.Lobby.IsValid();
            if (GUILayout.Button("Invite friend", GUILayout.Height(34))) TryAction(() => lobby.Invite());
            GUI.enabled = available;
            GUILayout.Label("Lobby ID", GUILayout.Width(65)); lobbyText = GUILayout.TextField(lobbyText, GUILayout.Width(210));
            GUI.enabled = available && !lobby.Busy && !lobby.Lobby.IsValid() && !manager.IsListening && !manager.ShutdownInProgress;
            if (GUILayout.Button("Join lobby ID", GUILayout.Height(34))) TryAction(() => { if (!ulong.TryParse(lobbyText, out ulong id)) throw new ArgumentException("Enter a numeric Steam lobby ID"); lobby.Join(id); status = "Joining lobby..."; });
            GUILayout.EndHorizontal(); GUILayout.BeginHorizontal();
            GUI.enabled = available && view != null && !view.Started;
            if (GUILayout.Button("Ready", GUILayout.Height(34))) SendServer(new SpikePacket { Kind = SpikeMessage.Ready, Ready = true });
            GUI.enabled = view != null && view.Started && !view.Paused && !ending;
            if (GUILayout.Button("Interact / retry pending", GUILayout.Height(34))) Interact();
            if (GUILayout.Button("Move -X", GUILayout.Height(34))) client.SetMovement(new WorldVector(-1, 0, 0));
            if (GUILayout.Button("Stop", GUILayout.Height(34))) client.SetMovement(default);
            if (GUILayout.Button("Move +X", GUILayout.Height(34))) client.SetMovement(new WorldVector(1, 0, 0));
            GUI.enabled = manager != null && manager.IsListening && !ending;
            if (GUILayout.Button("Drop connection", GUILayout.Height(34)))
            { if (manager.IsServer) EndHost("Host exited; session ended (no host migration)"); else { StopVoice(); manager.Shutdown(); view = null; Log("Local drop; click Reconnect"); } }
            GUI.enabled = !failed && manager != null && !manager.IsListening && !manager.ShutdownInProgress && lobby != null && lobby.Lobby.IsValid() && !hostWasLost;
            if (GUILayout.Button("Reconnect", GUILayout.Height(34))) TryAction(() => BeginNetwork(false));
            GUI.enabled = !failed && manager != null && !manager.IsListening && !manager.ShutdownInProgress && lobby != null;
            if (GUILayout.Button("Leave / reset", GUILayout.Height(34))) { lobby.Leave(); view = null; status = "Steam ready"; }
            GUILayout.EndHorizontal(); GUI.enabled = true;
            if (lobby != null) GUILayout.Label("Lobby " + lobby.Lobby.m_SteamID + " / original host " + lobby.OriginalHost);
            DrawVoiceControls();
            if (view != null)
            {
                GUILayout.Label($"Shared reconnect budget: {view.Grace:F1}s / next command: {view.NextSequence} / tick: {view.Snapshot.SimulationTick}");
                if (view.Snapshot.Private != null) GUILayout.Label("Retained private marker: " + view.Snapshot.Private.PrivateResult);
                if (!manager.IsServer && manager.IsConnectedClient) GUILayout.Label("Steam socket RTT: " + transport.GetCurrentRtt(0) + " ms");
                foreach (var slot in view.Slots)
                {
                    var player = HostCommandGateway.Player(slot.SteamId);
                    string position = slot.Connected && client.TryReadPose(player, out var corrected) ? $"   x={corrected.X:F2} m" : "";
                    GUILayout.BeginHorizontal();
                    GUILayout.Label($"{slot.SteamId}   connected={slot.Connected}   ready={slot.Ready}   expired={slot.Expired}{position}");
                    if (voice != null && slot.Connected && slot.SteamId != localSteam) DrawSpeakerControls(slot.SteamId, player);
                    GUILayout.EndHorizontal();
                }
            }
            if (manager != null && manager.IsServer && playHost != null)
                fixtureSightBlocked = GUILayout.Toggle(fixtureSightBlocked, "Block host front door line of sight");
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(420)); foreach (string line in lines) GUILayout.Label(line); GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawVoiceControls()
        {
            if (voice == null) return;
            GUILayout.BeginHorizontal();
            bool nextOpen = GUILayout.Toggle(openMic, "Open mic");
            if (nextOpen != openMic)
            {
                openMic = nextOpen;
                voice.Capture.SetMode(openMic ? VoiceMode.OpenMic : VoiceMode.PushToTalk);
            }
            bool nextMuted = GUILayout.Toggle(micMuted, "Mute my mic");
            if (nextMuted != micMuted)
            {
                micMuted = nextMuted;
                voice.Capture.SetLocalMuted(micMuted);
            }
            GUI.enabled = voiceFocused && !openMic && !micMuted && view != null && view.Started;
            bool held = GUILayout.RepeatButton("Hold to talk");
            if (Event.current.type == EventType.Repaint || Event.current.rawType == EventType.MouseUp)
                voice.Capture.SetPtt(GUI.enabled && held && Event.current.rawType != EventType.MouseUp);
            GUI.enabled = true;
            var capture = voice.Capture;
            GUILayout.Label($"Mic {capture.MicLevel:P0}   {(capture.IsSpeaking ? "Speaking" : capture.IsCapturing ? "Listening" : "Idle")}");
            GUILayout.EndHorizontal();
        }

        private void DrawSpeakerControls(ulong steamId, PlayerId player)
        {
            var mix = RenderedVoiceMix(player);
            bool isMuted = mutedSpeakers.Contains(player);
            bool next = GUILayout.Toggle(isMuted, "Mute");
            if (next != isMuted) voice.SetListenerMuted(player, next);
            var range = mix.Gain == 0 ? "Far" : mix.Gain >= .999f ? "Near" : "Falloff";
            GUILayout.Label(voice.IsSpeaking(player) ? range + " · Speaking" : range);
            if (playHost != null)
            {
                if (GUILayout.Button("Near")) SetVoiceFixtureRange(steamId, near: true);
                if (GUILayout.Button("Far")) SetVoiceFixtureRange(steamId, near: false);
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            voiceFocused = focused;
            if (!focused) voice?.Capture.SetPtt(false);
        }

        private void OnDisable() => voice?.Capture.SetConnected(false);

        private void StopVoice()
        {
            voice?.Dispose();
            voice = null;
        }
        private void TryAction(Action action) { try { action(); } catch (Exception ex) { status = ex.Message; Log(status); } }
        private void OnApplicationQuit()
        {
            // The transport close reason and lobby departure are fallback signals if the End packet cannot flush.
            if (steam != null && steam.Initialized && manager != null && manager.IsServer) lobby?.MarkEnded();
            Cleanup();
        }
        private void OnDestroy() => Cleanup();
        private void Cleanup()
        {
            StopVoice();
            if (manager != null)
            {
                manager.ConnectionApprovalCallback -= Approve;
                manager.OnClientConnectedCallback -= OnConnected;
                manager.OnClientDisconnectCallback -= OnDisconnected;
                manager.Shutdown();
                // Unity shutdown is deferred; release all native sockets BEFORE SteamAPI.Shutdown.
                if (steam != null && steam.Initialized && transport != null) transport.Shutdown();
                Destroy(manager.gameObject); manager = null;
            }
            lobby?.Dispose(); lobby = null; steam?.Dispose(); steam = null;
        }

        private sealed class HarnessAuthority : IRunAuthority
        {
            private readonly FakeRunAuthority fixture;
            private readonly Dictionary<PlayerId, PlayerView> markers = new Dictionary<PlayerId, PlayerView>();

            public HarnessAuthority(Guid run) => fixture = new FakeRunAuthority(run, 0);

            public void Enqueue(AcceptedIntent intent) => fixture.Enqueue(intent);

            public void ApplyRoster(RosterEvent update)
            {
                fixture.ApplyRoster(update);
                if (update.Connected && !markers.ContainsKey(update.Player))
                    markers.Add(update.Player, new PlayerView(update.Player, new[] { new ItemStack("Fixture.ReconnectMarker", 1) },
                        1, false, "Fixture.Marker:" + Guid.NewGuid().ToString("N")));
            }

            public void Step(long simulationTick, WorldFacts facts) => fixture.Step(simulationTick, facts);
            public IReadOnlyList<RunEvent> DrainEvents() => fixture.DrainEvents();

            public RunSnapshot ReadSnapshot(PlayerId player)
            {
                var source = fixture.ReadSnapshot(player);
                markers.TryGetValue(player, out var marker);
                return new RunSnapshot(source.Version, source.RunId, source.Epoch, source.Revision, source.SimulationTick,
                    source.LastEventSequence, source.Phase, source.DeadlineTick, source.Integrity, source.Roster,
                    source.Entries, source.Stash, source.Threats, marker);
            }
        }
    }
}
