# Authoritative play

Developer A's play layer is based on the Steam/NGO spike at [e37da68](https://github.com/aayushkcodes/NightWatchHouse/commit/e37da68)
and its Unity-resolved lockfile at [4f0daf3](https://github.com/aayushkcodes/NightWatchHouse/commit/4f0daf3).
The branch is `dev-a/authoritative-play` and the draft PR base is `dev-a/steam-spike-on-contracts`.

## Host path

`NetSpikeHarness` binds each NGO connection token to the Steam identity from the transport after verifying lobby membership.
Local host commands use the same admission path. `PlayHost` owns the stream, rejects reused connection tokens,
and removes routing when that token disconnects. The original Steam host remains the run owner.
A reconnect requires a fresh approved token and a full recipient snapshot. The player's pose and next action
sequence survive reconnect. The host owns ready state, the fixed-step driver, and the monotonic reconnect clock.

The host proposes 3 m/s planar speed, 12 m/s² acceleration and a 200 ms input timeout for this slice.
The client sends a unit-or-shorter direction at 25 Hz. The message carries neither an absolute position nor a player ID.
Direction, sequence and stream checks precede integration. A direction outside the accepted unit range rejects
oversized input. Velocity is acceleration-limited, the host integrates one 40 ms step at a time, and
a proposed position outside the host bounds leaves the last position in place. Movement rejections carry reason codes to
the host log. The same host world provider supplies the bounds predicate and captures validated reach, sight and contacts
in `WorldFacts`. The fixture uses a 12 m box, a front-door anchor with 2 m reach, and a host LOS toggle.
C supplies cottage collision, sight, contact and safe-return geometry at integration.

`PlayHost` checks version, run, epoch and per-player sequence before mutation. Admitted sequence 1 is
independent for each player. A gap leaves the sequence available for the missing command, and a duplicate consumes
neither sequence nor authority order. The configured action policy checks action, target, arguments and permission.
The current host pose and `ReachFact` gate range and line of sight. Host admission order is contiguous across
commands and roster changes. `IRunAuthority.Enqueue` receives the original envelope bound to the host's PlayerId.
B rechecks gameplay conditions at execution against the host facts and owns gameplay outcomes.
The provisional `Cancel` command points to the sender's own active sequence at the same target.
It has its own sequence and authority order. Cancellation can reach B after the original target becomes
unreachable. B resolves the completion race and reports the action outcome.

`ReportAction` maps execution status by authority order to the owner's original command version, run,
epoch and sequence. The adapter emits admission and ingress rejection immediately. The authority can report
in-progress, success, cancellation or rejection with a reason. Feedback reported during `Step` is sent after
the step returns. The Steam fixture acknowledges `Interact` using `FakeRunAuthority`. The contention
and cancellable channel outcomes in the tests are test-owned scripts. The production disconnect path removes
the old connection and queues an ordered roster update for B. B is responsible for terminalizing affected gameplay
actions. A test exercises B-style disconnect cancellation and recipient recovery.

A disconnected player receives an individual 60-second reconnect lease. One shared 60-second technical grace budget
is debited once per elapsed real interval while one or more leases stay open. Rejoining spends the elapsed portion
and grants no new shared budget. Below two connected players, the run remains suspended through the latest
eligible lease and ends as interrupted if no player returns. At two or more connected players, play can resume
after grace expires while an individual reconnect lease remains live. Simulation ticks stay frozen while paused.
B still needs the reservation expiry handoff for returning stock and adapting gameplay.

## Client and wire

- `NightWatch.Play.1` carries versioned play packets alongside the schema 1 API. NGO requests reliable fragmented
  delivery for commands, snapshots, events and recovery. Motion and pose batches use replaceable unreliable Steam sends.
  Voice has no lane in this harness.
- Snapshots publish at 10 Hz and use a host publication revision. The host asks B for the named recipient's
  snapshot and strips any private view for a different player. The host publishes connection status from the roster.
  Inventory, battery, private results and action feedback only travel to their owner's connection.
- Join and reconnect get a full checkpoint with the current view, next command sequence, recipient event watermark
  and up to 16 recent private action states. Incremental deliveries are complete state views with a new revision.
  They advertise missing cues without advancing the client's cue cursor.
- Public cues and private action status use one ordered event journal per recipient. The client ignores duplicates,
  requests the missing tail on a gap, and retries the request at 250 ms intervals. A 128-event window is available
  for replay. Older gaps get a full checkpoint and recent private states. Expired transients are not replayed.
- C can read snapshots and subscribe through `IRunClient`. This branch adds a proposed typed `PlayClient.ActionChanged`
  hook for private action feedback and `TryReadPose` for corrected positions. The pose buffer renders 100 ms
  behind its host-time estimate, extrapolates up to 50 ms, and snaps at a 2 m correction. Facing follows the latest
  authoritative direction. A roster update removes disconnected poses even while simulation is paused.
- Schema 1 Contracts and Fixtures source are unchanged. The network packet fields, key vocabulary, movement limits,
  and recovery rules are described for Developer B/C review in [CONTRACTS.md](CONTRACTS.md#authoritative-play-follow-up-schema-1).

## Verification

The pure layer and tests compiled with C# 9 against .NET Standard 2.1. The scratch suite used Mono
and NUnitLite 3.13.3 and completed **73/73**, with zero failures or skips. It includes 43 prior
pure cases and 30 new cases. NUnit compatibility warning CS1701 was suppressed for test compilation.
A separate scratch compile checked the Steam adapter and harness against cached package DLLs and the
installed Editor's managed assemblies. Both compiles used warnings as errors.

The static audit found 81 valid, unique, non-orphan metadata GUIDs and nine valid asmdefs with zero
duplicate references or unresolved local assembly names. All existing metadata matched the base.
The Unity project checker found zero errors across 143 files and the same 30 warnings as the spike
(24 package-script references without an imported package cache and six folder metadata warnings).

The two revised lease assertions failed on the spike. The new suite was authored before the play types
existed and initially failed compilation against the spike. Later red runs showed the disconnected-pose,
in-step-publication and 60 FPS input cadence regressions before the corresponding fixes.

| Area | Scratch evidence | Unity |
| --- | --- | --- |
| Host identity and action ingress | Wrong version/run/epoch; forged identity argument; reach and LOS; duplicate before/after a tick; sequence 2 before 1; stale command and stale disconnect after reconnect | Pending |
| Fixed-step movement | Oversized input, bounds log, stale/wrong-stream input, acceleration and speed under a burst, 25 inputs in 60 render frames, corrected poses under loss | Pending |
| Recipient state | Different inventories and battery/private markers, mis-tagged private view stripped before encoding, monotonic snapshot revision, checkpoint recovery and reconnect without a refill | Pending |
| Cue journal | Dropped initial checkpoint, missing tail and dropped recovery request, jitter/reordering/duplicates, history overrun and recovery | Pending |
| Cancellable actions | Foreign cancel rejected; own cancel still routes out of reach; success stays terminal; disconnect during hold; feedback sent after Step | Pending |
| Last stash item | Two distinct authenticated players contend at 75 ms each way (150 ms RTT). Host arrival order wins and exactly one scripted item transfers | Pending |
| Simulated pose buffer | 100 ms interpolation, 50 ms extrapolation, snap and late-frame rejection, paused roster removes disconnects | Pending |
| Roster | Independent 60 s lease, shared grace consumption, staggered drops, suspension at the minimum and original-host exit | Pending |

The simulated transport uses a virtual clock and seed, supports configurable delay, jitter, loss,
reordering and duplication, and encodes/decodes packets with the production codec. The suite
does not start Unity, NGO or Steam. Pinned Unity import and Console, test discovery, network launch,
real transport loss and fragmentation, invited 2–4-player sessions, B's real gameplay rules,
and integration with C's cottage and presentation remain unverified. The installed Graphify wrapper
could not start because the Python runtime recorded in its virtual environment is missing.

### Repeat scratch verification

On the current machine, with the pinned Editor installed and the existing NUnitLite DLLs:

```powershell
$nwhEditorData = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Data'
& .\Assets\NightWatch\Bootstrap\Tools\Check-SteamSpike.ps1 `
  -ScratchRoot "$env:TEMP/NightWatch-authoritative-play/final" `
  -BundledMonoEditorData $nwhEditorData `
  -NUnitLiteDirectory "$env:TEMP/NightWatch-spike-on-contracts-mono"
```

On a workstation with the .NET 11 SDK and NUnitLite restore access, the same script without
arguments selects the SDK runner. Read `scratch-tests.xml` for the completed 73-case result.

### Unity handoff

1. Open a clean checkout of the play branch in Unity **6000.3.29f1**. A clean checkout has no
   `Library` yet. Let package resolution, import and compilation finish, and require **0 Console errors**.
   Check that the tracked manifest, lockfile, ProjectSettings and build settings are clean.
2. Open **Window → General → Test Runner → EditMode** and choose **Run All**. Expect **89 passed,
   0 failures and 0 skips** (59 from the spike plus 30 new cases).
3. For batch evidence with the checkout closed in the Editor, run the following and verify the compilation log and
   completed NUnit XML. The test invocation exits when the suite finishes.

```powershell
$nwhUnity = 'C:/Program Files/Unity/Hub/Editor/6000.3.29f1/Editor/Unity.exe'
New-Item -ItemType Directory -Force .\TestResults | Out-Null
& $nwhUnity -batchmode -nographics -quit -projectPath "$PWD" -logFile "$PWD/TestResults/compile.log"
& $nwhUnity -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD/TestResults/editmode.xml" -logFile "$PWD/TestResults/editmode.log"
[xml]$nwhEditMode = Get-Content "$PWD/TestResults/editmode.xml"
$nwhEditMode.'test-run' | Select-Object result, total, passed, failed, skipped
```

4. On two Windows machines with distinct Steam accounts, follow the [spike harness setup](NET_SPIKE.md).
   Use `NetSpike` for the developer harness, ready both players, move toward and away from the fixture
   door, exercise the host LOS toggle, then disconnect and reconnect. Verify the same marker and pose
   return, the next command sequence does not reset, and original-host exit ends the session.

### Publish the stacked branch

```powershell
Set-Location 'C:/Users/rishi/.codex/worktrees/steam-spike-on-contracts/NightWatchHouse'
git switch dev-a/authoritative-play
git diff --check
git add -- Assets/NightWatch/Bootstrap/NetSpikeHarness.cs Assets/NightWatch/Bootstrap/Tools/Check-SteamSpike.ps1 Assets/NightWatch/Network/Replication Assets/NightWatch/Network/Roster/RosterService.cs Assets/NightWatch/Network/Steam/SteamSocketsTransport.cs Assets/NightWatch/Tests/EditMode/Network docs/architecture/CONTRACTS.md docs/architecture/AUTHORITATIVE_PLAY.md
git diff --cached --check
git commit -m "Add host-authoritative play over the Steam spike"
git push -u origin dev-a/authoritative-play
$nwhDraft = Join-Path $env:TEMP 'NightWatch-authoritative-play-draft.md'
$doc = Get-Content -Raw docs/architecture/AUTHORITATIVE_PLAY.md
($doc -split '(?m)^## Draft PR description\r?\n', 2)[1] | Set-Content -LiteralPath $nwhDraft -Encoding UTF8
gh pr create --draft --base dev-a/steam-spike-on-contracts --head dev-a/authoritative-play --title "Add host-authoritative play over the Steam spike" --body-file $nwhDraft
```

## Draft PR description

### Summary

- Route Steam/NGO commands through authenticated host admission, shared ordering, range and LOS checks, and recipient-only status feedback.
- Add fixed-step movement, unreliable pose replication, interpolation, full reconnect snapshots and ordered event recovery.
- Keep the shared contract at schema 1. Review the proposed Network handoff with B and C before integrating real authority and cottage geometry.

### Verification

- C# 9/.NET Standard 2.1 scratch compile and NUnitLite **73/73**. Steam/NGO harness source compiled against cached DLLs.
- Unity 6000.3.29f1 clean import, Console, EditMode **89 expected**, live Steam and cottage integration pending.
- Next review belongs to B for execution/cancellation and reconnect expiry, and C for world facts and recipient presentation.
