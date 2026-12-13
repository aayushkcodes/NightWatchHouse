using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NightWatch.Simulation
{
    /// <summary>Immutable B-owned timing configuration. Load once before ticking.</summary>
    public sealed class PhaseRules
    {
        public string ContentVersion { get; }
        public int TickRate { get; }
        public int InitialIntegrity { get; }
        public long PreparationTicks { get; }
        public long DefenseTicks { get; }
        public long ResolutionTicks { get; }
        public long DawnTicks { get; }
        internal long MaximumNightTicks { get; }

        private PhaseRules(TimingData data)
        {
            if (string.IsNullOrWhiteSpace(data.ContentVersion) || data.TickRate <= 0 ||
                data.InitialIntegrity <= 0 || data.PreparationSeconds <= 0 ||
                data.DefenseSeconds <= 0 || data.ResolutionSeconds <= 0 ||
                data.ResolutionSeconds > 20 || data.DawnSeconds <= 0)
                throw new ArgumentException("Tuning requires a content version, positive timings, tick rate and integrity; resolution must be at most 20 seconds.");

            ContentVersion = data.ContentVersion;
            TickRate = data.TickRate;
            InitialIntegrity = data.InitialIntegrity;
            PreparationTicks = (long)data.PreparationSeconds * TickRate;
            DefenseTicks = (long)data.DefenseSeconds * TickRate;
            ResolutionTicks = (long)data.ResolutionSeconds * TickRate;
            DawnTicks = (long)data.DawnSeconds * TickRate;
            try
            {
                MaximumNightTicks = checked(PreparationTicks + DefenseTicks + ResolutionTicks + DawnTicks);
            }
            catch (OverflowException exception)
            {
                throw new ArgumentException("Tuning exceeds the logical clock range.", exception);
            }
        }

        /// <summary>Reads B's JSON format without an engine dependency. The caller owns the stream.</summary>
        public static PhaseRules Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var serializer = new DataContractJsonSerializer(typeof(TimingData));
            var data = (TimingData)serializer.ReadObject(stream);
            if (data == null) throw new ArgumentException("Tuning must contain an object.", nameof(stream));
            return new PhaseRules(data);
        }

        [DataContract]
        private sealed class TimingData
        {
            [DataMember(Name = "contentVersion", IsRequired = true)] public string ContentVersion { get; set; }
            [DataMember(Name = "tickRate", IsRequired = true)] public int TickRate { get; set; }
            [DataMember(Name = "preparationSeconds", IsRequired = true)] public int PreparationSeconds { get; set; }
            [DataMember(Name = "defenseSeconds", IsRequired = true)] public int DefenseSeconds { get; set; }
            [DataMember(Name = "resolutionSeconds", IsRequired = true)] public int ResolutionSeconds { get; set; }
            [DataMember(Name = "dawnSeconds", IsRequired = true)] public int DawnSeconds { get; set; }
            [DataMember(Name = "initialIntegrity", IsRequired = true)] public int InitialIntegrity { get; set; }
        }
    }
}
