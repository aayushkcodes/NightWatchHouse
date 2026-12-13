using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Ordered public cue or fixture acknowledgement; never contains voice.</summary>
    public sealed class RunEvent
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public RunEvent(int version, Guid runId, long epoch, long sequence, long simulationTick, string kind, LocationId target, long? authorityOrder)
        {
            Version = version;
            RunId = runId;
            Epoch = epoch;
            Sequence = sequence;
            SimulationTick = simulationTick;
            Kind = ContractCopy.Text(kind, nameof(kind));
            Target = target;
            AuthorityOrder = authorityOrder;
        }
        /// <summary>Schema version.</summary>
        public int Version { get; }
        /// <summary>Run identity.</summary>
        public Guid RunId { get; }
        /// <summary>Stream generation.</summary>
        public long Epoch { get; }
        /// <summary>Strictly increasing event sequence, starting at one.</summary>
        public long Sequence { get; }
        /// <summary>Tick at which the event was published.</summary>
        public long SimulationTick { get; }
        /// <summary>B-owned public event key; fixture keys use Fixture. prefix.</summary>
        public string Kind { get; }
        /// <summary>Associated anchor; default when the event has no location.</summary>
        public LocationId Target { get; }
        /// <summary>Optional correlated admission order; no private payload.</summary>
        public long? AuthorityOrder { get; }
    }
}
