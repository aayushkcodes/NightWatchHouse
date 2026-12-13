namespace NightWatch.Simulation
{
    public readonly struct DropSnapshot
    {
        public long Id { get; }
        public StackSnapshot Stack { get; }
        internal DropSnapshot(long id, StackSnapshot stack) { Id = id; Stack = stack; }
    }

    /// <summary>Recipient-private view. The host derives actor from the authenticated recipient.</summary>
    public readonly struct EconomySnapshot
    {
        public int Actor { get; }
        public InventorySnapshot Inventory { get; }
        public FlashlightSnapshot Flashlight { get; }
        public ChannelState Channel { get; }
        internal EconomySnapshot(int actor, InventorySnapshot inventory, FlashlightSnapshot flashlight, ChannelState channel)
        { Actor = actor; Inventory = inventory; Flashlight = flashlight; Channel = channel; }
    }

    /// <summary>Only public stock, socket and drop values. Arrays are detached copies.</summary>
    public readonly struct PublicEconomySnapshot
    {
        public StockSnapshot Stash { get; }
        public bool[] Traps { get; }
        public DropSnapshot[] Drops { get; }
        internal PublicEconomySnapshot(StockSnapshot stash, bool[] traps, DropSnapshot[] drops)
        { Stash = stash; Traps = traps; Drops = drops; }
    }

    public sealed partial class RunAuthority
    {
        public EconomySnapshot ReadEconomy(int actor)
        {
            RequireEconomyActor(actor);
            var index = actor - 1;
            return new EconomySnapshot(actor, inventories[index].Read(), flashlights[index].Read(),
                economyChannels[index]?.Read(currentTick) ?? default);
        }

        public PublicEconomySnapshot ReadPublicEconomy()
        {
            RequireEconomy();
            return new PublicEconomySnapshot(new StockSnapshot(stash[0], stash[1], stash[2], stash[3]),
                (bool[])traps.Clone(), drops.ToArray());
        }
    }
}
