using System;

namespace NightWatch.Simulation
{
    public enum EconomyAction { Withdraw, Deposit, Drop, Pickup, DeployTrap, RecoverTrap, ReplaceBattery, ToggleFlashlight }

    /// <summary>
    /// B-local host command. Actor is authenticated by A. LogicalId is strictly increasing across all
    /// action kinds and connections for this actor/run. Epoch is diagnostic only: A rejects stale epochs.
    /// </summary>
    public readonly struct EconomyCommand
    {
        public int Actor { get; }
        public long LogicalId { get; }
        public long Epoch { get; }
        public EconomyAction Action { get; }
        public ResourceType Type { get; }
        public int Amount { get; }
        public int Slot { get; }
        public EntryId Target { get; }
        public long DropId { get; }
        public EconomyCommand(int actor, long logicalId, long epoch, EconomyAction action, ResourceType type,
            int amount, int slot, EntryId target, long dropId)
        {
            RunAuthority.ValidateActor(actor);
            Inventory.ValidateType(type);
            EntryState.Validate(target);
            if (logicalId <= 0 || epoch <= 0 || amount <= 0 || slot < 0 || slot > 1 || dropId < 0 ||
                action < EconomyAction.Withdraw || action > EconomyAction.ToggleFlashlight)
                throw new ArgumentOutOfRangeException(nameof(logicalId), "Invalid economy command fields.");
            Actor = actor; LogicalId = logicalId; Epoch = epoch; Action = action; Type = type;
            Amount = amount; Slot = slot; Target = target; DropId = dropId;
        }
    }

    /// <summary>
    /// Verified host observation; never deserialize a client boolean here. Eligible means actor active,
    /// required reach/line of sight and held action, with no movement/damage interruption since last facts.
    /// For stash/drop/contact the host checks that exact anchor or numbered drop, not a client position.
    /// </summary>
    public readonly struct EconomyActorFacts
    {
        private readonly EconomyCommand command;
        private readonly bool eligible;
        internal int Actor => command.Actor;
        internal EconomyCommand Command => command;
        internal bool IsEligible => eligible;
        public EconomyActorFacts(EconomyCommand command, bool eligible)
        { RunAuthority.ValidateActor(command.Actor); this.command = command; this.eligible = eligible; }
        internal bool Matches(EconomyCommand other) => eligible && command.Actor == other.Actor &&
            command.LogicalId == other.LogicalId && command.Action == other.Action && command.Target == other.Target &&
            command.DropId == other.DropId && command.Slot == other.Slot && command.Type == other.Type &&
            command.Amount == other.Amount && command.Epoch == other.Epoch;
    }

    public sealed class EconomyWorldFacts
    {
        private readonly EconomyActorFacts[] actors = new EconomyActorFacts[4];
        private readonly bool[] present = new bool[4];
        public long Tick { get; }
        public EconomyWorldFacts(long tick, params EconomyActorFacts[] observations)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            if (observations == null) throw new ArgumentNullException(nameof(observations));
            Tick = tick;
            foreach (var observation in observations)
            {
                RunAuthority.ValidateActor(observation.Actor);
                var index = observation.Actor - 1;
                if (present[index]) throw new ArgumentException("Duplicate actor observation.", nameof(observations));
                actors[index] = observation;
                present[index] = true;
            }
        }
        internal EconomyActorFacts[] CopyObservations()
        {
            var result = new System.Collections.Generic.List<EconomyActorFacts>();
            for (var i = 0; i < present.Length; i++) if (present[i]) result.Add(actors[i]);
            return result.ToArray();
        }
        internal bool Eligible(EconomyCommand command) => present[command.Actor - 1] && actors[command.Actor - 1].Matches(command);
    }
}
