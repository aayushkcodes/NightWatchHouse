using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Proposed shared schema and scheduling constants; review with B and C before integration.</summary>
    public static class ContractVersion
    {
        /// <summary>Schema version for commands, roster events, snapshots and events.</summary>
        public const int Current = 1;
        /// <summary>Provisional fixed-step frequency, in simulation ticks per second.</summary>
        public const int SimulationHz = 25;
    }
    internal static class ContractCopy
    {
        internal static IReadOnlyList<T> List<T>(IEnumerable<T> source) =>
            new List<T>(source ?? throw new ArgumentNullException(nameof(source))).AsReadOnly();
        internal static string Text(string value, string name) =>
            !string.IsNullOrWhiteSpace(value) ? value : throw new ArgumentException("A nonblank value is required.", name);
    }
}
