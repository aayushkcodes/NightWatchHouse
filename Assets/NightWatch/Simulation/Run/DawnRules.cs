using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NightWatch.Simulation
{
    /// <summary>Explicit opt-in to MVP progression; not v1 persistence or checkpoint saving.</summary>
    public sealed class DawnRules
    {
        public string ContentVersion { get; }
        public int Nights { get; }
        private DawnRules(Data data)
        {
            if (string.IsNullOrWhiteSpace(data.ContentVersion) || data.Nights != 3)
                throw new ArgumentException("MVP dawn rules require a version and exactly three nights.");
            ContentVersion = data.ContentVersion; Nights = data.Nights;
        }
        public static DawnRules Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var data = (Data)new DataContractJsonSerializer(typeof(Data)).ReadObject(stream);
            if (data == null) throw new ArgumentException("Dawn tuning must contain an object.", nameof(stream));
            return new DawnRules(data);
        }
        [DataContract] private sealed class Data
        {
            [DataMember(Name = "contentVersion", IsRequired = true)] public string ContentVersion { get; set; }
            [DataMember(Name = "nights", IsRequired = true)] public int Nights { get; set; }
        }
    }
}
