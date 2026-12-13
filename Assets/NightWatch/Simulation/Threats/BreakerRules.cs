using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NightWatch.Simulation
{
    /// <summary>B-owned SRS §§3.1, 5.2, 5.5 tuning, loaded before ticking.</summary>
    public sealed class BreakerRules
    {
        public string ContentVersion { get; }
        public int TickRate { get; }
        public long WarningTicks { get; }
        public long InspectionTicks { get; }
        public long StrikeIntervalTicks { get; }
        public int MaximumStrikes { get; }
        public long HazardTicks { get; }
        public int BreachIntegrityLoss { get; }
        public long UrgentTicks { get; }

        private BreakerRules(Data data)
        {
            if (string.IsNullOrWhiteSpace(data.ContentVersion) || data.TickRate <= 0 ||
                data.WarningSeconds <= 0 || data.InspectionSeconds <= 0 || data.StrikeIntervalSeconds <= 0 ||
                data.MaximumStrikes < 1 || data.MaximumStrikes > 3 || data.HazardSeconds <= 0 ||
                data.HazardSeconds > 20 || data.BreachIntegrityLoss <= 0 || data.UrgentSeconds <= 0)
                throw new ArgumentException("Breaker tuning requires positive values, at most three strikes and a hazard of at most twenty seconds.");
            ContentVersion = data.ContentVersion;
            TickRate = data.TickRate;
            WarningTicks = (long)data.WarningSeconds * data.TickRate;
            InspectionTicks = (long)data.InspectionSeconds * data.TickRate;
            StrikeIntervalTicks = (long)data.StrikeIntervalSeconds * data.TickRate;
            MaximumStrikes = data.MaximumStrikes;
            HazardTicks = (long)data.HazardSeconds * data.TickRate;
            BreachIntegrityLoss = data.BreachIntegrityLoss;
            UrgentTicks = (long)data.UrgentSeconds * data.TickRate;
        }

        public static BreakerRules Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var data = (Data)new DataContractJsonSerializer(typeof(Data)).ReadObject(stream);
            if (data == null) throw new ArgumentException("Tuning must contain an object.", nameof(stream));
            return new BreakerRules(data);
        }

        [DataContract]
        private sealed class Data
        {
            [DataMember(Name = "contentVersion", IsRequired = true)] public string ContentVersion { get; set; }
            [DataMember(Name = "tickRate", IsRequired = true)] public int TickRate { get; set; }
            [DataMember(Name = "warningSeconds", IsRequired = true)] public int WarningSeconds { get; set; }
            [DataMember(Name = "inspectionSeconds", IsRequired = true)] public int InspectionSeconds { get; set; }
            [DataMember(Name = "strikeIntervalSeconds", IsRequired = true)] public int StrikeIntervalSeconds { get; set; }
            [DataMember(Name = "maximumStrikes", IsRequired = true)] public int MaximumStrikes { get; set; }
            [DataMember(Name = "hazardSeconds", IsRequired = true)] public int HazardSeconds { get; set; }
            [DataMember(Name = "breachIntegrityLoss", IsRequired = true)] public int BreachIntegrityLoss { get; set; }
            [DataMember(Name = "urgentSeconds", IsRequired = true)] public int UrgentSeconds { get; set; }
        }
    }
}
