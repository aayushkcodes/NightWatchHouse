using System;

namespace NightWatch.Simulation
{
    public enum ResourceType { Plank, Trap, Bandage, Battery }

    public readonly struct StackSnapshot
    {
        public ResourceType Type { get; }
        public int Count { get; }
        internal StackSnapshot(ResourceType type, int count) { Type = type; Count = count; }
    }

    public readonly struct InventorySnapshot
    {
        public StackSnapshot First { get; }
        public StackSnapshot Second { get; }
        internal InventorySnapshot(StackSnapshot first, StackSnapshot second) { First = first; Second = second; }
        public int Count(ResourceType type)
        {
            Inventory.ValidateType(type);
            return (First.Type == type ? First.Count : 0) + (Second.Type == type ? Second.Count : 0);
        }
    }

    public readonly struct StockSnapshot
    {
        private readonly int planks, traps, bandages, batteries;
        internal StockSnapshot(int planks, int traps, int bandages, int batteries)
        { this.planks = planks; this.traps = traps; this.bandages = bandages; this.batteries = batteries; }
        public int Count(ResourceType type)
        {
            Inventory.ValidateType(type);
            switch (type)
            {
                case ResourceType.Plank: return planks;
                case ResourceType.Trap: return traps;
                case ResourceType.Bandage: return bandages;
                default: return batteries;
            }
        }
    }

    /// <summary>Exactly two stack slots. All writes occur after transaction preflight on the host thread.</summary>
    internal sealed class Inventory
    {
        private readonly StackSnapshot[] slots = new StackSnapshot[2];
        internal StackSnapshot Read(int slot) => slots[slot];
        internal InventorySnapshot Read() => new InventorySnapshot(slots[0], slots[1]);
        internal bool Fits(int slot, ResourceType type, int amount, StockRules rules) => amount > 0 &&
            (slots[slot].Count == 0 || slots[slot].Type == type) && amount <= rules.Cap(type) - slots[slot].Count;
        internal bool Holds(int slot, ResourceType type, int amount) => amount > 0 &&
            slots[slot].Type == type && slots[slot].Count >= amount;
        internal void Add(int slot, ResourceType type, int amount) => slots[slot] = new StackSnapshot(type, slots[slot].Count + amount);
        internal void Remove(int slot, int amount) => slots[slot] = new StackSnapshot(slots[slot].Type, slots[slot].Count - amount);
        internal int Find(ResourceType type)
        {
            for (var i = 0; i < slots.Length; i++) if (Holds(i, type, 1)) return i;
            return -1;
        }
        internal static void ValidateType(ResourceType type)
        {
            if (type < ResourceType.Plank || type > ResourceType.Battery) throw new ArgumentOutOfRangeException(nameof(type));
        }
    }
}
