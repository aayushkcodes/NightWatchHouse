using System;
using System.Globalization;
using Steamworks;

namespace NightWatch.Network.Steam
{
    public sealed class SteamLobbyService : IDisposable
    {
        public const string Protocol = "nightwatch-spike-1";
        private readonly CallResult<LobbyCreated_t> created;
        private readonly CallResult<LobbyEnter_t> entered;
        private readonly Callback<GameLobbyJoinRequested_t> invite;
        private readonly Callback<LobbyChatUpdate_t> membership;
        private bool pending;
        public SteamLobbyService()
        {
            created = CallResult<LobbyCreated_t>.Create(OnCreated);
            entered = CallResult<LobbyEnter_t>.Create(OnEntered);
            invite = Callback<GameLobbyJoinRequested_t>.Create(x => Join(x.m_steamIDLobby.m_SteamID));
            membership = Callback<LobbyChatUpdate_t>.Create(OnMembership);
        }
        public CSteamID Lobby { get; private set; }
        public ulong OriginalHost { get; private set; }
        public bool IsHost => OriginalHost == SteamUser.GetSteamID().m_SteamID;
        public bool Busy => pending;
        public event Action<bool> Connected;
        public event Action<string> Log;
        public event Action<string> HostLost;
        public void Host()
        {
            if (pending || Lobby.IsValid()) throw new InvalidOperationException("Leave the current lobby before hosting.");
            pending = true;
            created.Set(SteamMatchmaking.CreateLobby(ELobbyType.k_ELobbyTypeFriendsOnly, 4));
        }
        private void OnCreated(LobbyCreated_t result, bool ioFailure)
        {
            pending = false;
            if (ioFailure || result.m_eResult != EResult.k_EResultOK) { Log?.Invoke("Create lobby failed: " + result.m_eResult); return; }
            Lobby = new CSteamID(result.m_ulSteamIDLobby);
            OriginalHost = SteamUser.GetSteamID().m_SteamID;
            bool ok = SteamMatchmaking.SetLobbyData(Lobby, "nwh.protocol", Protocol);
            ok &= SteamMatchmaking.SetLobbyData(Lobby, "nwh.host", OriginalHost.ToString(CultureInfo.InvariantCulture));
            ok &= SteamMatchmaking.SetLobbyData(Lobby, "nwh.ended", "0");
            if (!ok) { Leave(); Log?.Invoke("Could not publish lobby metadata"); return; }
            Log?.Invoke("Friends-only lobby " + Lobby.m_SteamID + "; original host " + OriginalHost);
            Connected?.Invoke(true);
        }
        public void Join(ulong lobbyId)
        {
            if (pending || Lobby.IsValid()) { Log?.Invoke("Already in a lobby or join pending"); return; }
            if (!new CSteamID(lobbyId).IsLobby()) { Log?.Invoke("Invalid lobby ID"); return; }
            pending = true; entered.Set(SteamMatchmaking.JoinLobby(new CSteamID(lobbyId)));
        }
        private void OnEntered(LobbyEnter_t result, bool ioFailure)
        {
            pending = false;
            if (ioFailure || result.m_EChatRoomEnterResponse != (uint)EChatRoomEnterResponse.k_EChatRoomEnterResponseSuccess)
            { Log?.Invoke("Join lobby rejected: " + (EChatRoomEnterResponse)result.m_EChatRoomEnterResponse); return; }
            Lobby = new CSteamID(result.m_ulSteamIDLobby);
            if (SteamMatchmaking.GetLobbyData(Lobby, "nwh.protocol") != Protocol ||
                SteamMatchmaking.GetLobbyData(Lobby, "nwh.ended") != "0" ||
                !ulong.TryParse(SteamMatchmaking.GetLobbyData(Lobby, "nwh.host"), out ulong host) ||
                host == SteamUser.GetSteamID().m_SteamID || !IsMember(host))
            { Leave(); Log?.Invoke("Wrong protocol or original host no longer available; session ended"); return; }
            OriginalHost = host; Connected?.Invoke(false);
        }
        public bool IsMember(ulong id)
        {
            if (!Lobby.IsValid()) return false;
            for (int i = 0; i < SteamMatchmaking.GetNumLobbyMembers(Lobby); i++)
                if (SteamMatchmaking.GetLobbyMemberByIndex(Lobby, i).m_SteamID == id) return true;
            return false;
        }
        private void OnMembership(LobbyChatUpdate_t update)
        {
            if (update.m_ulSteamIDLobby != Lobby.m_SteamID || OriginalHost == 0 || IsHost) return;
            if (!IsMember(OriginalHost)) HostLost?.Invoke("Original host left Steam lobby; session ended (no migration)");
        }
        public void Invite() { if (Lobby.IsValid()) SteamFriends.ActivateGameOverlayInviteDialog(Lobby); }
        public void MarkEnded()
        {
            if (Lobby.IsValid() && IsHost)
            { SteamMatchmaking.SetLobbyData(Lobby, "nwh.ended", "1"); SteamMatchmaking.SetLobbyJoinable(Lobby, false); }
        }
        public static bool TryLaunchLobby(string[] args, out ulong lobby)
        {
            lobby = 0;
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "+connect_lobby") return ulong.TryParse(args[i + 1], out lobby) && new CSteamID(lobby).IsLobby();
            return false;
        }
        public void Leave()
        {
            if (Lobby.IsValid()) SteamMatchmaking.LeaveLobby(Lobby);
            Lobby = CSteamID.Nil; OriginalHost = 0;
        }
        public void Dispose() { Leave(); created.Dispose(); entered.Dispose(); invite.Dispose(); membership.Dispose(); }
    }
}
