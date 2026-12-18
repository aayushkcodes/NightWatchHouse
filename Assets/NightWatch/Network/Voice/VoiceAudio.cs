using System;
using NightWatch.Contracts;

namespace NightWatch.Network.Voice
{
    public enum VoiceMode { PushToTalk, OpenMic }

    public interface IVoiceCapture
    {
        int SampleRate { get; }
        bool TryStart();
        void Stop();
        int Read(byte[] destination);
        void DiscardPending();
    }

    public interface IVoiceDecoder
    {
        int SampleRate { get; }
        int Decode(ReadOnlyMemory<byte> compressed, short[] destination);
        int Conceal(int samples, short[] destination);
    }

    /// <summary>Playback consumes or copies samples before returning. Stop clears any queued audio.</summary>
    public interface IVoicePlayback
    {
        void Write(PlayerId speaker, int sampleRate, ReadOnlySpan<short> samples);
        void SetSpatial(PlayerId speaker, VoiceMix spatial);
        void Stop(PlayerId speaker);
    }
}
