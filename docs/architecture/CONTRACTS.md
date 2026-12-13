# Kickoff contract proposal — schema 1

**Status: proposal for Developer B and C review.** A maintains this AI-assisted
scaffold. No B/C approval or production implementation is implied.

The user brief asks to "Scaffold the repo and the shared contracts so Developers
B and C can start" and says "No Steam or Netcode code yet." It assigns gameplay
rules to B and World/Presentation to C. Those instructions control this kickoff;
the SRS and team plan provide context, not evidence of approval for this API.

## Assembly boundary

Names below have the `NightWatch.` prefix. References are extracted from the
asmdef configuration, not inferred runtime behavior.

| Assembly | Project references | Engine references | Owner |
| --- | --- | --- | --- |
| Contracts | none | disabled; precompiled plugin references also disabled | A, B/C review |
| Simulation | Contracts | disabled | B |
| Fixtures | Contracts | disabled | A, B/C review |
| Network | Contracts | enabled for future adapters | A |
| Presentation | Contracts | enabled | C |
| World | Contracts | enabled | C |
| Bootstrap | Contracts, Simulation, Network, Presentation, World, Fixtures | enabled | A |

World has its own assembly so future scripts do not fall into Assembly-CSharp.
Fixtures has a separate pure assembly so no fake enters the Contracts surface.
Bootstrap is the only runtime composition layer; it has no startup code yet.
Runtime definitions use autoReferenced false and explicit project references.
Each layer has separate EditMode and PlayMode test definitions. EditMode targets
Editor and references both test runners; PlayMode omits the Editor runner.
Tests reference NUnit and use UNITY_INCLUDE_TESTS. Only Contracts and Fixtures
currently have test bodies. The existing manifest supplies Test Framework 1.6.0.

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

See [the handoff](BOOTSTRAP_HANDOFF.md) for scratch results. Unity import, assembly
resolution, discovery/tests, PlayMode, Windows build and real API validation remain
pending. CI stays disabled until A configures the runner and build entry point.
