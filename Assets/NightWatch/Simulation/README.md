# Module 1: provisional B-local phase reducer

Current health/rescue integration and loss ordering are documented in
[Module 5 handoff](Module5-Handoff.md). Module 5 opts into health alongside Module 4's
inventory authority; it retains the single-night boundary and defers roster/dawn lifecycle.

For the current single-Breaker extension, integration APIs and cue examples, see
[Module 3 handoff](Module3-Handoff.md). Earlier module descriptions below document their
original scope; Module 3 connects the obligation lifecycle to the phase reducer.

This is pure C# gameplay logic for one night, not an implementation of Developer A's
`IRunAuthority`. No shared contract types, player IDs, transport, Steam or Unity objects are
defined here. Developer A's draft contracts do not yet specify the ready/start handoff.

`PhaseRules.Load(Stream)` reads `Content/Tuning/mvp-nights.json` once; the caller owns the
stream. Timings use whole seconds converted to integer logical ticks. Version and positive
values are required; resolution is capped at 20 seconds. Load failures propagate to the
caller before a run is created. At 25 Hz the provisional targets are 3000 preparation,
9000 defense, up to 500 resolution and 500 dawn ticks. The starting integrity is 100.

`RunAuthority` is a B-local fixture seam owned by one host thread:

- `TryStartReadyRoster` accepts an already validated count of 2–4 players. It does not
  identify players, validate membership or collect readiness.
- `TryEndPreparation` consumes an already validated all-connected-ready signal. Otherwise
  preparation reaches its configured deadline. The defense deadline starts at the actual
  preparation exit tick.
- `Step` accepts nonnegative monotonic logical ticks. Duplicate ticks have no repeated
  effects; skipped ticks catch up using scheduled boundaries. Start checks that the entire
  maximum night duration fits before mutating state. It reads no real-time clock.
- `Resolve` signals that resolution is clear. This module contains no threats, so reaching
  the resolution cap also enters dawn. Tasks 3/7 must connect obligation completion and
  admission so an unresolved obligation cannot be silently discarded at this boundary.
- `ApplyIntegrityLoss` and `Interrupt` are fixture mutation seams. They are not player
  commands. Positive integrity loss clamps at zero and latches one terminal result.
- `State` is an immutable value projection. Dawn results contain the outgoing integrity,
  tick and content version. Terminal results latch once. Draining transfers pending values
  to the caller; it does not persist or replay them.

At dawn end this single-night seam emits `NightCompleted` and becomes terminal. That is a
module boundary, not an MVP victory: Task 6 owns the three-night cycle, ready check after
dawn, health/integrity/entry reset and stock replacement. Tasks 4/5/6 own inventory,
all-downed loss, roster changes, grace and interruption reasons. This module does not
establish their same-tick precedence. No checkpoint saving or networking is present.

The EditMode tests exercise a 100-tick start offset, exact/adjacent deadlines, 2/3/4-player
start and rejected roster counts, early preparation readiness, skipped/duplicate/backwards
ticks, overflow, loaded custom timing, damage and terminal immutability. The JSON fixtures
are explicit test inputs, not a copy of an approved cross-team contract.

Unity import, the pinned Editor/Test Framework suite and A's adapter integration remain
required. The standalone NUnit runner verifies these C# rules only. No frame-based code
runs here: ordinary ticks are constant-time without allocations; phase changes queue at
most one dawn and one terminal value, and draining returns arrays on demand.

## Module 2: provisional B-local barricade repair

This module implements revised SRS §§5.4–5.5 and architecture §2 defense rules on the
Module 1 authority. It does not approve or implement A's draft contract. The constructor
`RunAuthority(PhaseRules, ActionRules, int initialPlanks)` opts into repairs. The original
phase-only constructor stays available. `ActionRules.Load(Stream)` loads
`Content/Tuning/mvp-actions.json` once: six seconds at 25 Hz is 150 ticks. Action and phase
tick rates must match. Failed loading/configuration happens before the run is created.

`EntryId` names the four B-local entry anchors. They start at three segments and cannot
exceed three or fall below zero. `ReadEntry` returns a value projection.
`TryRemoveEntrySegment` is a fixture debit for damage, not a threat/strike implementation.
`Planks` is an explicit shared fixture pool, not player inventory or the basement stash.
Task 4 must connect the transaction to the approved inventory owner; no starting stock
table, withdrawal, carry cap or reconnect identity is introduced here.

The lifecycle is `None → Running → Completed/Canceled`. `TryStartRepair` takes a B-local
actor slot 1–4, a positive action ID, target, logical tick and current host observations.
Each actor's IDs must increase for the lifetime of this authority, including after rejected
starts. Repeating an ID cannot restart or spend again. Only one channel per actor may run;
a newer start while running is rejected and its ID is retired. `TryCancelRepair` must name
the exact running ID, so an old cancel cannot affect a newer channel. These are local
lifecycle guards, not the Task 4 cross-epoch accepted-command deduplication contract.

`Step(tick, RepairWorldFacts)` rechecks current eligibility before any completion. Facts
must match the tick exactly and contain at most one observation per actor. A missing actor,
changed target, lost reach, released interaction, movement or player damage cancels the
channel before spending, including at the exact completion tick. Canceled elapsed progress
is zero; a fresh ID starts a full new duration. For skipped ticks the host must report any
interruption since the previous observation, even if the player returned to the same pose
or pressed interaction again. Final pose alone is insufficient. Reach includes the future
adapter's range/line-of-sight validation; this pure simulation does not infer world geometry.

Completion rechecks stock and capacity together, spends exactly one plank and restores
exactly one segment in a single host-thread transaction. Competing due channels are visited
in their accepted start-call order, and later contenders cancel if the first filled the
entry or spent the final plank. This is a deterministic B-local repair policy only.
Repair/strike, roster, grace, loss and dawn ordering across owners remains unapproved and
belongs to its later task/contract checkpoint. Inspection and revive may reuse the internal
resource-free `ActionChannel` lifecycle; their gameplay rules are not implemented here.

Repairs are allowed during preparation, defense and resolution. Entering dawn or terminal
immediately cancels them without spending; jumping over the repair deadline into those
phases also cancels. The legacy public `Step(tick)` cancels running repairs because it has
no fresh facts. Existing phase/integrity fixture methods advance the clock internally
without that missing-facts cancellation: nonlethal house damage is not player damage.
Only the facts-bearing step completes repairs. Backward ticks, mismatched facts and
completion overflow throw before clock, channel or identity mutation.

Normal ticks iterate at most four actor slots, allocate no simulation objects, and read no
wall clock. Observation batches are immutable defensive copies built outside the tick;
starts allocate one small channel. Tests cover timing, four interruption causes at the
deadline, fresh restart, replay/stale cancellation, competition, stock/capacity, all four
anchors, invalid facts/ticks, tuning, and phase/integrity integration. Unity import and the
team's pinned EditMode runner, host input/physics integration, latency and target hardware
frame-time checks remain required. No save, scene, network or progression changes occur.
