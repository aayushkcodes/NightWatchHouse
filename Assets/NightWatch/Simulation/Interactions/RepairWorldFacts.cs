using System;

namespace NightWatch.Simulation
{
    /// <summary>B-local host observation, not an AcceptedIntent or shared WorldFacts contract.</summary>
    public readonly struct RepairActorFacts
    {
        public int Actor { get; }
        public EntryId Target { get; }
        public bool InReach { get; }
        public bool Held { get; }
        public bool Moved { get; }
        public bool Damaged { get; }

        public RepairActorFacts(int actor, EntryId target, bool inReach, bool held, bool moved, bool damaged)
        {
            RunAuthority.ValidateActor(actor);
            EntryState.Validate(target);
            Actor = actor;
            Target = target;
            InReach = inReach;
            Held = held;
            Moved = moved;
            Damaged = damaged;
        }

        internal bool Eligible(EntryId target) => Target == target && InReach && Held && !Moved && !Damaged;
    }

    /// <summary>
    /// Immutable observation batch. The host must accumulate interruptions since the previous
    /// observation when skipping ticks; final pose alone cannot establish continuous eligibility.
    /// </summary>
    public sealed class RepairWorldFacts
    {
        private readonly RepairActorFacts[] actors = new RepairActorFacts[4];
        private readonly bool[] present = new bool[4];
        public long Tick { get; }

        public RepairWorldFacts(long tick, params RepairActorFacts[] observations)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            if (observations == null) throw new ArgumentNullException(nameof(observations));
            Tick = tick;
            foreach (var observation in observations)
            {
                RunAuthority.ValidateActor(observation.Actor);
                var index = observation.Actor - 1;
                if (present[index]) throw new ArgumentException("Duplicate actor observation.", nameof(observations));
                actors[index] = observation;
                present[index] = true;
            }
        }

        internal RepairActorFacts[] CopyObservations()
        {
            var result = new System.Collections.Generic.List<RepairActorFacts>();
            for (var i = 0; i < present.Length; i++) if (present[i]) result.Add(actors[i]);
            return result.ToArray();
        }
        internal bool Eligible(int actor, EntryId target) => present[actor - 1] && actors[actor - 1].Eligible(target);
    }
}
