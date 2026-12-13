using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using NightWatch.Contracts;
namespace NightWatch.Fixtures
{
    /// <summary>Explicit display state for one tick; no simulation rules or automatic deadlines.</summary>
    public sealed class FixtureFrame
    {
        /// <summary>Copies a script frame. Private views must be keyed by their own recipient.</summary>
        public FixtureFrame(long simulationTick, string phase, long? deadlineTick, int integrity,
            IReadOnlyList<EntryState> entries, IReadOnlyList<ItemStack> stash,
            IReadOnlyList<ThreatStatus> threats, IReadOnlyDictionary<PlayerId, PlayerView> privateViews,
            IReadOnlyList<FixtureCue> cues)
        {
            if (simulationTick < 1) throw new ArgumentOutOfRangeException(nameof(simulationTick));
            if (string.IsNullOrWhiteSpace(phase)) throw new ArgumentException("Phase is required.", nameof(phase));
            SimulationTick = simulationTick; Phase = phase; DeadlineTick = deadlineTick; Integrity = integrity;
            Entries = Copy(entries); Stash = Copy(stash); Threats = Copy(threats); Cues = Copy(cues);
            if (privateViews == null) throw new ArgumentNullException(nameof(privateViews));
            var copy = new Dictionary<PlayerId, PlayerView>();
            foreach (var pair in privateViews)
            {
                if (!pair.Key.IsValid || pair.Value == null || pair.Key != pair.Value.Player)
                    throw new ArgumentException("Private view recipient mismatch.", nameof(privateViews));
                copy.Add(pair.Key, pair.Value);
            }
            PrivateViews = new ReadOnlyDictionary<PlayerId, PlayerView>(copy);
        }
        private static IReadOnlyList<T> Copy<T>(IReadOnlyList<T> source) =>
            new List<T>(source ?? throw new ArgumentNullException(nameof(source))).AsReadOnly();
        /// <summary>Tick on which this frame replaces the scripted display state.</summary>
        public long SimulationTick { get; }
        /// <summary>Explicit phase key, interpreted only by consumers.</summary>
        public string Phase { get; }
        /// <summary>Explicit simulation deadline, if any.</summary>
        public long? DeadlineTick { get; }
        /// <summary>Explicit house integrity value.</summary>
        public int Integrity { get; }
        /// <summary>Public entry states.</summary>
        public IReadOnlyList<EntryState> Entries { get; }
        /// <summary>Public stash stacks.</summary>
        public IReadOnlyList<ItemStack> Stash { get; }
        /// <summary>Explicit revealed threat states.</summary>
        public IReadOnlyList<ThreatStatus> Threats { get; }
        /// <summary>Recipient-filtered state sources, never sent as a dictionary to clients.</summary>
        public IReadOnlyDictionary<PlayerId, PlayerView> PrivateViews { get; }
        /// <summary>Ordered public cues emitted once when the frame is reached.</summary>
        public IReadOnlyList<FixtureCue> Cues { get; }
    }
    /// <summary>Scripted public display cue. Payloads and voice are deliberately absent.</summary>
    public sealed class FixtureCue
    {
        /// <summary>Creates an explicit public cue, without gameplay interpretation.</summary>
        public FixtureCue(string kind, LocationId target)
        {
            if (string.IsNullOrWhiteSpace(kind)) throw new ArgumentException("Kind is required.", nameof(kind));
            Kind = kind; Target = target;
        }
        /// <summary>Public cue key.</summary>
        public string Kind { get; }
        /// <summary>Associated stable anchor; default for an untargeted cue.</summary>
        public LocationId Target { get; }
    }
}
