using System;
using NightWatch.Contracts;

namespace NightWatch.Network.Voice
{
    public readonly struct VoiceMix
    {
        internal VoiceMix(float gain, float pan, WorldVector direction)
        { Gain = gain; Pan = pan; Direction = direction; }
        public float Gain { get; }
        public float Pan { get; }
        public WorldVector Direction { get; }
    }

    public static class VoiceSpatial
    {
        public const float NearMetres = 2;
        public const float FarMetres = 12;

        internal static void CheckRange(float near, float far)
        {
            if (!float.IsFinite(near) || !float.IsFinite(far) || near < 0 || far <= near)
                throw new ArgumentOutOfRangeException(nameof(far), "Require 0 <= near < far.");
        }

        public static VoiceMix Evaluate(WorldVector listener, WorldVector speaker, WorldVector listenerRight,
            float near = NearMetres, float far = FarMetres, float occlusion = 1)
        {
            CheckRange(near, far);
            if (!float.IsFinite(occlusion)) return default;
            double x = (double)speaker.X - listener.X, y = (double)speaker.Y - listener.Y, z = (double)speaker.Z - listener.Z;
            double distance = Math.Sqrt(x * x + y * y + z * z);
            if (distance >= far) return default;
            double t = Math.Clamp((distance - near) / (far - near), 0, 1);
            float gain = (float)((1 - t * t * (3 - 2 * t)) * Math.Clamp(occlusion, 0, 1));
            if (distance == 0) return new VoiceMix(gain, 0, default);
            var direction = new WorldVector((float)(x / distance), (float)(y / distance), (float)(z / distance));
            double right = Math.Sqrt((double)listenerRight.X * listenerRight.X +
                (double)listenerRight.Y * listenerRight.Y + (double)listenerRight.Z * listenerRight.Z);
            float pan = right > 0
                ? (float)Math.Clamp((direction.X * (double)listenerRight.X + direction.Y * (double)listenerRight.Y +
                    direction.Z * (double)listenerRight.Z) / right, -1, 1)
                : 0;
            return new VoiceMix(gain, pan, direction);
        }
    }
}
