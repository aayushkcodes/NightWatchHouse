using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace NightWatch.Simulation
{
    /// <summary>Immutable SRS §5.4 allocation/timing data. No state is created while loading.</summary>
    public sealed class StockRules
    {
        private readonly StockSnapshot[,] allocations = new StockSnapshot[3, 3];
        private readonly int plankCap;
        private readonly int otherCap;
        public string ContentVersion { get; }
        public int TickRate { get; }
        public long ChannelTicks { get; }
        public long BatteryTicks { get; }

        private StockRules(Data data)
        {
            if (string.IsNullOrWhiteSpace(data.ContentVersion) || data.TickRate <= 0 ||
                data.ChannelSeconds <= 0 || data.BatterySeconds <= 0 || data.PlankCap <= 0 ||
                data.OtherCap <= 0 || data.Allocations == null || data.Allocations.Length != 9)
                throw new ArgumentException("Stock tuning requires positive timings/caps and all nine roster/night allocations.");
            ContentVersion = data.ContentVersion;
            TickRate = data.TickRate;
            ChannelTicks = (long)data.ChannelSeconds * TickRate;
            BatteryTicks = (long)data.BatterySeconds * TickRate;
            plankCap = data.PlankCap;
            otherCap = data.OtherCap;
            var seen = new bool[3, 3];
            foreach (var row in data.Allocations)
            {
                if (row == null || row.Players < 2 || row.Players > 4 || row.Night < 1 || row.Night > 3 ||
                    row.Planks < 0 || row.Traps < 0 || row.Bandages < 0 || row.Batteries < 0)
                    throw new ArgumentException("Invalid stock allocation.");
                var p = row.Players - 2;
                var n = row.Night - 1;
                if (seen[p, n]) throw new ArgumentException("Duplicate stock allocation.");
                seen[p, n] = true;
                allocations[p, n] = new StockSnapshot(row.Planks, row.Traps, row.Bandages, row.Batteries);
            }
        }

        public StockSnapshot Allocation(int players, int night)
        {
            if (players < 2 || players > 4) throw new ArgumentOutOfRangeException(nameof(players));
            if (night < 1 || night > 3) throw new ArgumentOutOfRangeException(nameof(night));
            return allocations[players - 2, night - 1];
        }

        public int Cap(ResourceType type)
        {
            Inventory.ValidateType(type);
            return type == ResourceType.Plank ? plankCap : otherCap;
        }

        public static StockRules Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            var data = (Data)new DataContractJsonSerializer(typeof(Data)).ReadObject(stream);
            if (data == null) throw new ArgumentException("Stock tuning must contain an object.", nameof(stream));
            return new StockRules(data);
        }

        [DataContract]
        private sealed class Data
        {
            [DataMember(Name = "contentVersion", IsRequired = true)] public string ContentVersion { get; set; }
            [DataMember(Name = "tickRate", IsRequired = true)] public int TickRate { get; set; }
            [DataMember(Name = "channelSeconds", IsRequired = true)] public int ChannelSeconds { get; set; }
            [DataMember(Name = "batterySeconds", IsRequired = true)] public int BatterySeconds { get; set; }
            [DataMember(Name = "plankCap", IsRequired = true)] public int PlankCap { get; set; }
            [DataMember(Name = "otherCap", IsRequired = true)] public int OtherCap { get; set; }
            [DataMember(Name = "allocations", IsRequired = true)] public Row[] Allocations { get; set; }
        }

        [DataContract]
        private sealed class Row
        {
            [DataMember(Name = "players", IsRequired = true)] public int Players { get; set; }
            [DataMember(Name = "night", IsRequired = true)] public int Night { get; set; }
            [DataMember(Name = "planks", IsRequired = true)] public int Planks { get; set; }
            [DataMember(Name = "traps", IsRequired = true)] public int Traps { get; set; }
            [DataMember(Name = "bandages", IsRequired = true)] public int Bandages { get; set; }
            [DataMember(Name = "batteries", IsRequired = true)] public int Batteries { get; set; }
        }
    }
}
