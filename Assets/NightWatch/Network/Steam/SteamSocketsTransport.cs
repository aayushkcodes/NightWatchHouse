using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using Steamworks;
using Unity.Netcode;
using UnityEngine;

namespace NightWatch.Network.Steam
{
    /// <summary>NGO adapter over ISteamNetworkingSockets P2P, not the legacy Steam P2P API.</summary>
    public sealed class SteamSocketsTransport : NetworkTransport
    {
        private readonly Dictionary<ulong, HSteamNetConnection> peers = new Dictionary<ulong, HSteamNetConnection>();
        private readonly Dictionary<ulong, string> closeReasons = new Dictionary<ulong, string>();
        private readonly Queue<(NetworkEvent type, ulong id, byte[] bytes)> events = new Queue<(NetworkEvent, ulong, byte[])>();
        private readonly IntPtr[] messages = new IntPtr[1];
        private Callback<SteamNetConnectionStatusChangedCallback_t> callback;
        private HSteamListenSocket listener;
        private bool server;
        private bool active;
        public ulong TargetSteamId { get; set; }
        public Func<ulong, bool> AllowPeer { get; set; }
        public string LastDisconnectReason { get; private set; }
        public void SetRemoteCloseReason(ulong steamId, string reason) => closeReasons[steamId] = reason;
        public override ulong ServerClientId => 0;
        public override void Initialize(NetworkManager networkManager = null)
        {
            callback?.Dispose();
            callback = Callback<SteamNetConnectionStatusChangedCallback_t>.Create(OnStatus);
        }
        public override bool StartServer()
        {
            server = true; active = true; LastDisconnectReason = null;
            listener = SteamNetworkingSockets.CreateListenSocketP2P(0, 0, null);
            return listener.m_HSteamListenSocket != 0;
        }
        public override bool StartClient()
        {
            server = false; active = true; LastDisconnectReason = null;
            var identity = new SteamNetworkingIdentity(); identity.SetSteamID(new CSteamID(TargetSteamId));
            var connection = SteamNetworkingSockets.ConnectP2P(ref identity, 0, 0, null);
            if (connection.m_HSteamNetConnection == 0) return false;
            peers[0] = connection; return true;
        }
        private void OnStatus(SteamNetConnectionStatusChangedCallback_t change)
        {
            if (!active) return;
            var state = change.m_info.m_eState;
            ulong identity = change.m_info.m_identityRemote.GetSteamID64();
            ulong id = server ? identity : 0;
            if (server && state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connecting)
            {
                if (change.m_info.m_hListenSocket != listener || identity == 0 || peers.Count >= 4 || peers.ContainsKey(id) || AllowPeer == null || !AllowPeer(identity))
                { SteamNetworkingSockets.CloseConnection(change.m_hConn, 1001, "Not an eligible lobby member or duplicate connection", false); return; }
                peers[id] = change.m_hConn;
                if (SteamNetworkingSockets.AcceptConnection(change.m_hConn) != EResult.k_EResultOK)
                { peers.Remove(id); SteamNetworkingSockets.CloseConnection(change.m_hConn, 1002, "Accept failed", false); }
            }
            if (!peers.TryGetValue(id, out var known) || known != change.m_hConn) return;
            if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_Connected)
            {
                // Identity is supplied by Steam's authenticated P2P connection, never message payload.
                if (!server && identity != TargetSteamId) { DisconnectLocalClient(); return; }
                events.Enqueue((NetworkEvent.Connect, id, null));
            }
            else if (state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ClosedByPeer ||
                     state == ESteamNetworkingConnectionState.k_ESteamNetworkingConnectionState_ProblemDetectedLocally)
            {
                LastDisconnectReason = change.m_info.m_szEndDebug;
                // Preserve final queued messages (notably NGO's rejection reason) before disconnect.
                for (int i = 0; i < 128 && TryRead(change.m_hConn, out var final); i++)
                    events.Enqueue((NetworkEvent.Data, id, final));
                SteamNetworkingSockets.CloseConnection(change.m_hConn, 0, "Closed", false);
                peers.Remove(id); events.Enqueue((NetworkEvent.Disconnect, id, null));
            }
        }
        public override void Send(ulong clientId, ArraySegment<byte> payload, NetworkDelivery networkDelivery)
        {
            if (!peers.TryGetValue(clientId, out var conn) || payload.Array == null) return;
            // Play requests unreliable delivery for replaceable motion and pose messages.
            bool unreliable = networkDelivery == NetworkDelivery.Unreliable;
            int flags = unreliable ? Constants.k_nSteamNetworkingSend_UnreliableNoDelay : Constants.k_nSteamNetworkingSend_Reliable;
            var pin = GCHandle.Alloc(payload.Array, GCHandleType.Pinned);
            try
            {
                var result = SteamNetworkingSockets.SendMessageToConnection(conn, IntPtr.Add(pin.AddrOfPinnedObject(), payload.Offset), (uint)payload.Count, flags, out _);
                if (unreliable && (result == EResult.k_EResultIgnored || result == EResult.k_EResultLimitExceeded)) return;
                if (result != EResult.k_EResultOK) Close(clientId, "Steam send failed: " + result, true);
            }
            finally { pin.Free(); }
        }
        public override NetworkEvent PollEvent(out ulong clientId, out ArraySegment<byte> payload, out float receiveTime)
        {
            receiveTime = Time.realtimeSinceStartup;
            if (events.Count > 0)
            {
                var item = events.Dequeue(); clientId = item.id; payload = new ArraySegment<byte>(item.bytes ?? Array.Empty<byte>()); return item.type;
            }
            foreach (var peer in peers.ToArray())
            {
                if (!TryRead(peer.Value, out var bytes)) continue;
                clientId = peer.Key; payload = new ArraySegment<byte>(bytes); return NetworkEvent.Data;
            }
            clientId = 0; payload = default; return NetworkEvent.Nothing;
        }
        private bool TryRead(HSteamNetConnection conn, out byte[] bytes)
        {
            bytes = null;
            if (SteamNetworkingSockets.ReceiveMessagesOnConnection(conn, messages, 1) <= 0) return false;
            try
            {
                var msg = Marshal.PtrToStructure<SteamNetworkingMessage_t>(messages[0]);
                if (msg.m_cbSize <= 0 || msg.m_cbSize > 65536) return false;
                bytes = new byte[msg.m_cbSize]; Marshal.Copy(msg.m_pData, bytes, 0, bytes.Length); return true;
            }
            finally { SteamNetworkingMessage_t.Release(messages[0]); }
        }
        private void Close(ulong id, string reason, bool notify, bool linger = false)
        {
            if (!peers.TryGetValue(id, out var conn)) return;
            if (linger) SteamNetworkingSockets.FlushMessagesOnConnection(conn);
            SteamNetworkingSockets.CloseConnection(conn, 1000, reason, linger); peers.Remove(id); closeReasons.Remove(id);
            if (notify) events.Enqueue((NetworkEvent.Disconnect, id, null));
        }
        public override void DisconnectRemoteClient(ulong clientId) => Close(clientId,
            closeReasons.TryGetValue(clientId, out var reason) ? reason : "Host disconnected client", false, true);
        public override void DisconnectLocalClient() => Close(0, "Client dropped connection", true);
        public override ulong GetCurrentRtt(ulong clientId)
        {
            if (!peers.TryGetValue(clientId, out var conn)) return 0;
            var status = new SteamNetConnectionRealTimeStatus_t(); var lanes = new SteamNetConnectionRealTimeLaneStatus_t();
            return SteamNetworkingSockets.GetConnectionRealTimeStatus(conn, ref status, 0, ref lanes) == EResult.k_EResultOK
                ? (ulong)Math.Max(0, status.m_nPing) : 0;
        }
        public override void Shutdown()
        {
            active = false;
            foreach (ulong id in peers.Keys.ToArray()) Close(id, server ? "Host exited; session ended" : "Client disconnected", false);
            if (listener.m_HSteamListenSocket != 0) SteamNetworkingSockets.CloseListenSocket(listener);
            listener = default; events.Clear(); closeReasons.Clear(); callback?.Dispose(); callback = null;
        }
    }
}
