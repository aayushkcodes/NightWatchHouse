# SRS: Night Watch House (Co-op Horror Game)

Original: Nov 20, 2026 · @Rishi  
Revision: December 11, 2026 · gameplay clarification and MVP reconciliation

## 1. Introduction

Night Watch House is a first-person online co-op horror game for 2–4 players defending a location by reading anomalies and preparing the threatened areas. The MVP contains three nights; v1 expands the run to seven nights.

### 1.1 Purpose

Provide implementable rules and release-specific acceptance criteria. This is a complete revised copy of the original SRS, not an amendment requiring the original to interpret it.

**Revision status:** The constraints marked Decided in section 11.2 come from the source. Newly specified mechanics are **adopted design defaults for this revision**, not separately approved user decisions. All numeric gameplay values, balance tables and experiential thresholds are **initial tuning targets**, not validated facts. Change them through playtesting while preserving the fairness contracts. Section 11.2 identifies remaining decisions.

### 1.2 Scope

- Steam, native Windows PC, first-person 3D, multiplayer only, 2–4 players.
- MVP: one map, four entry points, three nights, Breaker and Crawler, three anomaly presentations, common player abilities, barricades, traps, flashlight, stash, revives and proximity voice.
- v1: seven nights, specialist characters, scavenging, sanity, additional entities, power systems and additional maps.
- No checkpoint saving or resuming. A temporary dropped player can rejoin the running session.

### 1.3 Definitions

| Term | Meaning |
| --- | --- |
| Run | One uninterrupted multiplayer session: three nights in MVP, seven in v1 |
| Night | Timed defense phase, followed by resolution and dawn |
| Day | v1 timed scavenging phase; MVP uses a supply/preparation phase instead |
| Entry point | A named window, door, vent or cellar hatch with a unique room/location identifier |
| Ambient anomaly | A disturbance that does not itself commit an attack |
| Committed tell | A persistent, inspectable warning associated with a real scheduled threat |
| Breach | A physical entity passes through an entry whose barricade reaches zero |
| Manifestation | A nonphysical entity becomes active in a warned room; does not require a broken barricade |
| Active obligation | An unresolved warning, attack, indoor hazard or manifestation requiring a player response |
| Integrity | Shared house health; zero immediately loses the run |
| Downed | Incapacitated but revivable; distinct from disconnected |
| Stash | Shared basement stock; deposits and withdrawals are atomic and visible |
| Target | Initial value to be tested, not a proven balance value |

## 2. Product overview

The hook is a readable warning-to-response loop: notice an anomaly, identify the entity and threatened location, coordinate, prepare, contain the attack, recover. The warning must supply enough information and time for a feasible response. Fear comes from uncertainty about timing, competing priorities and limited resources; mandatory counters cannot depend on an arbitrary guess.

### 2.1 Tone

Eerie and tense, with systemic scares, positional sounds, blackouts and deceptive entities in v1. No gore. Reference tone: Phasmophobia and Lethal Company. These references do not constitute market or uniqueness claims.

### 2.2 Target players

Friends playing cooperatively in groups of 2–4. Target MVP duration: 25–35 minutes. Target v1 duration: about 90 minutes, with an upper playtest target of 105 minutes including transitions. Validate these separately for new and experienced teams.

### 2.3 Assumptions and constraints

- Solo developer; the original 6–8 week MVP estimate remains provisional and must be re-estimated after the first networked threat-loop prototype.
- One MVP map with two Breaker entries (one window, one door) and two Crawler entries (one vent, one cellar hatch).
- Every supported team size uses the same four entries; pressure and resources scale by roster, not by deleting character requirements.
- Proximity voice is built in. Voice never attracts entities; explicit in-game noises may do so under bounded rules.
- No solo mode, saves or character swapping during a run.
- Additional maps reuse systems but require their own travel-budget validation.

## 3. Game structure

### 3.1 Release-specific phases and progression

**MVP:** ready check → supply/preparation → defense → resolution/dawn → next preparation. There is no scavenging or outside area. Preparation target: 120 seconds; all connected players may ready to end it early. Defense target: 360 seconds each night. Dawn results target: 20 seconds, followed by a ready check that may extend real session duration. The first preparation teaches inventory, location labels, repair and trap placement through safe interactions. Night 1 includes a guided first warning.

Defense ending stops new attacks. Resolve every existing obligation before dawn, with a target maximum 20-second overrun after the defense timer. This bound applies to ordinary defense obligations; the separate v1 boss finale has its own timer. An obligation scheduled too late to meet that bound must be deferred or omitted. Dawn restores player health, revives downed players, restores integrity and all barricades, and resets MVP stock to the next night's allocation. This prevents an early mistake making the prototype's later nights unwinnable.

| MVP night | Content | Warning target | Maximum active obligations | Event count: 2 / 3 / 4 players |
| --- | --- | --- | --- | --- |
| 1 | Breaker; teach inspection and response | 90 s | 1 / 1 / 1 | 2 / 2 / 2 |
| 2 | Breaker + Crawler; teach trap containment | 60 s | 1 / 1 / 1 | 3 / 3 / 3 |
| 3 | Both types; routes and supply pressure | 45 s | 1 / 2 / 2 | 4 / 6 / 8 |

Counts are scheduling targets, not a requirement to force events into an infeasible window. Record skipped events. No boss appears; completing night 3 wins MVP.

**v1:** timed day scavenging → dusk preparation → defense → resolution/dawn → ready check. Day expiring advances to dusk, not directly to defense. Players still outside receive a clear recall warning and return to the house automatically at dusk; no unavoidable outside death. Day target: 120 seconds, dusk: 60 seconds, defense: 480 seconds, dawn: 20 seconds. Night 7 defense target: 600 seconds. This totals about 81 minutes before ready checks, lobby time and bounded resolution overruns. The separate boss finale adds up to 180 seconds, bringing the phase budget to about 84 minutes before those other extensions; measure actual duration against section 2.2.

| v1 night | New content | Progression |
| --- | --- | --- |
| 1 | Breaker | Generous supplies, 90-second warnings |
| 2 | Crawler | Additional threat routes, 60-second warnings |
| 3 | Ghost | Verified ambient decoys; sanity consequences introduced |
| 4 | Mimic | House and barricade damage now persists between nights |
| 5 | Coordinated two-front pressure | Limited fuel and blackouts |
| 6 | Whisperer | Shorter warnings only where action budgets permit |
| 7 | Boss sequence | All unlocked types; no new resource income |

Before night 4, dawn restores integrity and barricades in v1. From night 4, players must repair persistent damage. Dawn still restores player health and revives downed players unless the run has already ended.

### 3.2 Difficulty and response budgets

For each mandatory defense, warning time must be at least:

**detection + verification + communication + travel + item retrieval/deployment + counter channel + safety margin.**

Use the slowest supported character and realistic starting positions. Initial budget example: 4 s detection + 2 s verification + 2 s communication + 10 s travel + 2 s deployment + 6 s repair + 5 s margin = 31 s. A stash trip adds measured retrieval and return time. The example is not a universal guarantee; validate every route and threat configuration.

The original 15-second late-night warning is experimental only: enable it solely for encounters whose complete measured budget fits. Do not shorten warnings automatically to 15 s on night 6. Failure due to a team's earlier explicit resource choice is allowed; failure caused by a physically impossible generated response is not.

Difficulty may increase through event rate, required movement, stock limits and overlapping duties. Change one major pressure lever at a time in early tests. Do not simultaneously shorten every timer and remove recovery supplies without evidence.

## 4. Functional requirements

Release is the first required delivery; later releases retain applicable behavior. Must/Should indicate priority within that release, not an obligation to include v1 content in MVP. Withdrawn requirements remain traceable.

| ID | Area | Requirement | Priority | Release |
| --- | --- | --- | --- | --- |
| FR-01 | Lobby | Create a Steam lobby and invite friends | Must | MVP |
| FR-02 | Lobby | Invite/friend join; 2–4 player start; maximum four | Must | MVP |
| FR-03 | Characters | Pick unique specialist characters in lobby; locked during run | Must | v1 |
| FR-04 | Replay | Public seed entry, sharing and replay UI | Could | Later |
| FR-05 | Solo | Solo mode | Withdrawn | Withdrawn |
| FR-06 | Movement | First-person walk, sprint, crouch and interact | Must | MVP |
| FR-07 | Equipment | Dedicated flashlight with replaceable battery | Must | MVP |
| FR-08 | Inventory | Two stack slots; Scavenger gets three in v1; section 5.4 | Must | MVP / v1 bonus |
| FR-09 | Supplies | Shared basement stash with visible counts | Must | MVP |
| FR-10 | Recovery | Teammate revive with bandage and bounded downed duration | Must | MVP |
| FR-11 | Defense | Barricade health on all four physical entries | Must | MVP |
| FR-12 | Defense | Six-second baseline repair, canceled by movement or damage | Must | MVP |
| FR-13 | Defense | Basic consumable trap in MVP; salt and reusable trap housing in v1 | Must | MVP / v1 extension |
| FR-14 | Power | Fueled generator and blackout/restart rules | Must | v1 |
| FR-15 | Observation | Powered cameras readable by every character | Should | v1 |
| FR-16 | Cycle | Three-night MVP cycle; seven-night v1 cycle per section 3.1 | Must | MVP / v1 extension |
| FR-17 | Cycle | Timed preparation in MVP; timed day then dusk in v1 | Must | MVP / v1 extension |
| FR-18 | Persistence | Integrity and barricade damage carry from night 4 onward | Must | v1 |
| FR-19 | Dawn | Results and explicit next-night supply allocation | Must | MVP |
| FR-20 | Saves | Checkpoint save/resume | Withdrawn | Withdrawn |
| FR-21 | Loss | Lose at zero integrity or all remaining connected players down | Must | MVP |
| FR-22 | Victory | Survive night 3 in MVP; survive night 7 and resolve boss in v1 | Must | MVP / v1 extension |
| FR-23 | Intensity | Toggle cosmetic scares and adjust brightness without removing tells | Should | v1 |
| FR-24 | Accessibility | Key audio cue captions and readable location labels | Must | MVP |
| FR-25 | Maps | Lobby map selection and multiple validated maps | Should | v1 |
| FR-26 | Fairness | Reliable tell/target, action budget and capacity rules | Must | MVP |
| FR-27 | Sanity | Isolation/darkness effects and verifiable personal hallucinations | Must | v1 |
| FR-28 | Communication | Location ping and contextual text calls as voice alternatives | Must | MVP |
| FR-29 | Scavenging | Timed v1 resource collection, return and income floor | Must | v1 |
| FR-30 | Resilience | Rejoin and roster handling in section 8 | Must | MVP |
| FR-31 | Diagnostics | Internal seed/configuration/input-event log for reproduction; no save/resume | Must | MVP |
| FR-32 | Communication | Powered radio communication beyond proximity range | Should | v1 |

## 5. Gameplay systems

### 5.1 Entities and tells

Committed tells remain until resolved or their attack starts. Inspecting a real tell takes 2 seconds, costs nothing and returns the entity category, named target and an urgency band. Inspection does not start or restart its timer. An uninspected tell still has its full original warning interval. Tell presentation must independently indicate location and remain readable without colour or sound alone.

| Entity / release | Committed tell and target | Behavior | Available counter |
| --- | --- | --- | --- |
| Breaker / MVP | Condensation with inward handprints on the exact threatened window or door | Three barricade strikes, 3 s apart, then retreats if no breach; each strike removes one segment | Add segments before attack, repair during recovery gaps; trap contains it after breach |
| Crawler / MVP | An open maintenance cupboard containing a moving scratch trail ending at the named vent/cellar; trail also visible at target | Three strikes, 3 s apart; enters when final segment is lost | Barricade and a charged trap at the target; same baseline interaction rules as Breaker |
| Ghost / v1 | Persistent visible frost in a named room, with optional temperature/audio presentation | Manifests in that room; ignores walls and barricades; pursues only within that room until expelled or 20 s expires | Restore powered room light for 3 continuous seconds, or place an unbroken salt threshold before manifestation |
| Mimic / v1 | Changed family portrait with an inspectable clue naming its spawn room | Appears after warning as one teammate's appearance; no real teammate marker; approaches and attacks at close range | Deliberate reciprocal gesture verifies a real player; a revealed Mimic is repelled by 3 s flashlight exposure or trapped |
| Whisperer / v1 | Overhead footsteps plus ceiling dust in a named upstairs room; inspection confirms no teammate present | Projects an apparent teammate silhouette/whisper from that room; following it into the marked room triggers the hazard | Confirm through communication, avoid the lure, or two players inspect its anchor together for 3 s to end it |

A Crawler's open cupboard is not an arbitrary playable door: the scratch trail resolves the vent/cellar ambiguity. For both MVP entities, physical entry attacks do not directly damage players through intact barricades. Strikes have a readable windup. A player safely beside the entry can complete a six-second repair; attacks cannot interrupt repair by proximity alone.

Ghost flashlight use does not replace powered room light. Salt blocks one Ghost manifestation at that threshold and is then consumed; another room exit does not bypass that protection during that event. If already manifested, placing salt cannot retroactively cancel its initial damage. In-game sound can redirect a Ghost toward a placed noise lure within its target room for 5 s, buying time but not expelling it. Voice has no effect. Noise lures and Ghosts are v1 content.

Whisperer observation and lure detection have equivalent visual cues/captions. It does not force movement, mute voice or punish a player for being unable to hear. Entering its hazard causes one normal player hit, then the event ends; no unavoidable instant death. Staying in voice range helps confirm identity but is not the only counter.

**Mimic contract:** It uses scripted non-player speech or silence; no player recording or voice cloning. A real player can return a requested gesture; a Mimic cannot. Gesture cooldown target: 2 s; range: 8 m with line of sight. It attacks only after a readable 2 s reveal windup. HUD lists real teammate status without through-wall tracking; real teammate world markers appear only after a deliberate verification ping. External voice questions are allowed and useful. Once revealed, the disguise cannot immediately reset. Its exact movement, encounter budget and damage use section 5.5.

### 5.2 Randomization, truth and pressure

MVP has exactly three anomaly presentations: (1) Breaker condensation/handprints, (2) Crawler cupboard/scratch trail, (3) harmless flickering lamp. The first two are committed tells; the third is ambient, never a required attack cue, and inspection identifies it as an electrical disturbance. MVP has no hallucinations or counterfeit committed tells.

In v1, decoys may imitate the initial appearance of a disturbance but cannot pass the guaranteed resource-free inspection as a real committed tell. Teams may spend resources before checking, but checking must be feasible inside the response budget. Decoys never consume the event capacity needed for a mandatory inspection without being counted as obligations themselves.

Randomize eligible target, time and encounter ordering within the release/night configuration. Do not change the meaning of a learned tell between seeds. Avoid immediate repeated attacks on the same target; initial cooldown target: 30 s after resolution.

**Capacity rule:** Count warning, attack and indoor/manifested stages as one continuous obligation until resolved. Time offsets of one second do not bypass the cap. Use MVP caps from section 3.1. For v1, begin at one obligation for two players and two for three/four players; from night 5 permit two for two players and three for four players only after measured feasibility tests. Three-player target remains two. A boss obligation reserves at least one responder and reduces ambient capacity accordingly.

Cap count alone is insufficient: the scheduler must ensure required players, counter items, travel and channel windows do not conflict. Never require one player to perform incompatible channels or cross the map simultaneously. A warning may be delayed or an event skipped to preserve feasibility. Active unresolved hazards continue occupying capacity. Verify recovery opportunities after damage, rather than continuously filling every free slot.

**Seed contract:** Internal reproduction requires seed, build/content version, difficulty, map, roster/character configuration, and the same relevant input/event trace. Seed alone reproduces the initial plan, not identical outcomes after different player actions, disconnects or adaptive deferrals. Public seed UI is Later. Diagnostic logs do not provide a player checkpoint or resume feature.

### 5.3 Sanity — v1 only

Sanity ranges 0–100. Initial targets: darkness drains 1/s; isolation beyond 10 m of any active teammate drains 0.5/s; together in a powered room restores 2/s. Clamp values; downed/disconnected players do not restore others. Hallucinations begin below 30 and cease above 40, avoiding rapid threshold flicker. Medium drain multiplier target: 1.2.

Personal hallucinations may produce sounds or preliminary visual disturbances, never a false verified attack label. A 2-second inspection identifies them as unconfirmed/personal; a second teammate independently sees no committed tell. Cameras show objective conditions, not the viewer's hallucination. Sanity never hides a real committed tell, changes its target, disables movement or removes required interaction prompts. Pings distinguish unverified observations from verified threats.

### 5.4 Inventory, economy and scarcity

Flashlight is dedicated equipment and consumes no inventory slot. Each normal slot holds one resource type stack, not one individual object. Baseline stack caps: 4 planks, 2 charged traps, 2 bandages or 2 spare batteries. Different types cannot share a slot. Scavenger adds one otherwise identical slot in v1. No hidden unlimited pockets. Dropped stacks remain available; every stash transfer displays its amount.

A plank represents a board with fasteners; separate nails are removed as an unnecessary MVP inventory tax. Repair costs one plank per segment. Baseline barricade capacity: 3 segments, starts full. Holding repair for 6 s adds one segment, capped at 3. Consume the plank only on completion; cancellation gives no progress or consumption. Restoring integrity in v1 costs 2 planks and an 8 s channel at a marked structural repair station, restores 10 integrity and cannot exceed 100. It does not rebuild entry segments.

Place a charged MVP trap in 2 s on an entry's indoor socket. It catches one physical entity crossing that socket, consumes the trap and ends that entity's obligation; it does not prevent the breach integrity penalty. Untriggered traps can be recovered in 2 s. MVP has no salt, fuel, nails or noise lure resources. Flashlight battery target: 360 s of active use; spare replacement takes 2 s. Batteries do not drain while switched off.

**MVP nightly stock reset targets:** each night's allocation replaces remaining stash, carried resources and deployed traps. Restore a full flashlight battery at dawn. Show this reset rule before play so players can spend intentionally.

| Players | N1 planks / traps / bandages / batteries | N2 | N3 |
| --- | --- | --- | --- |
| 2 | 8 / 2 / 3 / 2 | 7 / 2 / 3 / 2 | 6 / 2 / 3 / 2 |
| 3 | 10 / 3 / 4 / 3 | 9 / 3 / 4 / 3 | 8 / 3 / 4 / 3 |
| 4 | 12 / 4 / 5 / 4 | 11 / 4 / 5 / 4 | 10 / 4 / 5 / 4 |

These allocations assume initial full barricades and the event table, not arbitrary enemy counts. Tune against successful repairs, wasted repairs, stockouts and travel. Supply scarcity must create choices while retaining a feasible low-waste defense.

**v1 economy:** unspent items persist; no nightly reset. Day scavenging offers a guaranteed accessible minimum plus optional risky surplus; randomness changes surplus locations, not the guaranteed floor. Dawn awards and scavenged items must appear separately in the results ledger. Floors must cover measured essential repair, battery and fuel costs for that night's scheduled pressure for each roster, with optional surplus supporting mistakes. Prototype the ledger before locking numeric v1 allocations. Resource types: planks, charged traps/refill charges, bandages, batteries, salt doses, fuel and noise lures. Stack caps for new types: 2 doses/charges/lures and 1 fuel can per slot.

From night 4, persistent damage is a sink in addition to new damage. If repeated poor play exhausts the recovery budget, loss is allowed, but communicate this before starting defense. Night 7 has no scavenging income, dawn grant or free supply spawn. Show a final-stock warning during night 6 dawn, then provide 180 s final preparation using only carried/stashed stock. Its resource plan must include boss counters; the boss must not demand an item that could become permanently unobtainable without an alternate baseline response.

### 5.5 Damage, breach, containment and recovery

Integrity starts at 100. Each physical breach causes 10 immediate integrity damage, once. The MVP deliberately uses a forgiving integrity budget: even eight breaches in the largest night cannot exhaust a full 100 integrity, and dawn resets it. Ordinary MVP defeat therefore comes primarily from the all-downed condition. Keep the zero-integrity loss boundary for scripted acceptance tests and v1 persistence; do not describe integrity attrition as a reachable normal MVP loss under these initial event counts. Review this prototype choice after playtests before adding pressure. A breached entity remains indoors for at most 20 s, pursues nearby active players and causes normal contact hits; it does not repeatedly drain integrity. A trap ends it immediately; otherwise it exits at timeout. Barricade rebuilding blocks future attacks but does not erase an indoor entity. No further attack is scheduled on an entry with an unresolved indoor obligation. Tell → warning → three-strike attack → retreat or breach → indoor hazard → containment/expiry → repairable resolved state is the MVP lifecycle.

v1 nonphysical events use the same bounded-hazard rule. A Ghost manifesting without its prepared counter causes 10 integrity damage once. A Mimic's successful uncountered reveal and a triggered Whisperer lure each cause one player hit, not additional integrity damage. All v1 encounter damage values remain tuning targets. The boss has its own explicit counter sequence below.

All baseline players have 2 health; one entity hit removes 1. Hit feedback is immediate; grant 3 s immunity after a hit to prevent repeated contact removing both health points instantly. At zero health, player is downed, cannot use items, and can crawl slowly or ping. Carried items remain on that player and may be transferred by a teammate. Downed players cannot block movement or tank an entity.

Revive target: 4 s teammate channel, costs one bandage on successful completion; movement or damage cancels without consuming it. Revive grants 1 health and 5 s immunity. At 45 s downed, automatically relocate that player to the safe recovery area, still incapacitated and revivable; no bleed-out elimination. Enemies cannot enter this area, and it has no view or influence over defenses. This limits rescue obstruction, not the bandage cost. Dawn revives everyone after existing obligations resolve. If all remaining connected players are down at once, immediately lose; no automatic dawn rescue.

A disconnected player is not a healthy survivor preventing team wipe. Section 8 governs technical disconnects separately. Report each integrity loss, down and consumed resource in dawn results. A lost run ends with the causal event and restart option, with no checkpoint continuation.

### 5.6 Power, salt, radio and boss — v1 defaults

Generator powers room lights, cameras and the radio; flashlights remain independent. Initial fuel target: 1 can gives 180 s, capacity 2 cans. Refuel channel: 3 s; restart after blackout: 3 s. A 30 s low-fuel warning is always readable. No mandatory entity response can depend solely on unavailable power: salt handles a Ghost event; baseline flashlight/traps handle Mimic. Camera failure does not hide physical tells.

A salt dose takes 2 s to draw across a marked room threshold, blocks one Ghost manifestation there and is consumed on success. All characters can place it. Reusable v1 trap housings remain after activation; any character resets one in 3 s using one refill charge. Trapper modifies cost/effect as section 6 states. Noise lures take 2 s to place, attract eligible Ghosts for 5 s and are consumed. Only explicit game-generated lure/hammer events affect enemy interest; player voice amplitude is never an AI input.

Radio is a fixed house station pair, not a new inventory item. When powered, interacting with either station lets the user broadcast to the other station; normal proximity listeners hear the message there. It does not expose enemy locations, create aggro or duplicate player speech to Mimics. Provide contextual text transmission at the same stations. A blackout removes this convenience; core threat coordination remains possible through pings, captions and movement.

Boss default: after ambient pressure ends on night 7, three successive marked anchors activate within the house. Each gives a reliable room tell and the section 3.2 response budget. Any player can hold the anchor interaction for 6 s; at least one other active player must keep a temporary finale beam on its visible seal for that same interval. The finale exposes a dedicated hold-to-illuminate interaction to every active player; it uses no battery, inventory item or generator power, grants no supplies and does not refill the normal flashlight. It is available only during the boss finale. One anchor at a time; no specialist, consumable or power requirement. Interrupted attempts retain no channel progress. Missing its window causes 10 integrity damage and restarts that anchor after a 10 s recovery interval; it does not silently advance. Ambient spawns remain stopped. Resolve three anchors before a 180 s finale timer expires to defeat the boss. Validate route budgets and completion feasibility before accepting these timing targets. v1 victory requires both night defense completion and the boss defeat; finale timeout loses the run.

## 6. Characters

MVP uses identical baseline abilities and neutral player appearances/identifiers; specialist selection is deferred. v1 has four unique, lobby-chosen characters locked for the entire run. Every character can inspect all tells, repair, use cameras/radio, revive, place traps/salt and complete boss interactions. No exclusive mandatory role action exists.

| Character | Strength: initial target | Weakness: initial target |
| --- | --- | --- |
| Carpenter | Repair channel 4.5 s; plank stack cap 6 | Movement speed 0.9×; hammering may draw an already active indoor physical entity toward the current repair location |
| Medium | Preliminary genuine tell visible 10 s earlier; normal verification still required | Sanity drain 1.2×; no false verified results |
| Trapper | Trap reset/placement 2 s; trap holds/ends the same eligible hazard reliably; salt blocks two Ghost events per dose | Repair channel 7.5 s |
| Scavenger | Movement 1.1×; three inventory slots | Revive channel 5 s; no exclusive carrying access |

The original Scavenger low-health penalty is replaced with slower reviving so a mobility role does not become disproportionately punishing with only two players. All players keep baseline health. These are revision defaults, pending testing.

### 6.1 Interdependence rules

Roles create efficiency choices, not required slots. All six two-character pairs must remain viable. A team may divide patrol and supply duties or rotate them; staying together restores sanity but costs coverage. No system assumes all four characters are present.

Carpenter noise never spawns a new enemy, shortens a warning, adds a strike, bypasses the active-obligation cap or makes repair itself deal damage. It redirects at most one existing eligible indoor entity with a 10 s redirect cooldown. Safe positioning and teammate containment remain useful.

Scale obligation count, supply demand and schedule to roster; do not compensate for missing roles solely by lowering enemy health. Validate every three-character subset too. Character bonuses are fixed per run; reconnect restores the same character and state.

## 7. Non-functional requirements

All figures below are verification targets. Release applicability is explicit.

| ID | Area | Requirement | Release |
| --- | --- | --- | --- |
| NFR-01 | Performance | Windows 10/11 64-bit Steam app; target 60 fps at 1080p on GTX 1060 / RX 580 class PC, settings recorded | MVP |
| NFR-02 | Networking | Host simulation target 20–30 Hz; validate interactions and tells at up to 150 ms RTT | MVP |
| NFR-03 | Authority | Host owns threats, resources, timers, integrity and outcomes | MVP |
| NFR-04 | Resilience | Same-session reconnect within 60 s with preserved state; section 8 | MVP |
| NFR-05 | Voice | 2–4 player positional proximity voice; no recording or storage | MVP |
| NFR-06 | Security | Validate client actions; invite/friends-only lobby defaults | MVP |
| NFR-07 | Accessibility | Key cue captions, non-colour tell identification and communication alternative; cosmetic intensity option in v1 | MVP / v1 extension |
| NFR-08 | Usability | New team learns repair, inspection, trap and revive through night-1 onboarding | MVP |
| NFR-09 | Maintainability | Threat, night, resource and character parameters in editable external data | MVP |
| NFR-10 | Testability | Reproduce plan and outcomes under section 5.2's seed/configuration/input contract | MVP |
| NFR-11 | Capacity | One host-owned run per lobby, maximum four, no dedicated servers | MVP |

## 8. Technical architecture

One player's game hosts the authoritative run; Steam supports lobby/invite connectivity. Engine remains undecided; Unity is a candidate. Choose implementation details after validating the gameplay slice. No engine-specific implementation is required by this document.

**Session and rejoin defaults:** Start only with 2–4 connected ready players. Keep each departed player's character, health and inventory reserved for 60 s; their body is inactive, nonblocking, untargetable and grants no sanity/support effects. Reserved items cannot be duplicated or transferred until return or timeout. Rejoin restores exactly the reserved state and location at a safe nearby point, without health, battery or item refill.

On a non-host disconnect, pause defense timers, enemy actions and preparation clocks for up to 60 s total per run, visibly labeled as technical grace. This is a shared budget, not a fresh pause for every reconnect. If grace is exhausted and at least two active players remain, continue the current schedule and warn the team; adapt future unscheduled events only. Never erase an active obligation to reward a disconnect. If fewer than two connected players remain, suspend play and show a reconnect countdown; at the disconnected player's original 60 s deadline, end as session interrupted if a second player has not returned. This cannot become a solo-play mode.

When a departed player times out and two or more remain, return reserved inventory to the stash, remove them from the active roster; after timeout neither that player nor a replacement may join the running session. Their character remains unavailable for the rest of the run. Recalculate future events and next-night stock once at timeout, not on every transient disconnect. A returned player never resets timers or produces a supply grant.

**Host departure default:** Ends the session for everyone with an explicit session-ended reason; no host migration in MVP or v1 baseline. This is a newly adopted scope default, pending confirmation, not an engine-dependent promise. No checkpoint is created. Diagnostic records are not playable saves.

## 9. External interfaces

### 9.1 HUD

Show held stack types/counts, dedicated flashlight/battery, named entry labels, night/phase timer, integrity, verified threat target/urgency and teammate connection/downed status. Sanity appears only in v1. Show personal unverified observations distinctly from verified shared threats. Avoid persistent world tracking that automatically exposes a Mimic; section 5.1 governs deliberate identity verification. Dawn reports breach causes, integrity losses, used supplies and next-night income/reset rules.

### 9.2 Controls

| Action | Default |
| --- | --- |
| Move / look | WASD / mouse |
| Sprint / crouch | Shift / Ctrl |
| Interact, inspect, channel repair/revive | E; context label must name action |
| Flashlight | F |
| Drop selected stack | G |
| Select slot | 1 / 2; 3 for v1 Scavenger |
| Push to talk | V; optional mode |
| Location/context ping | Middle mouse |
| Context communication wheel / verification gesture | Q; MVP calls, v1 gesture extension |

Prompts must resolve overlapping interactions without silently repairing when the player intends to revive. Rebinding remains a later interface improvement; do not rely on sound-only instructions.

### 9.3 Audio

Positional knocks, scratches and whispers support localization. Every actionable audio event has an equivalent labeled visual/caption cue; ambient sound cannot override the reliable inspection result. Cosmetic intensity changes preserve threat timing, location information and damage rules.

### 9.4 Voice

Players hear nearby teammates with distance falloff. Voice does not attract entities. Use contextual location calls/pings for teams unable to speak or hear. v1 radio follows section 5.6. External voice chat is allowed; do not assume secrets can be enforced by proximity audio alone.

## 10. Scope and roadmap

| Phase | Included | Explicitly deferred |
| --- | --- | --- |
| MVP | One map/four entries; 2–4 players; three nights; Breaker/Crawler; three defined anomaly presentations; baseline characters; two-slot stack inventory; dedicated flashlight; planks/traps/bandages/batteries; stash; health/revive/integrity; baseline captions/pings; proximity voice; internal reproduction logs; reconnect | Scavenging, sanity, specialist bonuses, generator/cameras/radio, salt/lures, Ghost/Mimic/Whisperer/boss, persistent night damage, multiple maps, intensity UI, public seed UI |
| v1 | Seven-night progression; four specialists; day scavenging; sanity/verified decoys; all listed entities and boss; persistence from night 4; power/cameras/radio; salt/lures; intensity setting; additional maps with lobby selection; Steam release build | Cosmetics, public seed sharing UI, additional content beyond tested budget |
| Later | Cosmetics, public seed entry/sharing UI and further maps; optional rebinding improvement | No automatic commitment to solo, saves or host migration |

The MVP 6–8 week estimate is not a release guarantee. Complete a stable 2-player and 4-player loop before estimating v1.

### 10.1 Build order

1. Steam lobby and movement with two real clients; 2–4 player start rules.
2. Four named entries, inventory/stash, barricade repair and shared state.
3. One reliable Breaker warning-to-breach-to-recovery loop; integrity and MVP loss.
4. Health, revive, containment trap, second entity and complete three-anomaly set.
5. Proximity voice, equivalent captions/pings and onboarding.
6. Three-night stock/schedule, MVP victory, reconnect and reproduction diagnostics.
7. Test release gates; only then add v1 systems in dependency order.

## 11. Risks, open questions and acceptance criteria

### 11.1 Risks

| Risk | Response |
| --- | --- |
| Warning cannot be acted upon | Validate the complete action budget by map, roster and counter |
| Offset events evade fairness | Count overlapping obligations and reserve response capacity |
| Deception makes learning useless | Committed tells remain verifiable; personal hallucinations cannot forge confirmation |
| Two-player pair lacks a required specialist | Baseline access to every required action; test all six pairs |
| Early loss creates unwinnable later prototype | MVP dawn reset; v1 separately tunes persistence and recovery floor |
| Resource logistics replace interesting defense | Define stack rules and measure stash-trip time, downtime and meaningful choices |
| Long run conflicts with no saves | Measure complete phase duration; keep ready checks and explicit one-sitting expectation |
| Downed player waits too long | Rescue relocation and dawn return; measure downtime; no extended bleed-out elimination |
| Host quits | Explicit session-ended behavior; no migration in baseline |
| Solo scope grows | Use release applicability table and a complete three-night MVP gate |
| Unproven differentiation claim | Validate the hook through playtests; no uniqueness assertion in requirements |

### 11.2 Decisions and open questions

**Decided in original source:** first-person; Steam/native Windows; multiplayer only 2–4; several maps eventually with one MVP map; characters selected in lobby and locked in the run; voice does not attract enemies; no checkpoint saving.

**New revision defaults requiring design validation, not separate approved facts:** identical MVP baseline players; three-night MVP win; reliable verification; phase durations; stock reset versus v1 persistence; capped indoor hazards; health/revive/relocation rules; role bonuses; boss anchor sequence; roster/grace handling; host departure ends the session. Numeric values throughout are initial targets.

**Remaining decisions before production lock:**

- Confirm engine; Unity is a candidate, not a settled requirement.
- Confirm countryside cottage setting/layout; validate four entries and slowest-character travel routes.
- Confirm host-departure default and grace-pause UX.
- Tune v1 guaranteed supply floors, optional surplus, warning floors and event capacities using the economy/action-budget ledger.
- Validate role penalties, identity gesture and boss sequence through the v1 prototype before adding further maps.
- Confirm whether fixed radio stations provide enough co-op value to keep them in v1.

### 11.3 Acceptance criteria

Functional gates are required behavior. Quantitative playtest thresholds below are proposed starting gates, to be revised from recorded evidence rather than represented as validated performance.

**MVP functional gates**

1. Two-, three- and four-player invited groups complete nights 1–3 and receive victory; all connected down produces loss with its causal event. A scripted integrity-zero test verifies that separate loss boundary, which normal MVP event counts intentionally cannot reach from full integrity.
2. Every committed physical attack has the correct tell, target, warning and response opportunity. Ambient lamp flicker never confirms a real attack.
3. Complete warning budgets fit tested routes using baseline speed; no generated required response is impossible under the reference low-waste defense plan.
4. Active-obligation caps include warnings and indoor hazards; offsets and deferred events cannot evade capacity. No forced late event exceeds the resolution bound.
5. A breach removes integrity once; indoor hazard expires within its bound or is trapped; repair/cancel/consumption and trap behavior match sections 5.4–5.5.
6. Revives consume exactly one bandage on completion; immunity and relocation work; no downed/disconnected body blocks routes or prevents a valid wipe.
7. Two-slot stack rules and nightly stock reset cannot duplicate resources. Flashlight occupies no slot.
8. Rejoin within 60 s preserves state without refills; fewer than two players cannot continue defense. Host departure ends all clients' sessions clearly.
9. Matching seed/configuration/input trace reproduces planned events, deferrals and outcomes; changing player inputs is not incorrectly claimed to reproduce identical nights.
10. Key cues and location calls remain actionable with voice muted and audio unavailable. No client reports contradictory confirmed targets or resource counts.

**MVP proposed playtest gates**

- Run at least three complete sessions at each team size, with both first-time and returning players represented; record failures rather than excluding them.
- At least 80% of first-time testers correctly identify a verified threat's type/location by the end of night 1 without facilitator explanation.
- In reference response trials, at least 90% of mandatory counters complete with a 5 s margin; any route below this triggers investigation, not an automatic difficulty increase.
- At least 80% of interviewed players can explain their last breach/loss and name a plausible alternative action.
- Median MVP completion time is 25–35 min; record ready-check extensions separately. Median downed downtime below 60 s; investigate any individual exceeding 120 s.
- Record verified/unverified observations, response time, stash trips, wasted resources, stockouts, skipped events, revives and integrity at each dawn. No essential-resource shortfall in the scripted low-waste reference plan for each roster.

**v1 functional gates**

- Every one of six two-character pairs and four three-character subsets can satisfy all required counter/boss actions with no exclusive absent-role dependency.
- Ghost target/counter, Mimic gesture/reveal, Whisperer lure and sanity confirmation obey sections 5.1–5.3, including captions and external-voice use.
- Power loss never removes the only feasible counter. Salt/trap/lure consumption and radio falloff/station behavior are consistent across clients.
- Damage persistence starts at night 4; night 7 grants no income and can be won from a documented viable carried-stock plan. Boss finale has explicit success/failure and feasible route budgets.
- Each added map passes the same warning, overlap, resource and cue-accessibility gates as the MVP map.

**v1 proposed playtest gates**

- At least two full-run trials for each two-character pair before balance sign-off; include observed resource ledger and failure causes. These trials demonstrate feasibility, not statistical proof of equal balance.
- Median complete run near 90 min and 90th-percentile target below 105 min, reporting voluntary ready-check time separately.
- At least 80% of testers correctly distinguish verified warnings from personal/ambient uncertainty after night 3.
- No pair is blocked by a missing ability; investigate large completion-rate or essential-stockout differences between pairs and team sizes before adjusting content volume.
- After the night-7 finale, teams can explain the boss counter and attribute misses to readable actions rather than an unavailable item or impossible simultaneous duty.
