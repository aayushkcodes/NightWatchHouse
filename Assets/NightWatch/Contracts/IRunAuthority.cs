using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>B-owned engine-independent authority. Host calls are serialized on one simulation thread.</summary>
    public interface IRunAuthority
    {
        /// <summary>Queues a host-validated intent. Deduplicate before mutation; never trust peer-created AcceptedIntent.</summary>
        void Enqueue(AcceptedIntent intent);
        /// <summary>Queues a validated roster update in the shared admission order.</summary>
        void ApplyRoster(RosterEvent rosterEvent);
        /// <summary>Advances exactly one tick at provisional 25 Hz using recorded host facts, without wall-clock reads.</summary>
        void Step(long simulationTick, WorldFacts worldFacts);
        /// <summary>Reads the latest full view filtered for the authenticated recipient; does not drain events.</summary>
        RunSnapshot ReadSnapshot(PlayerId player);
        /// <summary>Returns ordered public events once to the host dispatcher, which fans out to all clients.</summary>
        IReadOnlyList<RunEvent> DrainEvents();
    }
}
