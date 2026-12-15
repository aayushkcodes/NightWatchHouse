# C02 cottage layout and map handoff

Open `Assets/NightWatch/World/Cottage/Cottage.unity` in Unity `6000.3.29f1`. The C02 greybox is a Developer C scene. The map manifest is `Assets/NightWatch/Content/Maps/CottageMap.asset`, and the shared entry prefab is `Assets/NightWatch/World/Interactables/EntryAnchor.prefab`.

| ID | Display label | Trap socket ID | Layout use |
| --- | --- | --- | --- |
| `FrontDoor` | Front Door | `FrontDoorTrapSocket` | Ground-floor defense entry |
| `Window` | Window | `WindowTrapSocket` | Ground-floor defense entry with a direct and an alternate approach |
| `Vent` | Vent | `VentTrapSocket` | Utility-area defense entry |
| `CellarHatch` | Cellar Hatch | `CellarHatchTrapSocket` | Basement defense entry |
| `BasementStash` | Basement Stash | — | Basement supply anchor |
| `SafeRecovery` | Safe Recovery | — | Basement recovery anchor beyond the dogleg |

Each of the four defense entries has a separate indoor trap socket and a reachable work position. The stash and recovery IDs identify locations without adding to the four defense entries. A and B can use these canonical identifiers when connecting their contracts.

## Layout verification

In the pinned Unity editor, run `CCottageLayoutTests` from the PlayMode Test Runner. The tests load the cottage independently of the shipping scene list. They check the exact entry and socket identities, clearance to entries and the stash, access to recovery and that the cottage shell blocks recovery sightlines. The sightline checks include visible control rays from defense approaches. Movement uses a 1.8 m tall, 0.32 m radius probe sampled at intervals no greater than 0.15 m. The straight stair proxy drops 3 m over a 6.6 m run. The disabled Editor-only observation camera and the `Routes` waypoints provide starting views for manual checks.

The two PlayMode layout cases passed after clearing the stair landing and moving the cellar-hatch repair stand away from its solid trap socket. Local XML evidence is in `TestResults/C02-layout-occlusion/playmode.xml`.

A scripted standing-eye camera walk sampled 12 approach and stand paths and saved 45 views after reopening the greybox. I checked the four entry labels, the stash and recovery at their intended positions. Reducing sign size and moving the stash sign onto the back wall resolved cropping. The shared depth-tested cottage material keeps labels legible while masking signs behind walls. The camera path and frames are in `TestResults/C02-camera-occlusion/`. This camera run supplements the physics probe and leaves controller feel and real-player timing for C03.

## Integration still pending

- C03 will measure travel and response margins with the approved movement profile and realistic roster conditions. A geometry-clear route does not establish warning-budget feasibility, teammate passing or a measured stash detour.
- B owns the rule that denies enemies access to Safe Recovery. C02 checks ally access and occlusion. The enemy exclusion and defense-interaction restrictions still need integrated rule tests.
- A owns production scene composition and build registration. Use the greybox as a local C scene until those owners integrate it.

## Cottage redesign verification

This section covers the local redesign of the existing scene on `codex/developer-c-cottage-redesign`, starting from C02 `4cd5390`. Open the scene in Unity `6000.3.29f1`.

| Level | Circulation and rooms |
| --- | --- |
| Ground | Front hallway → Living Room → Kitchen/Dining → front hallway. Laundry has its own rear hall doorway beside the basement stair entrance. The Front Door, Window and Vent retain their original positions, interaction stands, labels and sockets. The Window remains approachable from the front hall and through the kitchen. |
| Upstairs | An independent 1.62 m wide front stair climbs 3 m over a 5.25 m run. The upper landing connects both bedrooms, the full bathroom, the compact WC and the utility nook. An offset partition blocks the direct sightline from the landing into the nook. |
| Attic | A 1.64 m wide rear stair climbs 3 m over a 5.3 m run. The route turns beyond the guarded opening and returns along the roof ridge to storage. The 35° main gable, projecting cross-gable, dormer and chimney follow the roof reference. |
| Basement | The original Lower Landing, Cellar Hatch, stash and Safe Recovery dogleg are preserved. A new quarter-turn stair reaches the same foot at (13.70, −3.00, 8.60). The ground opening shrank from 22.44 to 11.43 m². |

Kitchen Pantry, Bathroom Cabinet and Attic Crate are passive markers with reachable approaches. The basement stash remains the source for MVP supply allocation. The upstairs utility nook provides cover through its geometry.

The protected comparison against C02 covers 210 serialized records, including all four defense entries, the original basement hierarchy, stash and recovery waypoints. The prefab, map manifest and scene GUID retain their original values. Unity tests check sampled capsule clearance, guards, stair headroom, occupied landing passage, recovery sightlines and the attic supply approaches. These checks and camera captures provide geometric evidence. Actual controller traversal, four-player traffic and measured response timing remain C03 playtest work.

Local evidence lives in `TestResults/CottageRedesign/`. The `final-views/` folder contains top and oblique images for every floor, a southwest roof view and the camera manifest. Use Unity's PlayMode Test Runner to run `CCottageLayoutTests` and run the full EditMode suite on the pinned editor.

The final run with baseline project settings passed all 6 PlayMode and 34 EditMode tests with zero failures or skips. See verified-playmode.xml and verified-editmode.xml in the local evidence directory.

## Timber interior and asymmetric exterior

The dressing pass uses the approved recently lived-in timber palette. It puts 24 furniture or fixture pieces and 51 smaller props in 11 above-grade room collections. The ground hall loop, both Window approaches, stairs, stash approaches and all defense work areas retain their tested geometry. A shallow dryer panel fits the baseline laundry footprint without covering the existing Clue Cupboard or changing its protected records.

The exterior adds a two-story bay below the front cross-gable, an offset porch canopy, and a west lean-to. Painted siding and matching roof materials tie those volumes to the main house. The exterior review renders include a temporary grade plane for context. The scene has no new outdoor traversal or gameplay targets.

Validation against f1fdb83 compared 325 serialized records, including the basement, entries, routes, supply markers and recovery viewpoints. Zero records changed. The scene GUID, shared entry prefab and map manifest match the baseline. Dressing roots add no gameplay colliders, rigidbodies, behaviours or triggers. The play tests now reach the other Window stand along the full alternate route while either stand is occupied. Unity 6000.3.29f1 passed 9 PlayMode and 34 EditMode cases with zero failures or skips in the isolated snapshot. The promoted files match that candidate by SHA-256. XML, logs and standing/overview captures are under TestResults/CottageDressing. The snapshots prove sampled layout clearance and readability. Actual controller and four-player timings remain C03.

The final exterior test uses temporary copies of the actual dressing meshes to check all eight repair/trap stand positions and their label sightlines. See verified-playmode.xml and verified-editmode.xml for the final 9/9 and 34/34 results.
