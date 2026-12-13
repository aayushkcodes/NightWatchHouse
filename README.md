# Night Watch House

A first-person co-op horror game by **NightWatch House Development Studio**, planned for **2–4 players on Steam for Windows**.

Read the warning, identify the threatened entry, and coordinate your defense. Players work together to repair barricades, manage shared supplies, contain intruders, and revive teammates through a night in the house.

## Development status

This branch adds Developer A's Unity development setup tooling, a minimal Bootstrap startup, scene-build policy and setup tests. Unity generates the package resolution and serialized project assets through the setup procedure. Use a handoff commit only with its matching clean-checkout import log and NUnit results; source files alone are not proof that setup passed. Gameplay and Steam integration remain unimplemented. Empty track directories use `.gitkeep` files to preserve the planned structure.

The team has three developer tracks. The architecture plan supersedes the original solo-developer staffing estimate in the SRS. Gameplay timings, balance figures, and playtest thresholds remain targets to validate during prototyping.

## Planned game scope

| Area | MVP | v1 expansion |
| --- | --- | --- |
| Progression | Three nights in one cottage | Seven nights and a final boss sequence |
| Threats | Breaker and Crawler, plus a harmless flickering-lamp anomaly | Ghost, Mimic, and Whisperer |
| Defense | Four entries: window, front door, vent, and cellar hatch | Persistent house damage from night 4 |
| Resources | Barricades, traps, flashlight, shared stash, and nightly stock resets | Scavenging, salt, fuel, and persistent supplies |
| Players | Shared baseline abilities and teammate revives | Four optional specialist abilities |
| Communication | Proximity voice, captions, location pings, and contextual calls | Powered radio stations |
| Session | Invite-only Steam play and same-session reconnect | Additional validated maps |

The core loop is **prepare → inspect warnings → coordinate → defend → recover → dawn**. Threat warnings must allow a feasible response, and actionable audio cues must have readable visual or text equivalents. Player voice does not attract enemies.

Solo play, checkpoint saves, and host migration are outside the baseline scope. Host departure ends the session.

## Getting started

Clone the repository if you do not already have a local checkout:

```powershell
git clone https://github.com/aayushkcodes/NightWatchHouse.git
cd NightWatchHouse
```

Before implementing a task, read:

1. [Agent and contributor instructions](AGENTS.md)
2. [Revised software requirements specification](docs/specs/SRS_Night_Watch_House_Co-op_Horror_Game_Revised.md)
3. [Architecture and three-developer work scope](docs/architecture/Night_Watch_House_Architecture_and_Team_Scope.md)

### Engine, builds, and tests

The development baseline targets **Unity 6000.3.29f1 (96d2fe17529c)**, Windows x64, URP 17.3.0, Input System 1.20.1 and Test Framework 1.6.0. These are development pins to unblock independent fixture work; the native setup runner must resolve and verify them before a commit is handed off. Netcode for GameObjects over a SteamNetworkingSockets adapter and Steam Voice remain a candidate networking stack.

The first multiplayer prototype must validate Steam invites and cold-launch join, a host-authoritative interaction, reconnect with preserved state, proximity voice and mute, and a repeatable Windows build on two PCs with separate Steam accounts and networks.

See [Unity development baseline](docs/architecture/UnityDevelopmentBaseline.md) for the exact Editor/test convention, shipping scene authority, native setup and verification requirements. After receiving a verified baseline commit, run:

```powershell
& .\scripts\Test-EditMode.ps1 -ProjectPath $PWD.Path
& .\scripts\Build-Windows.ps1 -ProjectPath $PWD.Path
```

The shipping entry is `Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity`. C owns its fixture scene and test assembly; fixture scenes are excluded from the explicit Windows shipping allowlist.

## Repository structure

```text
Assets/NightWatch/
  Bootstrap/       Application startup and shared composition
  Contracts/       Shared IDs, commands, snapshots, and events
  Fixtures/        Fake authority/client data for independent development
  Network/         Steam sessions, replication, roster, and voice
  Simulation/      Run rules, threats, economy, recovery, and diagnostics
  World/           Cottage geometry, interactables, and test scenes
  Presentation/    Controls, HUD, cues, audio, and onboarding
  Content/
    Tuning/        Night, threat, and resource definitions
    Maps/          Map identifiers and measured routes
  Tests/
    EditMode/      Planned contract and simulation tests
    PlayMode/      Planned integration and presentation tests
Packages/          Placeholder for package configuration
ProjectSettings/   Placeholder for editor and project settings
.github/workflows/ Placeholder for CI workflows
docs/
  specs/           Gameplay requirements and acceptance criteria
  architecture/    System design and team ownership
  playtests/       Route measurements and playtest evidence
```

The planned simulation stays independent of Unity and Steam. Networking validates player intents and delivers authoritative state; presentation renders that state. `Bootstrap` composes the layers.

## Team ownership and contribution

| Track | Ownership |
| --- | --- |
| Developer A | Bootstrap, networking, Unity settings, packages, and CI; maintains shared contracts and fixtures with B and C |
| Developer B | Gameplay simulation, tuning data, and simulation tests |
| Developer C | World, presentation, map content, route measurements, and playtest documentation |

- Work on separate branches and use separate test scenes; Developer A maintains the shared bootstrap scene.
- Coordinate shared contract changes with affected owners and update the fixtures together.
- Keep Unity-generated `.meta` files with their assets.
- Agree Git LFS patterns before committing large binary assets; LFS patterns are not configured yet.
- Include the relevant issue, commit, interface changes, and validation results in each pull request or handoff.
- Each developer owns tests for their track. Follow the pinned engine and test commands once recorded by the team.

## Next milestones

1. Validate the Steam networking prototype and pin the engine and package versions.
2. Integrate a two-player slice with one readable Breaker warning, repair, breach, and recovery loop.
3. Validate two- and four-player sessions, latency, reconnect, voice, and measured travel routes.
4. Complete the three-night MVP and evaluate the SRS acceptance criteria with 2-, 3-, and 4-player groups.
5. Expand into v1 systems after the MVP gates pass.

See the [architecture plan](docs/architecture/Night_Watch_House_Architecture_and_Team_Scope.md) for handoffs and the [SRS](docs/specs/SRS_Night_Watch_House_Co-op_Horror_Game_Revised.md) for detailed rules and acceptance criteria.
