using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NightWatch.Simulation
{
    public enum AdmissionReason
    {
        Admitted,
        LockedContent,
        RouteUnavailable,
        WarningBudget,
        SupplyUnavailable,
        ResponderConflict,
        Capacity,
        TargetCooldown,
        ResolutionBudget,
        DefenseEnded,
        EventTargetReached,
        Suspended
    }

    public sealed class ThreatSchedulerRules
    {
        public string ContentVersion { get; }
        public int TickRate { get; }
        public long CooldownTicks { get; }
        public long DetectionTicks { get; }
        public long CommunicationTicks { get; }
        public long SafetyTicks { get; }

        private readonly long[] warnings = new long[3];
        private ThreatSchedulerRules(Data d)
        {
            if (d == null || string.IsNullOrWhiteSpace(d.Version) || d.Rate <= 0 || d.Warnings == null || d.Warnings.Length != 3 || d.Cooldown < 0 || d.Detection < 0 || d.Communication < 0 || d.Safety < 5)
                throw new ArgumentException("Scheduler requires versioned three-night budgets and at least five seconds safety.");
            for (int i = 0; i < 3; i++)
            {
                if (d.Warnings[i] <= 0)
                    throw new ArgumentException("Warnings must be positive.");
                warnings[i] = (long)d.Warnings[i] * d.Rate;
            }

            ContentVersion = d.Version;
            TickRate = d.Rate;
            CooldownTicks = (long)d.Cooldown * d.Rate;
            DetectionTicks = (long)d.Detection * d.Rate;
            CommunicationTicks = (long)d.Communication * d.Rate;
            SafetyTicks = (long)d.Safety * d.Rate;
        }

        public long WarningTicks(int night)
        {
            if (night < 1 || night > 3)
                throw new ArgumentOutOfRangeException(nameof(night));
            return warnings[night - 1];
        }

        public int EventTarget(int night, int players) => night == 1 ? 2 : night == 2 ? 3 : players == 2 ? 4 : players == 3 ? 6 : 8;
        public int Capacity(int night, int players) => night < 3 || players <= 2 ? 1 : 2;
        public static ThreatSchedulerRules Load(Stream s)
        {
            if (s == null)
                throw new ArgumentNullException(nameof(s));
            return new ThreatSchedulerRules((Data)new DataContractJsonSerializer(typeof(Data)).ReadObject(s));
        }

        [DataContract]
        private sealed class Data
        {
            [DataMember(Name = "contentVersion", IsRequired = true)]
            public string Version { get; set; }

            [DataMember(Name = "tickRate", IsRequired = true)]
            public int Rate { get; set; }

            [DataMember(Name = "warningSeconds", IsRequired = true)]
            public int[] Warnings { get; set; }

            [DataMember(Name = "cooldownSeconds", IsRequired = true)]
            public int Cooldown { get; set; }

            [DataMember(Name = "detectionSeconds", IsRequired = true)]
            public int Detection { get; set; }

            [DataMember(Name = "communicationSeconds", IsRequired = true)]
            public int Communication { get; set; }

            [DataMember(Name = "safetySeconds", IsRequired = true)]
            public int Safety { get; set; }
        }
    }

    public readonly struct ScheduleDecision
    {
        public long Sequence { get; }
        public long Tick { get; }
        public EntryId Target { get; }
        public ThreatCategory Category { get; }
        public AdmissionReason Reason { get; }
        public long ObligationId { get; }
        public int Responder { get; }
        public long ResponseBudgetTicks { get; }
        public int RosterRevision { get; }

        internal ScheduleDecision(long sequence, long tick, EntryId target, ThreatCategory category, AdmissionReason reason, long id, int responder, long budget, int revision)
        {
            Sequence = sequence;
            Tick = tick;
            Target = target;
            Category = category;
            Reason = reason;
            ObligationId = id;
            Responder = responder;
            ResponseBudgetTicks = budget;
            RosterRevision = revision;
        }
    }

    public readonly struct ThreatSnapshot
    {
        public long ObligationId { get; }
        public ThreatCategory Category { get; }
        public EntryId Target { get; }
        public ThreatStage Stage { get; }
        public long WarningTick { get; }
        public long AttackTick { get; }
        public int Strikes { get; }
        public long? HazardDeadlineTick { get; }
        public ThreatEndReason EndReason { get; }
        public int Responder { get; }

        internal ThreatSnapshot(ThreatObligation t)
        {
            ObligationId = t.Id;
            Category = t.Category;
            Target = t.Target;
            Stage = t.Stage;
            WarningTick = t.WarningTick;
            AttackTick = t.AttackTick;
            Strikes = t.Strikes;
            HazardDeadlineTick = t.HazardDeadlineTick;
            EndReason = t.EndReason;
            Responder = t.Responder;
        }
    }

    // Fixed SplitMix64 stream, independent of runtime System.Random and enumeration order.
    internal sealed class ThreatRandom
    {
        private ulong state;
        internal ThreatRandom(ulong seed)
        {
            state = seed;
        }

        internal ulong Next()
        {
            unchecked
            {
                var z = (state += 0x9E3779B97F4A7C15UL);
                z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
                z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
                return z ^ (z >> 31);
            }
        }

        internal int Below(int n)
        {
            var limit = ulong.MaxValue - (ulong.MaxValue % (ulong)n + 1) % (ulong)n;
            ulong x;
            do
            {
                x = Next();
            }
            while (x > limit);
            return (int)(x % (ulong)n);
        }
    }
}
