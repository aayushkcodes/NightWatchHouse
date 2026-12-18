using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Fixtures;
using NightWatch.Network.Replication;
using NightWatch.Network.Roster;
using NightWatch.Network.Steam;
using Steamworks;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NightWatch.Bootstrap
{
    /// <summary>Disposable developer harness. Composes fixtures, never Simulation/World/Presentation.</summary>
    public sealed class NetSpikeHarness : MonoBehaviour
    {
        private const string Channel = "NightWatch.Spike.1";
        private readonly Queue<string> lines = new Queue<string>();
        private readonly Dictionary<ulong, ulong> identities = new Dictionary<ulong, ulong>();
        private readonly Dictionary<ulong, PlayerView> retainedViews = new Dictionary<ulong, PlayerView>();
        private SteamRuntime steam;
        private SteamLobbyService lobby;
        private NetworkManager manager;
        private SteamSocketsTransport transport;
        private RosterService roster;
        private HostCommandGateway gateway;
        private FakeRunAuthority authority;
        private SpikeRunClient client;
        private SpikePacket view;
        private CommandEnvelope pending;
        private ulong localSteam;
        private long tick, revision;
        private double nextStep, nextSnapshot;
        private double endingAt;
        private string lobbyText = "";
        private string status = "Initializing";
        private bool failed, ending, hostWasLost;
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
                lobby = new SteamLobbyService(); lobby.Log += Log;
                lobby.Connected += hosting => TryAction(() => BeginNetwork(hosting));
                lobby.HostLost += reason => { hostWasLost = true; status = reason; Log(reason); if (manager != null) manager.Shutdown(); };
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
            hostWasLost = false; ending = false; view = null; pending = null; identities.Clear();
            client = new SpikeRunClient(HostCommandGateway.Player(localSteam), c => SendServer(new SpikePacket { Kind = SpikeMessage.Command, Command = c }));
            client.Subscribe(e => Log($"EVENT {e.Sequence} order={e.AuthorityOrder} tick={e.SimulationTick} {e.Kind}"));
            if (hosting)
            {
                retainedViews.Clear(); RetainFixtureView(localSteam);
                var run = Guid.NewGuid(); roster = new RosterService(localSteam, new StopwatchClock());
                roster.Join(localSteam, out _); authority = new FakeRunAuthority(run, 0);
                gateway = new HostCommandGateway(authority, roster, run, 0);
                gateway.ApplyRoster(localSteam, true); gateway.SetInitialHostPosition(localSteam, new WorldVector(1, 0, 0));
                tick = revision = 0; nextStep = nextSnapshot = Time.realtimeSinceStartupAsDouble;
                transport.AllowPeer = id => lobby.IsMember(id) &&
                    SteamFriends.GetFriendRelationship(new CSteamID(id)) == EFriendRelationship.k_EFriendRelationshipFriend;
                if (!manager.StartHost()) { lobby.MarkEnded(); lobby.Leave(); throw new InvalidOperationException("NGO StartHost failed"); }
            }
            else
            {
                roster = null; gateway = null; authority = null;
                transport.TargetSteamId = lobby.OriginalHost;
                if (!manager.StartClient()) { lobby.Leave(); throw new InvalidOperationException("NGO StartClient failed"); }
            }
            manager.CustomMessagingManager.RegisterNamedMessageHandler(Channel, Receive);
            status = hosting ? "Hosting; waiting for ready players" : "Connecting to original host " + lobby.OriginalHost;
            Log(status);
        }
        private void Approve(NetworkManager.ConnectionApprovalRequest request, NetworkManager.ConnectionApprovalResponse response)
        {
            ulong id = request.ClientNetworkId;
            if (id == NetworkManager.ServerClientId)
            { identities[id] = localSteam; response.Approved = true; response.CreatePlayerObject = false; response.Pending = false; return; }
            ulong steamId = manager.GetTransportIdFromClientId(id);
            string reason = "Not an authenticated member of this lobby";
            bool allowed = steamId != ulong.MaxValue && lobby.IsMember(steamId) && roster.Join(steamId, out reason);
            response.Approved = allowed; response.CreatePlayerObject = false; response.Pending = false;
            response.Reason = allowed ? "" : reason;
            if (!allowed) transport.SetRemoteCloseReason(steamId, reason);
            if (allowed)
            {
                identities[id] = steamId; gateway.ApplyRoster(steamId, true);
                RetainFixtureView(steamId);
                // Static door/spawn host facts, not peer coordinates or a gameplay movement system.
                gateway.SetInitialHostPosition(steamId, new WorldVector(1, 0, 0));
            }
            Log("Approval " + steamId + ": " + (allowed ? "accepted" : reason));
        }
        private void OnConnected(ulong id)
        {
            Log("NGO connected " + id);
            if (manager.IsServer)
            {
                // A fresh full view is always sent before this peer may send an interaction.
                PublishState();
            }
        }
        private void OnDisconnected(ulong id)
        {
            if (authority != null && identities.TryGetValue(id, out ulong steamId) && steamId != localSteam)
            {
                identities.Remove(id); roster.Disconnect(steamId); gateway.ApplyRoster(steamId, false);
                Log("Reserved " + steamId + "; remaining shared grace " + roster.GraceRemaining.ToString("F1"));
            }
            else if (authority == null)
            {
                string reason = manager.DisconnectReason;
                if (string.IsNullOrWhiteSpace(reason)) reason = transport.LastDisconnectReason;
                status = hostWasLost ? status : "Disconnected: " + (string.IsNullOrWhiteSpace(reason) ? "host unavailable or connection lost; use Reconnect" : reason);
                Log(status); view = null;
            }
        }
        private void Update()
        {
            if (failed || steam == null || !steam.Initialized) return;
            try
            {
                steam.Pump();
                if (manager == null || !manager.IsServer || authority == null) return;
                if (ending)
                {
                    if (Time.realtimeSinceStartupAsDouble >= endingAt) { manager.Shutdown(); lobby.Leave(); authority = null; roster = null; status = "Host ended session"; }
                    return;
                }
                roster.Tick();
                if (roster.CanStart && roster.Start()) Log("All ready; run started");
                double now = Time.realtimeSinceStartupAsDouble;
                if (now >= nextStep)
                {
                    nextStep = now + 1.0 / ContractVersion.SimulationHz;
                    if (!roster.Paused)
                    {
                        tick++; authority.Step(tick, new WorldFacts(tick, Array.Empty<PoseFact>(), Array.Empty<ReachFact>(), Array.Empty<ContactFact>()));
                        foreach (var e in authority.DrainEvents()) Broadcast(new SpikePacket { Kind = SpikeMessage.Event, Event = e });
                    }
                }
                if (now >= nextSnapshot) { nextSnapshot = now + 0.2; PublishState(); }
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
                if (ending || !identities.TryGetValue(sender, out ulong steamId)) return;
                if (packet.Kind == SpikeMessage.Ready) roster.SetReady(steamId, packet.Ready);
                else if (packet.Kind == SpikeMessage.Command)
                {
                    string result = gateway.Admit(steamId, packet.Command);
                    Send(sender, new SpikePacket { Kind = SpikeMessage.Receipt, Text = result });
                    Log("COMMAND " + steamId + " seq=" + packet.Command.Sequence + " " + result);
                }
                else Log("Rejected client packet kind " + packet.Kind);
            }
            else if (sender == NetworkManager.ServerClientId) Apply(packet);
        }
        private void Apply(SpikePacket packet)
        {
            if (packet.Kind == SpikeMessage.Snapshot)
            {
                bool initial = client.ReadSnapshot() == null;
                if (!client.Apply(packet.Snapshot)) return;
                view = packet;
                if (pending != null && packet.NextSequence > pending.Sequence) pending = null;
                status = packet.Paused ? "Paused: fewer than 2 connected players" : packet.Started ? "Run active" : "Ready roster: 2 to 4 players";
                if (initial) Log($"FULL SNAPSHOT run={packet.Snapshot.RunId} revision={packet.Snapshot.Revision} tick={packet.Snapshot.SimulationTick} watermark={packet.Snapshot.LastEventSequence} nextSeq={packet.NextSequence}");
            }
            else if (packet.Kind == SpikeMessage.Event) client.Deliver(packet.Event);
            else if (packet.Kind == SpikeMessage.Receipt) Log("RECEIPT " + packet.Text);
            else if (packet.Kind == SpikeMessage.End) { hostWasLost = true; status = packet.Text; Log(status); if (!manager.IsServer) manager.Shutdown(); view = null; }
        }
        private void PublishState()
        {
            if (ending || !manager.IsServer || authority == null) return;
            revision++;
            foreach (ulong id in manager.ConnectedClientsIds.ToArray())
            {
                if (!identities.TryGetValue(id, out ulong steamId)) continue;
                var s = authority.ReadSnapshot(HostCommandGateway.Player(steamId));
                // Connection roster can change while the fixture clock is paused. Keep a separate publication revision.
                var publicRoster = roster.Slots.Select(x => new RosterMember(HostCommandGateway.Player(x.SteamId), x.Connected,
                    x.Expired ? "Spike.Expired" : x.Ready ? "Spike.Ready" : "Spike.Waiting")).ToArray();
                var full = new RunSnapshot(s.Version, s.RunId, s.Epoch, revision, s.SimulationTick, s.LastEventSequence, s.Phase,
                    s.DeadlineTick, s.Integrity, publicRoster, s.Entries, s.Stash, s.Threats, s.Private ?? retainedViews[steamId]);
                Send(id, new SpikePacket { Kind = SpikeMessage.Snapshot, Snapshot = full, NextSequence = gateway.NextSequence(steamId),
                    Started = roster.Started, Paused = roster.Paused, Grace = roster.GraceRemaining, Slots = roster.Slots.ToArray() });
            }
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
            manager.CustomMessagingManager.SendNamedMessage(Channel, id, writer, NetworkDelivery.ReliableFragmentedSequenced);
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
        private void RetainFixtureView(ulong steamId)
        {
            // A visible per-player marker retained by the host through disconnects. No item rules.
            if (!retainedViews.ContainsKey(steamId)) retainedViews.Add(steamId, new PlayerView(HostCommandGateway.Player(steamId),
                new[] { new ItemStack("Fixture.ReconnectMarker", 1) }, 1, false, "Fixture.Marker:" + Guid.NewGuid().ToString("N")));
        }
        private void EndHost(string reason)
        {
            if (manager == null || !manager.IsServer || ending) return;
            ending = true; roster.End(reason); lobby.MarkEnded();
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
            GUILayout.Label("NIGHT WATCH HOUSE / STEAM NETWORK SPIKE / App 480");
            GUILayout.Label(status); GUILayout.Label("Fixture acknowledgement only. No gameplay rules or voice.");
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
            GUI.enabled = manager != null && manager.IsListening && !ending;
            if (GUILayout.Button("Drop connection", GUILayout.Height(34)))
            { if (manager.IsServer) EndHost("Host exited; session ended (no host migration)"); else { manager.Shutdown(); view = null; Log("Local drop; click Reconnect within shared grace"); } }
            GUI.enabled = !failed && manager != null && !manager.IsListening && !manager.ShutdownInProgress && lobby != null && lobby.Lobby.IsValid() && !hostWasLost;
            if (GUILayout.Button("Reconnect", GUILayout.Height(34))) TryAction(() => BeginNetwork(false));
            GUI.enabled = !failed && manager != null && !manager.IsListening && !manager.ShutdownInProgress && lobby != null;
            if (GUILayout.Button("Leave / reset", GUILayout.Height(34))) { lobby.Leave(); view = null; status = "Steam ready"; }
            GUILayout.EndHorizontal(); GUI.enabled = true;
            if (lobby != null) GUILayout.Label("Lobby " + lobby.Lobby.m_SteamID + " / original host " + lobby.OriginalHost);
            if (view != null)
            {
                GUILayout.Label($"Shared reconnect budget: {view.Grace:F1}s / next command: {view.NextSequence} / tick: {view.Snapshot.SimulationTick}");
                if (view.Snapshot.Private != null) GUILayout.Label("Retained private marker: " + view.Snapshot.Private.PrivateResult);
                if (!manager.IsServer && manager.IsConnectedClient) GUILayout.Label("Steam socket RTT: " + transport.GetCurrentRtt(0) + " ms");
                foreach (var slot in view.Slots) GUILayout.Label($"{slot.SteamId}   connected={slot.Connected}   ready={slot.Ready}   expired={slot.Expired}");
            }
            if (manager != null && manager.IsServer && roster != null)
            {
                GUILayout.Label("Host-only range fixture controls:");
                GUILayout.BeginHorizontal();
                foreach (var slot in roster.Slots.Where(x => x.Connected))
                {
                    if (GUILayout.Button(slot.SteamId + " near")) gateway.SetHostPosition(slot.SteamId, new WorldVector(1, 0, 0));
                    if (GUILayout.Button("far")) gateway.SetHostPosition(slot.SteamId, new WorldVector(10, 0, 0));
                }
                GUILayout.EndHorizontal();
            }
            scroll = GUILayout.BeginScrollView(scroll, GUILayout.Height(420)); foreach (string line in lines) GUILayout.Label(line); GUILayout.EndScrollView();
            GUILayout.EndArea();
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
    }
}
