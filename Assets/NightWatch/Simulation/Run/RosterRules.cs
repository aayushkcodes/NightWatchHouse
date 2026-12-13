using System;

namespace NightWatch.Simulation
{
    public enum RosterStatus { Connected, Reserved, Expired }
    public enum RosterDecisionKind { Reserve, Resume, Expire, TechnicalPause, TechnicalResume, Interrupted, HostExited }

    /// <summary>Opaque host-validated safe placement value; B never queries geometry.</summary>
    public readonly struct SafeReturnPoint
    {
        public string Location { get; }
        public double X { get; }
        public double Y { get; }
        public double Z { get; }
        public SafeReturnPoint(string location, double x, double y, double z)
        {
            if (string.IsNullOrWhiteSpace(location) || double.IsNaN(x) || double.IsInfinity(x) ||
                double.IsNaN(y) || double.IsInfinity(y) || double.IsNaN(z) || double.IsInfinity(z))
                throw new ArgumentException("A finite host-validated safe point is required.");
            Location = location; X = x; Y = y; Z = z;
        }
    }

    /// <summary>A owns authentication, lease deadlines and the shared grace policy. No real time in B.</summary>
    public readonly struct RosterDecision
    {
        public long Sequence { get; }
        public RosterDecisionKind Kind { get; }
        public int Actor { get; }
        public long ReservationId { get; }
        public SafeReturnPoint SafeReturn { get; }
        public string Reason { get; }
        public RosterDecision(long sequence, RosterDecisionKind kind, int actor = 0, long reservationId = 0,
            SafeReturnPoint safeReturn = default, string reason = null)
        { Sequence = sequence; Kind = kind; Actor = actor; ReservationId = reservationId; SafeReturn = safeReturn; Reason = reason; }
    }

    /// <summary>Recipient-private reservation projection. Never broadcast safe coordinates or stock.</summary>
    public readonly struct RosterSnapshot
    {
        public RosterStatus Status { get; }
        public long ReservationId { get; }
        public SafeReturnPoint SafeReturn { get; }
        public StockSnapshot UnfundedStock { get; }
        internal RosterSnapshot(RosterStatus status, long id, SafeReturnPoint point, StockSnapshot unfunded)
        { Status = status; ReservationId = id; SafeReturn = point; UnfundedStock = unfunded; }
    }
}
