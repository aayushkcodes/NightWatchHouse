using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NightWatch.Simulation
{
    /// <summary>Versioned baseline recovery tuning; runtime state remains in the authority.</summary>
    public sealed class RecoveryRules
    {
        public string ContentVersion { get; }
        public int TickRate { get; }
        public int InitialHealth { get; }
        public int ReviveHealth { get; }
        public long HitImmunityTicks { get; }
        public long ReviveTicks { get; }
        public long ReviveImmunityTicks { get; }
        public long RelocationTicks { get; }

        private RecoveryRules(Data data)
        {
            if (string.IsNullOrWhiteSpace(data.ContentVersion) || data.TickRate <= 0 || data.InitialHealth <= 0 ||
                data.ReviveHealth <= 0 || data.ReviveHealth > data.InitialHealth || data.HitImmunitySeconds <= 0 ||
                data.ReviveSeconds <= 0 || data.ReviveImmunitySeconds <= 0 || data.RelocationSeconds <= 0)
                throw new ArgumentException("Recovery tuning requires version, positive health/timings and revive health within initial health.");
            ContentVersion = data.ContentVersion;
            TickRate = data.TickRate;
            InitialHealth = data.InitialHealth;
            ReviveHealth = data.ReviveHealth;
            HitImmunityTicks = (long)data.HitImmunitySeconds * TickRate;
            ReviveTicks = (long)data.ReviveSeconds * TickRate;
            ReviveImmunityTicks = (long)data.ReviveImmunitySeconds * TickRate;
            RelocationTicks = (long)data.RelocationSeconds * TickRate;
        }

        public static RecoveryRules Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var data = (Data)new DataContractJsonSerializer(typeof(Data)).ReadObject(stream);
            if (data == null) throw new ArgumentException("Recovery tuning must contain an object.", nameof(stream));
            return new RecoveryRules(data);
        }

        [DataContract] private sealed class Data
        {
            [DataMember(Name = "contentVersion", IsRequired = true)] public string ContentVersion { get; set; }
            [DataMember(Name = "tickRate", IsRequired = true)] public int TickRate { get; set; }
            [DataMember(Name = "initialHealth", IsRequired = true)] public int InitialHealth { get; set; }
            [DataMember(Name = "reviveHealth", IsRequired = true)] public int ReviveHealth { get; set; }
            [DataMember(Name = "hitImmunitySeconds", IsRequired = true)] public int HitImmunitySeconds { get; set; }
            [DataMember(Name = "reviveSeconds", IsRequired = true)] public int ReviveSeconds { get; set; }
            [DataMember(Name = "reviveImmunitySeconds", IsRequired = true)] public int ReviveImmunitySeconds { get; set; }
            [DataMember(Name = "relocationSeconds", IsRequired = true)] public int RelocationSeconds { get; set; }
        }
    }
}
