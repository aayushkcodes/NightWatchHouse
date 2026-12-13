using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NightWatch.Simulation
{
    /// <summary>Load once before the run. Numeric values are editable B-owned tuning targets.</summary>
    public sealed class ActionRules
    {
        public string ContentVersion { get; }
        public int TickRate { get; }
        public long RepairTicks { get; }

        private ActionRules(ActionData data)
        {
            if (string.IsNullOrWhiteSpace(data.ContentVersion) || data.TickRate <= 0 || data.RepairSeconds <= 0)
                throw new ArgumentException("Action tuning requires a version and positive tick rate and repair duration.");
            ContentVersion = data.ContentVersion;
            TickRate = data.TickRate;
            RepairTicks = (long)data.TickRate * data.RepairSeconds;
        }

        public static ActionRules Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var data = (ActionData)new DataContractJsonSerializer(typeof(ActionData)).ReadObject(stream);
            if (data == null) throw new ArgumentException("Action tuning must contain an object.", nameof(stream));
            return new ActionRules(data);
        }

        [DataContract]
        private sealed class ActionData
        {
            [DataMember(Name = "contentVersion", IsRequired = true)] public string ContentVersion { get; set; }
            [DataMember(Name = "tickRate", IsRequired = true)] public int TickRate { get; set; }
            [DataMember(Name = "repairSeconds", IsRequired = true)] public int RepairSeconds { get; set; }
        }
    }
}
