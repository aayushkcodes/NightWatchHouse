using System;
using System.Collections.Generic;
using NightWatch.Contracts;

namespace NightWatch.Network.Replication
{
    /// <summary>Buffers authoritative positions in host monotonic time.</summary>
    public sealed class PlayPoseBuffer
    {
        public const double DelaySeconds = .1;
        private const double MaxExtrapolation = .05;
        private const float SnapDistance = 2;
        private readonly List<Sample> samples = new List<Sample>(8);

        public void Add(long sequence, double seconds, WorldVector position)
        {
            if (samples.Count > 0)
            {
                var last = samples[samples.Count - 1];
                if (sequence <= last.Sequence || seconds <= last.Seconds) return;
                var delta = Subtract(position, last.Position);
                if (LengthSquared(delta) >= SnapDistance * SnapDistance) samples.Clear();
            }
            if (samples.Count == 8) samples.RemoveAt(0);
            samples.Add(new Sample(sequence, seconds, position));
        }

        public bool TrySample(double hostSeconds, out WorldVector position)
        {
            if (samples.Count == 0) { position = default; return false; }
            double renderTime = hostSeconds - DelaySeconds;
            position = samples[0].Position;
            if (samples.Count == 1 || renderTime <= samples[0].Seconds) return true;

            for (int i = 1; i < samples.Count; i++)
            {
                if (renderTime > samples[i].Seconds) continue;
                position = Between(samples[i - 1], samples[i], renderTime);
                return true;
            }

            var latest = samples[samples.Count - 1];
            position = Between(samples[samples.Count - 2], latest,
                Math.Min(renderTime, latest.Seconds + MaxExtrapolation));
            return true;
        }

        private static WorldVector Between(Sample from, Sample to, double time) =>
            Add(from.Position, Scale(Subtract(to.Position, from.Position), (float)((time - from.Seconds) / (to.Seconds - from.Seconds))));

        internal static WorldVector Add(WorldVector left, WorldVector right) =>
            new WorldVector(left.X + right.X, left.Y + right.Y, left.Z + right.Z);

        internal static WorldVector Subtract(WorldVector left, WorldVector right) =>
            new WorldVector(left.X - right.X, left.Y - right.Y, left.Z - right.Z);

        internal static WorldVector Scale(WorldVector vector, float scale) =>
            new WorldVector(vector.X * scale, vector.Y * scale, vector.Z * scale);

        internal static float LengthSquared(WorldVector vector) =>
            vector.X * vector.X + vector.Y * vector.Y + vector.Z * vector.Z;

        private readonly struct Sample
        {
            public Sample(long sequence, double seconds, WorldVector position)
            { Sequence = sequence; Seconds = seconds; Position = position; }
            public long Sequence { get; }
            public double Seconds { get; }
            public WorldVector Position { get; }
        }
    }
}
