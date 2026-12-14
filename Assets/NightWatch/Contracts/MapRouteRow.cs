using System;
using System.Collections.Generic;
namespace NightWatch.Contracts
{
    /// <summary>Measured map evidence supplied by C, never a gameplay timing rule.</summary>
    public sealed class MapRouteRow
    {
        /// <summary>Creates a proposed immutable data view; collections are defensively copied.</summary>
        public MapRouteRow(string startClass, LocationId targetSocket, double routeSeconds, double stashRoundTripSeconds, string obstruction, int sampleCount, string buildSha)
        {
            StartClass = ContractCopy.Text(startClass, nameof(startClass));
            TargetSocket = targetSocket;
            RouteSeconds = routeSeconds;
            StashRoundTripSeconds = stashRoundTripSeconds;
            Obstruction = ContractCopy.Text(obstruction, nameof(obstruction));
            SampleCount = sampleCount;
            BuildSha = ContractCopy.Text(buildSha, nameof(buildSha));
        }
        /// <summary>Named start class, such as stash or upstairs.</summary>
        public string StartClass { get; }
        /// <summary>C-defined socket ID, separate from its entry anchor.</summary>
        public LocationId TargetSocket { get; }
        /// <summary>Measured one-way route duration in seconds.</summary>
        public double RouteSeconds { get; }
        /// <summary>Measured stash retrieval round-trip duration in seconds.</summary>
        public double StashRoundTripSeconds { get; }
        /// <summary>Obstruction description or explicit none key.</summary>
        public string Obstruction { get; }
        /// <summary>Number of measured samples, to be validated on import.</summary>
        public int SampleCount { get; }
        /// <summary>Full Git SHA for the measured build; verified by C on import.</summary>
        public string BuildSha { get; }
    }
}
