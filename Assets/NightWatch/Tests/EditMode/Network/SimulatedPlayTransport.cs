using System;
using System.Collections.Generic;
using NightWatch.Network.Replication;
using NightWatch.Network.Roster;

namespace NightWatch.Tests.EditMode.Network
{
    // Virtual time and seeded network faults. Each delivery crosses the real wire codec.
    internal sealed class SimulatedPlayTransport : IMonotonicClock
    {
        private readonly Random random = new Random(483);
        private readonly List<(double Due, long Order, Action Deliver)> queue = new List<(double, long, Action)>();
        private long order;
        public double Seconds { get; private set; }
        public double Delay { get; set; } = 0.075;
        public double Jitter { get; set; }
        public double Loss { get; set; }
        public double Reorder { get; set; }
        public double Duplication { get; set; }
        public int Dropped { get; private set; }

        public void Send(SpikePacket packet, Action<SpikePacket> receive, double? delay = null)
        {
            SendBytes(SpikeWire.Encode(packet), bytes => receive(SpikeWire.Decode(bytes)), delay);
        }

        public void SendBytes(byte[] bytes, Action<byte[]> receive, double? delay = null)
        {
            if (random.NextDouble() < Loss)
            {
                Dropped++;
                return;
            }

            double due = Seconds + Math.Max(0, (delay ?? Delay) + (2 * random.NextDouble() - 1) * Jitter);
            if (random.NextDouble() < Reorder) due += Delay * 2;
            queue.Add((due, ++order, () => receive(bytes)));
            if (random.NextDouble() < Duplication)
                queue.Add((due + 0.002, ++order, () => receive(bytes)));
        }

        public void Advance(double seconds, Action pump = null)
        {
            double end = Seconds + seconds;
            while (Seconds < end)
            {
                queue.Sort((left, right) => left.Due == right.Due ? left.Order.CompareTo(right.Order) : left.Due.CompareTo(right.Due));
                double next = Math.Min(end, Seconds + 0.005);
                if (queue.Count > 0) next = Math.Max(Seconds, Math.Min(next, queue[0].Due));
                Seconds = next;
                if (queue.Count > 0 && queue[0].Due <= Seconds)
                {
                    var delivery = queue[0].Deliver;
                    queue.RemoveAt(0);
                    delivery();
                }
                pump?.Invoke();
            }
        }
    }
}
