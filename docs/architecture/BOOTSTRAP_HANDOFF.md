# Developer A kickoff handoff

Date: December 13, 2026. Branch: `dev-a/bootstrap`.
Checkout: `C:\gitwork\NightWatchHouse`.

The brief requests a scaffold and proposed contracts so B/C can start. Contract
semantics here are AI-assisted proposals, pending B/C review. No gameplay, Steam,
Netcode or voice implementation/packages were added. No commits or pushes were
made by this task. The existing Unity template assets, Packages and ProjectSettings
were already untracked at task start; they were preserved. The commands below
include those Unity base files so the kickoff commit contains an importable project.

## Verification actually performed

- .NET SDK 11.0.100 was present. Separate scratch Contracts and Fixtures projects
  compiled as **netstandard2.1 / C# 9**, with XML documentation and warnings as
  errors: **0 warnings, 0 errors**. No scratch project was placed in the repository.
- The repository's NUnit sources compiled/executed with NUnitLite 3.13.3 in a
  scratch **net11.0** runner: **16 passed, 0 failed, 0 skipped**. NUnitLite was
  restored only outside the repository; the Unity manifest/lockfile did not change.
  This was **not a Unity test run** and does not prove Unity discovery or compatibility.
- Scratch root: `C:\Users\rishi\AppData\Local\Temp\NightWatch-contract-check-f9a44417007a4cf1a28521a9cc6b49d0`.
  `scratch-tests.xml` contains the NUnit result. To repeat while it exists:

```powershell
$nwhScratch = 'C:\Users\rishi\AppData\Local\Temp\NightWatch-contract-check-f9a44417007a4cf1a28521a9cc6b49d0'
dotnet build "$nwhScratch\Fixtures\Fixtures.csproj" --nologo
dotnet run --project "$nwhScratch\Tests\Tests.csproj" -- --noheader "--result=$nwhScratch\scratch-tests.xml"
```

- All **21 asmdefs** parsed as JSON; project references resolved, had no cycles,
  and satisfied the declared pure-layer boundaries in static checks. Those checks
  do not exercise Unity's assembly importer.
- New NightWatch folders/assets have authored metadata with unique GUIDs. Existing
  template metadata was preserved. The installed Unity metadata checker returned
  **0 errors, 38 warnings**, all unconfirmed package-script references in the
  existing template assets because `Library/PackageCache` is absent. A first Unity
  import/package resolution and another reference check remain necessary.
- `git diff --check` and a separate whitespace scan including untracked authored
  files passed. Unity caches/builds/test output match ignore rules. `git check-attr`
  confirmed LFS binary handling for FBX/PNG/WAV/OGG/PSD/EXR, including uppercase.
  Git LFS 3.5.1 is available; upload/pointer round-trip was not exercised.
- The pinned Editor executable exists, but Unity was **not invoked**. Unity
  compilation, test discovery, EditMode/PlayMode execution, serialization/import,
  Windows build, licensing and clean-clone behavior are unverified.
- CI has two deliberately disabled jobs, no credentials and no activation. It is
  a skeleton, not a quality gate. YAML was manually reviewed; no YAML parser was
  available in the active Python environment, and no GitHub Actions run occurred.
- Optional Graphify structural mapping could not run: its installed wrapper points
  to a missing Python interpreter. No graph was generated or runtime repaired;
  dependency checks used the actual asmdef JSON instead.
- The .NET SDK's first invocation initialized its normal first-run files and
  reported installing a local development certificate; no certificate trust command ran.

## Acceptance boundaries for the next owners

A/B review sequence, retry/denial, epoch, real-time grace clock and wire encoding
semantics. B supplies gameplay schemas, health/status detail and the real authority.
C reviews IDs, sockets, units, private-view needs and route measurement conventions.
A supplies authenticated host validation and transport receipts before any fixture
can be replaced in networked play. Tests currently exercise the plain fake/client
API; no real server, multiplayer security or gameplay acceptance has been tested.

## Exact add, commit and push commands

Run these from PowerShell after reviewing the change. This stages the scaffold,
existing local Unity base project and docs; caches, scratch artifacts and local
secrets are outside the staged paths or ignored. `git lfs install --local` installs
repository-local LFS hooks before any existing template binaries are staged.

```powershell
cd C:\gitwork\NightWatchHouse
git switch dev-a/bootstrap
git lfs install --local
git add -- .gitattributes .gitignore AGENTS.md README.md .github Assets Packages ProjectSettings docs
git diff --cached --stat
git status --short
git commit -m "Scaffold Unity layers and propose shared run contracts"
git push --set-upstream origin dev-a/bootstrap
```

No main push or force-push is needed. The scratch projects and test XML live in
Temp and are not included. Check staged files before committing; other teammates'
new work could arrive after this handoff.

## Draft kickoff PR

Title: `Bootstrap Unity layers and propose shared run contracts`
Base: `main`. Head: `dev-a/bootstrap`. Create as **draft**; request B and C review.

Copy this description:

```markdown
B and C need shared engine-independent types and a deterministic client fixture
before implementing Simulation and World/Presentation. This PR adds the Unity
assembly boundaries, proposed schema-1 contracts and a scripted fixture session.

- Add IDs/anchors, ordered intent/roster handoff, validated-world-fact shapes,
  recipient snapshots, ordered public events, IRunClient and route evidence DTOs.
- Add FakeRunAuthority/FixtureRunClient, shared event fanout, duplicate/order tests,
  and separate per-layer EditMode/PlayMode test definitions.
- Preserve the existing Unity 6000.3.29f1/URP project and package pins; configure
  Unity ignores, binary LFS patterns, ownership/test docs and disabled CI jobs.

Validation: Contracts/Fixtures compiled separately as .NET Standard 2.1 / C# 9
with 0 warnings/errors; 16 NUnit cases passed in an external NUnitLite/.NET runner.
21 assembly definitions passed static reference/cycle checks. Metadata checker:
0 errors, 38 unresolved package-reference warnings awaiting first Unity import.

Unity compile/import, Unity tests, PlayMode, clean clone, LFS round-trip and Windows
build have not run. CI jobs remain skipped until runner/licensing/build setup.

Review requested from B/C: sequence and epoch policy, schema/version evolution,
action/status/argument vocabulary, recipient data needs, stable trap sockets and
route units. All API details are proposals. No gameplay, Steam, Netcode or voice
implementation/packages are included. See docs/architecture/CONTRACTS.md and
BOOTSTRAP_HANDOFF.md for semantics, evidence and remaining work.
```

## File handoff

Asset paths in this table are relative to `Assets/NightWatch/` unless rooted in
backticks. Every authored asset/asmdef also has a corresponding `.meta` file.

| File | Owner | Status | What remains unverified |
| --- | --- | --- | --- |
| Contracts/CommandEnvelope.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/ContactFact.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/ContractVersion.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/EntryState.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/InitialAnchors.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/IRunAuthority.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/IRunClient.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/ItemStack.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/LocationId.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/MapRouteRow.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/ObligationId.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/PlayerId.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/PlayerView.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/PoseFact.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/ReachFact.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/RosterEvent.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/RosterMember.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/RunEvent.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/RunSnapshot.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/ThreatStatus.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Contracts/WorldFacts.cs | A (B/C review) | Written; scratch C# compiled | B/C approval, Unity compile/import, real adapter validation |
| Fixtures/FakeRunAuthority.cs | A (B/C review) | Written; scratch compiled; exercised by NUnit | Unity integration and C view lifecycle |
| Fixtures/FixtureFrame.cs | A (B/C review) | Written; scratch compiled; exercised by NUnit | Unity integration and C view lifecycle |
| Fixtures/FixtureRunClient.cs | A (B/C review) | Written; scratch compiled; exercised by NUnit | Unity integration and C view lifecycle |
| Contracts/NightWatch.Contracts.asmdef | A (B/C review) | JSON/reference/cycle checks passed | Unity assembly resolution |
| Fixtures/NightWatch.Fixtures.asmdef | A (B/C review) | JSON/reference/cycle checks passed | Unity assembly resolution |
| Bootstrap/NightWatch.Bootstrap.asmdef | A | JSON/reference/cycle checks passed | Unity assembly resolution |
| Network/NightWatch.Network.asmdef | A | JSON/reference/cycle checks passed | Unity assembly resolution |
| Simulation/NightWatch.Simulation.asmdef | B; scaffold by A | JSON/reference/cycle checks passed | Unity assembly resolution |
| World/NightWatch.World.asmdef | C; scaffold by A | JSON/reference/cycle checks passed | Unity assembly resolution |
| Presentation/NightWatch.Presentation.asmdef | C; scaffold by A | JSON/reference/cycle checks passed | Unity assembly resolution |
| Tests/EditMode/Contracts/ContractValueTests.cs | A (shared tests) | Written; scratch NUnit passed | Unity test discovery/execution |
| Tests/EditMode/Fixtures/CommandOrderingTests.cs | A (shared tests) | Written; scratch NUnit passed | Unity test discovery/execution |
| Tests/{EditMode,PlayMode}/*/*.asmdef (14 files) | Respective A/B/C layer owner | Written; static references checked | Unity discovery; non-Contracts/Fixtures suites have no bodies |
| Network/*/.gitkeep, Simulation/*/.gitkeep | A / B | Empty scopes retained | Network spike and B implementation |
| World/*/.gitkeep, Presentation/*/.gitkeep, Content/*/.gitkeep | C / B tuning | Empty scopes retained | C implementation; approved content |
| All new asset/folder .meta files | Respective asset owner; scaffold by A | Authored; checker has no GUID errors | First Unity import |
| `Packages/manifest.json`, `Packages/packages-lock.json` | A | Existing local files preserved | Clean package resolution |
| `ProjectSettings/*`, existing template `Assets/*` | A | Existing local files preserved | Clean Unity import; package reference warnings |
| `.gitignore`, `.gitattributes` | A | Written; ignore/LFS attributes checked | Fresh-clone LFS round-trip |
| `.github/workflows/unity-ci.yml` | A | Disabled skeleton; manually reviewed | YAML parser/Actions execution, runner/license/build entry point |
| `AGENTS.md`, `README.md` | A | Updated | Unity setup/test commands need a real run |
| `docs/architecture/CONTRACTS.md` | A (B/C review) | Proposal documented | Owner approval and actual implementation |
| `docs/architecture/BOOTSTRAP_HANDOFF.md` | A | Evidence, commands and PR draft written | Commit/push/PR creation not performed |
