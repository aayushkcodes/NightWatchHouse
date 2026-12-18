using System;
using NightWatch.Contracts;

namespace NightWatch.Network.Replication
{
    public enum PlayActionState : byte { Admitted = 1, InProgress, Succeeded, Rejected, Cancelled }

    public enum PlayReason : byte
    {
        None, WrongStream, SequenceGap, RunInactive, InvalidAction, OutOfReach, Obstructed,
        NoActiveAction, Busy, Disconnected, Requested, NoStock, InvalidMovement, OutOfBounds,
        StaleMovement, RulesDenied
    }

    /// <summary>Recipient-only correlated feedback. Revision is the recipient's event sequence.</summary>
    public sealed class ActionFeedback
    {
        public ActionFeedback(long revision, int commandVersion, Guid commandRun, long commandEpoch, long commandSequence,
            long? authorityOrder, LocationId target,
            PlayActionState state, PlayReason reason)
        {
            Revision = revision;
            CommandVersion = commandVersion;
            CommandRun = commandRun;
            CommandEpoch = commandEpoch;
            CommandSequence = commandSequence;
            AuthorityOrder = authorityOrder;
            Target = target;
            State = state;
            Reason = reason;
        }

        public long Revision { get; }
        public int CommandVersion { get; }
        public Guid CommandRun { get; }
        public long CommandEpoch { get; }
        public long CommandSequence { get; }
        public long? AuthorityOrder { get; }
        public LocationId Target { get; }
        public PlayActionState State { get; }
        public PlayReason Reason { get; }
    }
}
