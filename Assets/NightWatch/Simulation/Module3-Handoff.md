# Module 3: single scripted Breaker

This B-local slice implements revised SRS §§3.1, 5.2 and 5.5 on Module 2. It does not
implement, approve or replace A's pending `IRunAuthority`, network IDs or shared fixtures.
Branch: `codex/night-watch-b-03-breaker-slice`, stacked on Module 2.

Load `BreakerRules` from `Content/Tuning/mvp-threats.json` and use the four-argument
`RunAuthority(PhaseRules, ActionRules, int initialPlanks, BreakerRules)` constructor. The
original constructors preserve the Module 1/2 paths. All tuning tick rates must match.
`TryScriptBreaker(target, tick)` admits one forced obligation during defense at `Window`
or `FrontDoor`. It never restarts, including after resolution. Crawler targets are rejected.
No scheduling, inventory, pursuit/contact damage, trap deployment, save or networking is
implemented. The indoor stage is a bounded logical hazard for A/C integration.

## Timing and order

Default 25 Hz fixture: preparation ends at 3000; warning begins at 3000; the **first
strike occurs exactly at warning expiry, 5250**, then 5325 and 5400. Each removes at most
one segment. A surviving barricade after the third strike causes retreat. Reaching zero
causes a single immediate integrity debit of 10 and ends the strike sequence. The indoor
deadline is breach tick +500; rebuilding does not remove it or charge integrity again.
`TryContainBreaker(obligationId, hostValidated, tick)` is an explicit fixture-only signal
for a host-validated containment contact. Wrong IDs, unvalidated, premature, expired and
duplicate signals do nothing. Task 4 must replace this integration seam with validated
trap/contact transactions. It must never accept a client-supplied boolean as authority.

Admission checks, using checked arithmetic, that first strike is strictly before defense
end and last possible strike + full hazard fits by defense end + configured resolution
(at most 20 seconds). It rejects an encounter too late for its whole hazard; it never
shortens an admitted hazard. With defense end 12000 and resolution end 12500, warning at
9600 is the last admissible default start; 9601 and 9750 are rejected. A warning/attack
cannot be started at 12000 or later. Already-started attack strikes may cross into
resolution if configured shorter hazard tuning leaves enough budget.

`Step(tick, RepairWorldFacts)` consumes overdue threat and phase deadlines in chronological
order before applying facts at `tick`. Facts never retroactively prevent earlier strikes.
At the **exact same tick only**, eligible repair completion precedes strike. This is a
**slice-local provisional order**, not production precedence; A/B approval is still
required. Host code must use the facts-bearing step to resolve a collision before invoking
other mutation methods at that same tick, since those methods consume due deadlines.
Hazard expiry precedes a tied dawn entry; existing Module 2 dawn cancellation remains in
effect. `Resolve` rejects an active obligation. Terminal interruption closes it once.

## A handoff

Map authenticated identity to B-local actor slots 1–4 and supply accumulated, tick-matched
eligibility observations using the existing Module 2 fact contract. `TryStartInspection`
uses the same resource-free `ActionChannel`; an actor cannot inspect and repair together.
Inspection takes 50 default ticks with no item cost. Missing/invalidated observations,
release, movement or player damage cancel it. `Step(tick)` without facts cancels both
channel types. Inspection completion at or after attack expiry is canceled; no stale
result is emitted. Rejected IDs are retired separately per action kind; cross-epoch intent
identity/deduplication remains A/Task 4 work.

Only `DrainInspectionResults(authenticatedActor)` exposes category, named target and
urgency. The default provisional urgency boundary is 15 seconds remaining; the two bands
are `Developing` and `Urgent`. Inspection never changes the original attack deadline.
Do not broadcast these results. `DrainThreatEvents()` contains only public warning,
attack-start, strike, breach and end cues. Public sequence numbers are contiguous and
independent of private activity. Array projections/drains allocate only when requested.

`ReadTrace(actor)` is recipient-filtered **internal diagnostic data**, not a network event
stream. It includes public cue facts, repair completions, only that actor's inspection
completion, and dawn entry. Its independent sequence can have gaps after filtering or
ring rollover. The ring retains the latest 128 records; it is deliberately not replay
infrastructure. Normal ticks inspect at most four actors and the one obligation. Starts,
facts construction and result/drain allocations occur outside the ordinary empty tick.

## C cue examples

- Inspection: warning `Window` at 3000; start at 3010; no result at 3059; private
  `Breaker / Window / Developing` at 3060; first strike stays at 5250. Caption/location
  cues must remain usable without color or audio alone.
- Prevention: warning 3000; strike 5250 leaves two segments; start six-second repair at
  5250; strike 5325 leaves one; repair at 5400 restores two, third strike leaves one;
  `Ended / Retreated` at 5400. One plank spent, integrity 100.
- Breach: warning 3000; attack-start/strike 5250; strikes 5325 and 5400; breach at 5400
  leaves zero segments and integrity 90; hazard expires at 5900. Repair at 5550 restores
  one segment but does not clear the hazard. End cue is emitted once.

## Verification and remaining integration

The initial test-first runner failed for the absent slice; typed behavior tests then
produced expected missing-API compile errors before production code was written. The
standalone runner compiles production as C# 9 against .NET Standard 2.1 and runs the full
B NUnit suite. At the first green run all 62 tests passed, including the 14 Breaker cases
and all 48 Module 1/2 cases. The runner also loads tracked threat tuning and exercises its
warning/three-strike/breach/expiry path. This is not a Unity Editor result.

A must still pin/import Unity and packages, conform the adapter to reviewed contracts,
and verify authenticated routing/current host facts. C must exercise the real target IDs,
input/cue/channel cancellation and both cue examples in a Windows hosted build, measure
warning-to-end duration and frame-time behavior on target hardware. Full trap/contact
containment and A/B production ordering approval remain the next integration gates.
