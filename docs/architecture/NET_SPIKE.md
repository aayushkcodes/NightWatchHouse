# Developer A: Steam / NGO spike

AI-assisted implementation for the current brief; this is not B/C sign-off or
production networking acceptance. Branch: `dev-a/steam-spike-on-contracts`, based
on the reviewed `dev-a/contracts-on-setup` at `24e463adf6d14c61c3232f9056dd5bd886696329`,
stacked above the contracts PR. That base carries Contracts/Fixtures on the verified
Unity setup `521d53ad` (reported baseline EditMode evidence: 32/32; not rerun here).
The committed spike source is `dev-a/steam-spike` at
`e1834c75d01a6b643176a9f89900718aa4c627e0`; that branch and its dirty checkout
were left untouched. Unity remains **6000.3.29f1**, C# 9, URP.
ProjectSettings, rendering assets, global build settings, the Bootstrap scene,
Presentation, World, Contracts and Fixtures are unchanged from the reviewed base.
No voice code or packages are added.

## Merge decisions and contract dependency

| File | Decision relative to `24e463a` | GUID handling |
| --- | --- | --- |
| `Packages/manifest.json` | Keep every baseline dependency/version; add only Steamworks.NET 2025.164.1 and NGO 2.7.0 | No Unity asset GUID |
| `Bootstrap/NightWatch.Bootstrap.asmdef` | Keep baseline name, namespace and default settings; add Contracts, Fixtures, Network, Unity.Netcode.Runtime, Unity.Collections and com.rlabrecque.steamworks.net references | Baseline `.meta` unchanged |
| `Network/NightWatch.Network.asmdef` | **Absent in the actual base**, rather than a shared file; add the spike definition with Contracts, Unity.Netcode.Runtime and com.rlabrecque.steamworks.net references | Preserve source `.meta` GUID |
| `Bootstrap/Scenes.meta` | Keep baseline folder metadata; add only NetSpike scene and its metadata inside it | Baseline GUID unchanged |
| `Packages/packages-lock.json` | Keep baseline bytes; resolution pending | Unity must regenerate; never edit by hand |

Paths in the table are under `Assets/NightWatch/` unless they start with Packages.
New Network folder metadata and the Network EditMode test asmdef/metadata are
carried with the spike so Unity can import and discover it. The old bootstrap's
Simulation, Presentation and World assembly scaffolds/references are not ported.
The scratch runner selects only the three pure test files, excluding the base's
16 Unity-only setup cases, and requires exactly 43 passed cases in completed XML.

The spike consumes the existing schema-1 `NightWatch.Contracts` without changing
its shapes or `ContractVersion`. `PlayerId` remains an opaque, ordinal,
case-sensitive string: only the authenticated host maps a Steam identity to the
spike key `steam:<decimal ID>`. `LocationId` and `ObligationId` retain their existing
value/validity rules in the codec; Interact targets `InitialAnchors.FrontDoor`.
`CommandEnvelope(Version, RunId, Epoch, Sequence, Action, Target, Args)` is the
untrusted intent format. Run ID is a nonempty Guid, epoch is host-issued, and
sequence is per player/run/epoch, starts at 1 and survives reconnect. Gateway
admission binds the sender, validates the spike allowlist/stream/range, deduplicates
and assigns an order shared with roster changes before constructing AcceptedIntent.
Constructors do not establish trust. `IRunAuthority` is backed by FakeRunAuthority;
`SpikeRunClient` implements `IRunClient` using recipient snapshots and ordered events.
These fixture action keys and host-set test positions are spike behavior, not B's
gameplay rules or production movement/contact validation. Production execution-time
checks still belong to B. Contract and fixture source files are byte-for-byte
unchanged from the reviewed base.

## Package decision

| Component | Exact selection | Licence |
| --- | --- | --- |
| Steam wrapper | Steamworks.NET **2025.164.1**, release commit `c21a8f0e31c56ae8707130967faf491f7dd7c0d8` | MIT; retain notices |
| NGO | `com.unity.netcode.gameobjects` **2.7.0** | Unity Companion License, for Unity-dependent projects |
| NGO transport | Project source `SteamSocketsTransport`, spike revision 1 in this branch | Project code; no additional transport package |
| Native Steam API | Steamworks SDK **1.64** redistributables included by the pinned wrapper | Valve Steamworks SDK terms; wrapper MIT does not replace Valve's terms |

Steamworks.NET exposes Valve's current `ISteamNetworkingSockets` directly and its
pinned UPM package includes the native Windows binaries, avoiding an unpinned
third-party NGO adapter. NGO 2.7.0 declares Unity 6000.0 as its minimum, and
Steamworks.NET declares 2019.4; those version floors include 6000.3, but actual
Unity 6.3 import/runtime compatibility remains unverified. A small owned
`NetworkTransport` keeps the identity boundary explicit and uses authenticated
Steam P2P sockets plus SDR access across separate networks. Facepunch is a viable
alternative, but mixing wrappers or using a legacy Steam P2P transport would add
unnecessary variables to this spike. All NGO delivery modes are deliberately
upgraded to one reliable ordered Steam channel; latency and head-of-line blocking
must be measured before expanding this adapter beyond the spike.

Source references carried from the original spike (not reverified during this port):
[Steamworks.NET release](https://github.com/rlabrecque/Steamworks.NET/releases/tag/2025.164.1),
[wrapper package and MIT declaration](https://github.com/rlabrecque/Steamworks.NET/blob/2025.164.1/com.rlabrecque.steamworks.net/package.json),
[NGO package requirements](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/blob/ngo/2.7.0/com.unity.netcode.gameobjects/package.json),
[NGO licence](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/blob/ngo/2.7.0/com.unity.netcode.gameobjects/License.md),
[NGO transport API](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects/blob/ngo/2.7.0/com.unity.netcode.gameobjects/Runtime/Transports/NetworkTransport.cs),
[NGO custom messages](https://docs.unity3d.com/Packages/com.unity.netcode.gameobjects@2.7/manual/advanced-topics/message-system/custom-messages.html),
[Valve sockets](https://partner.steamgames.com/doc/api/ISteamNetworkingSockets),
[Valve lobbies/invites](https://partner.steamgames.com/doc/api/ISteamMatchmaking).

### Package Manager setup (UNVERIFIED)

Only these exact direct dependencies were added to `Packages/manifest.json`:

```json
"com.rlabrecque.steamworks.net": "https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net#2025.164.1",
"com.unity.netcode.gameobjects": "2.7.0"
```

The generated `Packages/packages-lock.json` is intentionally **not fabricated**.
It still describes `dev-a/contracts-on-setup` until Unity resolves the new manifest. Do not call
the package setup complete or commit the spike as build-ready until resolution
has succeeded and the resulting lockfile has been reviewed and included.
NGO's package declares Unity Transport 2.6.0 and Mono.Cecil 1.11.4 dependencies;
UPM may select higher already-required transitive versions. Unity Transport is a
transitive library dependency, **not** the active Steam transport.

1. Install Git for Windows if not already present, so UPM can resolve the Git URL.
2. Open **this repo root** with Unity Hub, Editor **6000.3.29f1**. Do not open the
   unrelated untracked `My project (1)` directory.
3. **Window > Package Management > Package Manager**. Wait for resolution. Select
   **In Project** and verify Steamworks.NET 2025.164.1 and Netcode for GameObjects
   2.7.0. Resolve console/package errors before opening Play Mode.
4. If manually installing into a clean manifest: **+ > Install package from git
   URL** and paste the full wrapper URL above; then **+ > Install package by name**,
   Name `com.unity.netcode.gameobjects`, Version `2.7.0`, **Install**. Do not import
   a second wrapper `.unitypackage`, the standalone .NET archive or a community
   transport. No other manually installed package is required.
5. Review the regenerated `Packages/packages-lock.json`, import/compile and tests.
   Keep the manifest and resolved lockfile together in the eventual commit.

## Host and wire boundaries

`SteamRuntime` creates `steam_appid.txt` containing `480` when missing, refuses to
overwrite another ID, checks native packing/DLLs, checks Steam is running and
initializes the API. The harness uses the project root in the Editor and the exe
directory in a player as working directory. Use a writable development build
folder. An existing Steam launch environment with another App ID is rejected.
Callbacks are pumped once per frame on the Unity main thread. Native startup,
overlay and shutdown ordering still require Unity/Steam verification.

`SteamLobbyService` creates a friends-only four-member lobby, stores protocol and
original-host metadata and opens Steam's invite overlay. It handles
`GameLobbyJoinRequested_t`, numeric lobby joins, process `+connect_lobby <id>` and
Steam launch-command arguments. App 480 is shared: unrelated Spacewar lobbies
are rejected by protocol. The original host is captured on entry; lobby ownership
is never used as gameplay authority or as a migration trigger. Original-host
departure ends the client session even if Steam assigns a different lobby owner.

Sockets authenticate a remote Steam ID. Server admission additionally checks
current lobby membership and friendship with the original host. NGO IDs are
mapped through `NetworkManager.GetTransportIdFromClientId`; neither command nor
ready packets contain a player identity. Connection approval reserves the roster
slot before approval is sent; simultaneous/fifth/duplicate identities are denied.
No player prefab, NetworkObject or scene synchronization is required for custom
messages in this harness.

The host starts automatically when 2â€“4 connected players are all ready. No new
identities enter a started run. `HostCommandGateway` validates version/run/epoch,
sequence, exact `Interact` key, `FrontDoor`, zero arguments, connected/run/pause
state and host-known distance <=2 metres. Coordinates are static fixture facts:
all approved players start 1 metre from the origin/door; host-only Near/Far
buttons set 1 or 10 metres. Clients cannot send poses. This proves admission and
reach checking, not movement, geometry, line-of-sight or B's gameplay rules.

Accepted commands and roster changes share one contiguous host order.
Per-player sequences start at one, gaps do not consume order and duplicates do
not mutate or emit another event, including after reconnect. `FakeRunAuthority`
is injected through `IRunAuthority`; the host steps it at a provisional 25 Hz and
fans each drained public event to all connected clients. Interact emits
`Fixture.IntentAccepted` with event sequence and admission order. It does **not**
open/repair a gameplay door. The driver intentionally performs at most one step
per frame; frame stalls slow fixture time instead of catching up unboundedly.

One named NGO channel uses `ReliableFragmentedSequenced`. The explicit binary
codec bounds packets to 32 KiB, UTF-8 strings to 256 bytes and collection counts;
it serializes every existing snapshot field, including recipient-only views.
`SpikeRunClient` implements `IRunClient`, rejects wrong streams/recipients/stale
views, suppresses old events and requires ordered events. The host sends full
recipient snapshots on join/rejoin and every 200 ms. Connection roster and a
separate increasing publication revision allow fresh roster views while paused.
There is no untrusted `AcceptedIntent` deserialization.

## Reconnect and host exit

The **single shared budget is 60 seconds of monotonic elapsed time while at least
one nonexpired player reservation is disconnected**. Overlapping drops spend
wall time once, not once per player. Healthy intervals do not consume or restore
budget; repeated drops never reset it. At exactly zero, disconnected reservations
expire; later drops expire immediately. For example: 30 s missing, rejoin, then
30 s missing exhausts the run's budget. These are explicit spike connection
policies; they do not change the existing B-owned gameplay recovery contract.

Reservations use authenticated Steam identity. Host authority, command counters
and private fixture markers stay in host memory. A newly connected peer receives
the full snapshot plus its next command sequence before Interact becomes enabled.
The private `Fixture.Marker:<random token>` shown on screen must match before and
after reconnect. Markers are composed in Bootstrap, never sent to other players.
Expiry revokes eligibility; retained fixture data is only freed on run reset.
No persistence across a host restart is provided.

Below two connected players, fixture stepping and new interactions pause. The
monotonic reservation clock and snapshot publication continue. Roster admissions
queued during pause retain their shared order and drain when stepping resumes.
With 3â€“4 players, dropping one does not pause if at least two remain connected.

Host **Drop connection** publishes a session-end reason, marks the lobby ended,
waits 0.5 seconds to give reliable delivery time, then shuts down. Normal window
close falls back to a Steam socket close reason and lobby departure; a crash or
network partition cannot guarantee delivery of an application End packet. The
client displays the available disconnect/host-loss reason. There is no host
migration. Unexpected connection loss may be retried against the same original
host; it never selects the new Steam lobby owner.

## Harness scene (import/render UNVERIFIED)

Open `Assets/NightWatch/Bootstrap/Scenes/NetSpike.unity`. The text scene contains
one root with `NetSpikeHarness` and its fixed script GUID; no external objects
are required. It creates the NetworkManager and Steam transport at runtime and
draws IMGUI controls/logs. Keep only one harness instance. A camera is unnecessary
for IMGUI; a no-camera Editor banner can be ignored for this scene.

If Unity refuses the minimal YAML, exact recreation:
**File > New Scene > Empty > Create**; **GameObject > Create Empty**, name it
`NetSpike Harness`; **Add Component > NetSpikeHarness**; **File > Save As**,
save over `Assets/NightWatch/Bootstrap/Scenes/NetSpike.unity`, preserving its
`.meta`. Do not add a second NetworkManager or SteamManager. No components belong
in World or Presentation for this spike.

Use at least a 1100Ã—800 window for readable diagnostic text. The layout scales
to fit smaller windows; accessibility, keyboard navigation, DPI and visual
layout remain unverified. Logs appear in the on-screen scroll view and Unity's
Player.log (`%USERPROFILE%/AppData/LocalLow/<Company>/<Product>/Player.log`).

## Two-PC checklist

Use two Windows x64 PCs, separate signed-in Steam accounts that are friends,
separate networks, same build/commit and App ID 480. Keep Steam online and the
overlay enabled. Record build hash, UTC timestamps, network conditions and logs
from both PCs. Extra accounts/devices are necessary for real 4/5-player capacity
testing; two accounts alone cannot verify fifth-player rejection.

1. **Startup error:** quit Steam, launch the harness. Confirm a visible error
   instructs you to start/sign in to Steam. Start Steam and relaunch.
2. **Invite/join:** A clicks Host, Invite friend, selects B in overlay. B accepts
   with harness running. Confirm matching lobby/original host and two roster rows.
   Repeat with B typing the displayed numeric lobby ID into Join lobby ID.
3. **Readiness:** A alone ready cannot start. With A/B joined, only A ready still
   cannot start. Both ready auto-start. Repeat with 3 and 4 accounts; all connected
   members must be ready. A fifth invite/join must fail. Observe host admission
   rejection as well as Steam's lobby limit when a seat is available but the run
   already reserves four identities.
4. **Cold launch by invite:** close B's harness but leave Steam running; A invites
   B. Observe which executable Steam launches. **App 480 is registered to Spacewar,
   not this game; steam_appid.txt alone does not register the harness as App 480's
   launch executable. End-to-end Steam cold launch is blocked/unverified until
   the test installation has an appropriate Steam launch registration or the
   game has its own App ID. Do not mark this PASS on argument parsing alone.**
   Separately verify the implemented cold-start path from PowerShell in B's build
   directory: `& '.\NightWatchNetSpike.exe' '+connect_lobby' '<A lobby ID>'`.
   It must join A before manual Join/Ready. A non-Steam shortcut does not by itself
   prove that accepting an App-480 lobby invitation launches this executable.
5. **Interact:** after both ready, B presses Interact. Both see exactly one
   `Fixture.IntentAccepted`, identical event sequence/order. Click repeatedly
   before the next snapshot; the pending envelope is retried and duplicates must
   not emit another accepted event. Save logs. On A choose B's Far; B Interact
   must reject range without consuming its sequence. Set Near and retry pending;
   exactly one event must result. A and B may independently use the same sequence.
6. **30 s rejoin:** note B's private marker, run ID, tick, event watermark and next
   sequence. B clicks Drop connection, remains in the lobby. At 30 seconds after
   the host logs reservation, B clicks Reconnect. Confirm a full-snapshot log,
   same marker/run, continued command sequence, no replayed old events, resumed
   tick and roughly 30 seconds remaining. Use a fresh run for each timed scenario.
7. **65 s rejoin:** fresh run; drop B and wait 65 seconds from host observation.
   Reconnect must reject `Reconnect grace expired`; no new slot/authority/run.
   Repeat a 30 s reconnect followed by another drop lasting >30 s in the same
   run; the grace must not reset to 60. If B's process exits, rejoin via the same
   lobby ID/invite while its reservation is live and verify the same state.
8. **Pause:** in a pair, B drops; A's snapshot tick freezes while grace counts
   down. A cannot interact. Reconnect resumes. With three clients, one drop
   leaves two connected, so stepping continues. Expiry does not invent gameplay
   failure/win rules; a run can remain paused until the host ends it.
9. **Host quit/owner:** A clicks Drop connection, then in another run closes the
   window; B receives a clear end/host-exit reason and cannot become game host.
   Repeat an abrupt process kill and record fallback reason/timeout. If Steam
   transfers lobby ownership, ensure the original run host ID never changes.
10. **150 ms RTT:** use a Windows network emulator (for example clumsy/WinDivert)
    on the test PC/network with **75 ms added outbound and 75 ms inbound** when
    starting near zero RTT; adjust for baseline RTT. Emulate the actual Steam
    P2P/relay traffic, not only port 7777 (this adapter does not use that port).
    Record measured Steam RTT as well as emulator configuration. Repeat invite,
    ready, interact/duplicate, 30 s reconnect and host exit. Disable the emulator
    after testing. No emulator, device or firewall configuration was changed here.

## Unity clean-import and test handoff (UNVERIFIED)

Unity and Steam cannot run in Codex for this task. No Editor/Steam process was
launched. Developer A must perform these checks in the new worktree, not the dirty
original spike checkout:
`C:\Users\rishi\.codex\worktrees\steam-spike-on-contracts\NightWatchHouse`.

1. Use the existing installed/licensed **6000.3.29f1** Editor and existing Windows
   x64 modules. The new worktree has no Library cache, so its first open is the
   clean import. Open this path in Hub without upgrading or creating a new project.
2. Accept package resolution. Let Unity generate `Packages/packages-lock.json`
   from the merged manifest. Inspect its diff: retain baseline direct pins,
   including URP 17.3.0, Input System 1.20.1 and Test Framework 1.6.0; review NGO's
   required transitive dependency changes. Do not hand-edit the lockfile, run
   DevelopmentSetup.Configure, or alter ProjectSettings/rendering assets.
3. Wait for all imports/compiles and require **Console: 0 errors**. Verify the
   original Bootstrap scene and global scene list remain unchanged. Resolve any
   import, asmdef, serialization or native/plugin failures before acceptance.
4. Keep the normal Windows platform/global profile active, with **no custom
   Build Profile active**. Run **Window > General > Test Runner > EditMode > Run
   All**. Expected completed count is **59 = baseline 32 + spike 27**, with zero
   failed, skipped or inconclusive cases. Require the XML and expected fixtures,
   not just a zero exit code. The baseline includes 16 Unity setup tests plus
   16 contract/fixture tests; the offline runner covers only the latter 16 + 27.
   `NoHiddenBuildProfileOverride` deliberately fails if a custom profile is active.
5. Review tracked changes before committing the Unity-regenerated lockfile using
   the separate command below. Keep generated cache files out of Git. If import
   changes protected settings, assets or GUIDs, stop and investigate; do not stage
   those changes into this spike.

Optional batch checks after initial resolution, with the project closed in Unity:

```powershell
Set-Location 'C:\Users\rishi\.codex\worktrees\steam-spike-on-contracts\NightWatchHouse'
$unityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force '.\TestResults' | Out-Null
& $unityEditor -batchmode -nographics -quit -projectPath "$PWD" -logFile "$PWD\TestResults\compile.log"
# Inspect compile.log for compiler/import errors as well as the process exit code.
& $unityEditor -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD\TestResults\editmode.xml" -logFile "$PWD\TestResults\editmode.log"
# Test invocation has no -quit. Inspect the completed XML: expected 59 passed.
```

## Separate dev-only Windows Build Profile (UNVERIFIED)

The shipping/global scene list and the Bootstrap-only build entry point remain
unchanged. This port creates no Build Profile asset and does not edit
`ProjectSettings/EditorBuildSettings.asset`, `ShippingScenePolicy.cs` or
`WindowsBuildEntry.cs`. Build the spike separately:

1. Complete the clean-import/tests above before activating any custom profile.
   Open only `Assets/NightWatch/Bootstrap/Scenes/NetSpike.unity`.
2. **File > Build Profiles > Add Build Profile > Windows**; name the separate
   local profile **NetSpike-DevOnly** and use Windows x86_64. Retain the baseline's
   existing Mono backend, Input System and URP configuration. Do not change global
   Player Settings or install/upgrade packages to follow this checklist.
3. In this profile, enable **Override Global Scene List** (or add its Scene List
   override), and set its own enabled scene list to only NetSpike at index 0.
   Verify the global list still contains only
   `Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity`. If an independent scene
   override is unavailable, stop; do not replace the global scene list.
4. Enable profile-local **Development Build** and optional **Script Debugging**.
   Build from this selected profile to `Builds/NetSpike/NightWatchNetSpike.exe`.
   Do not use the Bootstrap-only `Night Watch/Build Windows Development Baseline`
   command to build NetSpike. Require a successful build and Console 0 errors.
5. Confirm `steam_api64.dll` is in the Windows x64 output. Copy the entire build
   to the second PC. The harness writes `steam_appid.txt` beside the executable;
   for the diagnostic App 480 you can create it with
   `Set-Content -Encoding ascii .\steam_appid.txt '480'`. Do not ship this file or
   App 480 in a retail depot. Run the two-PC checklist above.
6. Switch back to the normal Windows platform/global profile after the spike.
   Recheck the Bootstrap-only list before rerunning all 59 tests or building the
   baseline. Keep the local dev-only profile asset/metadata outside this PR;
   do not stage it with the spike. IL2CPP/native stripping is separately unverified
   and is not a reason to change the team's baseline settings here.

## Offline evidence on the stacked branch

The default SDK runner was attempted but the machine's `dotnet` installation has
**no SDK**. No SDK or Unity package was installed. The fallback invoked only the
pinned Editor installation's bundled Mono/C# compiler and Mono runtime, without
launching Unity. Pure code compiled as **C# 9 / .NET Standard 2.1** with warnings
as errors. NUnitLite 3.13.3 from the existing local NuGet cache ran a completed
XML suite: **43 passed, 0 failed, 0 skipped** (3 ContractValueTests, 13
CommandOrderingTests, 27 SteamSpikeTests). Test-assembly compilation emitted
CS1701 compatibility warnings for NUnit's netstandard2.0 reference against the
netstandard2.1 reference assembly; these are not Unity Console results.

The current worktree's Steam adapter and NetSpikeHarness sources also compiled
with zero compiler errors/warnings against the existing scratch Steamworks.NET
and NGO dependency DLLs plus installed Unity managed/Collections/Burst/Math
assemblies. Dependency DLLs were reused, not freshly resolved or rebuilt. This
bypasses Unity's import, asmdef resolution, IL post-processing, native loading,
serialization, rendering, Player builds and Steam/NGO runtime behavior.

The metadata checker examined 131 files: **0 errors, 30 warnings**. Its warnings
are 24 unresolved package-script references in unchanged baseline scenes/rendering
assets because this new worktree has no Library/PackageCache, and six pre-existing
unmet folder-metadata warnings (Content, Network/Voice, Presentation, Simulation,
Tests/PlayMode, World). Protected assets were not repaired or regenerated.
An independent static audit found **75 valid, unique, non-orphan metadata GUIDs**,
metadata present for every new asset/folder, **9 parseable asmdefs**, zero duplicate
asmdef references and no unresolved local assembly names. Package reference
resolution still requires Unity. All baseline metadata is unchanged.

Of the verified setup's 106 tracked files, **104 are unchanged** and only the
manifest and Bootstrap asmdef have the intentional minimal additions described
above. No tracked base file was deleted. `git diff --check` passes. Contracts and
Fixtures have unchanged Git content; no interface/version change was needed.

Scratch evidence (external to application source):
`%TEMP%/NightWatch-spike-on-contracts-mono/scratch-tests.xml`,
`harness-compile.log` and `metadata-check.json` in the same directory.

On a machine with .NET SDK 11 and NUnitLite available, the carried runner's
updated file selection and exact 43-case XML gate can be repeated with:

```powershell
Set-Location 'C:\Users\rishi\.codex\worktrees\steam-spike-on-contracts\NightWatchHouse'
& .\Assets\NightWatch\Bootstrap\Tools\Check-SteamSpike.ps1
```

The SDK execution path remains unverified here because the SDK is absent.
The completed Mono scratch run is not a Unity Test Framework run. Expected Unity
59/59, clean import, package resolution, lockfile generation, builds and all Steam
scenarios remain UNVERIFIED.

## Acceptance record — fill only after real checks

Leave PASS/FAIL blank until observed; attach logs and build commit hash.

| Scenario | PASS | FAIL | Evidence / unverified item |
| --- | --- | --- | --- |
| UPM resolution and regenerated lockfile | | | Unity pending |
| Console 0 errors, scene import/render, asmdefs | | | Unity pending |
| Unity EditMode completed 59/59 | | | Unity pending; Mono scratch 43/43 only |
| Independent dev profile; shipping Bootstrap list retained | | | Static list retained; Unity profile/build pending |
| Windows build and native plugin startup | | | Unity/Steam pending |
| Steam-not-running error | | | Steam pending |
| Friends-only create, invite, warm join | | | Two PCs pending |
| Actual invite-to-cold-launch join | | | App 480 launch registration limitation above |
| Cold-start +connect_lobby argument | | | Two PCs pending |
| 2–4 all-ready start; fifth rejected | | | Extra accounts/devices pending |
| Bound identity, range rejection, independent valid interaction | | | Real host API/two PCs pending |
| Retry dedup; ordered events on both PCs | | | Two PCs pending |
| 30 s rejoin, full recipient view and continued sequences | | | Two PCs pending |
| 65 s rejection; repeated/overlapping shared budget | | | Two PCs pending |
| Below-two pause/resume | | | Two PCs pending |
| Host quit/crash reason; original host retained | | | Two PCs pending |
| Principal flows at measured 150 ms RTT | | | Network emulator + PCs pending |
| IL2CPP/native stripping | | | Separate future validation; baseline retained |

## Git handover (no commit, push or PR created here)

The local branch/worktree already exists at base `24e463a`. Its source branch
`dev-a/steam-spike` remains at `e1834c7`; unrelated source-checkout changes remain
untouched. Run these commands from the **new worktree** to make a source-only
review commit, explicitly leaving the baseline lockfile pending Unity resolution:

```powershell
Set-Location 'C:\Users\rishi\.codex\worktrees\steam-spike-on-contracts\NightWatchHouse'
if ((git branch --show-current) -ne 'dev-a/steam-spike-on-contracts') { throw 'Wrong branch' }
git status --short --branch
git diff --check
$spikePaths = @(
  'Assets/NightWatch/Network.meta',
  'Assets/NightWatch/Network/NightWatch.Network.asmdef',
  'Assets/NightWatch/Network/NightWatch.Network.asmdef.meta',
  'Assets/NightWatch/Network/Steam', 'Assets/NightWatch/Network/Steam.meta',
  'Assets/NightWatch/Network/Replication', 'Assets/NightWatch/Network/Replication.meta',
  'Assets/NightWatch/Network/Roster', 'Assets/NightWatch/Network/Roster.meta',
  'Assets/NightWatch/Bootstrap/NightWatch.Bootstrap.asmdef',
  'Assets/NightWatch/Bootstrap/NetSpikeHarness.cs',
  'Assets/NightWatch/Bootstrap/NetSpikeHarness.cs.meta',
  'Assets/NightWatch/Bootstrap/Scenes/NetSpike.unity',
  'Assets/NightWatch/Bootstrap/Scenes/NetSpike.unity.meta',
  'Assets/NightWatch/Bootstrap/Tools', 'Assets/NightWatch/Bootstrap/Tools.meta',
  'Assets/NightWatch/Tests/EditMode/Network', 'Assets/NightWatch/Tests/EditMode/Network.meta',
  'Packages/manifest.json', 'docs/architecture/NET_SPIKE.md'
)
git add -- $spikePaths
git diff --cached --name-status
git diff --cached --check
git commit -m 'Stack Steam NGO spike on reviewed contracts; Unity resolution pending'
```

After the Unity handoff succeeds, review and commit only its regenerated lockfile:

```powershell
if ((git branch --show-current) -ne 'dev-a/steam-spike-on-contracts') { throw 'Wrong branch' }
git status --short
git diff -- Packages/manifest.json Packages/packages-lock.json
git diff -- ProjectSettings Assets/Settings Assets/UniversalRenderPipelineGlobalSettings.asset Assets/DefaultVolumeProfile.asset Assets/NightWatch/Presentation Assets/NightWatch/World Assets/NightWatch/Bootstrap/Rendering Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity
# Require no protected-file drift and review direct pins/transitive resolution first.
git add -- Packages/packages-lock.json
git diff --cached --name-only
git diff --cached --check
git commit -m 'Record Unity-resolved Steam NGO spike dependencies'
# This explicit refspec updates only the requested branch on origin.
git push --set-upstream origin dev-a/steam-spike-on-contracts:refs/heads/dev-a/steam-spike-on-contracts
```

For an early draft review before Unity is available, the same push command can be
used after the source commit, with the pending lockfile and Unity evidence clearly
recorded. Never push to main, force-push or rewrite either published base branch.
Review the staged list before each commit; it must contain only the intended files.
No remote write was performed. A read-only connector lookup could not access the
repository (404), so no contracts-PR number/link or review approval is claimed.

## Draft PR text

**Title:** Stack Steam/NGO diagnostic spike on reviewed contracts

**Base:** `dev-a/contracts-on-setup`

**Head:** `dev-a/steam-spike-on-contracts`

**State:** Draft; stacked on the contracts PR. Add its real link when available.

Move the committed Steam/NGO diagnostic harness from `e1834c7` onto the reviewed
contracts/setup base `24e463a`. Add Steam runtime/lobby/owned sockets transport,
roster, host admission gateway, wire codec/client, NetSpike test scene and 27 tests.
The original spike branch is unchanged. The manifest retains every baseline pin
and adds only Steamworks.NET 2025.164.1 and NGO 2.7.0; Bootstrap references are
merged minimally. Network/test asmdefs and required metadata accompany the spike.

Interface delta: no Contracts/Fixtures changes. Depends on schema-1 IDs,
CommandEnvelope, AcceptedIntent, IRunAuthority and IRunClient. Fixture actions,
roster timing and host-set positions are diagnostic spike behavior; production
gameplay validation remains with B. No voice implementation is included.

Protected setup: no ProjectSettings, URP/rendering, shipping/build policy,
Bootstrap scene, Presentation or World changes. Existing GUIDs are retained.
The shipping/global list stays Bootstrap only; NetSpike uses a separate local
NetSpike-DevOnly Build Profile with its own scene override, documented in NET_SPIKE.

Validation: pure C# 9/.NET Standard 2.1 scratch compile succeeded; Mono/NUnitLite
completed 43/43 (16 contracts/fixtures + 27 spike), zero failures/skips. Harness
and Steam sources compile against cached dependency DLLs. Nine asmdefs have no
duplicate references; 75 metadata GUIDs are valid/unique; metadata checker has
zero errors and 30 documented warnings; diff whitespace check passes.

UNVERIFIED: Unity clean import, Console 0 errors, asmdef/package/native resolution,
expected 59/59 Unity EditMode cases, scene/profile/builds, Steam two-PC scenarios,
150 ms RTT and IL2CPP. The default SDK runner is blocked by the missing SDK;
Mono compiler-only validation was used. packages-lock.json retains the base until
Unity regenerates it; A must review/commit that generated file before build readiness.
Update this evidence after real validation. No multiplayer/gameplay acceptance or
B/C sign-off is implied. Next owner: Developer A for Unity/Steam evidence and lockfile;
B/C review any future cross-layer behavior or contract change.

## File report

Paths under `Assets/NightWatch/` include accompanying new `.meta` files. Status
refers to this port and offline checks, never Unity or multiplayer acceptance.

| File | Status | Unverified items |
| --- | --- | --- |
| Network/Steam/SteamRuntime.cs | Carried from committed spike; C# compile passes | Native load, Steam startup/shutdown |
| Network/Steam/SteamLobbyService.cs | Carried; C# compile passes | Lobby, invites/overlay, cold launch |
| Network/Steam/SteamSocketsTransport.cs | Carried; C# compile passes | NGO lifecycle, authenticated P2P/SDR, RTT |
| Network/Replication/HostCommandGateway.cs | Carried; pure compile and scratch tests pass | Real host admission/identity/reach |
| Network/Replication/SpikeWire.cs | Carried; codec scratch tests pass | NGO delivery/fragmentation |
| Network/Replication/SpikeRunClient.cs | Carried; stream/privacy/order tests pass | Live cross-process behavior |
| Network/Roster/RosterService.cs | Carried; roster/rejoin scratch tests pass | Real reconnect timing/host loss |
| Network/NightWatch.Network.asmdef | Added; absent in reviewed base; source GUID retained | Unity package assembly resolution |
| Bootstrap/NightWatch.Bootstrap.asmdef | Baseline kept; six required references added; baseline GUID retained | Unity assembly resolution |
| Bootstrap/NetSpikeHarness.cs | Carried; C# compile passes | Unity lifecycle, GUI and all Steam flows |
| Bootstrap/Scenes/NetSpike.unity | Carried; script GUID resolves statically; not in shipping list | Unity import/render/profile build |
| Bootstrap/Scenes.meta | Baseline retained unchanged | Unity import |
| Bootstrap/Tools/Check-SteamSpike.ps1 | Narrowed to three pure test files; exact 43-case gate | SDK execution blocked by absent SDK; Mono fallback passed |
| Tests/EditMode/Network/SteamSpikeTests.cs | Carried; 27/27 Mono scratch cases pass | Unity discovery/execution |
| Tests/EditMode/Network/NightWatch.Network.EditModeTests.asmdef | Carried with source GUID for test discovery | Unity discovery; expected total 59 |
| Packages/manifest.json | Baseline kept; only Steamworks.NET and NGO added | Unity package resolution |
| Packages/packages-lock.json | Baseline retained unchanged | Unity must regenerate/review/commit |
| ProjectSettings / URP / build policy / Bootstrap scene / Presentation / World | Protected tracked content and GUIDs unchanged | Unity baseline regression/profile/build checks |
| Contracts / Fixtures | Reviewed base retained unchanged | Unity integration with spike |
| docs/architecture/NET_SPIKE.md | Updated base, merge decisions, dependencies and draft PR/handoff | Developer A's real Unity/Steam evidence |
