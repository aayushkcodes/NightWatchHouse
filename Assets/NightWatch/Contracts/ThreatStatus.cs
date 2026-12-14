using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Publicly revealed threat state only; hidden scheduler data stays in B.</summary>
    public sealed class ThreatStatus
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public ThreatStatus(ObligationId obligation, LocationId target, string category, string status, long? deadlineTick)
        {
            Obligation = obligation;
            Target = target;
            Category = ContractCopy.Text(category, nameof(category));
            Status = ContractCopy.Text(status, nameof(status));
            DeadlineTick = deadlineTick;
        }
        /// <summary>Obligation identity.</summary>
        public ObligationId Obligation { get; }
        /// <summary>Revealed target anchor.</summary>
        public LocationId Target { get; }
        /// <summary>Revealed category key.</summary>
        public string Category { get; }
        /// <summary>B-defined public threat status.</summary>
        public string Status { get; }
        /// <summary>Optional absolute simulation deadline.</summary>
        public long? DeadlineTick { get; }
    }
}
