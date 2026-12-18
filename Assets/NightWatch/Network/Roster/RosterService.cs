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
        internal double ReconnectDeadline { get; set; }

        internal RosterSlot Copy() => (RosterSlot)MemberwiseClone();
    }
    /// <summary>Session reservations and shared technical grace on the host thread.</summary>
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
        public IReadOnlyList<RosterSlot> Slots => slots.Values.OrderBy(x => x.SteamId).Select(x => x.Copy()).ToArray();
        public int ConnectedCount => slots.Values.Count(x => x.Connected);
        public bool Paused => Started && EndReason == null && (ConnectedCount < 2 ||
            (grace > 0 && slots.Values.Any(IsReserved)));
        public double GraceRemaining { get { Tick(); return grace; } }
        public bool CanStart => EndReason == null && !Started && ConnectedCount >= 2 &&
            ConnectedCount <= 4 && slots.Values.All(x => x.Connected && x.Ready);
        public void Tick()
        {
            double now = clock.Seconds;
            if (double.IsNaN(now) || double.IsInfinity(now) || now < lastTime)
                throw new InvalidOperationException("Clock must be finite and monotonic.");
            if (Started && EndReason == null)
            {
                double latestDeadline = slots.Values.Where(IsReserved)
                    .Select(x => x.ReconnectDeadline).DefaultIfEmpty(lastTime).Max();
                grace = Math.Max(0, grace - Math.Max(0, Math.Min(now, latestDeadline) - lastTime));
                foreach (var slot in slots.Values.Where(IsReserved))
                    if (now >= slot.ReconnectDeadline) slot.Expired = true;
                if (ConnectedCount < 2 && !slots.Values.Any(IsReserved))
                    EndReason = "Session interrupted; reconnect lease expired";
            }
            lastTime = now;
        }
        public bool Join(ulong steamId, out string reason)
        {
            Tick(); reason = null;
            if (EndReason != null) reason = EndReason;
            else if (steamId == 0) reason = "Invalid Steam identity";
            else if (slots.TryGetValue(steamId, out var slot))
            {
                if (slot.Connected) reason = "Identity already connected";
                else if (slot.Expired) reason = "Reconnect lease expired";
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
            else
            {
                slot.Connected = false;
                slot.Ready = false;
                slot.ReconnectDeadline = lastTime + 60;
            }
        }
        public bool SetReady(ulong steamId, bool ready)
        {
            Tick();
            if (Started || EndReason != null || !slots.TryGetValue(steamId, out var slot) || !slot.Connected) return false;
            slot.Ready = ready; return true;
        }
        public bool Start() { Tick(); if (!CanStart) return false; Started = true; return true; }
        public bool IsConnected(ulong steamId) => slots.TryGetValue(steamId, out var slot) && slot.Connected;
        private static bool IsReserved(RosterSlot slot) => !slot.Connected && !slot.Expired;
        public void End(string reason) { Tick(); EndReason = reason ?? "Session ended"; }
    }
}
