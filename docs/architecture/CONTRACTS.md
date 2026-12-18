# Contracts on verified Unity setup — schema 1

**Status: proposal for Developer B and C review.** A maintains this AI-assisted
scaffold. No B/C approval or production implementation is implied.

The user brief asks to "Scaffold the repo and the shared contracts so Developers
B and C can start" and says "No Steam or Netcode code yet." It assigns gameplay
rules to B and World/Presentation to C. Those instructions control this kickoff;
the SRS and team plan provide context, not evidence of approval for this API.

## Assembly boundary on this branch

This branch starts at setup commit `521d53ad6da44813c49ce7872bcca8e2f9204984`
and carries only Contracts, Fixtures and their two EditMode suites from
`553ec1293c10073ca26f13223fffe2561c8b8bbd`. Packages, lockfile, ProjectSettings,
URP, Bootstrap and every pre-existing file/GUID remain baseline. The original
bootstrap branch and PR #3 are not rewritten. See [the carry report](CONTRACTS_ON_SETUP.md)
for every tree overlap, coordination, validation and the new PR handoff.

Names below have the `NightWatch.` prefix. References are extracted from the
asmdef configuration, not inferred runtime behavior.

| Assembly | Project references | Engine references | Owner |
| --- | --- | --- | --- |
| Contracts | none | disabled; precompiled plugin references also disabled | A, B/C review |
| Fixtures | Contracts | disabled | A, B/C review |
| Contracts.EditModeTests | Contracts, Fixtures, UnityEngine.TestRunner, UnityEditor.TestRunner | Editor only; NUnit explicit | A |
| Fixtures.EditModeTests | Fixtures, Contracts, UnityEngine.TestRunner, UnityEditor.TestRunner | Editor only; NUnit explicit | A |
| Baseline Bootstrap, Bootstrap.Editor and setup tests | unchanged from setup | unchanged | A |

Fixtures remains a separate pure assembly. The two carried runtime definitions
use autoReferenced false and explicit references. The two carried test definitions
follow the baseline: Editor only, explicit runners once each, overrideReferences,
nunit.framework.dll, autoReferenced false and UNITY_INCLUDE_TESTS. There is no
optionalUnityReferences property. No other layer or PlayMode asmdef is carried.
Presentation and World asmdefs are absent in the setup baseline; C's assemblies
and GUIDs are left to C. No Bootstrap composition change is made here.

See Unity's [6000.3 asmdef format](https://docs.unity.com/en-us/engine/6000.3/manual/programming-environment/script-compilation/assembly-definition-files/file-format)
for the fields. Actual Unity resolution and discovery remain unverified.

## IDs and versioning

- `ContractVersion.Current = 1`; `SimulationHz = 25` is provisional.
- PlayerId, LocationId and ObligationId are immutable ordinal, case-sensitive
  string value types. Default values are invalid and must be rejected at ingress.
  PlayerId is opaque and host-bound; it is not a Steam account type.
- InitialAnchors defines Window, FrontDoor, Vent, CellarHatch, BasementStash and
  SafeRecovery. C supplies separate stable trap socket IDs and display labels.
  Never rename IDs to localize a label.
- RunId is a nonempty System.Guid. Epoch is a nonnegative host-issued stream
  generation, unrelated to Steam lobby ownership or wall-clock time. New streams
  need a full snapshot. No epoch-transition or host-migration code is supplied.
- Commands, roster updates, snapshots and events carry version, run and epoch.
  Reject unknown versions/stale streams before mutation. Breaking shape/meaning
  changes need a version bump and affected-owner review.
- DTOs use plain C# 9 / .NET Standard 2.1, with no Unity, Steam or serialization
  types. Collections are defensively copied and their DTO elements immutable.
  A future explicit codec must validate fields and lengths. This proposal does
  not select a wire format or Unity Inspector serialization scheme.

## Commands and trust

`CommandEnvelope(Version, RunId, Epoch, Sequence, Action, Target, Args)` holds
untrusted scalar intent. B owns action allowlists, argument schemas and gameplay
meaning. Args is a copied ordinal string dictionary, not a channel for opaque
blobs, audio or arbitrary objects. Constructor checks are basic shape checks;
they do not authorize an action or prove sender identity or target existence.

The future host adapter binds an authenticated player, bounds input sizes,
validates schema/run/epoch/action/arguments and host pose/reach/contacts/permissions,
then constructs `AcceptedIntent(Player, AuthorityOrder, Command)`. Never accept a
peer-serialized AcceptedIntent. B rechecks gameplay eligibility at execution
time. No real host adapter or security validation is implemented in this PR.

Proposed ordering policy exercised by the fixture:

1. Sequence begins at 1 per PlayerId/RunId/Epoch. Distinct players can both send
   sequence 1. Preserve counters on reconnect within the same stream.
2. Deduplication key: (RunId, Epoch, PlayerId, Sequence). Admitted sequences are
   no-ops before and after Step. Retries keep the original envelope; a conflicting
   retry cannot replace the first admitted intent.
3. Gaps are rejected without advancing counters. Resend the missing sequence,
   then retry the later command. The fixture does not buffer or reorder gaps.
4. AuthorityOrder begins at 1 and is contiguous across new intents and roster
   updates. The host assigns it. A duplicate consumes no new order. Roster updates
   have no client sequence and arrive once in host order; stale/gapped roster
   orders throw in the fixture.
5. Version/run/epoch checks precede deduplication. Invalid input cannot consume
   ordering state. Admission consumes the client sequence even if B later denies
   a gameplay mutation. A must expose rejection/resynchronization behavior in the
   real adapter; SendAction returning is not an acknowledgement.
6. Enqueue and ApplyRoster queue in admission order; Step applies queued inputs.
   Inputs admitted between ticks apply on the next tick. Calls are serialized;
   neither the DTOs nor the fake define a concurrent networking queue.

The fixture throws ArgumentException for stream/shape rejection and
InvalidOperationException for sequence/order/tick gaps. Production error encoding,
limits, stale-connection protection, duplicate receipts and resynchronization
remain A/B decisions for the next spike.

## Authority and host facts

`IRunAuthority` exposes Enqueue(AcceptedIntent), ApplyRoster(RosterEvent),
Step(simulationTick, WorldFacts), ReadSnapshot(PlayerId) and DrainEvents(). B owns
the real implementation; A calls it on the host. Fixed-step simulation must not
read Unity frame delta, physics objects, wall-clock time or Steam state.

The fake starts with tick/revision/event watermark 0. Step starts at tick 1 and
advances exactly one tick. WorldFacts must match that tick. Invalid Step calls do
not consume queued work. Every successful step publishes the next revision even
when the scripted display state is unchanged.

WorldFacts contains host-validated PoseFact, ReachFact and ContactFact batches.
WorldVector has finite scalar components in map metres. Axes and forward-vector
normalization need A/C agreement and validation. Reach carries target/range/line
of sight; contacts carry stable location/category. An empty batch supplies no
facts, not unlimited reach. The fake validates only the enclosing tick and does
not interpret these facts. Real validation and physics replay remain pending.

Reconnect/grace requires a separate monotonic real-time source per the existing
architecture. Clock injection and its relationship to paused simulation ticks
remain an A/B decision. No gameplay/grace timers, roster capacity, health,
repair, economy or threat scheduling rules are implemented here.

## Snapshots and events

RunSnapshot is a full replacement filtered for one recipient: version/run/epoch,
revision, tick, last event sequence, phase/deadline, house integrity, public roster,
entries, stash, revealed threats and optional recipient-only PlayerView
(inventory, battery, flashlight and private result). Health/downed/grace detail,
status/action vocabulary and units require B/C review. String keys avoid inventing
gameplay enums or rules in the scaffold.

Within a run/epoch, published revisions strictly increase; ticks/event watermarks
never decrease. Repeated reads may return the same revision. DeadlineTick is an
absolute simulation tick or null. C renders from that clock without independent
gameplay countdowns. The future client adapter must reject stale/wrong-stream
publications and obtain a full view on join/reconnect; that transport code is absent.

RunEvent contains a strictly increasing Sequence, publication tick, public Kind,
optional target (default LocationId means untargeted), and optional correlated
AuthorityOrder. Event order differs from admission order: a tick can emit multiple
cues. Only revealed public information belongs here; private results stay in the
recipient view. Private gameplay events would need a separately reviewed recipient
contract. No generic event payload or voice field exists.

DrainEvents returns each batch once to the host dispatcher. FixtureSession drains
once after stepping and fans out to every FixtureRunClient. Subscribe returns an
idempotently disposable token. Callbacks run synchronously on the stepping thread;
they must not throw or re-enter Step. A callback exception propagates and can
interrupt delivery in this developer fixture. There is no retry/history replay or
subscriber isolation. Dispose subscriptions when views detach.

IRunClient.SendAction sends the original envelope bound to the fixture player.
Fake identities are explicitly supplied for development, without authentication.
Only the last explicit FixtureFrame persists between scripted ticks, and its cues
emit once. Commands emit Fixture.IntentAccepted and roster changes emit
Fixture.RosterApplied; neither changes scripted gameplay values. Snapshot reads
return only the requested player's private view, or null.

## Map evidence and diagnostics

MapRouteRow contains StartClass, TargetSocket, RouteSeconds,
StashRoundTripSeconds, Obstruction, SampleCount and BuildSha. C provides measured
values, stable socket IDs, method and full build Git SHA; B reviews approved routes
for scheduling. No route timings are invented. Import must check a positive sample
count, finite nonnegative times, SHA and known sockets. The DTO constructor does
not validate evidence. Aggregation, start classes and obstruction vocabulary need
B/C review. Retest after layout or dressing changes.

Future replay records approved gameplay inputs, host facts and host events.
**Voice is never in gameplay diagnostics or threat logic.** This PR supplies no
voice capture, buffers, packages, diagnostics recorder or generic event payload.
Host action/argument allowlists must prevent the string fields from becoming an
unreviewed voice/transcript or arbitrary diagnostic channel.

## Acceptance scenarios and evidence

These scenarios follow the brief independently of any gameplay implementation.

| Scenario | Evidence supplied | Still pending |
| --- | --- | --- |
| Retry before and after a tick | One applied acknowledgement/event | Real adapter replay/receipts |
| Deliver sequence 2 before 1, then recover | Gap leaves counters untouched; retry works | Real transport recovery |
| Reverse/gap host admission orders | Rejection preserves client counters | Real host dispatcher |
| Interleave players at sequence 1 | Per-player dedup and host order | Authenticated multiplayer |
| Change version/run/epoch | Rejection without mutation/order consumption | Host ingress and wire codec |
| Interleave roster/drop/rejoin and retry | Shared order; reconnect preserves counters | B's reconnect/grace rules |
| Supply wrong/repeated/skipped ticks | Reject before consuming queued work | Fixed-step driver |
| Read different recipients; retain old view | Private filtering and defensive copies | Network privacy and C UI |
| Step the same script twice | Matching cues, monotonic revision/watermark | B's gameplay replay |
| Subscribe two clients; dispose one | Fanout and disposal | Transport and C lifecycle |

See [the carry report](CONTRACTS_ON_SETUP.md) for current scratch results.
Unity import, assembly resolution, discovery/tests, PlayMode, Windows build/run
and real API validation remain unverified. The baseline's build scripts and
Bootstrap-only shipping policy are preserved.

## Decisions needed by C

**Status of every decision below: proposed, pending B/C review.** These are
AI-authored engineering proposals, not previously agreed APIs. Schema 1 above
is the executable API carried in this branch. The following new types/fields
are **not implemented**; do not code against them yet. Accepting them requires
A to bump ContractVersion to 2, implement immutable DTOs and fixture examples,
and add A/B/C tests together. No version bump is made for documentation alone.
Existing string fields must not be repurposed as an encoded payload for these
structures. Schema 1 cannot yet drive C's full clock, action or result cases.

### 1. Clocks during paused simulation

**Owners:** A produces session clocks and delivery; B owns gameplay pause rules
and applies the session state. **Depends:** C01 fixture feed, C05-A HUD/reconnect.

Propose a separate `IRunClient.ReadSessionClock(): SessionClockView`, published
by A's session pump even when `IRunAuthority.Step` is paused. It carries
`Version:int`, `RunId:Guid`, `Epoch:long`, `ClockRevision:long`,
`HostMonotonicSeconds:double`, `SimulationPaused:bool`,
`PauseReason:PauseReason` (`None`, `TechnicalGrace`, `BelowMinimumPlayers`),
`SharedGraceRemainingSeconds:double`, `GraceActive:bool`,
`GraceEndsAtHostSeconds:double?`, `Suspended:bool`,
`SuspensionEndsAtHostSeconds:double?`, and `Reconnects:IReadOnlyList<ReconnectLease>`.
`ReconnectLease` has `Player:PlayerId`, `Connected:bool`,
`DeadlineHostSeconds:double?`, `RemainingSeconds:double`, `Expired:bool`.
Seconds are finite, nonnegative monotonic host elapsed seconds within an epoch,
never UTC or simulation ticks. SharedGraceRemainingSeconds is the unused run
budget (initial target 60 s), not a separate budget per disconnected player.
RemainingSeconds is computed by A at publication; nullable deadlines are absent
for connected/expired leases. A consumes shared grace only while grace is active,
once per real interval regardless of how many players are disconnected.

C reads both views: phase/action/threat deadlines use the frozen simulation tick;
grace/reconnect/suspension use this live clock stream. A owns synchronization
and may expose a host-time estimate for display interpolation. C clamps display
countdowns at zero; it never expires a lease or resumes play itself. A/B resolve
the actual boundary and publish the authoritative state. No fresh budget on
reconnect, no reset of a player's original 60 s lease on another player's drop.
Below two connected players, the proposed suspension deadline is the latest
unexpired original lease that can restore a second player; expire earlier leases
individually. B/C must review that multiple-drop edge explicitly against SRS §8.
After grace exhausts, two or more can resume; below two remains suspended to the
applicable lease deadline and then ends interrupted. Host departure is a separate
session-ended reason, never a host migration or a new epoch with renewed grace.

### 2. Correlating intent, progress and host result

**Owners:** A owns ingress receipts/deduplication and recipient delivery; B owns
execution eligibility, channel progress, cancellation and resource transactions.
**Depends:** C04-A/B action chooser/focus cancellation; C05-B stash feedback.

Propose `ActionKey(RunId:Guid, Epoch:long, Player:PlayerId, Sequence:long)`.
This includes the original client sequence, unlike AuthorityOrder, which is
not assigned for ingress rejection. A returns a recipient-only `ActionReceipt`
with `Key:ActionKey`, `ReceiptRevision:long`, `AuthorityOrder:long?`,
`State:ActionState` (`Admitted`, `InProgress`, `Succeeded`, `Rejected`, `Cancelled`),
`Reason:ActionReason`, `ReasonTextKey:string`, `Target:LocationId`,
`Action:string`, `StartedTick:long?`, `CompletesTick:long?`,
`Progress01:double` (0..1). Proposed reason codes include `None`, `WrongStream`,
`SequenceGap`, `InvalidTarget`, `OutOfReach`, `NoStock`, `Moved`, `Damaged`,
`FocusLost`, `Superseded`, `CompletedBeforeCancel`. Text keys are bounded,
localizable allowlisted keys supplied by A for ingress and B for gameplay;
C supplies the player-facing text mapping and safe fallback.

`PlayerView.Actions:IReadOnlyList<ActionReceipt>` retains current actions and
unacknowledged terminal receipts across reconnect; `IRunClient` adds explicit
receipt acknowledgement and a receipt subscription. A bounds retention with
backpressure/resync, never silently discards an unseen terminal result. Old-epoch
rejection arrives on A's correlated receipt path, not as a wrong-stream snapshot.
Local `Pending` is C's display state only; SendAction returning proves no host
acceptance. Admission is not successful completion. B reports progress from
simulation ticks, which freezes while paused. The snapshot remains authoritative
for counts and publishes both sides of a successful stash transfer atomically.

Cancellation is a new sequenced intent with `CancelOf:ActionKey`; B terminalizes
the original action and returns a separate cancel receipt. Retries retain their
key and return the retained receipt; they cannot spend twice. If completion won
the ordering race, original success is immutable and the cancel reports
CompletedBeforeCancel. C shows rejection/cancellation plus ReasonTextKey; it
never displays Fixture.IntentAccepted or a public RunEvent as a personal result.
Superseded or out-of-order receipts cannot roll back a terminal result.

### 3. Verified cues, night, dawn and outcome

**Owners:** B owns revealed gameplay facts, inspection and results; A owns stream
filtering/delivery and terminal session reasons; C owns presentation and captions.
**Depends:** C01 scripted frames, C06-A/B/C threats/lamp/duplicate cues,
C08-A/B onboarding and dawn/end screens; C05 displays night and phase.

Propose `CueView(CueId:Guid, Kind:CueKind, Target:LocationId?,
Obligation:ObligationId?, Family:ThreatFamily?, Urgency:ThreatUrgency?,
Verification:VerificationState, CaptionKey:string, DeadlineTick:long?)`.
Kinds: `Tell`, `Ambient`, `LocationPing`, `VerifiedResult`; verification:
`Unverified`, `VerifiedThreat`, `VerifiedAmbient`; family: `Breaker`, `Crawler`;
urgency: `Warning`, `Attack`, `IndoorHazard` (B defines transitions).
Only B's completed inspection may publish VerifiedThreat, always with a known
obligation, exact entry Target, Family and Urgency. No ambient cue, ping or
caption can promote itself to a verified threat. An inspected flickering lamp
is VerifiedAmbient with CaptionKey `Inspection.ElectricalDisturbance`, no
obligation, family, urgency or attack deadline. Ambient target is nullable until
C supplies a reviewed lamp anchor; do not invent or rename C's existing IDs.
Unverified tells must not reveal hidden family/obligation information to clients.

Extend `ThreatStatus` with explicit `Verification` and `Urgency`; only revealed
fields enter `RunSnapshot.Threats`. `RunEvent` adds a typed cue payload and keeps
its existing sequence/tick. C deduplicates transients by run/epoch/event sequence;
snapshot replacement restores persistent warnings without replaying sound.
Verified family/target/urgency must remain readable without audio or colour.

Propose `RunSnapshot.NightNumber:int` (one-based),
`Dawn:DawnSummary?`, `Outcome:RunOutcome?`. `DawnSummary` carries `NightNumber:int`,
`Causes:IReadOnlyList<DawnCause>` (obligation, entry, reason key,
`IntegrityLost:int`, `PlayersDowned:IReadOnlyList<PlayerId>`),
`SuppliesConsumed:IReadOnlyList<ItemStack>`, `NextNightNumber:int?`,
`NextAllocation:IReadOnlyList<ItemStack>`, `StockReset:bool`.
Counts are integer units; phase/deadline remain simulation ticks.
`RunOutcome` carries `Kind` (`Victory`, `Loss`, `Interrupted`), `ReasonTextKey`,
`CausalEventSequence:long?`, `CompletedNight:int`. B produces gameplay endings;
A delivers an explicit `SessionEnded` terminal message for host departure or
transport loss when no final B snapshot is possible. A must retain terminal
state for C to read after disconnect. Do not infer victory from a phase string
or invent dawn causes from transient cues. No checkpoint/continue option.

### 4. Route seconds and the C03 handoff to B

**Owners:** A maintains MapRouteRow/schema and evidence validation; B accepts the
budget composition and scheduling inputs. **Depends:** C02 layout paths,
C03 route ledger, C06/C08 readable warning and practice budgets. C measures routes.

The current DTO states only one-way route seconds and stash retrieval round-trip
seconds. Its inclusion boundaries are unresolved: existing numbers must be
remeasured or annotated, not silently reinterpreted. Proposed schema 2 definitions:

| MapRouteRow field | Type / unit | Proposed precise boundary |
| --- | --- | --- |
| StartClass | string, stable marker/class key | C records actual start pose and movement profile in evidence |
| TargetSocket | LocationId, no unit | C's stable trap socket, mapped to its entry |
| RouteSeconds | double, seconds | Direct movement from the recorded start to actionable reach of the target; **excludes all stash travel**, retrieval, queues and interactions |
| StashRoundTripSeconds | double, seconds | Movement from that same start to BasementStash and back to that exact start; excludes retrieval and queue; then RouteSeconds is traversed once |
| RetrievalSeconds (new) | double, seconds | At-stash selection/withdrawal transaction from arrival with uncontested access to confirmed item in inventory; excludes all movement and contention queue |
| QueueSeconds (new) | double, seconds | Waiting for access/reservation before retrieval or target action, recorded as disjoint intervals; excludes retrieval, movement and channel progress |
| Obstruction | string, key/description | Physical detour is already in measured movement, never added again as queue; record location and variant |
| SampleCount | int, count | Positive number of complete trials for this row; not seconds |
| BuildSha | string, full Git SHA | Exact measured build; not a duration or an approval flag |

All duration values are finite, nonnegative seconds. Proposed evidence uses the
slowest supported movement profile and the maximum complete-trial budget for the
row; keep raw per-trial values and aggregation method. Never combine maxima from
unrelated routes as if they were one observed trial. B may conservatively choose
larger bounds explicitly. A validates import; B approves the scheduling table.

For carried stock: `travel = RouteSeconds`, retrieval = 0. For the defined
stash-return variant: `travel = StashRoundTripSeconds + RouteSeconds`, retrieval
= RetrievalSeconds. QueueSeconds is added once in either case. If the start is
already BasementStash, round-trip movement is zero; retrieval still counts.
An optimized start -> stash -> target detour is a separate measured variant,
with leg boundaries in C's raw ledger; it must not be inserted into RouteSeconds
or combined with the round-trip formula. B must approve an explicit leg-based
schema before consuming that variant.

The total response budget is `DetectionSeconds + VerificationSeconds +
CommunicationSeconds + travel + RetrievalSeconds + QueueSeconds +
DeploymentSeconds + CounterSeconds + MarginSeconds`; carried-stock retrieval is
zero. These other durations belong in C03 trial evidence/B's action tuning,
not RouteSeconds. Each interval has a start/end marker. Deployment and counter
must be disjoint: a trap-placement channel is deployment, not also counter.
Queue covers contention waiting, not physical obstruction or network time already
inside the retrieval transaction. Measure sequential intervals once; for parallel
obligations B checks overlap/responder reservations separately.

C's current CSV `travel_s` maps to the chosen travel expression above;
`stash_retrieval_s` maps only to RetrievalSeconds. Propose C adds `queue_s` and
explicit travel-leg columns to its own ledger; this branch does not edit C's CSV.
Other `_s` columns map one-to-one to the corresponding budget terms. A recorded
warning is the available window, not an additional response term. Example only,
not measured evidence: direct 10 s + stash movement 12 s + retrieval 2 s + queue
3 s gives 27 s before detection/verification/communication/deploy/counter/margin.

### Review gates before schema 2 implementation

A/B/C should exercise paused tick with advancing clock publications; staggered
drops and boundary reconnect; ingress rejection before AuthorityOrder exists;
duplicate completion and cancel/complete races; recipient privacy; ambient lamp
versus verified target; reconnect without duplicate transients; all three endings;
and route interval accounting with carried and stash-return stock. These are
acceptance scenarios for the proposed API, **not tests claimed by schema 1**.

## Authoritative play follow-up (schema 1)

The play branch supplies the Network transport and host/client adapter described
in [AUTHORITATIVE_PLAY.md](AUTHORITATIVE_PLAY.md). Shared Contracts and Fixtures
stay at schema 1. The earlier sections describe the historical scaffold and the
separate schema 2 proposal.

- **B/C review pending.** `NightWatch.Play.1`, `PlayClient.ActionChanged`,
  `PlayClient.TryReadPose`, and the `Network.Action.*` status cues are
  Network-layer interfaces. A recipient's sequence covers public cues and that
  player's private status cues. A publishes typed feedback separately from the
  existing RunEvent fields, including original command version/run/epoch/sequence,
  optional authority order, state and reason code. These keys and the bounded
  replay/recent-state retention need B/C review before integration.
- **B review pending.** `Cancel` uses the `sequence` argument for the sender's
  still-active command at the same target. Enqueue consumes only admitted client
  sequences. The authority rechecks gameplay and calls the proposed A-side
  `ReportAction` callback for progress and outcomes. This callback supplies
  states and reason codes. Percentages, deadline ticks, terminal acknowledgement
  and a typed expiry/stock-return handoff remain schema 2 decisions.
- **C review pending.** The host world provider supplies a companion bounds
  predicate and captures instance-specific range, LOS and contacts in schema 1
  `WorldFacts`. WorldFacts has no bounds field. Host corrections use planar
  input and provisional 25 Hz movement limits. C owns the actual map query,
  collision and safe re-entry inputs; B owns gameplay movement effects.
- **A/B review pending.** Player leases last 60 seconds and share a separate
  60-second real-time technical pause budget. Simulation can resume when two
  players remain and the budget is exhausted. Below the minimum, suspension
  holds through the latest eligible lease. Reconnect in the same run and epoch
  preserves admitted sequence counters. The harness retains a fixture marker;
  B owns health, inventory, action cancellation and timeout stock behavior.
