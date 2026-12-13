# Module 6: roster effects, dawn and three-night progression

Base: Module 5, `e6c9d07`; branch `codex/night-watch-b-06-roster-and-dawn`.
Only B's simulation, tuning and simulation tests change. This is an opt-in pure C#
MVP lifecycle, not A's shared `IRunAuthority`, session transport or a playable save.
Earlier constructors retain their single-night behavior and all 121 prior tests.

## Composition and ownership

Load `DawnRules.Load(Stream)` from `Content/Tuning/mvp-dawn.json`, then use:

```csharp
new RunAuthority(phases, actions, breakerRules, stockRules, recoveryRules,
    dawnRules, players, night);
```

MVP tuning requires exactly three nights. Production starts at night 1; the explicit
night argument remains a trusted fixture/configuration seam, not checkpoint resume.
A owns authentication, actor identity, epochs, monotonic real time, each original
60-second lease deadline, the one shared technical-grace budget, and whether a return
at a deadline is timely. B never creates a timer or fresh grace budget. No scheduler,
Crawler, shared protocol adaptation, geometry, movement or presentation was added.

## Ordered roster input and freezing

`ApplyRoster(RosterDecision, logicalTick)` consumes a positive strictly increasing
A decision sequence. `Reserve`, `Resume`, `Expire` carry the stable initial actor slot
and positive reservation ID. Each new reservation for one actor needs a larger ID;
resume/expiry must match that actor's current reserved ID. Replayed/older decisions,
duplicate transitions, stale lease expiry and any return after expiry cannot mutate.
Rejected gameplay transitions retire the decision sequence. Syntax/actor validation
happens before clock advancement. A retains/map-orders its accepted host events into
this namespace and records them for future replay integration.

`SafeReturnPoint(Location, X, Y, Z)` is a finite, host-validated safe nearby placement
supplied at reserve. `ReadRoster(authenticatedActor)` preserves it across the lease;
A must apply it to the real body exactly once on accepted resume. The detached view
is recipient-private, including its stock-overhang value; do not broadcast it.
B retains health, downed/safe-recovery flags, inventory, flashlight charge and switch
state while reserved. Channels by/targeting the departed actor cancel without spend.
The disconnected body cannot act, take contact damage, rescue/support others, drain
its light or relocate. Existing obligation IDs/deadlines remain intact.

A sends `TechnicalPause` and `TechnicalResume` from its shared-budget policy. Below
two connected players B also suspends immediately, even after a resume decision.
All channels cancel on either kind of suspension; their logical IDs remain retired.
Held input must be re-observed and a new channel started after play resumes. While
suspended, A pumps roster decisions at the unchanged logical tick. Any attempt to
advance that tick throws `InvalidOperationException` before gameplay mutation;
same-tick gameplay actions reject. This is an adapter contract, not conversion of
wall time into simulation time. A can expire leases, resume actors or end the session
without advancing a frozen gameplay clock. TechnicalResume does not override the
minimum roster and no resume resets a threat or grants supplies.

Due threat/relocation deadlines preceding a roster call's logical tick run first.
A roster call before a same-tick phase step defers that final phase boundary; if the
step ran first, that phase already entered. Connected-only wipe is checked immediately
on connectivity change and beats automatic suspension, preserving Module 5 precedence.
Zero connected players is suspension, not a vacuous gameplay wipe. Expiry with fewer
than two connected players ends once as `Interrupted`, reason `InsufficientRoster`.
A can instead submit `Interrupted`/`HostExited` with its explicit nonempty reason; it
is retained in `TerminalResult.Reason`. First terminal result wins. There is no host
migration. The old `SetRecoveryConnected` fixture API throws on this lifecycle so it
cannot bypass leases, stable slots or expiry.

Expiry returns carried stock once and permanently expires that initial slot. Slots
never compact: actor 4 stays actor 4 if actor 2 expires. `EligiblePlayers` includes
connected and reserved slots, excludes expired ones; `ConnectedPlayers` is separate.
`RosterRevision` increases once per accepted expiry for future schedule admission.
Active obligations are never removed or rescheduled by a roster reduction. A still
owns the real deadline and B's forced Breaker seam is not future-event scheduling.

## Dawn and pending reservation policy

Dawn restores live integrity and all four barricades, revives/restores connected
players, clears their immunity/downed/relocation markers, empties their carried slots,
refills and switches off their dedicated lights, and clears every drop and trap.
`DawnResult.Integrity` remains outgoing integrity for results; `State.Integrity` is
restored integrity. After the 20-second tuned dawn, nights 1/2 enter Ready with the
next night number. A validated ready count must equal connected players, not reserved
allocation slots. Night 3 dawn completion emits one `Victory` terminal result.

**Pending-owner ruling (requires A/B agreement before protocol adoption):** SRS exact
reserved-state restoration conflicts with replacing every inventory at dawn. Preserve
reserved health, equipment and inventory exactly. Debit their held resource counts
from the next allocation before granting its stash, flooring the stash at zero. Fund
multiple reservations in stable actor-slot order. `ReadRoster(actor).UnfundedStock`
shows reserved excess over the allocation. On expiry return only the funded portion;
retire its unfunded excess. On resume the exact held stock vests to that player, so
clear the old reservation's funding tags before later inventory use/new leases. A
subsequent pending-allocation rebalance still debits held returned stock but cannot
reattach expiry debt to a connected player. This costs exact total-allocation equality
when a returning reservation has overhang; it preserves the SRS no-refill/exact-return
contract and cannot mint that excess merely by expiring an absent player.

For example, four reserved planks against two next-night planks leaves stash zero,
reserved four, unfunded two. Expiry yields stash two; resume yields exactly four held
and stash zero. Depositing those returned four is a normal player choice, and a later
empty reservation expiry cannot subtract the old two-plank debt from shared stock.

The pending allocation includes unexpired leases and excludes expired slots. An expiry
before dawn returns outgoing items and the dawn reset overwrites that old stock. An
expiry during Dawn or the next Ready recomputes the still-pending allocation against
the reduced eligible roster, subtracting all retained carried stock. Initial Ready
is not reallocated. The allocation locks on Preparation entry: later expiry returns
funded current stock once and changes only future schedule inputs/next dawn allocation.
Thus expiry just before/after dawn or during next Ready cannot add outgoing stock on
top of an already-reset allocation. DawnResult.AllocationPlayers is the historical
roster at dawn entry; after later expiry read current public stock and eligible count.
After night 3 there is no incoming stock allocation.

Neither dawn nor Ready resets actor action IDs, decision/lease sequences, public cue
or diagnostic sequences, drop IDs, or obligation IDs. The one scripted Breaker state
resets for the next night; its lifetime obligation ID increases, so prior-night contacts
cannot damage players or consume a trap for a new obligation at the same socket.

## Validation and remaining gates

Typed tests first failed compilation on missing roster APIs. An API-only scaffold then
produced 13 intended assertion failures, previous 121 passing, zero errors/warnings.
After first green, review regressions were observed RED before fixes for outgoing dawn
integrity, connected readiness, stale funding after return, implicit suspension channel
cancellation, next-Ready allocation and funding reattachment after another expiry.
Latest standalone C# 9/.NET Standard 2.1 compile/NUnitLite suite: **146/146**, zero
failures/errors/warnings. Coverage includes successful return, duplicate/stale expiry,
active-threat preservation, staggered host grace decisions, minimum/zero roster,
connected-only wipe, explicit interruption/host exit reasons, both dawn call orders,
actual reserve overhang, full live dawn restoration, three-night victory, lifetime
action/drop/obligation IDs, and private safe return state.

Runtime scans remain bounded by four actor slots/four resource types and one existing
Breaker; no wall-clock reads, elapsed-tick loops or per-tick allocations were added.
Dawn/expiry allocate replacement inventories and snapshots allocate on read. No target
hardware frame-time measurements, Unity Editor import/tests, Steam or Windows packaged
playtest were performed. The project has no pinned ProjectVersion/manifest yet.
A/C still need protocol/fixture agreement on this pending-owner reservation policy,
ordered lease/grace pumping at frozen ticks, exact deadline/phase collisions, safe body
placement, inventory privacy and next-stock HUD updates. Then validate invited 2/3/4
player runs, host quit and 150 ms RTT on the pinned Unity/Windows stack. Scheduler,
Crawler, complete replay diagnostics and downed-teammate inventory transfer remain
separate pending work; this does not claim full MVP acceptance.
