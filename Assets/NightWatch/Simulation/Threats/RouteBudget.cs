using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace NightWatch.Simulation
{
    public sealed class MeasuredRoute
    {
        public int Actor { get; }
        public EntryId Target { get; }
        public string StartClass { get; }
        public string TargetSocket { get; }
        public long RouteTicks { get; }
        public long StashRoundTripTicks { get; }
        public bool Blocked { get; }
        public int SampleCount { get; }
        public string BuildSha { get; }
        public string ChannelGroup { get; }

        public MeasuredRoute(int actor, EntryId target, string startClass, string targetSocket, long routeTicks, long stashRoundTripTicks, bool blocked, int sampleCount, string buildSha, string channelGroup)
        {
            RunAuthority.ValidateActor(actor);
            EntryState.Validate(target);
            if (string.IsNullOrWhiteSpace(startClass) || string.IsNullOrWhiteSpace(targetSocket) || string.IsNullOrWhiteSpace(channelGroup) || routeTicks < 0 || stashRoundTripTicks < 0 || sampleCount < 0 || buildSha == null || buildSha.Length != 40)
                throw new ArgumentException("Route requires explicit anchors, nonnegative measured ticks and a full build SHA.");
            foreach (var c in buildSha)
                if (!Uri.IsHexDigit(c))
                    throw new ArgumentException("Build SHA must be hexadecimal.");
            Actor = actor;
            Target = target;
            StartClass = startClass;
            TargetSocket = targetSocket;
            RouteTicks = routeTicks;
            StashRoundTripTicks = stashRoundTripTicks;
            Blocked = blocked;
            SampleCount = sampleCount;
            BuildSha = buildSha;
            ChannelGroup = channelGroup;
        }
    }

    public sealed class RouteLedger
    {
        public string MapVersion { get; }
        public string RouteVersion { get; }
        public string Provenance { get; }
        public IReadOnlyList<MeasuredRoute> Rows { get; }
        public string BuildSha { get; }

        public RouteLedger(string mapVersion, string routeVersion, string provenance, MeasuredRoute[] rows)
        {
            if (string.IsNullOrWhiteSpace(mapVersion) || string.IsNullOrWhiteSpace(routeVersion) || string.IsNullOrWhiteSpace(provenance) || rows == null)
                throw new ArgumentException("Routes require map/route versions and evidence provenance.");
            var copy = (MeasuredRoute[])rows.Clone();
            var seen = new bool[4, 4];
            string build = null;
            foreach (var row in copy)
            {
                if (row == null || seen[row.Actor - 1, (int)row.Target])
                    throw new ArgumentException("Route rows must be nonnull and unique by actor/entry.");
                seen[row.Actor - 1, (int)row.Target] = true;
                if (build != null && build != row.BuildSha)
                    throw new ArgumentException("One ledger cannot mix builds.");
                build = row.BuildSha;
            }

            MapVersion = mapVersion;
            RouteVersion = routeVersion;
            Provenance = provenance;
            BuildSha = build;
            Rows = new ReadOnlyCollection<MeasuredRoute>(copy);
        }

        internal MeasuredRoute Find(int actor, EntryId entry)
        {
            foreach (var row in Rows)
                if (row.Actor == actor && row.Target == entry)
                    return row;
            return null;
        }
    }
}
