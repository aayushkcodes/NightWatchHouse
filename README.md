# Night Watch House

Four-player Steam co-op horror for Windows, by **NightWatch House Development Studio**.
The existing design describes sessions of 2–4 players. This kickoff supplies the
shared C# boundaries and fixtures so Developers B and C can begin independently.

**Stack:** Unity 6.3 LTS, C#, URP. The existing project pins Editor **6000.3.29f1**,
URP **17.3.0**, Input System **1.20.1**, and Test Framework **1.6.0**. Package and
project settings files were already present locally and are preserved. No packages
were added. Multiplayer Center is part of that existing template; transport,
Steam, Netcode and voice integration remain the next spike.

## Start here

```powershell
cd C:\gitwork\NightWatchHouse
git switch dev-a/bootstrap
git lfs install
git lfs pull
```

Open this checkout in Unity Hub with the pinned Editor. Keep new/imported `.meta`
files together with their assets. Git LFS tracks FBX, PNG, WAV, OGG, PSD and EXR
(case-insensitively); run `git lfs install` before adding binaries. No LFS history
migration is included. Generated caches, builds and test output are ignored.

Read the [contributor rules](AGENTS.md), [contract proposal](docs/architecture/CONTRACTS.md),
[SRS](docs/specs/SRS_Night_Watch_House_Co-op_Horror_Game_Revised.md), and
[team architecture](docs/architecture/Night_Watch_House_Architecture_and_Team_Scope.md).
The older architecture calls the stack a candidate; this bootstrap preserves the
current local pins and does not claim the multiplayer spike has passed.

## Scaffold and ownership

```text
Assets/NightWatch/
  Bootstrap/                           A: composition (no startup code yet)
  Contracts/                           A, reviewed by B/C: plain C# proposal
  Fixtures/                            A, reviewed by B/C: scripted authority/client
  Network/{Steam,Replication,Roster,Voice}/  A: placeholders
  Simulation/{Run,Threats,Interactions,Economy,Recovery,Diagnostics}/  B
  World/{Cottage,Interactables,TestScenes}/  C
  Presentation/{Player,HUD,Cues,Audio,Onboarding}/  C
  Content/{Tuning,Maps}/                B/C
  Tests/{EditMode,PlayMode}/            per-layer assembly definitions
Packages/                              A: existing manifest and lockfile
ProjectSettings/                       A: existing Unity settings
.github/workflows/                     A: disabled CI skeleton
docs/{specs,architecture,playtests}/    existing design and handoff evidence
```

Contracts and Simulation use `noEngineReferences`; Simulation depends only on
Contracts. Network, World and Presentation each depend on Contracts. Fixtures
also depends only on Contracts. Bootstrap explicitly references all runtime layers.
Each layer has separate EditMode/PlayMode test assemblies. Only Contracts and
Fixtures have test bodies so far; the other layers are placeholders.

## Use the fixture

This plain C# example requires only Contracts and Fixtures (Bootstrap can compose
it). C's actual presentation assembly continues to depend only on Contracts.

```csharp
var player = new NightWatch.Contracts.PlayerId("fixture-player");
var authority = new NightWatch.Fixtures.FakeRunAuthority(System.Guid.NewGuid(), 0);
var session = new NightWatch.Fixtures.FixtureSession(authority);
NightWatch.Contracts.IRunClient client = session.CreateClient(player);
using (client.Subscribe(cue => { /* update public cue views */ }))
{
    client.SendAction(new NightWatch.Contracts.CommandEnvelope(
        NightWatch.Contracts.ContractVersion.Current, authority.RunId, authority.Epoch,
        1, "Fixture.Ping", NightWatch.Contracts.InitialAnchors.Window,
        new System.Collections.Generic.Dictionary<string, string>()));
    session.Step(1, new NightWatch.Contracts.WorldFacts(1,
        System.Array.Empty<NightWatch.Contracts.PoseFact>(),
        System.Array.Empty<NightWatch.Contracts.ReachFact>(),
        System.Array.Empty<NightWatch.Contracts.ContactFact>()));
    var view = client.ReadSnapshot();
}
```

Supply `FixtureFrame` objects to script phase/deadline, integrity, entries, stash,
threats, private views and cues. The fake acknowledges intents and preserves order;
it implements no repairs, damage, stock, threat scheduling, reconnect timers or
permission checks. Treat every `Fixture.*` key as test-only. FixtureSession drains
once and fans out events; clients must not drain the authority themselves.

## Tests and build status

[AGENTS.md](AGENTS.md#verification-and-commands) contains exact Unity batch commands.
Use Test Runner > EditMode for the Contracts/Fixtures suites. They cover duplicate
and out-of-order admission, stream checks, roster order, recipient filtering,
monotonic publication, immutable inputs and multi-client subscriptions.

Scratch .NET validation and handoff evidence are recorded in
[BOOTSTRAP_HANDOFF.md](docs/architecture/BOOTSTRAP_HANDOFF.md). **Unity compilation,
Unity test discovery/execution, PlayMode and Windows builds remain unverified.**
The CI jobs are deliberately skipped, with no secrets or activation configured.

A next implements the approved networking spike; B supplies the real fixed-step
simulation; C supplies world/presentation and measured MapRouteRow evidence.
No gameplay acceptance or network readiness is implied by this scaffold.
