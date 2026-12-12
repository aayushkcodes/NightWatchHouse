# C02 Cottage Blockout Brief

Proposed room graph for the first Unity greybox. Use the actual controller to size the rooms and test the approaches once A’s baseline is available. See the [C01 sightline and route cases](c01-fixture-preflight.md) and the [revised SRS](../specs/SRS_Night_Watch_House_Co-op_Horror_Game_Revised.md).

```text
Ground
  Front Entry [FrontDoor] ---- Central Hall ---- Sitting Room [Window]
         |                          |                       |
         +----- Side Passage -------+----- Utility Hall ----+
                                         [Vent, clue cupboard]
                                                   |
                                              Main Stair
                                                   |
Basement                                      Lower Landing
                                  +----------------+----------------+
                           Supply Room        Cellar Corridor    Bent Passage
                         [BasementStash]       [CellarHatch]     [SafeRecovery]
```

The ground-floor loop gives players a way around a live teammate holding an interaction beside a doorway. The single stair is a known bottleneck. Check whether two players can pass on the stair and landing with the approved controller before deciding whether the basement needs a second route. Use two staggered corners at the recovery approach as a starting geometry. Verify that allies can reach a downed teammate and no player inside recovery can see or influence defenses. B owns enemy exclusion behavior.

| Stable ID | First greybox placement and check |
| --- | --- |
| `FrontDoor` | Front Entry off Central Hall. From the hall, handprints and location label identify this door even if the window is visible. Reserve a repair standing position and a distinct indoor trap socket. |
| `Window` | Sitting Room, visible from its entrance. Keep a usable approach through Utility Hall if the direct doorway is occupied. Reserve a repair position and distinct indoor trap socket. |
| `Vent` | Utility Hall. Give the cupboard clue a readable trail to the vent, with a second cue at the vent itself. Keep the repair position and distinct indoor trap socket clear of the stair approach. |
| `CellarHatch` | End of Cellar Corridor. When the cupboard clue targets the hatch, the trail must lead past the stair threshold and resolve at the hatch label. Reserve a repair position and distinct indoor trap socket. |
| `BasementStash` | Supply Room off Lower Landing. The stash transaction position sits clear of the stair exit. Measure queues and retrieval with a teammate already at the stash. |
| `SafeRecovery` | Behind the bent basement passage. Give an ally a reachable revive position and verify that there is no sightline to any defended entry, including from the boundary and crouched viewpoints. |

## First Unity blockout pass

1. Lay out the halls and stairs in primitive geometry, then add the six named anchors. Use [the route worksheet](c03-route-trials-template.csv) to pick repeatable spawn, far-side, stair and entry starts.
2. Walk from plausible starts to all four repair and trap positions, direct and via the stash. Repeat with one live teammate blocking the direct approach. Check that collision and camera height leave prompts reachable; report any dead end or unpassable stair.
3. Walk the prep tutorial path in this order: inventory and stash, entry labels, repair, trap placement, then guided warning. Reserve a safe revive practice position near the tutorial route. Confirm the path with a first-time player before dressing.
4. Repeat the [C01 sightline cases](c01-fixture-preflight.md#reference-sightline-cases-for-the-blockout) with audio off and low light. Keep the harmless lamp legible as an electrical disturbance. Give every action cue a readable label or caption.
5. Record observed route splits with the A-approved movement profile and pass the ledger to B. Rerun after geometry, collider, controller or lighting changes that affect travel or detection.

This brief records a candidate topology. Room dimensions, route timings and response feasibility remain unmeasured.

## Route worksheet instructions

Copy the starter rows for each measured roster of 2, 3 and 4 as applicable. Keep both rows of a parallel trial together. Record all movement legs, including movement to and from the stash, in `travel_s`. Record the stash transaction or queue time in `stash_retrieval_s`. Count each interval once. Use zero for a measured inapplicable step and a blank for a step nobody measured. Calculate `margin_s` as `warning_s` minus the observed detection, verification, communication, travel, stash retrieval, deployment and counter times. The SRS reference target is at least 5 seconds of margin in at least 90% of mandatory counters. Investigate all trials below 5 seconds. For rescue trials without a warning budget, record access time and leave the warning and margin blank.
