using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Host-validated roster update in the same admission stream as intents.</summary>
    public sealed class RosterEvent
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public RosterEvent(int version, Guid runId, long epoch, long authorityOrder, PlayerId player, bool connected)
        {
            Version = version;
            RunId = runId;
            Epoch = epoch;
            AuthorityOrder = authorityOrder;
            Player = player;
            Connected = connected;
        }
        /// <summary>Schema version.</summary>
        public int Version { get; }
        /// <summary>Run stream identity.</summary>
        public Guid RunId { get; }
        /// <summary>Host stream generation.</summary>
        public long Epoch { get; }
        /// <summary>Next global admission order; never supplied by a client.</summary>
        public long AuthorityOrder { get; }
        /// <summary>Affected host-bound player.</summary>
        public PlayerId Player { get; }
        /// <summary>Connection state only; grace and expiry policies belong to B.</summary>
        public bool Connected { get; }
    }
}
