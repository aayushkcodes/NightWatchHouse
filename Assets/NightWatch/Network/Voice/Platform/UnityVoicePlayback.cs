using System;
using System.Collections.Generic;
using System.Linq;
using NightWatch.Contracts;
using UnityEngine;
using UnityEngine.Audio;

namespace NightWatch.Network.Voice
{
    /// <summary>Owns transient streaming clips. The supplied game mix controls gain and stereo pan.</summary>
    public sealed class UnityVoicePlayback : IVoicePlayback, IDisposable
    {
        private readonly Transform parent;
        private readonly AudioMixerGroup voiceBus;
        private readonly Dictionary<PlayerId, VoiceMix> mixes = new Dictionary<PlayerId, VoiceMix>();
        private readonly Dictionary<PlayerId, Output> outputs = new Dictionary<PlayerId, Output>();

        public UnityVoicePlayback(Transform parent, AudioMixerGroup voiceBus = null)
        {
            this.parent = parent;
            this.voiceBus = voiceBus;
        }

        public void Write(PlayerId speaker, int sampleRate, ReadOnlySpan<short> samples)
        {
            if (!mixes.TryGetValue(speaker, out var mix) || mix.Gain <= 0) return;
            if (!outputs.TryGetValue(speaker, out var output))
            {
                var root = new GameObject("Team Voice");
                root.transform.SetParent(parent, worldPositionStays: false);
                var source = root.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.loop = true;
                source.spatialBlend = 0;
                source.outputAudioMixerGroup = voiceBus;
                var pcm = new VoicePcmRing(sampleRate / 4);
                source.clip = AudioClip.Create("Team Voice Stream", sampleRate, 1, sampleRate, true,
                    data => pcm.Read(data));
                output = new Output(source, pcm);
                outputs.Add(speaker, output);
                Apply(output.Source, mix);
            }
            output.Pcm.Write(samples);
            if (!output.Source.isPlaying) output.Source.Play();
        }

        public void SetSpatial(PlayerId speaker, VoiceMix spatial)
        {
            mixes[speaker] = spatial;
            if (outputs.TryGetValue(speaker, out var output)) Apply(output.Source, spatial);
        }

        public void Stop(PlayerId speaker)
        {
            mixes.Remove(speaker);
            if (!outputs.TryGetValue(speaker, out var output)) return;
            outputs.Remove(speaker);
            output.Pcm.Clear();
            output.Source.Stop();
            UnityEngine.Object.Destroy(output.Source.clip);
            UnityEngine.Object.Destroy(output.Source.gameObject);
        }

        public void Dispose()
        {
            foreach (var speaker in outputs.Keys.ToArray()) Stop(speaker);
            mixes.Clear();
        }

        private static void Apply(AudioSource source, VoiceMix mix)
        {
            source.volume = mix.Gain;
            source.panStereo = mix.Pan;
        }

        private sealed class Output
        {
            internal Output(AudioSource source, VoicePcmRing pcm) { Source = source; Pcm = pcm; }
            internal AudioSource Source { get; }
            internal VoicePcmRing Pcm { get; }
        }
    }
}
