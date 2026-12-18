using System;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Voice
{
    /// <summary>Local capture hooks. Call from the frame thread.</summary>
    public sealed class VoiceCaptureController
    {
        private readonly PlayerId player;
        private readonly IMonotonicClock clock;
        private readonly IVoiceCapture capture;
        private readonly Action<VoicePacket> send;
        private readonly IVoiceDecoder meter;
        private readonly byte[] compressed = new byte[VoiceWire.MaxPayload];
        private readonly short[] pcm;
        private long sequence, captureRevision;
        private double meterUntil;
        private float level;
        private bool connected, pressed, muted;
        private VoiceMode mode;

        public VoiceCaptureController(PlayerId player, IMonotonicClock clock, IVoiceCapture capture,
            Action<VoicePacket> send, IVoiceDecoder meter = null)
        {
            if (!player.IsValid) throw new ArgumentException("Voice player is missing.", nameof(player));
            this.player = player;
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.capture = capture ?? throw new ArgumentNullException(nameof(capture));
            this.send = send ?? throw new ArgumentNullException(nameof(send));
            this.meter = meter;
            pcm = meter == null ? Array.Empty<short>() : new short[Math.Clamp(meter.SampleRate, 8000, 48000) / 4];
        }

        public bool IsCapturing { get; private set; }
        public float MicLevel => IsCapturing && clock.Seconds < meterUntil ? level : 0;
        public bool IsSpeaking => MicLevel >= .02f;

        public void SetConnected(bool value)
        {
            connected = value;
            if (!connected) pressed = false;
            StopIfDisabled();
        }

        public void SetMode(VoiceMode value) { mode = value; StopIfDisabled(); }
        public void SetPtt(bool held) { pressed = held; StopIfDisabled(); }
        public void SetLocalMuted(bool value) { muted = value; StopIfDisabled(); }

        public void Pump()
        {
            if (!Enabled)
            {
                capture.DiscardPending();
                return;
            }
            if (!IsCapturing)
            {
                if (!capture.TryStart()) return;
                IsCapturing = true;
            }

            long revision = captureRevision;
            try
            {
                int count = capture.Read(compressed);
                if (count < 1 || count > compressed.Length || revision != captureRevision || !Enabled) return;
                var packet = new VoicePacket(VoiceWire.Version, player, 0, ++sequence, (long)(clock.Seconds * 1000),
                    compressed.AsSpan(0, count));
                if (meter != null)
                {
                    int samples = meter.Decode(packet.Payload, pcm);
                    int peak = 0;
                    for (int i = 0; i < samples && i < pcm.Length; i++)
                        peak = Math.Max(peak, Math.Abs((int)pcm[i]));
                    level = peak / 32768f;
                    meterUntil = clock.Seconds + .2;
                }
                if (revision == captureRevision && Enabled) send(packet);
            }
            finally
            {
                Array.Clear(compressed, 0, compressed.Length);
                Array.Clear(pcm, 0, pcm.Length);
            }
        }

        private bool Enabled => connected && !muted && (mode == VoiceMode.OpenMic || pressed);

        private void StopIfDisabled()
        {
            if (Enabled || !IsCapturing) return;
            captureRevision++;
            IsCapturing = false;
            level = 0;
            capture.Stop();
        }
    }
}
