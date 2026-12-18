using System.Collections.Generic;
using System.Linq;

namespace NightWatch.Network.Voice
{
    internal sealed class VoiceJitterBuffer
    {
        private const int Capacity = 12;
        private readonly double depth;
        private readonly SortedDictionary<long, (VoicePacket Packet, double Arrived)> waiting =
            new SortedDictionary<long, (VoicePacket, double)>();
        private long lastPlayed;
        private double warmUntil;
        private bool mayConceal;

        internal VoiceJitterBuffer(double depth)
        {
            this.depth = depth;
            LastArrival = double.NegativeInfinity;
        }

        internal double LastArrival { get; private set; }
        internal bool HasPackets => waiting.Count > 0;

        internal void Add(VoicePacket packet, double now)
        {
            if (packet.Sequence <= lastPlayed || waiting.ContainsKey(packet.Sequence)) return;
            if (waiting.Count == Capacity)
            {
                long farthest = waiting.Keys.Last();
                if (packet.Sequence >= farthest) return;
                waiting.Remove(farthest);
            }
            if (now - LastArrival > .25)
            {
                warmUntil = now + depth;
                mayConceal = false;
            }
            LastArrival = now;
            waiting.Add(packet.Sequence, (packet, now));
        }

        // A null packet with a true return identifies a bounded concealment opportunity.
        internal bool TryRead(double now, out VoicePacket packet)
        {
            packet = null;
            while (waiting.Count > 0 && now >= warmUntil)
            {
                var first = waiting.First();
                if (now - first.Value.Arrived > .3)
                {
                    lastPlayed = first.Key;
                    waiting.Remove(first.Key);
                    continue;
                }
                long jump = first.Key - lastPlayed;
                if (mayConceal && jump > 1)
                {
                    if (now < first.Value.Arrived + depth) return false;
                    if (jump <= 4)
                    {
                        lastPlayed++;
                        return true;
                    }
                }
                lastPlayed = first.Key;
                waiting.Remove(first.Key);
                packet = first.Value.Packet;
                mayConceal = true;
                return true;
            }
            return false;
        }

        internal void Clear()
        {
            if (waiting.Count > 0) lastPlayed = waiting.Keys.Last();
            waiting.Clear();
            LastArrival = double.NegativeInfinity;
            mayConceal = false;
        }
    }
}
