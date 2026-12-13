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
