using System;

namespace NightWatch.Simulation
{
    /// <summary>A authenticates actor/epoch and continuously validates reach, hold and interruptions.</summary>
    public readonly struct RecoveryActorFacts
    {
        public int Actor { get; }
        public long LogicalId { get; }
        public long Epoch { get; }
        public int Target { get; }
        public bool InReach { get; }
        public bool Held { get; }
        public bool Moved { get; }
        public bool Damaged { get; }
        public RecoveryActorFacts(int actor, long logicalId, long epoch, int target, bool inReach, bool held, bool moved, bool damaged)
        {
            RunAuthority.ValidateActor(actor); RunAuthority.ValidateActor(target);
            if (logicalId <= 0 || epoch <= 0) throw new ArgumentOutOfRangeException(nameof(logicalId));
            Actor = actor; LogicalId = logicalId; Epoch = epoch; Target = target;
            InReach = inReach; Held = held; Moved = moved; Damaged = damaged;
        }
        internal bool Eligible(long id, long epoch, int target) => LogicalId == id && Epoch == epoch &&
            Target == target && InReach && Held && !Moved && !Damaged;
    }

    /// <summary>Detached observations. Skipped ticks require accumulated interruptions, not just final pose.</summary>
    public sealed class RecoveryWorldFacts
    {
        private readonly RecoveryActorFacts[] actors = new RecoveryActorFacts[4];
        private readonly bool[] present = new bool[4];
        public long Tick { get; }
        public RecoveryWorldFacts(long tick, params RecoveryActorFacts[] observations)
        {
            if (tick < 0) throw new ArgumentOutOfRangeException(nameof(tick));
            if (observations == null) throw new ArgumentNullException(nameof(observations));
            Tick = tick;
            foreach (var observation in observations)
            {
                RunAuthority.ValidateActor(observation.Actor); RunAuthority.ValidateActor(observation.Target);
                if (observation.LogicalId <= 0 || observation.Epoch <= 0) throw new ArgumentException("Invalid recovery observation.", nameof(observations));
                var i = observation.Actor - 1;
                if (present[i]) throw new ArgumentException("Duplicate actor observation.", nameof(observations));
                actors[i] = observation; present[i] = true;
            }
        }
        internal RecoveryActorFacts[] CopyObservations()
        {
            var result = new System.Collections.Generic.List<RecoveryActorFacts>();
            for (var i = 0; i < present.Length; i++) if (present[i]) result.Add(actors[i]);
            return result.ToArray();
        }
        internal bool Eligible(int actor, long id, long epoch, int target) =>
            present[actor - 1] && actors[actor - 1].Eligible(id, epoch, target);
    }
}
