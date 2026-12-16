using System;
using System.IO;
using Steamworks;

namespace NightWatch.Network.Steam
{
    /// <summary>Owned by the harness. One Steam API instance and callback pump per process.</summary>
    public sealed class SteamRuntime : IDisposable
    {
        public bool Initialized { get; private set; }
        public const uint AppId = 480;
        public void Initialize(string appIdDirectory)
        {
            if (Initialized) return;
            // Development harness only. Never silently overwrite somebody else's App ID.
            string path = Path.Combine(appIdDirectory, "steam_appid.txt");
            if (!File.Exists(path)) File.WriteAllText(path, "480\n");
            if (File.ReadAllText(path).Trim() != "480")
                throw new InvalidOperationException("steam_appid.txt must contain 480 for this spike: " + path);
            if (!Packsize.Test() || !DllCheck.Test()) throw new InvalidOperationException("Steamworks native DLL/packing mismatch; install the pinned Windows x64 package.");
            if (!SteamAPI.IsSteamRunning()) throw new InvalidOperationException("Steam is not running. Start Steam, sign in, then relaunch NetSpike.");
            if (!SteamAPI.Init()) throw new InvalidOperationException("Steam initialization failed. Check signed-in Steam account, App ID 480, working directory and steam_api64.dll.");
            Initialized = true;
            if (SteamUtils.GetAppID().m_AppId != AppId) { Dispose(); throw new InvalidOperationException("Wrong running Steam App ID; expected 480."); }
            if (!SteamUser.BLoggedOn()) { Dispose(); throw new InvalidOperationException("Steam is running but not logged on. Sign in online, then relaunch NetSpike."); }
            SteamNetworkingUtils.InitRelayNetworkAccess();
        }
        public void Pump() { if (Initialized) SteamAPI.RunCallbacks(); }
        public void Dispose() { if (Initialized) { SteamAPI.Shutdown(); Initialized = false; } }
    }
}
