using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace NightWatch.Network.Roster
{
    public interface IMonotonicClock { double Seconds { get; } }
    public sealed class StopwatchClock : IMonotonicClock
    {
        private readonly Stopwatch watch = Stopwatch.StartNew();
        public double Seconds => watch.Elapsed.TotalSeconds;
    }
    public sealed class RosterSlot
    {
        public ulong SteamId { get; internal set; }
        public bool Connected { get; internal set; }
        public bool Ready { get; internal set; }
        public bool Expired { get; internal set; }
    }
    /// <summary>Spike connection policy only. No gameplay/recovery rules. Single host thread.</summary>
    public sealed class RosterService
    {
        private readonly IMonotonicClock clock;
        private readonly Dictionary<ulong, RosterSlot> slots = new Dictionary<ulong, RosterSlot>();
        private double lastTime;
        private double grace = 60;
        public RosterService(ulong host, IMonotonicClock clock)
        {
            if (host == 0) throw new ArgumentOutOfRangeException(nameof(host));
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            Host = host; lastTime = clock.Seconds;
        }
        public ulong Host { get; }
        public bool Started { get; private set; }
        public string EndReason { get; private set; }
        public IReadOnlyList<RosterSlot> Slots => slots.Values.OrderBy(x => x.SteamId).ToArray();
        public int ConnectedCount => slots.Values.Count(x => x.Connected);
        public bool Paused => Started && ConnectedCount < 2;
        public double GraceRemaining { get { Tick(); return grace; } }
        public bool CanStart => EndReason == null && !Started && ConnectedCount >= 2 &&
            ConnectedCount <= 4 && slots.Values.All(x => x.Connected && x.Ready);
        public void Tick()
        {
            double now = clock.Seconds;
            if (double.IsNaN(now) || double.IsInfinity(now) || now < lastTime)
                throw new InvalidOperationException("Clock must be finite and monotonic.");
            if (Started && EndReason == null && slots.Values.Any(x => !x.Connected && !x.Expired))
                grace = Math.Max(0, grace - (now - lastTime));
            lastTime = now;
            if (Started && grace <= 0)
                foreach (var slot in slots.Values.Where(x => !x.Connected)) slot.Expired = true;
        }
        public bool Join(ulong steamId, out string reason)
        {
            Tick(); reason = null;
            if (EndReason != null) reason = EndReason;
            else if (steamId == 0) reason = "Invalid Steam identity";
            else if (slots.TryGetValue(steamId, out var slot))
            {
                if (slot.Connected) reason = "Identity already connected";
                else if (slot.Expired) reason = "Reconnect grace expired";
                else { slot.Connected = true; slot.Ready = false; return true; }
            }
            else if (Started) reason = "Run started; only reserved identities may rejoin";
            else if (slots.Count >= 4) reason = "Session full (4 players)";
            else
            {
                slots.Add(steamId, new RosterSlot { SteamId = steamId, Connected = true });
                return true;
            }
            return false;
        }
        public void Disconnect(ulong steamId)
        {
            Tick();
            if (steamId == Host) { End("Host exited; session ended (no host migration)"); return; }
            if (!slots.TryGetValue(steamId, out var slot) || !slot.Connected) return;
            if (!Started) slots.Remove(steamId);
            else { slot.Connected = false; slot.Ready = false; slot.Expired = grace <= 0; }
        }
        public bool SetReady(ulong steamId, bool ready)
        {
            Tick();
            if (Started || EndReason != null || !slots.TryGetValue(steamId, out var slot) || !slot.Connected) return false;
            slot.Ready = ready; return true;
        }
        public bool Start() { Tick(); if (!CanStart) return false; Started = true; return true; }
        public bool IsConnected(ulong steamId) => slots.TryGetValue(steamId, out var slot) && slot.Connected;
        public void End(string reason) { Tick(); EndReason = reason ?? "Session ended"; }
    }
}
