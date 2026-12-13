using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Read-only item amount; inventory capacities are B-owned rules.</summary>
    public sealed class ItemStack
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public ItemStack(string item, int count)
        {
            Item = ContractCopy.Text(item, nameof(item));
            Count = count;
        }
        /// <summary>B-defined item key.</summary>
        public string Item { get; }
        /// <summary>Amount in this stack.</summary>
        public int Count { get; }
    }
}
