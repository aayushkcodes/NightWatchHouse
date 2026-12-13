using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Public roster view; private inventory is excluded.</summary>
    public sealed class RosterMember
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public RosterMember(PlayerId player, bool connected, string status)
        {
            Player = player;
            Connected = connected;
            Status = ContractCopy.Text(status, nameof(status));
        }
        /// <summary>Stable player identity.</summary>
        public PlayerId Player { get; }
        /// <summary>Whether the player is currently connected.</summary>
        public bool Connected { get; }
        /// <summary>B-defined public status key.</summary>
        public string Status { get; }
    }
}
