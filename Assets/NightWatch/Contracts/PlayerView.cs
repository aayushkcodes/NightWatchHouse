using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Recipient-only state; never broadcast another player's private view.</summary>
    public sealed class PlayerView
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public PlayerView(PlayerId player, IReadOnlyList<ItemStack> inventory, float battery, bool flashlightOn, string privateResult)
        {
            Player = player;
            Inventory = ContractCopy.List(inventory);
            Battery = battery;
            FlashlightOn = flashlightOn;
            PrivateResult = ContractCopy.Text(privateResult, nameof(privateResult));
        }
        /// <summary>Snapshot recipient.</summary>
        public PlayerId Player { get; }
        /// <summary>Recipient inventory.</summary>
        public IReadOnlyList<ItemStack> Inventory { get; }
        /// <summary>B-defined battery units.</summary>
        public float Battery { get; }
        /// <summary>Recipient flashlight state.</summary>
        public bool FlashlightOn { get; }
        /// <summary>Recipient result key; use an explicit none key when absent.</summary>
        public string PrivateResult { get; }
    }
}
