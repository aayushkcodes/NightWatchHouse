# Night Watch House — Game Architecture and Three-Developer Scope

**Source:** `SRS_Night_Watch_House_Co-op_Horror_Game_Revised.md`, revised December 11, 2026. This plan uses three developers. The SRS's original solo staffing estimate does not apply.

Gameplay timings and balance figures below are initial tuning targets. Confirm the engine, cottage layout, host-exit behavior and technical-grace presentation in the first playable build. Confirm v1 role penalties, supply floors, radio value and finale feasibility before locking v1 content.

## 1. Release scope

**MVP.** A first-person, invite-only Steam game for 2–4 players on Windows 10/11 x64. One cottage has four named entrances: window and front door for Breaker, vent and cellar hatch for Crawler. The team plays three nights with preparation, defense, resolution and dawn. Players inspect threats, repair barricades, place traps, use a shared stash and flashlight, and revive teammates. Proximity voice, captions, location pings and contextual calls are part of MVP, along with same-session reconnect and internal diagnostic replay.

**v1.** Expand to seven nights, four optional specialist abilities, day scavenging, sanity, Ghost/Mimic/Whisperer, powered lights/cameras/radio, persistent damage from night 4, and the night-7 finale. Additional maps need their own route and accessibility validation. Keep solo play and checkpoint saving outside the design. Public seed sharing remains a later feature.

## 2. Game architecture

**Engine candidate.** Unity 6.3 LTS, C#, URP and Input System. Prototype Netcode for GameObjects over a SteamNetworkingSockets adapter, plus Steam Voice capture/codec and game-owned positional playback. Confirm the stack on two Windows PCs with separate Steam accounts and networks before pinning the editor and package versions. The spike must show Steam invite and cold-launch join, one host-authoritative interaction, a reconnect with preserved state, near/far voice and mute, and a repeatable Windows build. Test established play up to 150 ms RTT. Use the project's Steam App ID before package acceptance. [Unity Netcode](https://github.com/Unity-Technologies/com.unity.netcode.gameobjects) · [Steam lobbies](https://partner.steamgames.com/doc/features/multiplayer/matchmaking) · [Steam networking](https://partner.steamgames.com/doc/api/ISteamNetworkingSockets) · [Steam Voice](https://partner.steamgames.com/doc/features/voice)

| Layer | Responsibility |
| --- | --- |
| **Session and networking** | Steam lobby/invite, authenticated player identity, host movement and interaction validation, command ordering, snapshots, voice and reconnect. The original game host owns the run even if Steam changes its lobby owner. |
| **Simulation** | Engine-independent, fixed-step C# for phases, threat scheduling, counter windows, inventory, stash, integrity, damage, recovery and result. Use a provisional 25 Hz host tick inside the SRS's 20–30 Hz target. Reconnect leases use monotonic real time. |
| **World and presentation** | Cottage scene, controller input and camera, interactable anchors, HUD, audio, captions, prompts and tutorial. Views read snapshots and cue events. They send player intents through the session adapter. |
| **Content** | Editable definitions for nights, threats, stock, map IDs and route timings. Runtime state lives in the simulation. An approved content version and per-map route table travel with each build. |

### Shared interface, agreed before the first integration

| Interface | Producer and consumer |
| --- | --- |
| `PlayerId`, `LocationId`, `ObligationId` | A maintains the contract. C supplies stable map IDs and display labels. B uses the same IDs in commands, schedule and outcomes. Initial anchors are `Window`, `FrontDoor`, `Vent`, `CellarHatch`, `BasementStash` and `SafeRecovery`. Give each entry its own trap socket. |
| `CommandEnvelope(Version, RunId, Epoch, Sequence, Action, Target, Args)` | C emits intent through A. A binds the sender to the connected Steam identity and forwards an ordered, validated `AcceptedIntent` to B. A and B agree the range, line-of-sight, movement, cancellation and duplicate rules. |
| `IRunAuthority` | B supplies `Enqueue(AcceptedIntent)`, `ApplyRoster(RosterEvent)`, `Step(simulationTick, WorldFacts)`, `ReadSnapshot(PlayerId)` and `DrainEvents()`. A calls it on the host. `WorldFacts` includes validated pose, reach and contacts. |
| `RunSnapshot` and `RunEvent` | B produces phase/deadline, integrity, roster, entries, stash and threat status. A delivers versioned, monotonic snapshots and ordered cue events. Each recipient gets their own inventory, battery and private results. C renders this state and does not maintain independent gameplay timers. |
| `IRunClient` and fixtures | A exposes snapshot reads, action sends and event subscription to C. A tests with a fake authority, B with scripted intents and clocks, and C with a fixture client. |
| `MapRouteRow` | C publishes start class, target socket, route and stash round-trip times, obstruction, sample count and build SHA. B uses approved route data when admitting events. |

Gameplay mutations go through ordered, deduplicated commands with host validation. Join and reconnect use a full snapshot. Route poses and voice separately from game mutations. The game's voice path uses a transient buffer and spatial falloff with mute and push-to-talk. Voice is never written to gameplay diagnostics or fed into threat logic.

### Rules the architecture must preserve

- **Threat fairness.** Breaker handprints indicate the exact window or door. Crawler scratch trails lead to the named vent or cellar hatch. The flickering lamp is harmless and verifies as electrical disturbance. A real tell can be inspected free in 2 seconds and reports category, target and urgency. Warning time always includes detection, verification, communication, measured travel, retrieval/deployment, action and safety margin. Inspection never resets the attack timer.
- **Scheduling.** One obligation occupies capacity from warning through attack and indoor resolution. The scheduler checks overlapping responders, required supplies and channel windows as well as the count. Use the SRS warning targets of 90/60/45 seconds and night targets of 2/3/4–8 events by roster. Night 3 allows one active obligation for two players and two for three or four. Defer or skip events when required, and log the reason. Stop launching attacks at defense end and budget up to 20 seconds to resolve an existing obligation.
- **Defense and recovery.** Barricades start with three segments. Physical entities strike three times, 3 seconds apart. A completed 6-second repair consumes one plank for one segment. A breach costs 10 integrity once, followed by a hazard of up to 20 seconds. A deployed trap can end the hazard and consumes once. Each player has two health, with hit immunity, a 4-second one-bandage revive and recovery relocation at 45 seconds downed. Repair and revive cancellations preserve supplies. MVP dawn restores health, integrity and entries and replaces inventory, stash and deployed stock with the next allocation. Both zero integrity and all connected players down cause loss. Night 3 completion wins.
- **Inventory.** Two stack slots, with caps of four planks or two traps, bandages or batteries per stack. The flashlight occupies its own equipment slot. Stash transfers, trap triggers, revive spends and timeout returns are atomic. Use the full roster-by-night stock table in SRS §5.4 as tuning data.
- **Reconnect.** Preserve each player's health, inventory, flashlight state and safe return position for 60 seconds. Use one shared technical grace budget of up to 60 seconds per run. Below two connected players, suspend play through the applicable deadline and end as interrupted if the roster remains too small. At timeout return stock once, remove that roster slot, preserve unresolved threats and adapt only future scheduling and next stock. Rejoining grants no extra items. Host exit ends the session with a clear reason.
- **Diagnostics.** Capture seed, build/content versions, map, difficulty, roster and ordered relevant input/host events. Replaying those inputs should reproduce outcomes and deferrals. Use recorded host world facts for contact outcomes that depend on engine physics.

## 3. Work scope for three developers

### Developer A — Steam, networking, player replication and builds

**Owns:** `Network/`, `Bootstrap/`, network tests, package registration, global Unity settings and CI. Maintains `Contracts/` and shared fixtures through review by the affected owners.

1. **Prototype and bootstrap.** Create the Windows Steam harness. Verify friends-only lobby, invite/cold-launch join, start at 2–4 ready players, reject a fifth, and package a clean build. Pin the candidate stack after the spike passes. Use fake run state while B builds the simulation.
2. **Connect authoritative play.** Implement identity, ready roster, host-validated movement and action ingress, reliable state mutations, snapshots, events and client pose interpolation. Hand C a fixture-compatible client. Pass duplicate-command, stale-connection and stash/target consistency tests under latency.
3. **Implement reconnect and voice.** Handle reservation and shared pause clocks, timeout and host departure. Integrate Steam voice capture/transport/decode, and provide C with playback and mute/PTT hooks. Test two staggered drops against one grace budget, successful return just before 60 seconds, expiry at the boundary, suspension below two and abrupt host quit.
4. **Own Windows integration.** Keep clean-import, EditMode/PlayMode and Windows build checks running. Stage the packaged invite/voice/latency playtests. For v1, add unique locked specialist selection, approved map selection and release packaging.

**First handoff:** Network harness, host/client types and a packaged two-account Steam invite build. **MVP done when:** 2/3/4-player invited sessions, voice, 150 ms interaction/tell checks, reconnect and host exit pass on packaged builds.

### Developer B — Gameplay simulation, rules, economy and diagnostics

**Owns:** `Simulation/`, gameplay tuning data and simulation tests.

1. **Build the run state.** Implement phase progression, logical clock, ready transition, integrity, win/loss and dawn results. Start from fixed clocks, fake player positions and A's contract. Pull the SRS's 120-second preparation, 360-second defense, and 20-second dawn targets into editable data.
2. **Build player actions and transactions.** Implement stack/inventory/flashlight, stash and drops, repair, trap deploy/recovery, health, revives and safe relocation. Test competing withdrawals of the last item, cancellation with no spend, exact-once consumption, and dawn stock replacement without duplication.
3. **Build the threat loop.** Implement Breaker first, then Crawler and ambient lamp. Add ordered warning/attack/hazard state, route/supply/overlap reservations, cooldown, skipped-event reasons and replay. Use C's real route measurements by the integrated slice. Test one-second-offset overlap, same-tick repair/strike, late breach resolution, harmless ambient inspection and replay equality.
4. **Expand after MVP.** Add seven-night rules, specialists, scavenging floors, sanity/power and v1 entities, then boss and persistence. Verify viable required counters for six two-character pairs and four three-character subsets, including a finale with no fuel or supplies.

**First handoff:** A tested single-Breaker simulation using real contract shapes. **MVP done when:** Required actions, all stock/health transitions, all three nights, generated schedule fairness and deterministic diagnostic replay pass independent tests and integrated play.

### Developer C — Cottage, controls, HUD, cues and playtest

**Owns:** `World/`, `Presentation/`, `Content/Maps/`, presentation tests and route/playtest evidence.

1. **Block out the cottage.** Build the four named entries, trap sockets, downstairs stash, safe recovery and simple spawn/routes. Use fixture state to work immediately. Measure travel from realistic starts, including a stash round trip, and retest after dressing or changing layout. Hand B the measured ledger.
2. **Build the player experience.** Set up WASD/mouse, Shift/Ctrl, E interaction, F flashlight, G drop, 1/2 selection, V PTT, middle mouse ping and Q context wheel. Build HUD for phase, threat, integrity, inventory, stash, lighting and teammate/downed/reconnect status. Make overlapping repair/revive paths explicitly selectable. Render the real tell at its named location and keep lamp cues unverified as attacks. Test the same loop without audio using visual cues, captions and text calls.
3. **Teach and validate the loop.** Add safe practice and a guided first-night warning. Keep the first live Crawler on night 2, with trap and revive practice available in night 1. Add dawn causes, stock and next-night results. Lead playtests with A facilitating network setup and B analyzing rule/tuning telemetry.
4. **Expand after MVP.** Add specialist UI, sanity and v1 cue equivalence, generator/camera/radio cues, the boss anchor/beam presentation and additional validated map manifests.

**First handoff:** A playable greybox, route ledger and fixture-driven warning/HUD demo. **MVP done when:** All four paths are actionable with sound off, onboarding and results are complete, and measured route and playtest evidence covers 2/3/4-player runs.

## 4. Parallel work and integration

| When | Team checkpoint |
| --- | --- |
| **Kickoff** | All three verify clone, branch push and draft PR access. Agree file ownership, protocol/fixtures and entry naming in one small PR. Confirm Steam accounts, tester devices, app access and Windows build tools. Recruit a fourth tester for capacity. Set up Git LFS for agreed large binaries and commit Unity `.meta` files with their assets. |
| **First working session** | A starts the Steam harness, B writes rule tests from fixed clocks and C blocks out routes against fixtures. Use separate branches and separate test scenes. A maintains the shared bootstrap scene. Contract PRs include affected owners and updated fixtures. |
| **First playable** | Integrate a two-player Steam invite followed by one readable Breaker warning, a repair/strike, and a breach with containment or expiry. Test with both participants in real Windows builds. |
| **Stable slice** | Run the same loop at two and four players. Add latency checks, reconnect, voice and route evidence. Estimate the remaining MVP from this working slice. |
| **MVP acceptance** | Apply the SRS §11.3 functional gates. Run at least three complete invited sessions at each roster size, including new and returning players. Check a 25–35 minute median, 80% first-time threat recognition, and a 5-second margin in 90% of reference responses. Record stockouts/skips, downtime, muted-cue results, and performance against 60 fps at 1080p on GTX 1060/RX 580 class hardware. |
| **v1 order** | Progression/roster/economy → Ghost/sanity/power/salt → Mimic and Whisperer → finale → further maps. Verify the six pairs and four triples, at least two full trials per pair, and route budgets for every map. |

For cross-track work, keep the issue, PR, commit SHA, interface change and test result together in GitHub. Use the existing shared ChatGPT project for one chat per owner and link those exact records when handing off to another person's agent. Shared project chats support branching. [OpenAI Projects](https://help.openai.com/en/articles/10169521-projects-in-chatgpt)

## 5. Proposed game folder structure

```text
NightWatchHouse/
├── AGENTS.md                          # Ownership, test commands and agent handoffs
├── README.md                          # Getting started and building
├── .gitignore                         # Unity caches, local secrets and test output
├── .gitattributes                     # Agreed LFS patterns and text handling
├── .github/
│   └── workflows/                     # A: build and test checks
├── Assets/
│   └── NightWatch/
│       ├── Bootstrap/                  # A: app startup, dependency wiring, shared scenes
│       ├── Contracts/                  # A maintains with B/C: IDs, intents, state, events
│       ├── Fixtures/                   # A maintains with B/C: fake authority and client data
│       ├── Network/                    # A: session and replication assembly
│       │   ├── Steam/                  # Lobby, invites, connection and SDK adapter
│       │   ├── Replication/            # Authority bridge, snapshots and player movement
│       │   ├── Roster/                 # Ready state, reconnect and disconnect
│       │   └── Voice/                  # Capture, network delivery and decode
│       ├── Simulation/                # B: pure C# assembly
│       │   ├── Run/                    # Phases, roster rules, dawn and outcomes
│       │   ├── Threats/                # Scheduling, tells, attacks and hazards
│       │   ├── Interactions/           # Shared channel rules and cancellation
│       │   ├── Economy/                # Inventory, stash, supplies and transactions
│       │   ├── Recovery/               # Health, damage, downed state and revive
│       │   └── Diagnostics/            # Ordered trace, seed and replay
│       ├── World/                      # C: scene geometry, bindings and world prefabs
│       │   ├── Cottage/
│       │   ├── Interactables/
│       │   └── TestScenes/
│       ├── Presentation/               # C: player-facing assembly and assets
│       │   ├── Player/                 # Input actions, camera and prompts
│       │   ├── HUD/                    # Run state, panels and accessibility
│       │   ├── Cues/                   # Tell visuals, captions, pings and contextual calls
│       │   ├── Audio/                  # SFX, positional playback, mixer and voice UI
│       │   └── Onboarding/             # Safe practice, guided tell and results
│       ├── Content/
│       │   ├── Tuning/                 # B: nights, threats, economy and character settings
│       │   └── Maps/                   # C: stable anchors, display labels, route tables
│       └── Tests/
│           ├── EditMode/               # Contract and simulation suites
│           └── PlayMode/               # Network, scene, presentation and integration suites
├── Packages/                          # A: tracked manifest and lockfile
├── ProjectSettings/                   # A: tracked editor version and global settings
└── docs/
    ├── specs/                         # Revised SRS and approved changes
    ├── architecture/                  # This plan and the approved engine decision
    └── playtests/                     # C: route evidence, test builds and findings
```

Create folders as the work lands. Use separate Unity assemblies for `Contracts`, `Simulation`, `Network` and `Presentation`. Only `Bootstrap` composes all layers. Keep engine object references in the world or adapter layers and keep the simulation independent of Unity and Steam. Put v1 features under their existing owner when work starts.
