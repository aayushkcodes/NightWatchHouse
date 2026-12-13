using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Public state of one entry or socket.</summary>
    public sealed class EntryState
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public EntryState(LocationId location, int integrity, string status)
        {
            Location = location;
            Integrity = integrity;
            Status = ContractCopy.Text(status, nameof(status));
        }
        /// <summary>Stable entry ID.</summary>
        public LocationId Location { get; }
        /// <summary>B-defined entry integrity units.</summary>
        public int Integrity { get; }
        /// <summary>B-defined state key.</summary>
        public string Status { get; }
    }
}
