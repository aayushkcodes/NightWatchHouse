using System;
using System.Collections.Generic;
using NightWatch.Contracts;
using NightWatch.Network.Roster;
using NightWatch.Network.Voice;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace NightWatch.Bootstrap
{
    /// <summary>NGO composition for the developer harness. Owns no gameplay messages or diagnostics.</summary>
    internal sealed class HarnessVoiceSession : IDisposable
    {
        private const string AudioChannel = "NightWatch.Voice.Audio.1";
        private const string ControlChannel = "NightWatch.Voice.Control.1";
        private readonly NetworkManager network;
        private readonly PlayerId local;
        private readonly UnityVoicePlayback playback;
        private readonly VoiceReceiver receiver;
        private readonly VoiceRouter router;
        private readonly CustomMessagingManager messages;
        private readonly HashSet<PlayerId> muted;
        private bool localPresent;
        private long rosterRevision;

        public HarnessVoiceSession(NetworkManager network, PlayerId local, SteamVoiceDevice device, Transform audioRoot,
            HashSet<PlayerId> muted, Func<PlayerId, VoiceMix> renderedMix, Func<PlayerId, VoiceFacts?> hostFacts)
        {
            this.network = network;
            this.local = local;
            this.muted = muted;
            messages = network.CustomMessagingManager;
            var clock = new StopwatchClock();
            playback = new UnityVoicePlayback(audioRoot);
            receiver = new VoiceReceiver(local, clock, device, playback, renderedMix);
            Capture = new VoiceCaptureController(local, clock, device, Upload, device);
            if (hostFacts != null)
                router = new VoiceRouter(clock, hostFacts, Relay, PublishRoster);
            messages.RegisterNamedMessageHandler(AudioChannel, ReadAudio);
            messages.RegisterNamedMessageHandler(ControlChannel, ReadControl);
        }

        public VoiceCaptureController Capture { get; }

        public void Join(ulong connection, PlayerId player) => router?.Join(connection, player);
        public void Leave(ulong connection) => router?.Leave(connection);
        public bool IsSpeaking(PlayerId player) => receiver.IsSpeaking(player);

        public void Pump(bool enabled)
        {
            Capture.SetConnected(enabled && localPresent);
            Capture.Pump();
            receiver.Pump();
        }

        public void SetListenerMuted(PlayerId speaker, bool value)
        {
            if (value) muted.Add(speaker);
            else muted.Remove(speaker);
            receiver.SetMuted(speaker, value);
            SendMute(speaker, value);
        }

        public void Dispose()
        {
            Capture.SetConnected(false);
            receiver.Clear();
            playback.Dispose();
            if (ReferenceEquals(network.CustomMessagingManager, messages))
            {
                messages.UnregisterNamedMessageHandler(AudioChannel);
                messages.UnregisterNamedMessageHandler(ControlChannel);
            }
        }

        private void Upload(VoicePacket packet)
        {
            if (!network.IsConnectedClient || !localPresent) return;
            byte[] bytes = VoiceWire.Encode(packet);
            if (router != null) router.Receive(NetworkManager.ServerClientId, bytes);
            else Send(NetworkManager.ServerClientId, AudioChannel, bytes, NetworkDelivery.Unreliable);
        }

        private void Relay(ulong listener, VoicePacket packet)
        {
            byte[] bytes = VoiceWire.Encode(packet);
            if (listener == NetworkManager.ServerClientId) receiver.Receive(bytes);
            else Send(listener, AudioChannel, bytes, NetworkDelivery.Unreliable);
        }

        private void PublishRoster(ulong listener, VoiceRoster roster)
        {
            if (listener == NetworkManager.ServerClientId) ApplyRoster(roster);
            else Send(listener, ControlChannel, VoiceWire.EncodeRoster(roster), NetworkDelivery.ReliableSequenced);
        }

        private void ApplyRoster(VoiceRoster roster)
        {
            if (roster.Revision <= rosterRevision) return;
            rosterRevision = roster.Revision;
            localPresent = false;
            receiver.ApplyRoster(roster);
            foreach (var entry in roster.Peers)
            {
                if (entry.Player.Equals(local)) { localPresent = true; continue; }
                if (!muted.Contains(entry.Player)) continue;
                receiver.SetMuted(entry.Player, true);
                SendMute(entry.Player, true);
            }
        }

        private void SendMute(PlayerId player, bool value)
        {
            if (router != null) router.SetMuted(NetworkManager.ServerClientId, player, value);
            else if (network.IsConnectedClient)
                Send(NetworkManager.ServerClientId, ControlChannel, VoiceWire.EncodeMute(player, value),
                    NetworkDelivery.ReliableSequenced);
        }

        private void ReadAudio(ulong sender, FastBufferReader reader)
        {
            if (!TryRead(reader, out var bytes)) return;
            if (router != null) router.Receive(sender, bytes);
            else if (sender == NetworkManager.ServerClientId) receiver.Receive(bytes);
        }

        private void ReadControl(ulong sender, FastBufferReader reader)
        {
            if (!TryRead(reader, out var bytes)) return;
            if (router != null)
            {
                if (VoiceWire.TryDecodeMute(bytes, out var control)) router.SetMuted(sender, control.Speaker, control.Muted);
            }
            else if (sender == NetworkManager.ServerClientId && VoiceWire.TryDecodeRoster(bytes, out var roster))
                ApplyRoster(roster);
        }

        private static bool TryRead(FastBufferReader reader, out byte[] bytes)
        {
            bytes = null;
            if (!reader.TryBeginRead(sizeof(int))) return false;
            reader.ReadValue(out int length);
            if (length < 6 || length > VoiceWire.MaxBytes || reader.Length - reader.Position != length) return false;
            bytes = new byte[length];
            reader.ReadBytesSafe(ref bytes, length);
            return true;
        }

        private void Send(ulong listener, string channel, byte[] bytes, NetworkDelivery delivery)
        {
            if (!network.IsListening) return;
            using var writer = new FastBufferWriter(bytes.Length + sizeof(int), Allocator.Temp);
            writer.WriteValueSafe(bytes.Length);
            writer.WriteBytesSafe(bytes);
            messages.SendNamedMessage(channel, listener, writer, delivery);
        }
    }
}
