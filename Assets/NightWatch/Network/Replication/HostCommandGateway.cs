using System;
using System.Collections.Generic;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Replication
{
    /// <summary>Admission boundary. Receives identity ONLY from authenticated transport mapping.</summary>
    public sealed class HostCommandGateway
    {
        private readonly IRunAuthority authority;
        private readonly RosterService roster;
        private readonly Dictionary<ulong, long> sequences = new Dictionary<ulong, long>();
        private readonly Dictionary<ulong, WorldVector> positions = new Dictionary<ulong, WorldVector>();
        public HostCommandGateway(IRunAuthority authority, RosterService roster, Guid runId, long epoch)
        { this.authority = authority; this.roster = roster; RunId = runId; Epoch = epoch; }
        public Guid RunId { get; }
        public long Epoch { get; }
        public long LastOrder { get; private set; }
        public static PlayerId Player(ulong steamId) => new PlayerId("steam:" + steamId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        public long NextSequence(ulong steamId) => sequences.TryGetValue(steamId, out long n) ? n + 1 : 1;
        // Harness host facts: clients cannot set these coordinates over the wire.
        public void SetHostPosition(ulong steamId, WorldVector position) => positions[steamId] = position;
        public void SetInitialHostPosition(ulong steamId, WorldVector position)
        { if (!positions.ContainsKey(steamId)) positions.Add(steamId, position); }
        public void ApplyRoster(ulong steamId, bool connected)
        {
            authority.ApplyRoster(new RosterEvent(ContractVersion.Current, RunId, Epoch, LastOrder + 1, Player(steamId), connected));
            LastOrder++;
        }
        public string Admit(ulong authenticatedSteamId, CommandEnvelope command)
        {
            roster.Tick();
            if (!roster.IsConnected(authenticatedSteamId)) return "Sender not connected";
            if (command == null || command.Version != ContractVersion.Current || command.RunId != RunId || command.Epoch != Epoch)
                return "Wrong schema/run/epoch";
            long next = NextSequence(authenticatedSteamId);
            if (command.Sequence < next) return "Duplicate; already admitted";
            if (command.Sequence != next) return "Sequence gap; retry missing command";
            if (roster.EndReason != null || !roster.Started || roster.Paused) return "Run inactive or paused";
            if (command.Action != "Interact" || !command.Target.Equals(InitialAnchors.FrontDoor) || command.Args.Count != 0)
                return "Unknown spike action/target/arguments";
            if (!positions.TryGetValue(authenticatedSteamId, out var p) || p.X * p.X + p.Y * p.Y + p.Z * p.Z > 4f)
                return "Outside host-validated 2m range";
            authority.Enqueue(new AcceptedIntent(Player(authenticatedSteamId), LastOrder + 1, command));
            LastOrder++; sequences[authenticatedSteamId] = command.Sequence;
            return "Admitted";
        }
    }
}
