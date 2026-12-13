using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Host-validated interaction eligibility facts; B applies gameplay eligibility.</summary>
    public sealed class ReachFact
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public ReachFact(PlayerId player, LocationId target, bool withinReach, bool hasLineOfSight)
        {
            Player = player;
            Target = target;
            WithinReach = withinReach;
            HasLineOfSight = hasLineOfSight;
        }
        /// <summary>Authenticated player.</summary>
        public PlayerId Player { get; }
        /// <summary>Target anchor or socket.</summary>
        public LocationId Target { get; }
        /// <summary>Host range check result.</summary>
        public bool WithinReach { get; }
        /// <summary>Host obstruction check result.</summary>
        public bool HasLineOfSight { get; }
    }
}
