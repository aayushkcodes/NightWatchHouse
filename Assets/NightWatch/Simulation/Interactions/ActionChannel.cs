namespace NightWatch.Simulation
{
    public enum ChannelStatus { None, Running, Canceled, Completed }

    public readonly struct ChannelState
    {
        public long ActionId { get; }
        public ChannelStatus Status { get; }
        public long ElapsedTicks { get; }

        internal ChannelState(long actionId, ChannelStatus status, long elapsed)
        {
            ActionId = actionId;
            Status = status;
            ElapsedTicks = elapsed;
        }
    }

    /// <summary>Resource-free lifecycle reusable by later inspection/revive rules.</summary>
    internal sealed class ActionChannel
    {
        internal long ActionId { get; }
        internal long StartTick { get; }
        internal long DurationTicks { get; }
        internal ChannelStatus Status { get; private set; } = ChannelStatus.Running;

        internal ActionChannel(long actionId, long startTick, long durationTicks)
        {
            ActionId = actionId;
            StartTick = startTick;
            DurationTicks = durationTicks;
        }

        internal bool IsDue(long tick) => Status == ChannelStatus.Running && tick - StartTick >= DurationTicks;
        internal void Cancel() { if (Status == ChannelStatus.Running) Status = ChannelStatus.Canceled; }
        internal void Complete() { if (Status == ChannelStatus.Running) Status = ChannelStatus.Completed; }
        internal ChannelState Read(long tick) => new ChannelState(ActionId, Status,
            Status == ChannelStatus.Canceled ? 0 : System.Math.Min(tick - StartTick, DurationTicks));
    }
}
