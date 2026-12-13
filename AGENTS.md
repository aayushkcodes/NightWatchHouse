# Night Watch House contributor instructions

Read the [SRS](docs/specs/SRS_Night_Watch_House_Co-op_Horror_Game_Revised.md),
[team architecture](docs/architecture/Night_Watch_House_Architecture_and_Team_Scope.md),
and [proposed contracts](docs/architecture/CONTRACTS.md) before changing interfaces.
The current task/approved brief takes precedence over older candidate-stack notes.
The contract proposal is AI-assisted engineering work for B/C review, not a record
of decisions already made by those developers.

## Ownership

All asset paths below are relative to `Assets/NightWatch/`.

| Owner | Files and responsibilities |
| --- | --- |
| A | Bootstrap, Network (Steam/Replication/Roster/Voice), Contracts, Fixtures, Packages, ProjectSettings, CI, shared repository configuration |
| B | Simulation (Run/Threats/Interactions/Economy/Recovery/Diagnostics), Content/Tuning, associated tests |
| C | World (Cottage/Interactables/TestScenes), Presentation (Player/HUD/Cues/Audio/Onboarding), Content/Maps, playtest/route evidence, associated tests |
| A with B/C review | Shared contracts/fixtures and cross-layer handoffs; B/C own their layer's test implementations |

A's scaffold may create owner-specific directories/assembly definitions; do not put
B/C gameplay or presentation implementation there during bootstrap. Coordinate
cross-owner edits. Preserve collaborators' existing changes and all asset GUIDs.

## Boundaries and rules

- Unity 6.3 LTS: use `ProjectSettings/ProjectVersion.txt` (currently 6000.3.29f1).
  Keep manifest/lockfile versions together. No new packages during this kickoff.
- No Steam, Netcode or voice implementation/packages before the next spike.
- Contracts references no Unity, Steam, networking or project assemblies. Simulation
  is pure C#, fixed-step, provisionally 25 Hz, and depends only on Contracts.
- Network, Presentation and World depend on Contracts, not Simulation or each other.
  Bootstrap composes runtime layers; Fixtures is a pure Contracts consumer.
- Host-bind identity; validate schema/run/epoch/action/arguments, movement, reach,
  contacts and permissions before admitting ordered intents. Constructors alone
  do not establish trust. B rechecks gameplay conditions at execution time.
- Deduplicate before mutation. Client sequences are per player/run/epoch;
  host admission order spans commands and roster changes. Never reset on reconnect.
- Use host facts for deterministic replay. Voice is never in gameplay diagnostics,
  command arguments, events or threat logic. No voice capture/diagnostic code here.
- C renders snapshots/cues and sends intents through IRunClient. Do not invent
  independent gameplay timers. B owns gameplay rules and tuning.
- Commit assets with their `.meta`; never regenerate an existing GUID. Empty
  directories use `.gitkeep`. Keep generated maps/reports outside application source.

## Verification and commands

From the repository root, in PowerShell, with the pinned Editor already installed
and licensed and this checkout closed in Unity:

```powershell
$unityEditor = 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe'
New-Item -ItemType Directory -Force '.\TestResults' | Out-Null
# Import/compile check. Inspect the log for compiler errors as well as the exit code.
& $unityEditor -batchmode -nographics -quit -projectPath "$PWD" -logFile "$PWD\TestResults\compile.log"
# Unity Test Framework exits when finished. Do not add -quit to test invocations.
& $unityEditor -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults "$PWD\TestResults\editmode.xml" -logFile "$PWD\TestResults\editmode.log"
# Future layer integration tests; no PlayMode test bodies exist in this scaffold.
& $unityEditor -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform PlayMode -testResults "$PWD\TestResults\playmode.xml" -logFile "$PWD\TestResults\playmode.log"
```

Read NUnit XML: require a completed run with zero failures and the expected tests,
not just exit zero or an absent results file. Windows build automation is a disabled
placeholder; A must add a build entry point, approved scenes and runner/licensing.
Plain C# scratch compilation is useful but does not prove Unity import, assembly
resolution, test discovery, serialization, IL2CPP or a playable build.

## Handoff rules

- Work on owner branches. This kickoff uses `dev-a/bootstrap`; never push to main
  and never force-push. Do not commit/push on behalf of another owner without scope.
- Contract PRs need affected-owner review and updated fixtures/tests/docs. Mark
  unapproved shapes and string keys as proposals; bump ContractVersion for incompatible
  changes. Do not silently reinterpret IDs, epochs, deadlines or sequence rules.
- Include issue/PR/commit links where they exist, interface delta, exact validation
  performed, setup requirements, remaining gaps and the next owner. Never invent
  links, approvals, test results or retrospective user-authored decisions.
- Derive scenarios from the brief independently: duplicates before/after ticks,
  reversed/gapped sequences, separate players, stale epochs/versions/runs, roster
  ordering/reconnect, recipient privacy and monotonic views/events. Production
  validation and gameplay must later be tested through the real host API.
- Preserve exact reproduction and a meaningful regression test for reported rule
  defects; prove legitimate independent players still work. Passing a fixture is
  not evidence of multiplayer correctness or gameplay acceptance.
