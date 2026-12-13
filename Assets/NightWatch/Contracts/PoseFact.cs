using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Host-validated map-space player pose for the enclosing WorldFacts tick.</summary>
    public sealed class PoseFact
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public PoseFact(PlayerId player, WorldVector position, WorldVector forward)
        {
            Player = player;
            Position = position;
            Forward = forward;
        }
        /// <summary>Authenticated player.</summary>
        public PlayerId Player { get; }
        /// <summary>Position in metres.</summary>
        public WorldVector Position { get; }
        /// <summary>Host-validated unit forward vector.</summary>
        public WorldVector Forward { get; }
    }
}
