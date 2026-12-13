using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Full replacement view scoped by version/run/epoch and recipient.</summary>
    public sealed class RunSnapshot
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public RunSnapshot(int version, Guid runId, long epoch, long revision, long simulationTick, long lastEventSequence, string phase, long? deadlineTick, int integrity, IReadOnlyList<RosterMember> roster, IReadOnlyList<EntryState> entries, IReadOnlyList<ItemStack> stash, IReadOnlyList<ThreatStatus> threats, PlayerView privateView)
        {
            Version = version;
            RunId = runId;
            Epoch = epoch;
            Revision = revision;
            SimulationTick = simulationTick;
            LastEventSequence = lastEventSequence;
            Phase = ContractCopy.Text(phase, nameof(phase));
            DeadlineTick = deadlineTick;
            Integrity = integrity;
            Roster = ContractCopy.List(roster);
            Entries = ContractCopy.List(entries);
            Stash = ContractCopy.List(stash);
            Threats = ContractCopy.List(threats);
            Private = privateView;
        }
        /// <summary>Schema version.</summary>
        public int Version { get; }
        /// <summary>Run identity.</summary>
        public Guid RunId { get; }
        /// <summary>Stream generation.</summary>
        public long Epoch { get; }
        /// <summary>Strictly increases for published views within this run/epoch.</summary>
        public long Revision { get; }
        /// <summary>Nondecreasing fixed-step tick.</summary>
        public long SimulationTick { get; }
        /// <summary>Event watermark included in this view.</summary>
        public long LastEventSequence { get; }
        /// <summary>B-defined phase key.</summary>
        public string Phase { get; }
        /// <summary>Absolute simulation tick deadline; null means none.</summary>
        public long? DeadlineTick { get; }
        /// <summary>B-defined house integrity units.</summary>
        public int Integrity { get; }
        /// <summary>Public roster.</summary>
        public IReadOnlyList<RosterMember> Roster { get; }
        /// <summary>Public entry states.</summary>
        public IReadOnlyList<EntryState> Entries { get; }
        /// <summary>Public shared stash.</summary>
        public IReadOnlyList<ItemStack> Stash { get; }
        /// <summary>Revealed threats only.</summary>
        public IReadOnlyList<ThreatStatus> Threats { get; }
        /// <summary>Recipient-only state; null when no private view is available.</summary>
        public PlayerView Private { get; }
    }
}
