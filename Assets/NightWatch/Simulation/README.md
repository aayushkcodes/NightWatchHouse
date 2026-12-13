# Module 1: provisional B-local phase reducer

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
