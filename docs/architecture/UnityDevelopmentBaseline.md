# Developer C Unity development baseline

This is Developer A's development setup. Steam transport acceptance remains pending the two-PC spike. A passing native setup report is required before naming a verified handoff commit; the repository files alone do not prove an import/test/build pass.

## Pins and settings

- Unity Editor: `6000.3.29f1 (96d2fe17529c)`, Windows standalone support.
- Requested development packages: URP `17.3.0`, Input System `1.20.1`, Unity Test Framework `1.6.0`. Unity Package Manager must generate the real manifest/lock resolution; the setup script refuses mismatched pins.
- Windows x64, Mono scripting backend, Direct3D11, Input System only (`activeInputHandler: 1`).
- Text serialization and visible `.meta` files.
- URP pipeline and renderer live under `Assets/NightWatch/Bootstrap/Rendering/`. A also maintains Unity's generated `Assets/UniversalRenderPipelineGlobalSettings.asset` and `Assets/DefaultVolumeProfile.asset` plus their metadata in the standard locations. Every quality tier uses the same baseline URP asset.

URP17.3's concrete global-settings class is internal. Setup reuses the standard assets that Unity creates during package import, validating their type and profile dependency. Only if missing does it discover the pinned type metadata for the public non-generic factory; it does not call non-public methods. Existing assets are never recreated or overwritten. Recheck this adapter when upgrading URP.

Only the explicit setup phase runs `ConfigureAndVerifyRepeatability`: it configures twice and verifies all four rendering asset GUIDs remain unchanged. Ordinary EditMode validation reads the saved project settings and never invokes setup to repair them.

## Scene authority

`Assets/NightWatch/Bootstrap/Editor/ShippingScenePolicy.cs` is the shipping scene allowlist. `WindowsBuildEntry.BuildWindows` passes it explicitly in `BuildPlayerOptions.scenes`; it does not glob assets or use a profile override. `EditorBuildSettings.asset` mirrors the same single enabled scene:

`Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity`

This is a minimal development startup with a camera and configuration probe. Gameplay/networking are not composed yet. No Build Profile is created; tests reject an unexpected active profile. Profile scene lists are not supported shipping entry points for this baseline.

`Assets/NightWatch/World/TestScenes/CottageFixture.unity` is excluded. C may open/run its fixture directly in the Editor without adding it to the shipping list. Neither C's fixture scene, C-owned test assembly nor `CFixtureTests.ReadAndSendAreIndependent` is implemented by this setup.

## EditMode convention and command

A's assembly is `NightWatch.DeveloperA.Setup.EditMode.Tests`, Editor-only, under `Assets/NightWatch/Tests/EditMode/DeveloperA/Setup/`. It explicitly references Unity's test runner assemblies and `nunit.framework.dll`, is not auto-referenced, and uses `UNITY_INCLUDE_TESTS`. C creates its own Editor-only test assembly on C's branch, referencing approved shared assemblies; it must not reference the predefined `Assembly-CSharp`.

Run all EditMode tests from the repository root:

```powershell
& .\scripts\Test-EditMode.ps1 -ProjectPath $PWD.Path -EvidencePath "$PWD\TestResults\C01-baseline"
```

Underlying command (substitute absolute project/result paths):

```powershell
& 'C:\Program Files\Unity\Hub\Editor\6000.3.29f1\Editor\Unity.exe' `
  -batchmode -nographics -projectPath '<absolute-checkout>' -buildTarget Win64 `
  -runTests -testPlatform EditMode -testResults '<absolute-results.xml>' -logFile '<absolute-tests.log>'
```

Do not add `-quit` to tests. Read NUnit XML, require positive discovery and no failures; the native baseline runner requires at least the 16 setup test cases. Exact executed totals belong to the real XML. Source-policy checks outside Unity do not count as EditMode tests.

## Windows build

```powershell
& .\scripts\Build-Windows.ps1 -ProjectPath $PWD.Path
```

The entry is `NightWatch.Bootstrap.Editor.WindowsBuildEntry.BuildWindows`. It checks the `BuildReport` and requires Windows64 active at startup. The player is only a baseline; no playable horror loop is claimed. The optional `-baselineSmokeResult <absolute-json>` switch records platform/pipeline/input/scene, then exits after two frames; regular launches do not auto-quit.

## Reproducible validation and ownership

`Initialize-DevelopmentBaseline.ps1` is a finite setup procedure: package resolution in a disposable project, Unity-generated settings/assets, Editor restart and tests, build, an A-scoped **local** candidate commit, then fresh checkout of that exact SHA with no `Library/`, clean import/tests/configuration/build and a Windows player smoke check. It does not push, merge, publish, activate licenses or modify B/C source.

The runner saves logs, NUnit XML, configuration JSON, player results and `handoff.json` outside the repository. Its positive result is still followed by an independent branch review before the PR is opened. Any fix after that candidate needs a new exact-SHA verification.

Use a short checkout path on Windows (for example `C:\src\NightWatchHouse`). Unity's managed shader importers can fail on package paths at the Windows path-length limit. The runner uses a short disposable verification path and rejects asset-import exceptions even if the Editor exits zero; a completed Editor process alone does not prove a clean import.

Tracked-file verification compares both the staged index and the working tree with the candidate commit using Git's text normalization. This permits Unity's LF output on a CRLF-configured checkout while rejecting changed settings, staged edits and tracked deletions.

`-UseExistingResolvedPackages` resumes after a verified package-resolution stage, validating both root manifest/lock pins and the Editor version before configuration. Package/configuration/report/build phases require their own completion markers and process exit0; tests require complete NUnit results. Unity's generic shutdown wording is not a success criterion because it differs for `EditorApplication.Exit(0)`.

Initial seeding refuses an existing `ProjectSettings` or `Packages` file (scaffold `.gitkeep` files are allowed) and directs the operator to resume mode. The destination's project marker is checked before seeding and rechecked immediately before copying the new package host's files. Existing settings and manifests are never replaced by initial seeding.

If a failed batch run leaves `Temp/UnityLockfile`, first save and close that checkout. The optional `-ConfirmProjectClosed` switch then permits a read-only exclusive-handle probe: a held or unreadable marker still blocks launch. A free marker is left intact for Unity's own startup logic. The tooling never deletes lock files or terminates a user's Editor.

Unity generates `.meta` files for empty scaffold folders during import. This setup stages only A's assets/test folders plus their shared ancestor-folder metadata; metadata for empty B/C folders stays with those owners and is not referenced by the bootstrap.
