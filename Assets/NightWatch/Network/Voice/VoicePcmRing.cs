using System;

namespace NightWatch.Network.Voice
{
    /// <summary>Bounded mono PCM queue shared by the game and audio threads.</summary>
    public sealed class VoicePcmRing
    {
        private readonly object gate = new object();
        private readonly short[] data;
        private int head, count;

        public VoicePcmRing(int capacity)
        {
            if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
            data = new short[capacity];
        }

        public void Write(ReadOnlySpan<short> samples)
        {
            if (samples.Length > data.Length) samples = samples.Slice(samples.Length - data.Length);
            lock (gate)
            {
                int overflow = Math.Max(0, count + samples.Length - data.Length);
                head = (head + overflow) % data.Length;
                count -= overflow;
                foreach (short sample in samples)
                {
                    data[(head + count) % data.Length] = sample;
                    count++;
                }
            }
        }

        public void Read(Span<float> samples)
        {
            lock (gate)
            {
                int available = Math.Min(count, samples.Length);
                for (int i = 0; i < available; i++)
                {
                    int index = (head + i) % data.Length;
                    samples[i] = data[index] / 32768f;
                    data[index] = 0;
                }
                head = (head + available) % data.Length;
                count -= available;
                samples.Slice(available).Clear();
            }
        }

        public void Clear()
        {
            lock (gate)
            {
                Array.Clear(data, 0, data.Length);
                head = count = 0;
            }
        }
    }
}
