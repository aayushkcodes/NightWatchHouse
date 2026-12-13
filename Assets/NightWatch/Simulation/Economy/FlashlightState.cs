namespace NightWatch.Simulation
{
    public readonly struct FlashlightSnapshot
    {
        public long RemainingTicks { get; }
        public bool On { get; }
        internal FlashlightSnapshot(long remainingTicks, bool on) { RemainingTicks = remainingTicks; On = on; }
    }

    internal sealed class FlashlightState
    {
        internal long RemainingTicks;
        internal bool On;
        internal FlashlightState(long ticks) { RemainingTicks = ticks; }
        internal void Drain(long elapsed)
        {
            if (!On) return;
            RemainingTicks = elapsed >= RemainingTicks ? 0 : RemainingTicks - elapsed;
            if (RemainingTicks == 0) On = false;
        }
        internal FlashlightSnapshot Read() => new FlashlightSnapshot(RemainingTicks, On);
    }
}
