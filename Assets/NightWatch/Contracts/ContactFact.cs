using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Host-validated contact with a stable map anchor.</summary>
    public sealed class ContactFact
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public ContactFact(PlayerId player, LocationId location, string kind)
        {
            Player = player;
            Location = location;
            Kind = ContractCopy.Text(kind, nameof(kind));
        }
        /// <summary>Authenticated player.</summary>
        public PlayerId Player { get; }
        /// <summary>Stable contacted anchor.</summary>
        public LocationId Location { get; }
        /// <summary>Host/B-agreed contact category key.</summary>
        public string Kind { get; }
    }
}
