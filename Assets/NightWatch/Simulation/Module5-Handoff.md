# Module 5: health, rescue and gameplay loss

Base: Module 4, `9dda4c8`. This extends only B's pure C# authority, tuning and EditMode
tests. No shared contract, Unity scene, roster lease, save or networking code changed.

## Host integration

Load `RecoveryRules.Load(Stream)` from `Content/Tuning/mvp-recovery.json` and opt in with
`RunAuthority(PhaseRules, ActionRules, BreakerRules, StockRules, RecoveryRules, players, night)`.
Tick rates must match. Initial players have two health. Earlier constructors retain their
previous behavior, including their integrity/dawn tie. This is still a single-night B-local
fixture, not `IRunAuthority` or a complete MVP run.

`TryPlayerContact(actor, obligationId, EntryId, hostValidated, tick)` is a host collision
seam. A must authenticate the actor and validate the actual contact against that exact live
indoor obligation/socket, pose and tick. A client must never supply the validation boolean.
Wrong obligation/socket, expired hazard, immunity, disconnection and an already downed body
cannot take damage. One accepted hit removes one health and grants 75 ticks of immunity;
the next hit at exactly the deadline is eligible. Actual damage cancels that actor's repair,
inspection, item and revive channels. An immune/rejected contact does not cancel them.

At zero health the dedicated light switches off, channels cancel and every item action is
blocked. Inventory is preserved in place. `ReadHealth(actor)` returns health, connection,
downed timestamp, immunity deadline and safe recovery state as detached values. Movement,
crawl/ping input, body nonblocking/untargetable physics and the safe area's exclusion from
defenses belong to A/C. The simulation does not implement world movement.

Start a rescue with `TryStartRevive(actor, logicalId, epoch, targetActor, tick, RecoveryWorldFacts)`.
A derives authenticated actor/epoch, uses the same lifetime logical action namespace as
economy/repair/inspection and validates teammate reach/line of sight, hold, movement and
damage. Facts bind the complete actor/ID/epoch/target identity. Call
`Step(tick, RepairWorldFacts, EconomyWorldFacts, RecoveryWorldFacts)` to revalidate and complete;
steps without recovery facts cancel pending rescues. Skipped observations must include all
interruptions since the previous facts batch. A final pose cannot prove uninterrupted work.
`TryCancelRevive(actor, logicalId, tick)` cancels only that running identity.

The four-second channel needs a bandage in the rescuer's actual two-slot inventory. It
rechecks both connected actors, the downed target, facts and stock before one atomic spend.
Accepted start-call order decides contention: one rescue restores one health, grants 125
ticks of immunity and spends one bandage; other contenders cancel without spending. Shared
actor busy state prevents simultaneous item/repair/inspection/rescue use. Rejected starts
also retire their identity, including across epochs.

`DrainRecoveryEvents()` yields ordered `Hit`, `Downed`, `Revived`, `Relocated` records with
sequence, tick, actor, rescuer, resulting health and causal obligation where applicable.
At 1125 ticks downed, a connected player gets exactly one `Relocated` event with
`Destination == "SafeRecovery"`; A must actually relocate the body and C must render it.
They remain downed and need the same paid rescue. Relocation cancels rescues targeting the
old location. Fresh host reach facts allow a new rescue at SafeRecovery. Revive clears the
downed-location marker, without issuing another movement event; A still enforces the safe
area from the actual pose. These event buffers are not diagnostic replay or persistent saves.

## Provisional B-local ordering

Ruling: keep all ordering inside B until A/B/C agree the real pump. Scheduled relocations,
threat deadlines and phase boundaries are merged by tick during catch-up; relocation wins
an exact tie and cancels old-position rescues. A skipped tick cannot delay a 45-second cue
to its arrival tick or emit one after dawn/terminal. Connected downed players are checked
immediately on hit or connectivity input, before any same-tick phase completion. Zero
integrity has the same priority on the recovery-enabled authority. Earlier chronological
boundaries win; neither loss retroactively overrides an already entered dawn.

Ruling: A must feed authoritative player contacts before the facts-bearing completion step
at the same tick. Contacts process due threat deadlines first, so expiry cannot hit and an
integrity-ending breach wins before contact. Existing repair-before-strike completion
ordering remains in place. Between otherwise tied host mutations, accepted call order is
the B-local order. The first terminal cause latches; later hits, loss or time cannot emit
another result. `TerminalResult.CauseActor` and `CauseObligationId` identify a wipe's final
contact; a breach loss names its obligation. Fixture integrity loss has no actor/obligation.
These rules need pump/fixture agreement before shared contract adoption.

`SetRecoveryConnected(actor, bool, tick)` exists only to distinguish disconnected from downed
in fixtures. Connected downed players count toward a wipe; disconnected players neither
prevent it nor participate in contact/rescue/items. With zero connected players no gameplay
wipe is emitted: session interruption belongs to Module 6. Disconnection cancels affected
channels without spending. Reconnection preserves health/items and grants no refill. A
disconnected downed body's relocation is postponed until reconnect; this is a fixture policy,
not an implemented lease/grace system. A connected-only wipe takes precedence over starting
technical grace; Module 6 must preserve this immediate SRS loss while implementing suspension.

## Evidence and remaining work

Typed tests first failed compilation on the missing recovery seam. A temporary API-only
scaffold then produced 16 assertion failures, all prior 97 cases passing, zero errors.
The scaffold was removed. The first implementation passed 113/113. Review exposed an
unintended legacy dawn-tie change: a new regression failed, then passed after the new loss
precedence was limited to the opt-in recovery constructor. A causal breach test also failed
before recording the obligation on terminal results. Additional integration coverage checks
real damage cancellation, light-off with preserved inventory, explicit cancellation,
disconnect, relocation/rescue ties and the last connected player at the resolution deadline.
Final standalone C# 9/.NET Standard 2.1 compile/NUnit run: 121/121, zero warnings/errors.
The scratch runner independently loads the checked-in recovery tuning and checks its defaults.

Ordinary ticks scan at most four health/channel slots with no new per-tick allocations or
wall-clock reads. Scheduled catch-up processes actual deadlines rather than iterating elapsed
ticks; channel starts, emitted events and snapshot reads allocate outside the steady scan.
No target-hardware frame-time measurement or Unity/Steam packaged playtest was performed.

Module 6 still owns leases, grace/suspension, timeout inventory return, safe reconnect poses,
dawn health/stock restoration and three-night victory. The existing economy API has no
teammate inventory transfer, so SRS transfer from a downed teammate remains pending gameplay
and adapter work; preserved stock alone does not complete that requirement. Module 7 owns
additional entities, Module 8 replay. A/C must validate host collision and exact-tick pump
ordering, location application, safe-area/nonblocking bodies, interruption facts, private
inventory routing and recovery cues in the pinned Unity/Windows build, including 150 ms RTT
and expected-load frame time. Numeric recovery targets remain SRS prototype tuning defaults.
