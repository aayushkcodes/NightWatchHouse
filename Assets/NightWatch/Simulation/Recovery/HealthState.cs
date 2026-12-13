namespace NightWatch.Simulation
{
    public readonly struct HealthSnapshot
    {
        public int Health { get; }
        public bool Downed => Health == 0;
        public bool Connected { get; }
        public bool AtSafeRecovery { get; }
        public long ImmunityUntilTick { get; }
        public long? DownedAtTick { get; }
        internal HealthSnapshot(HealthState state)
        {
            Health = state.Health; Connected = state.Connected; AtSafeRecovery = state.AtSafeRecovery;
            ImmunityUntilTick = state.ImmunityUntilTick; DownedAtTick = state.DownedAtTick;
        }
    }

    internal sealed class HealthState
    {
        internal int Health;
        internal bool Connected = true;
        internal bool AtSafeRecovery;
        internal long ImmunityUntilTick;
        internal long? DownedAtTick;
        internal long? RelocationTick;
    }

    public enum RecoveryEventKind { Hit, Downed, Revived, Relocated }

    /// <summary>B-local authoritative cue; A/C must apply Relocated to the actual body at Destination.</summary>
    public readonly struct RecoveryEvent
    {
        public long Sequence { get; }
        public long Tick { get; }
        public RecoveryEventKind Kind { get; }
        public int Actor { get; }
        public int Rescuer { get; }
        public int Health { get; }
        public long ObligationId { get; }
        public string Destination => Kind == RecoveryEventKind.Relocated ? "SafeRecovery" : null;
        internal RecoveryEvent(long sequence, long tick, RecoveryEventKind kind, int actor, int rescuer, int health, long obligationId)
        { Sequence = sequence; Tick = tick; Kind = kind; Actor = actor; Rescuer = rescuer; Health = health; ObligationId = obligationId; }
    }
}
