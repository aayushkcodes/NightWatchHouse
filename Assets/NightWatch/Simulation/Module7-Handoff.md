# Module 7: Crawler, ambient lamp and fair threat admission

Base: Module 6 `347dbf6`; branch `codex/night-watch-b-07-threat-scheduling`.
Only B-owned simulation, tuning and simulation tests change. The reducer remains a
B-local pure C# seam, pending A's real `IRunAuthority` adapter and C's measured map.
All 146 existing cases remain green. No network, world geometry, map asset or
presentation changes are included.

## Composition and host workflow

Load `ThreatSchedulerRules.Load(Stream)` from `Content/Tuning/mvp-scheduling.json`.
Keep the existing `BreakerRules` as common physical strike/breach/inspection tuning.
Use the new constructor:

```csharp
new RunAuthority(phases, actions, breakerRules, stockRules, recoveryRules,
    dawnRules, schedulerRules, routeLedger, seed, players, night);
```

Earlier constructors retain their single forced Breaker behavior. With scheduling
enabled, use `ReadThreats()` for the detached plural view; `ReadBreaker()` remains
the legacy fixture view. `TryScriptBreaker` on the new constructor goes through
admission, so it cannot bypass night counts, routes or budgets.

A must process ordered roster decisions/contacts and the facts-bearing `Step` for
the current tick before `TryScheduleThreat(tick)`. The scheduling pump refuses to
advance the logical clock, preventing it from stealing a tied repair-before-strike
completion. Step does not automatically schedule events. The pump is opt-in and
selects an eligible entry and next attempt 30–45 seconds later using fixed SplitMix64.
No attempt is made while suspended, outside defense, before the next attempt or
after the admitted count target. Missed host pump ticks use their actual arrival
tick; they never backdate a warning or reserve future player actions retroactively.
`TryAdmitThreat(category, target, tick)` is the explicit trusted test/content seam;
it can advance time like the legacy forced-encounter API. Normal adapters should
also call it after facts if using an authored candidate plan.

Ruling: seeded targets/time plus adaptive admission, rather than forcing every
target event, preserves the SRS fairness contract. An attempted event can defer;
the next pump tries a fresh eligible candidate. This can yield fewer events than
the 2/3/4–8 targets, particularly under conservative route/resource reservations.
Record `DrainScheduleDecisions()` in host diagnostics. It includes a sequence,
actual tick, category/entry, admitted ID, responder, response budget, roster revision
and explicit denial reason. Full trace/header replay remains Module 8.

## Physical obligations and private inspection

Crawler unlocks on night 2 and targets only Vent/CellarHatch. It shares three strikes
3 seconds apart, one 10-integrity breach debit, at most 20 seconds indoors and exact
socket containment with Breaker. The host supplies actual collision facts; no path,
pursuit or collision is fabricated by this reducer. Each admitted obligation has a
run-lifetime ID and independent warning/strike/hazard state. Earliest deadline wins;
equal physical deadlines use admitted order. All repairs at a facts tick finish
before tied strikes, preserving B's provisional ordering. An attack starts strictly
before defense ends and its entire worst-case sequence must finish by resolution
end. `Resolve` considers every active obligation. Terminal ends each live obligation
once; next night clears encounter history but keeps lifetime IDs and sequences.

Trap and player contact APIs resolve exactly the supplied live obligation ID and
entry; duplicate trap contact cannot consume twice or end another obligation.
Player hits retain existing immunity, connected/downed and safe-recovery rules.
Reserved/expired actors cannot contact or fund new schedules. Active obligations
survive roster reduction and keep their reservations until their own resolution.

Inspection binds the selected obligation ID, so one attack/containment does not
cancel another tell's inspection. Completion remains free, takes two seconds and
does not move its warning deadline. Results are drained only for the authenticated
recipient, with category, named target and urgency; existing private trace routing
continues to apply.

For a lamp, C/A must first supply a trusted real world observation through
`TryPublishLampTell(actualLampAnchor, reachAnchor, tick)`. The unique string is the
actual lamp anchor; the entry enum is only a B-local reach-facts bridge, not a claim
that the lamp is an entry or attack target. This is never accepted from a client.
`TryStartLampInspection(actor, actionId, actualLampAnchor, tick, facts)` requires the
matching published tell. A replacement cancels old channels; dawn/terminal clears
the tell. `ReadLampAnchor()` gives the current public observation. Completion names
`ElectricalDisturbance`, retains `LampAnchor`, and uses obligation ID zero. It emits
no threat, takes no capacity or resources and creates no hazard. A real committed
tell at the mapped reach anchor takes precedence over lamp inspection. Presentation
and actual lamp anchor/reach validation remain A/C integration work.

## Route evidence and supply policy

`RouteLedger` is an immutable detached input with map version, route version,
provenance and one bound full 40-hex build SHA. Rows explicitly bridge a stable actor
slot plus worst-supported `StartClass` to B's entry and C's separate `TargetSocket`.
Each row supplies route ticks, stash round-trip ticks, blocked flag, sample count,
build SHA and a channel/obstruction group. Duplicate actor/entry or mixed-build
rows are rejected. Missing rows, blocked/unapproved rows and zero samples defer.
The adapter must verify that this ledger belongs to the active map/build and that
each selected start class bounds the actor's actual supported starting positions;
metadata does not prove geometry or measurement approval.

Bridge A's `MapRouteRow.RouteSeconds` and `StashRoundTripSeconds` using ceiling at
the authority tick rate. Preserve C's actual socket ID and observation/build
provenance; mark obstructed or unapproved routes blocked. A safe integration must
never replace missing measurements with the SRS illustrative 10-second travel.
No C measurement is available on this branch. Every row in the test fixture is
explicitly synthetic (250 route ticks, 100 stash ticks, three fictional samples,
fixture SHA/anchor names). These prove arithmetic and failure policy only. C03
timed routes on C's real anchors/build remain a release gate.

Budget = detection + resource-free inspection + communication + measured travel +
stash round-trip + required trap deployment + **each** required six-second repair
+ at least five seconds safety. A damaged entry reserves enough planks for its
missing segments plus one response repair. A full entry still reserves a response
repair. Crawler additionally reserves a charged trap unless its socket already has
one. Required counter stacks must fit the responder's two existing slots without
assuming free inventory rearrangement or dropping/depositing unrelated items.

Ruling: reserve feasibility, not economy ownership. Admission never spends or
locks items; explicit player stock choices after a warning may invalidate the plan.
Available counters include only stash and the selected connected responder's own
carried items. Other actors' carried, reserved/disconnected stock and drops are not
assumed retrievable. Subtract all active counter reservations conservatively from
this pool; this can double-constrain private carried items across responders, but
cannot oversubscribe supply. Exact per-source resource escrow is deferred. A
responder already using any channel, already assigned an active obligation, or
sharing another active route channel group cannot take a second obligation. The
entire warning/attack/indoor lifetime occupies capacity and reservations, then a
30-second target cooldown begins. These intentionally conservative rules can skip
otherwise solvable teamwork and recovery opportunities; test actual play pacing
before loosening them.

## Validation and remaining gates

Typed tests first failed on missing APIs. An API-only scaffold then produced ten
intended assertion failures, all prior 146 passing, zero errors/warnings. First
implementation passed 156/156. Further observed RED→GREEN regressions cover usable
inventory, published lamp anchors/replacement, current-tick scheduling order and
the damaged-target multi-repair response budget. Latest standalone C# 9 / .NET
Standard 2.1 NUnitLite run: **169/169**, zero compiler/test warnings or errors.
The scratch runner also loads tracked scheduling JSON and verifies all nine
night/roster warning, cap and event mappings. A 200-seed sweep compares independent
authorities, admitted counts and every full warning; seed-zero target/time is pinned.
Additional coverage includes both Crawler entries, one-second channel overlap,
cap scaling, route absence/blockage/zero samples, private results, exact and false
trap contacts, contact immunity, expiry preservation, terminal cleanup, lifetime
IDs, full late-boundary resolution and tied repair/strike handling.

Steady clock scans at most eight nightly records and four actor slots. Admission
does bounded row/resource checks, with no wall-clock reads or elapsed-tick loops.
Normal scheduling attempts allocate only candidate/admission records; empty scans
do not allocate. Snapshot reads/diagnostic drains allocate detached arrays. No
Unity import/EditMode, target-device frame-time measurement, Steam networking or
Windows packaged playtest was performed; no pinned editor/packages exist here.
Next: A/C approve bridge and pump ordering, supply C03 measured routes, apply actual
lamp anchors/collision/pursuit/presentation, then playtest invited 2/3/4-player runs
including grace/expiry, response recognition, recovery gaps, 150 ms RTT and frame
time. Module 8 still owns complete replay and MVP session acceptance. Nothing here
claims integrated map feasibility or completed MVP acceptance.
