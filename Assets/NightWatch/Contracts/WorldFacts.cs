using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Engine-independent position or direction components in map metres.</summary>
    public readonly struct WorldVector
    {
        /// <summary>Creates finite components. Pose validation remains the host adapter's responsibility.</summary>
        public WorldVector(float x, float y, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(y) || float.IsInfinity(y) ||
                float.IsNaN(z) || float.IsInfinity(z)) throw new ArgumentException("Components must be finite.");
            X = x; Y = y; Z = z;
        }
        /// <summary>Map X component.</summary>
        public float X { get; }
        /// <summary>Map Y component.</summary>
        public float Y { get; }
        /// <summary>Map Z component.</summary>
        public float Z { get; }
    }
    /// <summary>Host-validated physics inputs for exactly one simulation tick; never raw client claims.</summary>
    public sealed class WorldFacts
    {
        /// <summary>Copies pose, reach and contact facts associated with the given tick.</summary>
        public WorldFacts(long simulationTick, IReadOnlyList<PoseFact> poses,
            IReadOnlyList<ReachFact> reach, IReadOnlyList<ContactFact> contacts)
        {
            if (simulationTick < 0) throw new ArgumentOutOfRangeException(nameof(simulationTick));
            SimulationTick = simulationTick; Poses = ContractCopy.List(poses);
            Reach = ContractCopy.List(reach); Contacts = ContractCopy.List(contacts);
        }
        /// <summary>Tick for all facts in this immutable batch.</summary>
        public long SimulationTick { get; }
        /// <summary>Host-validated player positions and forward directions.</summary>
        public IReadOnlyList<PoseFact> Poses { get; }
        /// <summary>Host-validated reach and line-of-sight outcomes.</summary>
        public IReadOnlyList<ReachFact> Reach { get; }
        /// <summary>Host-validated contacts used by B for deterministic outcomes.</summary>
        public IReadOnlyList<ContactFact> Contacts { get; }
    }
}
