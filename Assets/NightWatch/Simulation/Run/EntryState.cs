using System;

namespace NightWatch.Simulation
{
    // Local names mirror architecture anchors; no shared ID type is declared or replaced.
    public enum EntryId { Window, FrontDoor, Vent, CellarHatch }

    public readonly struct EntrySnapshot
    {
        public int Segments { get; }
        internal EntrySnapshot(int segments) { Segments = segments; }
    }

    internal sealed class EntryState
    {
        internal const int Capacity = 3;
        internal int Segments = Capacity;

        internal static void Validate(EntryId entry)
        {
            if (entry < EntryId.Window || entry > EntryId.CellarHatch)
                throw new ArgumentOutOfRangeException(nameof(entry));
        }
    }
}
