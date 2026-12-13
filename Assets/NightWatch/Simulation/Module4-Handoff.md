# Module 4: inventory and stock transactions

B-owned pure C# implementation of revised SRS §§5.4–5.5, with the logical reconnect
identity boundary from §8. Branch `codex/night-watch-b-04-inventory-and-transactions`
is stacked on Module 3 (`d3b9905`). This is an opt-in host seam, not A's pending shared
`IRunAuthority`/snapshot contracts or a network transport implementation.

Load `StockRules.Load(Stream)` from `Content/Tuning/mvp-stock.json` and construct:

```csharp
new RunAuthority(phases, actions, breakerRules, stockRules, players, night);
```

All four tick rates must agree. `players` is 2–4 and `night` is 1–3; the ready roster
must match that selected allocation. The checked-in table contains all nine SRS rows.
The initial distribution is an explicit integration assumption: all allocated resources
start in the basement stash, carried stacks start empty, and every player has a full,
switched-off flashlight. The SRS specifies totals but no automatic carried distribution.
Older constructors retain Module 1–3 fixture behavior and their synthetic plank pool.
For this constructor repairs consume only the acting player's carried planks; `Planks`
remains the legacy fixture-pool property, not a total-stock or inventory view.

## Host input and identity

A binds authenticated identity to the same B-local actor slot across connections.
`EconomyCommand` carries actor, positive logical operation ID, epoch, action, resource,
amount, selected slot (0/1), entry and numbered drop. Unused fields still have valid
values. `TryEconomy(command, tick, facts)` retires the logical ID after syntax, actor,
facts-batch tick and clock-overflow preflight, including gameplay/fact rejection.

For this opt-in authority, repair starts, inspection starts and economy commands share
one strictly increasing logical ID sequence per actor/run. Duplicate or older IDs cannot
mutate again, even if the payload, action kind or connection epoch changes. A must retain
this sequence or map its approved connection ordering into it. A validates the current
epoch before calling B; B does not infer connection validity from a larger epoch, reset
identity on reconnect, or grant items on a new epoch. Cancellation of a repair/inspection
references the original channel ID and cannot cancel a different channel.

`EconomyActorFacts(command, eligible)` is a verified host observation, never a client
boolean. Eligibility means that actor is active and authorized, with the required reach,
line of sight and held action and no movement/damage interruption. Match the complete
immutable command payload, including epoch, type and amount. Stash actions require the
real basement anchor, traps the exact entry socket, and pickup the exact numbered drop.
A/C own geometry, positions and range checks. For dropped stacks, A/C must associate the
host-validated world placement with B's returned public drop ID. This module owns stock
and IDs, not physics objects or their transform lifecycle.

Call `Step(tick, repairFacts, economyFacts)` with fresh, matching tick batches. Missing
actor facts, invalid eligibility or a changed command cancel that actor's channel without
spend or progress. The host must accumulate interruptions when skipping ticks; a final
pose cannot prove a continuous held action. `Step(tick)` cancels all action channels;
`Step(tick, repairFacts)` also cancels economic channels because it has no fresh facts.
Mutations run on one host thread and follow A's accepted command order.

## Transactions and channels

There are exactly two resource stacks, capped by checked-in tuning at four planks or two
traps/bandages/batteries each. A different resource cannot share an occupied slot; two
stacks of the same type are permitted. The flashlight consumes no stack slot.

Withdraw/deposit use an explicit amount and selected slot and either change both sides
or neither. There is no partial fulfillment: ordered competing withdrawals of a final
item produce one winner. Drop removes the whole selected stack (amount must match),
assigns a monotonic ID and retains its type/count. Pickup transfers that entire numbered
stack into the selected slot; unavailable drops/full or incompatible stacks change
nothing. Empty slots can take any valid type. Every public transfer amount is visible
through the resulting stash/drop counts and the recipient's private stack counts.

Trap deployment, untriggered recovery and spare-battery replacement use the existing
`ActionChannel` for 50 default ticks (2 seconds). Completion rechecks stock and socket
before either mutation. Deployment moves one charged carried trap onto that socket;
recovery moves it back into the selected stack. Competing completions resolve in accepted
host-start order. A contact that consumes the socket while recovery runs cancels recovery
without granting an item. Repairs, inspections and economic channels exclude one another
per actor; inventory transactions/toggle are also rejected during a running channel.

`TryTrapContact(obligationId, target, hostValidated, tick)` is exclusively A's verified
host-physics callback for the entity actually crossing that exact indoor socket at that
logical tick. It requires the active indoor Breaker, matching obligation and target, and
a charged deployed trap. It removes the charged socket and ends the obligation exactly
once. It does not refund the earlier breach integrity debit. Wrong target/ID, unvalidated,
premature, duplicate or expired contact preserves the trap. On the Module 4 constructor,
legacy `TryContainBreaker` always rejects, so it cannot bypass charged trap stock.

All elapsed deadlines run before a contact, including tied hazard expiry. The combined
facts step retains Module 3's provisional repair-before-exact-tick-strike order, completes
economic channels after repair/inspection, then resolves the exact-tick strike. Supply
the facts step before same-tick contacts; a recovery that already completed wins over a
later contact in host call order. These are B-local integration semantics requiring A/B
production-order agreement. They do not claim a shared protocol decision.

## Flashlight and snapshots

A full battery supplies 9000 switched-on logical ticks (360 seconds). Switching off
preserves charge; depletion switches it off and rejects switching on until replacement.
Replacement consumes one spare only on completion and fills the dedicated equipment
battery, preserving its current switch state. A running flashlight drains during the
replacement channel. There is no free refill on a new epoch. The clock drains during
preparation/defense/resolution and stops at dawn/terminal; it does not read wall time.
A must freeze the logical game clock during technical grace/suspension.

`ReadPublicEconomy()` contains only stash counts, four entry-indexed charged sockets and
numbered public stacks. Its arrays are detached copies. `ReadEconomy(authenticatedActor)`
contains only that recipient's two stack values, flashlight and economic channel; no
other recipient's inventory/light is present. A must derive the recipient actor from the
connection and must not broadcast this view. Public IDs have no private actor ownership.
Existing inspection results and diagnostic traces retain Module 3's recipient filtering.

## Verification and remaining gates

Typed tests first produced missing-API compile failures; a temporary API-only scaffold
then produced assertion RED: 24 new failures, previous 62 passing, zero errors. The
scaffold was removed. First implementation passed 86/86. Review-edge fixtures then
observed six assertion failures for mismatched fact payload/epoch, inconsistent allocation
roster and outside-roster actors advancing the clock; those are now fixed. The latest
standalone C# 9/.NET Standard 2.1 compile and NUnitLite run passed 97/97 with no warnings.
The runner also independently loads the checked-in stock JSON and checks all nine rows,
stack caps and durations. This is not a Unity Editor, Steam or packaged Windows test.

Ordinary ticks inspect fixed four-actor/channel arrays and the existing single Breaker;
no elapsed-time iteration or per-tick allocations were added. Drop lookup is linear in
live dropped stacks, bounded by this fixed allocation; snapshots allocate only on read.
A/C must still validate socket reach/crossing, dropped-object placement/despawn, UI transfer
amounts, channel release/movement/damage, flashlight presentation and recipient routing
in an imported Unity build, then measure frame time under expected load and 150 ms RTT.

No save, health/revive, Crawler/scheduler, roster reservation/timeout, grace pump or dawn
replacement was added. Task 6 must atomically replace outgoing carried/stash/deployed/drop
stock and refill equipment and coordinate expiry without double returns. This module's
single-night dawn freezes existing stock; it does not claim the MVP dawn lifecycle is
complete. Full economy/contact replay records remain Task 8 work.
