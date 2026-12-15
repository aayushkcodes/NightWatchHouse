namespace NightWatch.Simulation
{
    public enum ThreatCategory { Breaker, Crawler, ElectricalDisturbance }
    public enum ThreatUrgency { Developing, Urgent }
    public enum ThreatStage { None, Warning, Attack, Indoor, Ended }
    public enum ThreatEndReason { None, Retreated, Expired, Contained, RunEnded }
    public enum ThreatEventKind { Warning, AttackStarted, Strike, Breach, Ended }

    public readonly struct BreakerSnapshot
    {
        public long ObligationId { get; }
        public ThreatCategory Category { get; }
        public EntryId Target { get; }
        public ThreatStage Stage { get; }
        public long WarningTick { get; }
        public long AttackTick { get; }
        public int Strikes { get; }
        public long? HazardDeadlineTick { get; }
        public ThreatEndReason EndReason { get; }

        internal BreakerSnapshot(ThreatObligation value)
        {
            ObligationId = value.Id;
            Category = value.Category;
            Target = value.Target;
            Stage = value.Stage;
            WarningTick = value.WarningTick;
            AttackTick = value.AttackTick;
            Strikes = value.Strikes;
            HazardDeadlineTick = value.HazardDeadlineTick;
            EndReason = value.EndReason;
        }
    }

    /// <summary>Public cues only. Inspection content has its own recipient-scoped result.</summary>
    public readonly struct ThreatEvent
    {
        public long Sequence { get; }
        public long Tick { get; }
        public long ObligationId { get; }
        public ThreatEventKind Kind { get; }
        public ThreatCategory Category { get; }
        public EntryId Target { get; }
        public int Segments { get; }
        public int Integrity { get; }
        public ThreatEndReason EndReason { get; }

        internal ThreatEvent(long sequence, long tick, ThreatObligation value, ThreatEventKind kind,
            int segments, int integrity)
        {
            Sequence = sequence;
            Tick = tick;
            ObligationId = value.Id;
            Category = value.Category;
            Kind = kind;
            Target = value.Target;
            Segments = segments;
            Integrity = integrity;
            EndReason = value.EndReason;
        }
    }

    public readonly struct InspectionResult
    {
        public long Tick { get; }
        public long ActionId { get; }
        public long ObligationId { get; }
        public ThreatCategory Category { get; }
        public EntryId Target { get; }
        public ThreatUrgency Urgency { get; }
        public string LampAnchor { get; }

        internal InspectionResult(long tick, long actionId, ThreatObligation value, ThreatUrgency urgency, string lampAnchor = null)
        {
            Tick = tick;
            ActionId = actionId;
            ObligationId = value.Id;
            Category = value.Category;
            Target = value.Target;
            Urgency = urgency;
            LampAnchor = lampAnchor;
        }
    }

    /// <summary>None → Warning → Attack → Indoor/Ended → Ended. Only the host reducer mutates it.</summary>
    internal sealed class ThreatObligation
    {
        internal long Id;
        internal ThreatCategory Category;
        internal int Responder;
        internal string ChannelGroup;
        internal int ReservedPlanks;
        internal int ReservedTraps;
        internal EntryId Target;
        internal ThreatStage Stage;
        internal long WarningTick;
        internal long AttackTick;
        internal long NextStrikeTick;
        internal int Strikes;
        internal long? HazardDeadlineTick;
        internal ThreatEndReason EndReason;
        internal bool Active => Stage == ThreatStage.Warning || Stage == ThreatStage.Attack || Stage == ThreatStage.Indoor;
        internal long? NextTick => Stage == ThreatStage.Warning ? AttackTick :
            Stage == ThreatStage.Attack ? NextStrikeTick : Stage == ThreatStage.Indoor ? HazardDeadlineTick : null;
    }
}
