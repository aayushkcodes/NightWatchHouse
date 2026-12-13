# Contracts carry onto the verified setup

Date: December 13, 2026. Branch: `dev-a/contracts-on-setup`.

Base: `521d53ad6da44813c49ce7872bcca8e2f9204984` (`origin/setup/developer-a-unity-baseline`, PR #1).
Source: `553ec1293c10073ca26f13223fffe2561c8b8bbd` (`dev-a/bootstrap`, PR #3).
C coordination ref inspected: `origin/codex/developer-c-c01-unity` at `528f9ffbd895ec4ef58350923a5a4dadce0b72f3`.
The older `origin/codex/developer-c-c01` at `f86f22da3f48f97c238459b7a1b6557e3ed5bd60` supplies C task/evidence templates.

The dirty Steam-spike checkout at `C:\gitwork\NightWatchHouse` was left intact.
This isolated worktree is `C:\Users\rishi\.codex\worktrees\contracts-on-setup\NightWatchHouse`.
No published branch was rewritten. No push or PR creation was performed.

## Every baseline/source file overlap

All 58 common paths are retained byte-for-byte from the setup Git blobs, even where the two source blobs already agree. Existing GUIDs are never replaced.

| File | Status | Decision |
| --- | --- | --- |
| .gitattributes | different blobs | Kept setup baseline unchanged |
| .gitignore | different blobs | Kept setup baseline unchanged |
| AGENTS.md | different blobs | Kept setup baseline unchanged |
| Assets/NightWatch.meta | different blobs | Kept setup baseline unchanged |
| Assets/NightWatch/Bootstrap.meta | different blobs | Kept setup baseline unchanged |
| Assets/NightWatch/Bootstrap/NightWatch.Bootstrap.asmdef | different blobs | Kept setup baseline unchanged |
| Assets/NightWatch/Bootstrap/NightWatch.Bootstrap.asmdef.meta | different blobs | Kept setup baseline unchanged |
| Assets/NightWatch/Content/Maps/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Content/Tuning/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Network/Replication/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Network/Roster/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Network/Steam/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Network/Voice/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Presentation/Audio/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Presentation/Cues/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Presentation/HUD/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Presentation/Onboarding/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Presentation/Player/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Simulation/Diagnostics/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Simulation/Economy/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Simulation/Interactions/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Simulation/Recovery/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Simulation/Run/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Simulation/Threats/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/Tests.meta | different blobs | Kept setup baseline unchanged |
| Assets/NightWatch/Tests/EditMode.meta | different blobs | Kept setup baseline unchanged |
| Assets/NightWatch/World/Cottage/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/World/Interactables/.gitkeep | same blob | Kept setup baseline unchanged |
| Assets/NightWatch/World/TestScenes/.gitkeep | same blob | Kept setup baseline unchanged |
| Packages/manifest.json | different blobs | Kept setup baseline unchanged |
| Packages/packages-lock.json | different blobs | Kept setup baseline unchanged |
| ProjectSettings/AudioManager.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/ClusterInputManager.asset | same blob | Kept setup baseline unchanged |
| ProjectSettings/DynamicsManager.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/EditorBuildSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/EditorSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/GraphicsSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/InputManager.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/MemorySettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/MultiplayerManager.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/NavMeshAreas.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/PackageManager.policy | same blob | Kept setup baseline unchanged |
| ProjectSettings/Physics2DSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/PresetManager.asset | same blob | Kept setup baseline unchanged |
| ProjectSettings/ProjectSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/ProjectVersion.txt | same blob | Kept setup baseline unchanged |
| ProjectSettings/QualitySettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/ShaderGraphSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/TagManager.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/TimeManager.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/URPProjectSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/UnityConnectSettings.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/VFXManager.asset | different blobs | Kept setup baseline unchanged |
| ProjectSettings/VersionControlSettings.asset | different blobs | Kept setup baseline unchanged |
| README.md | different blobs | Kept setup baseline unchanged |
| docs/architecture/Night_Watch_House_Architecture_and_Team_Scope.md | same blob | Kept setup baseline unchanged |
| docs/playtests/.gitkeep | same blob | Kept setup baseline unchanged |
| docs/specs/SRS_Night_Watch_House_Co-op_Horror_Game_Revised.md | same blob | Kept setup baseline unchanged |

## Additional C overlaps and assembly coordination

Setup has no Presentation or World asmdef. Absence is preserved; no C-owned asset, reference or GUID is changed or copied. The five additional path overlaps below are between PR #3 and the fetched C setup branch, not conflicts invented in PR #1.

| File | Status | Decision / proposal for C |
| --- | --- | --- |
| Assets/NightWatch/Presentation.meta | overlap with fetched C01 Unity tree | Not carried; retain C file/GUID when integrating |
| Assets/NightWatch/Presentation/NightWatch.Presentation.asmdef | overlap with fetched C01 Unity tree | Not carried; retain C file/GUID when integrating |
| Assets/NightWatch/Presentation/NightWatch.Presentation.asmdef.meta | overlap with fetched C01 Unity tree | Not carried; retain C file/GUID when integrating |
| Assets/NightWatch/World.meta | overlap with fetched C01 Unity tree | Not carried; retain C file/GUID when integrating |
| Assets/NightWatch/World/TestScenes.meta | overlap with fetched C01 Unity tree | Not carried; retain C file/GUID when integrating |
| Assets/NightWatch/World/NightWatch.World.asmdef | In PR #3; absent in setup and both fetched C refs | Not carried; C02 coordination only; no reference/GUID edits |
| Assets/NightWatch/World/NightWatch.World.asmdef.meta | In PR #3; absent in setup and both fetched C refs | Not carried; C owns creation/GUID if needed |
| Assets/NightWatch/Presentation/NightWatch.Presentation.asmdef | C01 assembly has only its name | Proposed only: C adds NightWatch.Contracts when ICViewFeed is adapted to IRunClient; add Fixtures only in an editor fixture adapter, not shipping Presentation |
| Assets/NightWatch/World/TestScenes/NightWatch.DeveloperC.Fixture.asmdef | C fixture assembly already references Presentation | Proposed only: C adds NightWatch.Contracts and NightWatch.Fixtures when adapting its fixture feed; preserve existing references and GUID |
| Assets/NightWatch/World/NightWatch.World.asmdef | Future C02 consumer | Proposed only: NightWatch.Contracts if World binds shared IDs; no dependency on Fixtures in a shipping assembly |

C01 tests and ICViewFeed remain C-owned. No adapter is wired by this carry. C02 local/unpushed assets were not available in these refs; their state is unverified. These coordination entries do not authorize edits to them.

Stable location IDs remain Window, FrontDoor, Vent, CellarHatch, BasementStash and SafeRecovery. Trap sockets remain C-provided LocationId values WindowTrapSocket, FrontDoorTrapSocket, VentTrapSocket and CellarHatchTrapSocket, mapped respectively to those four entries. No existing ID or GUID is renamed.

## Scope and build scene inspection

Carried 65 new files: Contracts and Fixtures sources/asmdefs/metadata, their two EditMode suites/asmdefs/metadata and CONTRACTS.md. Among carried asset files, only the two test asmdefs differ from their source blobs; CONTRACTS.md is revised separately: optionalUnityReferences is removed entirely. Two Contracts/Fixtures .gitkeep files already in setup remain untouched.

The complete setup tree is preserved. EditorBuildSettings.asset has exactly one scene, enabled: Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity (GUID 8fd9da90fb12799479865e6f5d556682). CottageFixture.unity and SampleScene.unity are absent from this branch and from that list. ShippingScenePolicy.GetShippingScenes returns the same single Bootstrap path. No scene setting was edited.

Executable ContractVersion.Current stays 1. No DTO meaning, fixture behavior or test body changed. Decisions needed by C contains concrete future schema-2 proposals; none is represented as implemented or approved.

## Verification actually performed

- .NET SDK 11.0.100; Contracts and Fixtures compiled as separate netstandard2.1,
  C# 9 projects, documentation enabled, warnings treated as errors: **0 warnings,
  0 errors**.
- NUnitLite 3.13.3 on net11.0, compiling only the carried Contracts/Fixtures test
  sources: **16 discovered, 16 passed, 0 failed, 0 skipped**, 0 inconclusive.
  This is a scratch run, not Unity Test Runner. No baseline Unity setup tests
  were included in or simulated by that runner.
- Static checks: all **106 pre-existing baseline files preserved**; all **7
  asmdefs** parse, **0 duplicate references**, 0 unresolved project references,
  0 cycles. External Unity package assembly names were checked against the
  baseline's conventions, not resolved by Unity. Both carried test asmdefs have
  explicit runners exactly once, NUnit explicit, Editor only, UNITY_INCLUDE_TESTS
  and no optionalUnityReferences property.
- All **56 .meta GUIDs unique**, no collisions with the fetched C setup branch,
  no orphan metadata and no asset files missing metadata. New metadata passes
  header/GUID/importer/folder-flag structural checks. Five baseline C# metadata
  files have only fileFormatVersion/GUID; preserved unchanged. The baseline has
  26 scaffold folders without metadata; no new folder is missing metadata.
  These pre-existing minimal/folder conventions are not repaired by this carry.
  Actual Unity metadata import and serialized references remain unverified.
- Static build-list inspection: exactly one enabled Bootstrap scene; no
  CottageFixture or SampleScene. Settings and shipping policy were not changed.
- git diff --check passed, including the staged additions at final review.
- No existing Graphify map was present; this constrained carry did not generate
  architecture artifacts. Assembly relationships above come from asmdef JSON.
- Unity skill references read: using-unity and unity-cli. No Unity CLI/Editor
  command, installation, package resolution or setup/repair runner was invoked.
  **Unity and Windows player build/run results are unverified.**

Scratch projects, validation script and XML are outside the repository:
`C:\Users\rishi\AppData\Local\Temp\NightWatch-contracts-on-setup-6134f4aebadb483f902ed5db7a7ad155`.
To repeat while those files exist:

```powershell
$nwhScratch = 'C:\Users\rishi\AppData\Local\Temp\NightWatch-contracts-on-setup-6134f4aebadb483f902ed5db7a7ad155'
dotnet build "$nwhScratch\Fixtures\Fixtures.csproj" --nologo
dotnet run --project "$nwhScratch\Tests\Tests.csproj" -- --noheader "--result=$nwhScratch\scratch-tests.xml" "--work=$nwhScratch"
& "$nwhScratch\Check-Carry.ps1"
```

## Exact Git handoff commands

The implementation is committed locally on the new branch. Review it and push
only this branch. These commands do not rewrite dev-a/bootstrap, PR #3 or main.

```powershell
Set-Location 'C:\Users\rishi\.codex\worktrees\contracts-on-setup\NightWatchHouse'
git branch --show-current
# Must print dev-a/contracts-on-setup before continuing.
git status --short --branch
git log -1 --oneline
git diff --stat 521d53ad6da44813c49ce7872bcca8e2f9204984 HEAD
git diff --exit-code 521d53ad6da44813c49ce7872bcca8e2f9204984 HEAD -- Packages ProjectSettings Assets/NightWatch/Bootstrap Assets/DefaultVolumeProfile.asset Assets/DefaultVolumeProfile.asset.meta Assets/UniversalRenderPipelineGlobalSettings.asset Assets/UniversalRenderPipelineGlobalSettings.asset.meta Assets/NightWatch/Presentation Assets/NightWatch/World
git push --set-upstream origin dev-a/contracts-on-setup:dev-a/contracts-on-setup
```

Create a **new draft PR**, base `setup/developer-a-unity-baseline`, head
`dev-a/contracts-on-setup`. Do not retarget/overwrite PR #3 or claim PR #1's
historical verification covers this new head. Request B/C contract review.

Title: `Carry Contracts and Fixtures onto verified Unity setup`

PR description:

```markdown
PR #3's Unity template conflicts with the verified PR #1 setup. This new branch
starts at 521d53ad6da44813c49ce7872bcca8e2f9204984 and carries only Contracts,
Fixtures, their two EditMode suites and documentation from 553ec129.

- Preserve all 106 setup files, including Packages, lockfile, ProjectSettings,
  URP and Bootstrap scene/build configuration. No SampleScene/template is added.
- Keep only the two runtime and two EditMode asmdefs from A's contract work;
  remove optionalUnityReferences entirely and use baseline test conventions.
- Leave Presentation/World and C's GUIDs/references untouched; list coordination
  proposals and every baseline/source overlap in CONTRACTS_ON_SETUP.md.
- Document proposed clocks while simulation is paused, correlated action
  feedback/cancellation, verified cues and night/dawn/end results, and exact
  route-duration boundaries. These future API shapes are pending B/C review;
  executable schema 1 and fixtures remain unchanged.

Validation: separate netstandard2.1/C# 9 scratch build, 0 warnings/errors;
NUnitLite 16 discovered/passed, 0 failed/skipped. Seven asmdefs pass static
reference/cycle checks with no duplicate references. Fifty-six unique metadata
GUIDs; no collision with fetched C01. Every setup file remains unchanged.
Static scene-list inspection shows only enabled Bootstrap, no CottageFixture.

Unity clean import, Unity Test Runner discovery/execution, Windows Build Profiles
build and player startup have not run on this new branch. Metadata import,
serialization and real A/B/C integration remain unverified. See the evidence
checklist in docs/architecture/CONTRACTS_ON_SETUP.md. This is a contract/fixture
carry, not a gameplay or network integration claim.
```

## Unity and Windows evidence for the user to collect

**Status: unverified. Tested SHA: ________________________________**

Use a fresh, short-path checkout of the candidate commit, with no Library/Temp
cache copied from another project. Keep evidence outside tracked source. Do not
run Initialize-DevelopmentBaseline or configuration repair against this carry;
it must validate the preserved setup as saved.

1. Record `git rev-parse HEAD` in the blank after selecting the exact candidate.
   Confirm the tree is clean and ProjectVersion.txt pins **6000.3.29f1**. Open
   this checkout in that exact licensed Editor with Windows support. Let a clean
   import/package resolution finish; save import logs and inspect all compiler,
   assembly, GUID and missing-script errors. Record any regenerated metadata or
   changed tracked files; do not silently commit settings/package changes.
2. Open **Window > General > Test Runner**, EditMode, run all tests. Record
   **discovered: ____ / passed: ____ / failed: ____ / skipped: ____** and export
   XML/logs. Source expectation is 16 setup cases plus 16 carried cases = **32**;
   this is not a discovery result. Require all 16 setup and all 16 carried cases
   individually, no missing/duplicate cases, zero failures/skips. Alternatively,
   with this checkout closed in Unity, use the unchanged runner below, then
   inspect suite names and XML; a total alone is insufficient.
3. Open **File > Build Profiles**, choose the global Windows x64 target with
   the baseline Mono/backend settings. Inspect the global scene list: exactly
   `Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity`, enabled and first.
   `CottageFixture.unity` and `SampleScene.unity` must be excluded. Do not create
   or activate a custom profile or enable a scene-list override: the baseline
   setup test explicitly requires no active custom profile. Build from this
   window using the saved global settings; record target/backend, scene list,
   build log and result. If the Editor requires a custom profile for this path,
   stop and record that limitation rather than changing the baseline.
4. Also validate the baseline's shipping entry with the unchanged Build-Windows
   script if appropriate; it passes the Bootstrap allowlist explicitly. A pass
   there is separate evidence from the requested Build Profiles window build.
5. Run the resulting Windows executable. Confirm the active scene is Bootstrap
   and inspect Player.log. The development baseline has a camera/configuration
   probe; it does not start the gameplay loop. Use its existing smoke-result
   switch below to capture scene, version, platform, render pipeline and input
   mode; require scene path Bootstrap, version 6000.3.29f1, WindowsPlayer, URP
   and Input System only. Record executable exit code and failures, and attach
   JSON/logs. Confirm the output scene list contains no CottageFixture.
6. After Editor/build checks, compare all tracked settings, Packages, Bootstrap
   and URP with the candidate and baseline. Record every unexpected change and
   any missing/extra metadata. A clean scratch build cannot replace these checks.

Optional unchanged baseline runners, from the fresh checkout while closed in Unity:

```powershell
& .\scripts\Test-EditMode.ps1 -ProjectPath $PWD.Path -MinimumTests 32 -EvidencePath "$PWD\TestResults\contracts-on-setup"
& .\scripts\Build-Windows.ps1 -ProjectPath $PWD.Path
# For the executable that was actually built (adjust only the output path):
$nwhPlayer = Start-Process -FilePath "$PWD\Builds\Windows\NightWatchHouse.exe" -ArgumentList @('-baselineSmokeResult', "$PWD\TestResults\contracts-player.json", '-logFile', "$PWD\TestResults\contracts-player.log") -WindowStyle Hidden -Wait -PassThru
$nwhPlayer.ExitCode
Get-Content .\TestResults\contracts-player.json
```

| File | Status | Unverified items |
| --- | --- | --- |
| Assets/NightWatch/Contracts/*.cs and metadata | Carried unchanged; scratch compiled; schema 1 | Unity import, codec/host validation, B/C approval; proposed schema 2 absent |
| Assets/NightWatch/Fixtures/*.cs and metadata | Carried unchanged; 16 scratch tests pass across the two suites | Unity integration and C view lifecycle; future proposal examples absent |
| Contracts/NightWatch.Contracts.asmdef; Fixtures/NightWatch.Fixtures.asmdef | Carried; static references/GUIDs checked | Unity assembly resolution |
| Tests/EditMode/Contracts/ContractValueTests.cs; Tests/EditMode/Fixtures/CommandOrderingTests.cs | Carried; NUnitLite 16/16 across both files | Unity discovery/execution; real authority gameplay |
| Tests/EditMode/{Contracts,Fixtures}/*.asmdef and metadata | No optionalUnityReferences; no duplicates; baseline conventions | Unity Test Runner discovery |
| Presentation/NightWatch.Presentation.asmdef and metadata | C overlap, not carried; no reference/GUID changes | C01/C02 integration; proposed Contracts reference |
| World/NightWatch.World.asmdef and metadata | Absent in setup/fetched C trees; not carried | C02 local state; proposed Contracts reference |
| World/TestScenes and C's test assemblies | Unchanged/absent from this carry | C's fixture adapter and tests; no shipping scene inclusion |
| Packages/*; ProjectSettings/*; Bootstrap/*; URP assets | All preserved baseline | Clean import, Unity tests, Build Profiles build, Windows startup on this new head |
| docs/architecture/CONTRACTS.md | Four concrete proposals with types, units, owners and C dependencies | B/C review, future implementation/tests |
| docs/architecture/CONTRACTS_ON_SETUP.md | Full overlap table, local evidence and new PR handoff | User push/new draft PR; Unity/Windows evidence and tested SHA |
