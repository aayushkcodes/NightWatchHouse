using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;
using NightWatch.Network.Roster;

namespace NightWatch.Network.Voice
{
    public sealed class VoiceReceiver
    {
        private readonly PlayerId local;
        private readonly IMonotonicClock clock;
        private readonly IVoiceDecoder decoder;
        private readonly IVoicePlayback playback;
        private readonly Func<PlayerId, VoiceMix> spatial;
        private readonly double depth;
        private readonly Dictionary<PlayerId, Speaker> speakers = new Dictionary<PlayerId, Speaker>();
        private readonly HashSet<PlayerId> muted = new HashSet<PlayerId>();
        private readonly short[] pcm;
        private long rosterRevision;

        public VoiceReceiver(PlayerId local, IMonotonicClock clock, IVoiceDecoder decoder, IVoicePlayback playback,
            Func<PlayerId, VoiceMix> spatial, double depth = .06)
        {
            if (!local.IsValid) throw new ArgumentException("Local listener is missing.", nameof(local));
            if (!double.IsFinite(depth) || depth < 0 || depth > .2) throw new ArgumentOutOfRangeException(nameof(depth));
            this.local = local;
            this.clock = clock ?? throw new ArgumentNullException(nameof(clock));
            this.decoder = decoder ?? throw new ArgumentNullException(nameof(decoder));
            this.playback = playback ?? throw new ArgumentNullException(nameof(playback));
            this.spatial = spatial ?? throw new ArgumentNullException(nameof(spatial));
            this.depth = depth;
            if (decoder.SampleRate < 8000 || decoder.SampleRate > 48000) throw new ArgumentOutOfRangeException(nameof(decoder));
            pcm = new short[decoder.SampleRate / 4];
        }

        public void ApplyRoster(VoiceRoster roster)
        {
            if (roster == null || roster.Revision <= rosterRevision || roster.Peers.Count > VoiceWire.MaxPeers) return;
            rosterRevision = roster.Revision;
            var current = roster.Peers.Where(p => !p.Player.Equals(local)).ToDictionary(p => p.Player, p => p.Generation);
            foreach (var entry in speakers.ToArray())
            {
                if (current.TryGetValue(entry.Key, out long generation) && generation == entry.Value.Generation) continue;
                playback.Stop(entry.Key);
                speakers.Remove(entry.Key);
            }
            foreach (var entry in current)
                if (!speakers.ContainsKey(entry.Key)) speakers.Add(entry.Key, new Speaker(entry.Value, depth));
        }

        public void SetMuted(PlayerId player, bool value)
        {
            if (!value) { muted.Remove(player); return; }
            muted.Add(player);
            if (speakers.TryGetValue(player, out var speaker)) Flush(player, speaker);
        }

        public bool IsSpeaking(PlayerId player) =>
            speakers.TryGetValue(player, out var speaker) && speaker.Playing && clock.Seconds < speaker.SpeakingUntil;

        public void Receive(byte[] bytes)
        {
            if (!VoiceWire.TryDecode(bytes, out var packet) || !speakers.TryGetValue(packet.Sender, out var speaker) ||
                packet.Generation != speaker.Generation || muted.Contains(packet.Sender)) return;
            speaker.Buffer.Add(packet, clock.Seconds);
        }

        public void Pump()
        {
            double now = clock.Seconds;
            foreach (var entry in speakers)
            {
                var player = entry.Key;
                var speaker = entry.Value;
                if (!speaker.Playing && !speaker.Buffer.HasPackets) continue;
                var mix = spatial(player);
                if (mix.Gain <= 0 || now - speaker.Buffer.LastArrival > .3)
                {
                    Flush(player, speaker);
                    continue;
                }

                playback.SetSpatial(player, mix);
                while (speaker.Buffer.TryRead(now, out var packet))
                {
                    try
                    {
                        int samples = packet == null
                            ? decoder.Conceal(speaker.LastSamples, pcm)
                            : decoder.Decode(packet.Payload, pcm);
                        if (samples <= 0 || samples > pcm.Length) continue;
                        if (packet != null)
                        {
                            speaker.LastSamples = samples;
                            speaker.SpeakingUntil = now + .2;
                        }
                        playback.Write(player, decoder.SampleRate, pcm.AsSpan(0, samples));
                        speaker.Playing = true;
                    }
                    finally { Array.Clear(pcm, 0, pcm.Length); }
                }
            }
        }

        public void Clear()
        {
            foreach (var player in speakers.Keys) playback.Stop(player);
            speakers.Clear();
            rosterRevision = 0;
        }

        private void Flush(PlayerId player, Speaker speaker)
        {
            speaker.Buffer.Clear();
            speaker.LastSamples = 0;
            speaker.Playing = false;
            speaker.SpeakingUntil = 0;
            playback.Stop(player);
        }

        private sealed class Speaker
        {
            internal Speaker(long generation, double depth)
            { Generation = generation; Buffer = new VoiceJitterBuffer(depth); }
            internal long Generation { get; }
            internal VoiceJitterBuffer Buffer { get; }
            internal bool Playing;
            internal int LastSamples;
            internal double SpeakingUntil;
        }
    }
}
