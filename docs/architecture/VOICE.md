# Proximity voice

Developer A's voice branch is `dev-a/voice`, stacked on
[`dev-a/authoritative-play` at `fd7b6a5`](https://github.com/aayushkcodes/NightWatchHouse/commit/fd7b6a5).
The base contributed 89 passing Unity EditMode cases per the team handoff.
The follow-up keeps Contracts at schema 1 and uses its own version 1 voice transport.

## Capture and playback

`VoiceCaptureController` defaults to push-to-talk. Presentation can call
`SetMode`, `SetPtt`, `SetLocalMuted` and `SetConnected`. The capture
adapter starts Steam Voice only while enabled, reads compressed chunks, and
gets Steam's preferred decoder sample rate. Releasing PTT, muting or disconnecting
stops capture and invalidates a read that has yet to be sent. Steam can expose a
short capture tail after stop. The device drains it into discard-only memory
before restarting. Audio already transmitted can finish its trip through the
receiver buffer. Mic level uses local decoded PCM and appears only in the
harness display. [Steam Voice guide](https://partner.steamgames.com/doc/features/voice) · [ISteamUser voice API](https://partner.steamgames.com/doc/api/ISteamUser)

`VoiceReceiver` holds a separate bounded jitter buffer per approved speaker generation.
It waits 60 ms by default, sorts and deduplicates queued packets, drops late
traffic, and calls `IVoiceDecoder.Conceal` for short gaps evidenced by a later
packet in the same talk burst. Steam playback uses silence for concealment.
There are at most 12 queued packets per speaker. Buffered packets are eligible
for at most 300 ms from local arrival. Rejoining replaces the generation and clears
the old speaker buffer. Listener mute and a roster removal also clear queued
compressed frames and playback PCM.

`IVoicePlayback` accepts decoded mono samples and a `VoiceMix` with linear gain,
stereo pan and world direction. The slice uses full volume within 2 m, smooth
falloff between 2 and 12 m, and silence at 12 m. An optional occlusion multiplier
is available for C. The host applies the hearing gate from exact host poses, and
the listener updates the mix from replicated host poses. The harness uses
`UnityVoicePlayback` with a bounded 250 ms PCM ring, streaming clips and a
fallback AudioListener since `NetSpike` has none. C can supply a voice mixer
group, an occlusion query, camera-relative right and the V binding. The
production movement correction, playback hooks and test fakes can be exercised
without B gameplay or a cottage scene. [Unity streaming AudioClip](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audioclip/create) · [Unity AudioSource pan](https://docs.unity.com/en-us/engine/6000.3/script-reference/unityengine/audiosource/panstereo)

## Host routing and privacy

`NightWatch.Voice.Audio.1` uses the spike's NGO unreliable mapping to Steam
UnreliableNoDelay. `NightWatch.Voice.Control.1` carries reliable voice-only
presence, connection generations and listener mute preferences. A packet carries
voice version, sender, connection generation, per-connection sequence, a sender
monotonic timestamp in milliseconds, and at most 1,024 compressed bytes.
The timestamp is metadata and does not decide playout. Receiver timing uses
local arrival time.

The router binds each upload to the Steam-authenticated NGO connection approved
by the play host. An upload that claims another player, supplies a host generation,
or comes from an old token is dropped before relay. The host stamps the connected
speaker's identity and generation itself. It rejects malformed frames and caps
each sender at 50 packets per second with an 8-packet burst allowance and a
64-sequence duplicate window. The router relays only to connected, in-range,
unmuted listeners, never back to the speaker. A reconnect lease has no voice
endpoint. A fresh connection can restart its audio sequence while its gameplay
sequence remains governed by the existing play layer.

Trusted `VoiceFacts` can block speech and hearing for downed players. The
developer harness provides host poses and connection state. B's real downed
state remains an integration input. Frozen play ticks continue publishing corrected
poses with the normal snapshot heartbeat so rejoining listeners can spatialize
voice while another lease still pauses play. The host-only Near/Far test buttons
change fixture poses through the same bounds check used by the host.

Voice packets and PCM flow only through the dedicated voice path. No voice data
or levels go to gameplay diagnostics, snapshots, cues, replay, WorldFacts,
threat logic or scheduling. The only shared input to the router is trusted
host pose/eligibility. The harness displays mic level, speaking status and range
without recording it. The privacy test compares real gameplay wire output and
diagnostic and replay inputs during the same play scenario with and without a
nonempty voice relay. The Unity-only assembly assertion and the static assembly
audit cover dependency direction.

## Test evidence

Tests were written before implementation. The first compile failed because the
voice API was absent. Behavior-focused red runs then reproduced muted/fresh-burst
concealment, malformed sender failure and missing paused-reconnect spatial anchors.

| Area | Scratch evidence | Unity |
| --- | --- | --- |
| `VoiceCaptureController` | PTT starts and stops capture, release discards the unsent packet, and open mic stops on mute/disconnect | Pending |
| `VoiceWire` / `VoiceRouter` | Version/size/identity checks, malformed/trailing packets, spoof rejection, fifth-player denial, rate cap, duplicate window | Pending |
| `VoiceRouter` | No loopback, far listener hears nothing, directional mute, downed inputs, no routing to reserved or stale connections | Pending |
| `VoiceReceiver` | 150 ms simulated RTT, seeded jitter and loss, reorder and duplication, mute flush, concealment, stale-generation drop | Pending |
| `VoiceSpatial` / `VoicePcmRing` | Near/mid/far gain, pan, occlusion, bounded PCM and zero-fill/clear | Pending |
| `PlayHost` | Host relocation changes the route and connected poses publish during reconnect pause with no tick advance | Pending |
| Privacy | Identical gameplay frames, events, diagnostics and replay inputs with and without nonempty voice. Assembly direction audited. | Pending |

The C# 9/.NET Standard 2.1 scratch run completed **98/98**, with zero failures
or skips. It includes 73 pure cases from the play branch and 25 new voice cases.
An offline build with separate Contracts, Fixtures and Network assemblies passed
**99/99**, including the assembly dependency assertion enabled by `UNITY_EDITOR`.
The Steam/Unity integration compiled offline against the pinned Editor's managed
libraries and already-resolved project DLLs. Scratch compilation uses warnings as
errors, with CS1701 suppressed only for NUnit compilation.

The temporary-index audit found zero duplicate references across nine asmdefs and
no protected paths in the patch. The local project had 118 valid, unique non-orphan
metadata GUIDs, including files generated by the prior Unity visit. Its project
checker scanned 194 files with zero errors or warnings. The existing Voice folder
GUID from that visit was carried into the patch. Other local Unity-generated
files and the pre-existing ShaderGraph settings difference are outside the patch.

Unity 6000.3.29f1 import and discovery on the voice branch, actual Steam microphone
capture and tail behavior, live NGO delivery, Unity audio callback timing and
audible spatial/mute/PTT behavior all remain unverified. Real downed-state and
occlusion inputs still need B/C integration. The installed Graphify wrapper
could not start because its configured Python interpreter is missing.

### Repeat the scratch run

```powershell
Set-Location 'C:/Users/rishi/.codex/worktrees/steam-spike-on-contracts/NightWatchHouse'
$nwhEditorData = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Data'
& .\Assets\NightWatch\Bootstrap\Tools\Check-SteamSpike.ps1 `
  -ScratchRoot "$env:TEMP/NightWatch-voice/final" `
  -BundledMonoEditorData $nwhEditorData `
  -NUnitLiteDirectory "$env:TEMP/NightWatch-spike-on-contracts-mono"
```

### Unity handoff

1. Open a clean checkout of the branch in **6000.3.29f1**. Finish package resolution
   and import, then require **0 Console errors**. Inspect generated Unity files
   separately from the voice changes.
2. Open **Window → General → Test Runner → EditMode** and choose **Run All**.
   Expect **115 passed, zero failed and zero skipped** (89 from the base, plus
   25 new pure cases and one Unity-only assembly check).
3. For batch evidence, close the project in Unity and run the following. Require
   both successful native exits and a completed NUnit XML run.

```powershell
$nwhUnity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe'
New-Item -ItemType Directory -Force .\TestResults | Out-Null
& $nwhUnity -batchmode -nographics -quit -projectPath "$PWD" -logFile "$PWD/TestResults/compile.log"
& $nwhUnity -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/TestResults/editmode.xml" -logFile "$PWD/TestResults/editmode.log"
[xml]$nwhVoiceEditMode = Get-Content "$PWD/TestResults/editmode.xml"
$nwhVoiceEditMode.'test-run' | Select-Object result,total,passed,failed,skipped
```

### Two-PC voice checklist

Use two Windows PCs with different Steam accounts and headsets. Follow the
[developer-only NetSpike setup](NET_SPIKE.md) for invites and builds. Open the
harness on both PCs, invite the peer and ready both players.

| Check | Expected result |
| --- | --- |
| Near, falloff, far | Host clicks **Near** for the second player. Both can speak and hear the other but hear no loopback. Move through falloff using the fixture motion buttons, then use **Far**. Gain fades and voice is silent at the far positions. |
| PTT and open mic | With default PTT, speak while holding **Hold to talk** and release mid-phrase. The capture indicator and mic level stop updating immediately, with only already-sent audio finishing. Toggle **Open mic** and verify speech after releasing the button. |
| Local and listener mute | **Mute my mic** stops capture and the other PC hears silence. Muting the remote row on one PC stops that listener immediately while the other direction stays audible. Unmute and speak a fresh phrase. |
| Loss and reorder | In a controlled test network, repeat a live phrase near the 150 ms displayed RTT target with jitter and modest packet loss. Missing audio yields brief silence without duplicate or late phrases. Recheck PTT release and mute while loss is active. |
| Reconnect and exit | Drop the non-host while speaking. The host hears silence and sees the speaker leave. Reconnect within its lease and verify fresh speech. End the session from the original host and verify both capture and playback stop. |

### Publish the stacked branch

```powershell
Set-Location 'C:/Users/rishi/.codex/worktrees/steam-spike-on-contracts/NightWatchHouse'
git switch dev-a/voice
git add -- Assets/NightWatch/Network/Voice.meta Assets/NightWatch/Network/Voice Assets/NightWatch/Network/Replication/PlayHost.cs Assets/NightWatch/Bootstrap/NetSpikeHarness.cs Assets/NightWatch/Bootstrap/HarnessVoiceSession.cs Assets/NightWatch/Bootstrap/HarnessVoiceSession.cs.meta Assets/NightWatch/Bootstrap/Tools/Check-SteamSpike.ps1 Assets/NightWatch/Tests/EditMode/Network/ProximityVoiceTests.cs Assets/NightWatch/Tests/EditMode/Network/ProximityVoiceTests.cs.meta Assets/NightWatch/Tests/EditMode/Network/SimulatedPlayTransport.cs docs/architecture/VOICE.md
git diff --cached --check
git diff --cached --name-status
git commit -m "Add host-routed Steam proximity voice"
git push -u origin dev-a/voice
$nwhDraft = Join-Path $env:TEMP 'NightWatch-voice-draft.md'
$doc = Get-Content -Raw docs/architecture/VOICE.md
($doc -split '(?m)^## Draft PR description\r?\n',2)[1] | Set-Content -LiteralPath $nwhDraft -Encoding UTF8
gh pr create --draft --base dev-a/authoritative-play --head dev-a/voice --title "Add host-routed Steam proximity voice" --body-file $nwhDraft
```

## Draft PR description

### Summary

- Add Steam Voice capture/decode, authenticated proximity relay and a bounded transient jitter and PCM path.
- Add PTT and mute hooks, spatial gain and pan, and NetSpike near/far and mic controls.
- Keep voice data out of gameplay streams and diagnostics. Retain schema 1.

### Verification

- C# 9/.NET Standard 2.1 scratch suite **98/98**. The harness and Steam voice adapters compile against resolved project DLLs.
- Unity 6000.3.29f1 clean import, EditMode **115 expected**, and the two-PC Steam checklist are pending.
- C reviews V binding, mixer and occlusion integration. B supplies trusted downed eligibility when gameplay is connected.
