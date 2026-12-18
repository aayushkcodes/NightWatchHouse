using System;
using Steamworks;

namespace NightWatch.Network.Voice
{
    /// <summary>Steam ISteamUser microphone and codec adapter. Invoke while Steam is initialized.</summary>
    public sealed class SteamVoiceDevice : IVoiceCapture, IVoiceDecoder
    {
        private readonly byte[] microphone = new byte[32768];
        private readonly byte[] compressed = new byte[VoiceWire.MaxPayload];
        private readonly byte[] decoded;
        private bool recording, draining;

        public SteamVoiceDevice()
        {
            uint preferred = SteamUser.GetVoiceOptimalSampleRate();
            SampleRate = preferred >= 8000 && preferred <= 48000 ? (int)preferred : 16000;
            decoded = new byte[SampleRate / 2];
        }

        public int SampleRate { get; }

        public bool TryStart()
        {
            DiscardPending();
            if (draining) return false;
            if (!recording)
            {
                SteamUser.StartVoiceRecording();
                recording = true;
            }
            return true;
        }

        public void Stop()
        {
            if (!recording) return;
            SteamUser.StopVoiceRecording();
            recording = false;
            draining = true;
        }

        public int Read(byte[] destination)
        {
            if (!recording) return 0;
            try
            {
                var result = SteamUser.GetVoice(true, microphone, (uint)microphone.Length, out uint count);
                if (result != EVoiceResult.k_EVoiceResultOK || count == 0 || count > destination.Length) return 0;
                Buffer.BlockCopy(microphone, 0, destination, 0, (int)count);
                return (int)count;
            }
            finally { Array.Clear(microphone, 0, microphone.Length); }
        }

        public void DiscardPending()
        {
            if (!draining) return;
            try
            {
                // Steam can retain a short tail after StopVoiceRecording. Never forward it.
                var result = SteamUser.GetVoice(true, microphone, (uint)microphone.Length, out _);
                if (result == EVoiceResult.k_EVoiceResultNotRecording) draining = false;
            }
            finally { Array.Clear(microphone, 0, microphone.Length); }
        }

        public int Decode(ReadOnlyMemory<byte> bytes, short[] destination)
        {
            if (bytes.Length < 1 || bytes.Length > compressed.Length || destination.Length == 0) return 0;
            bytes.Span.CopyTo(compressed);
            try
            {
                uint capacity = (uint)(Math.Min(destination.Length, decoded.Length / 2) * 2);
                var result = SteamUser.DecompressVoice(compressed, (uint)bytes.Length, decoded, capacity,
                    out uint count, (uint)SampleRate);
                if (result != EVoiceResult.k_EVoiceResultOK || count > capacity || (count & 1) != 0) return 0;
                int samples = (int)count / 2;
                for (int i = 0; i < samples; i++)
                    destination[i] = unchecked((short)(decoded[2 * i] | (decoded[2 * i + 1] << 8)));
                return samples;
            }
            finally
            {
                Array.Clear(compressed, 0, compressed.Length);
                Array.Clear(decoded, 0, decoded.Length);
            }
        }

        public int Conceal(int samples, short[] destination)
        {
            int count = Math.Clamp(samples, 0, destination.Length);
            Array.Clear(destination, 0, count);
            return count;
        }
    }
}
