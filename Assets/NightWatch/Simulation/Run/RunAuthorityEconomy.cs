using System;
using System.Collections.Generic;

namespace NightWatch.Simulation
{
    public sealed partial class RunAuthority
    {
        private readonly StockRules stockRules;
        private readonly int economyPlayers;
        private readonly Inventory[] inventories = new Inventory[4];
        private readonly FlashlightState[] flashlights = new FlashlightState[4];
        private readonly int[] stash = new int[4];
        private readonly bool[] traps = new bool[4];
        private readonly List<DropSnapshot> drops = new List<DropSnapshot>();
        private readonly long[] latestActionIds = new long[4];
        private readonly ActionChannel[] economyChannels = new ActionChannel[4];
        private readonly EconomyCommand[] economyCommands = new EconomyCommand[4];
        private readonly List<int> economyOrder = new List<int>(4);
        private long nextDropId;
        private long economyTick;

        /// <summary>
        /// Opt-in Module 4 host seam. Starts with empty carried stacks and full dedicated flashlights;
        /// the entire selected allocation is in the stash. Not a lifecycle/dawn or network adapter.
        /// </summary>
        public RunAuthority(PhaseRules rules, ActionRules actions, BreakerRules threats, StockRules stocks,
            int players, int night) : this(rules, actions, 0, threats)
        {
            stockRules = stocks ?? throw new ArgumentNullException(nameof(stocks));
            if (stocks.TickRate != rules.TickRate) throw new ArgumentException("Stock and phase tick rates must match.", nameof(stocks));
            var allocation = stocks.Allocation(players, night);
            economyPlayers = players;
            for (var i = 0; i < stash.Length; i++) stash[i] = allocation.Count((ResourceType)i);
            for (var i = 0; i < players; i++)
            {
                inventories[i] = new Inventory();
                flashlights[i] = new FlashlightState(stocks.BatteryTicks);
            }
        }

        private void RequireEconomy()
        {
            if (stockRules == null) throw new InvalidOperationException("Opt in with stock tuning before using economy commands.");
        }

        private void RequireEconomyActor(int actor)
        {
            RequireEconomy();
            ValidateActor(actor);
            if (actor > economyPlayers) throw new ArgumentOutOfRangeException(nameof(actor), "Actor is outside this initial roster.");
        }

        // A maps authenticated reconnects to the same actor and preserves this logical ID namespace.
        // Epoch validation is exclusively A's responsibility; changing epoch never resets this latch.
        private bool TryRetireAction(int actor, long logicalId)
        {
            RequireEconomyActor(actor);
            var index = actor - 1;
            if (logicalId <= latestActionIds[index]) return false;
            latestActionIds[index] = logicalId;
            return true;
        }

        private bool EconomyBusy(int index) => economyChannels[index]?.Status == ChannelStatus.Running;
        private bool ActorBusy(int index) => EconomyBusy(index) || ReviveBusy(index) ||
            repairs[index]?.Status == ChannelStatus.Running || inspections[index]?.Status == ChannelStatus.Running;

        private void ValidateEconomyFacts(long tick, EconomyWorldFacts facts)
        {
            ValidateTick(tick);
            RequireEconomy();
            if (facts == null) throw new ArgumentNullException(nameof(facts));
            if (facts.Tick != tick) throw new ArgumentException("Economy facts must match the current logical tick.", nameof(facts));
        }

        public bool TryEconomy(EconomyCommand command, long tick, EconomyWorldFacts facts)
        {
            RequireEconomyActor(command.Actor); // Also rejects a default-constructed command.
            if (command.LogicalId <= 0 || command.Epoch <= 0 || command.Amount <= 0)
                throw new ArgumentException("Command must have positive identity, epoch and amount.", nameof(command));
            ValidateEconomyFacts(tick, facts);
            var channelAction = command.Action == EconomyAction.DeployTrap || command.Action == EconomyAction.RecoverTrap ||
                command.Action == EconomyAction.ReplaceBattery;
            if (channelAction && tick > long.MaxValue - stockRules.ChannelTicks)
                throw new ArgumentOutOfRangeException(nameof(tick));
            AdvanceClock(tick);
            if (!TryRetireAction(command.Actor, command.LogicalId)) return false;
            var index = command.Actor - 1;
            if (!RepairPhase || !ActorAvailable(index) || !facts.Eligible(command) || ActorBusy(index)) return false;
            if (!channelAction) return ApplyInstantEconomy(command);
            if (!CanCompleteEconomy(command)) return false;
            economyChannels[index] = new ActionChannel(command.LogicalId, tick, stockRules.ChannelTicks);
            economyCommands[index] = command;
            economyOrder.Remove(index);
            economyOrder.Add(index); // Accepted host start order wins socket contention.
            return true;
        }

        private bool ApplyInstantEconomy(EconomyCommand command)
        {
            var inventory = inventories[command.Actor - 1];
            var slot = command.Slot;
            var type = command.Type;
            var count = command.Amount;
            switch (command.Action)
            {
                case EconomyAction.Withdraw:
                    if (stash[(int)type] < count || !inventory.Fits(slot, type, count, stockRules)) return false;
                    stash[(int)type] -= count;
                    inventory.Add(slot, type, count);
                    return true;
                case EconomyAction.Deposit:
                    if (!inventory.Holds(slot, type, count) || stash[(int)type] > int.MaxValue - count) return false;
                    inventory.Remove(slot, count);
                    stash[(int)type] += count;
                    return true;
                case EconomyAction.Drop:
                    var stack = inventory.Read(slot);
                    if (!inventory.Holds(slot, type, count) || count != stack.Count || nextDropId == long.MaxValue) return false;
                    drops.Add(new DropSnapshot(++nextDropId, stack));
                    inventory.Remove(slot, count);
                    return true;
                case EconomyAction.Pickup:
                    var dropIndex = FindDrop(command.DropId);
                    if (dropIndex < 0) return false;
                    var drop = drops[dropIndex];
                    if (!inventory.Fits(slot, drop.Stack.Type, drop.Stack.Count, stockRules)) return false;
                    inventory.Add(slot, drop.Stack.Type, drop.Stack.Count);
                    drops.RemoveAt(dropIndex);
                    return true;
                case EconomyAction.ToggleFlashlight:
                    var light = flashlights[command.Actor - 1];
                    if (!light.On && light.RemainingTicks == 0) return false;
                    light.On = !light.On;
                    return true;
                default: return false;
            }
        }

        private int FindDrop(long id)
        {
            for (var i = 0; i < drops.Count; i++) if (drops[i].Id == id) return i;
            return -1;
        }

        private bool CanCompleteEconomy(EconomyCommand command)
        {
            var inventory = inventories[command.Actor - 1];
            switch (command.Action)
            {
                case EconomyAction.DeployTrap:
                    return !traps[(int)command.Target] && inventory.Holds(command.Slot, ResourceType.Trap, 1);
                case EconomyAction.RecoverTrap:
                    return traps[(int)command.Target] && inventory.Fits(command.Slot, ResourceType.Trap, 1, stockRules);
                case EconomyAction.ReplaceBattery:
                    return inventory.Holds(command.Slot, ResourceType.Battery, 1);
                default: return false;
            }
        }

        private void CompleteEconomy(long tick, EconomyWorldFacts facts)
        {
            if (stockRules == null) return;
            foreach (var index in economyOrder)
            {
                var channel = economyChannels[index];
                if (channel.Status != ChannelStatus.Running) continue;
                var command = economyCommands[index];
                if (!RepairPhase || !ActorAvailable(index) || facts == null || !facts.Eligible(command)) { channel.Cancel(); continue; }
                if (!channel.IsDue(tick)) continue;
                if (!CanCompleteEconomy(command)) { channel.Cancel(); continue; }
                var inventory = inventories[index];
                switch (command.Action)
                {
                    case EconomyAction.DeployTrap:
                        inventory.Remove(command.Slot, 1);
                        traps[(int)command.Target] = true;
                        break;
                    case EconomyAction.RecoverTrap:
                        traps[(int)command.Target] = false;
                        inventory.Add(command.Slot, ResourceType.Trap, 1);
                        break;
                    case EconomyAction.ReplaceBattery:
                        inventory.Remove(command.Slot, 1);
                        flashlights[index].RemainingTicks = stockRules.BatteryTicks;
                        break;
                }
                channel.Complete();
            }
        }

        /// <summary>
        /// A verifies actual entity crossing at this exact indoor socket for this obligation/tick.
        /// Not a client intent. Timeout/phase deadlines run first. Debit socket and end obligation once.
        /// </summary>
        public bool TryTrapContact(long obligationId, EntryId target, bool hostValidated, long tick)
        {
            RequireEconomy();
            EntryState.Validate(target);
            AdvanceClock(tick);
            if (!hostValidated || !RepairPhase || !traps[(int)target] || breaker.Id != obligationId ||
                breaker.Target != target || breaker.Stage != ThreatStage.Indoor) return false;
            traps[(int)target] = false;
            EndBreaker(ThreatEndReason.Contained, tick);
            return true;
        }

        private void AdvanceEconomyClock(long tick)
        {
            if (stockRules == null) return;
            var elapsed = tick - economyTick;
            if (RepairPhase) for (var i = 0; i < economyPlayers; i++) if (recoveryRules == null || health[i].Connected) flashlights[i].Drain(elapsed);
            economyTick = tick;
        }

        private void CancelEconomy()
        {
            foreach (var channel in economyChannels) channel?.Cancel();
        }

        private bool HasRepairPlank(int actor) => stockRules == null ? planks > 0 :
            inventories[actor - 1].Find(ResourceType.Plank) >= 0;

        private bool CompleteRepairTransaction(int actor, EntryState entry)
        {
            if (stockRules == null) return StockTransactions.TryRepair(ref planks, entry);
            var inventory = inventories[actor - 1];
            var slot = inventory.Find(ResourceType.Plank);
            if (slot < 0 || entry.Segments >= EntryState.Capacity) return false;
            inventory.Remove(slot, 1);
            entry.Segments++;
            return true;
        }
    }
}
