# Module 8: deterministic recording, replay and acceptance evidence

Base: Module 7 `630359e`; only B simulation, tuning boundary and B EditMode tests.
This uses the actual opt-in Module 7 `RunAuthority`, not a fixture-only reducer,
A transport implementation, save/checkpoint system or public seed UI. Release
acceptance and pending A/C evidence are in [Module8-Acceptance.md](Module8-Acceptance.md).

## Host boundary and independently constructible example

Build a `ReplayConfiguration` from the seven immutable rule objects (phase, action,
physical threat, stock, recovery, dawn and scheduler), the approved route ledger,
seed, initial 2–4 actor slots, starting night, difficulty label and **executing build
full 40-hex SHA**. `Build` is the executing binary identity; `RouteBuild` separately
retains C's route measurement build. Neither may substitute for the other. The host
must verify routes belong to the active map/build before composing the authority.
The fingerprint includes both identities, each config version and every rule/route
value, including stock rows, obstruction groups and provenance. Thus changing rule
values without bumping a content version also rejects compatibility.

```csharp
// phaseRules/actions/etc come from their existing Load(Stream) APIs.
var config = new ReplayConfiguration(phaseRules, actions, threats, stocks,
    recovery, dawn, scheduler, routes, 42UL, 3, 1, "MVP-baseline", executingBuildSha);
var recording = new RunRecording(config, maxIngress: 120000);
recording.Submit(ReplayInput.Start(3, 0));
recording.Submit(ReplayInput.Ready(true, 0));
recording.Submit(ReplayInput.Step(25, new RepairWorldFacts(25),
    new EconomyWorldFacts(25), new RecoveryWorldFacts(25)));
recording.Submit(ReplayInput.Schedule(25));
var trace = recording.Capture();
var replayed = RunReplay.Replay(trace, config);
// Optional persistent diagnostic, never a network payload:
using (var buffer = new System.IO.MemoryStream())
{
    trace.Write(buffer);
    buffer.Position = 0;
    var independentlyReplayed = RunReplay.Read(buffer, config);
}
```

`RunReplayTests.Config` supplies a complete independently constructible synthetic
configuration without Unity or C's map. `PersistentTraceRoundTripKeepsFactsOrderAndAllOutputs`
is the recorded lamp-inspection plus seeded scheduling example; the full-action test
also crosses actual host contact, revive, resources and trap resolution. These are
synthetic proof fixtures, not approved route or low-waste reference play evidence.

On one host thread, submit **every mutation** through `Submit(ReplayInput)` from
construction onwards. The exposed `Authority` is only for reads and result drains;
mutating it directly bypasses capture and invalidates the trace. The input order is
its one-based frame sequence. Same-tick calls preserve exact order. Booleans that
return false are recorded too: rejected commands can retire action IDs and advance
time. Match the actual `Step` overload: no facts cancels channels, repair-only and
repair/economy facts remain distinct from the full recovery facts path. Supply
accumulated movement/damage interruptions when skipping ticks, never just final pose.
Supply recorded host-validated collision/contact observations rather than rerunning
Unity physics. Contacts include exact obligation, target, actor, tick and validation.

A must preserve its own identity, epoch, lease and grace checks before supplying
B-local inputs. B records the resulting ordered Reserve/Resume/Expire, technical
pause/resume, host-exit and interruption decisions at their logical ticks; it does
not reconstruct real-time lease decisions from a wall clock. `Schedule` is explicit:
apply facts/contacts first, then pump at the same current tick. There is no implicit
schedule pump or invented missing input. Fixture-only debit/remove/interrupt and the
legacy script/contain calls are also typed, so scripted diagnostic fixtures remain
reproducible; they do not become player commands.

## What is compared and persisted

The versioned header declares schema 1, `SplitMix64-v1`, seed, both builds, map/route,
difficulty, initial actor slots, initial night and seven content versions. Roster
slots are stable B integers, not Steam IDs or names. Facts are immutable detached
batches copied on original construction. Captures expose read-only copied input and
frame lists; no caller collection or subsequently drained queue can rewrite them.

Each frame retains accepted/rejected status, phase/ticks/integrity/result, night,
roster counts/revision/suspension, lamp, all four entries, stash/traps/drops, each
actor's private roster/health/inventory/battery and all channel states, plural
threats, new public/private cues, threat/recovery events, schedule admissions and
explicit deferral reasons, inspection, dawn and causal terminal results. The trace
observer receives records at emission without incrementing a sequence counter or
consuming a gameplay queue. It therefore retains cues after the ordinary 128-record
ring wraps, including records emitted during a catch-up call. Private observations
remain **host-internal**, and original recipient-specific drains remain intact.

The binary archive writes explicit scalar header/input/fact fields and a SHA-256
of each full observation. It never serializes arbitrary objects or private arrays
implicitly. Reading reconstructs the same typed constructors and actual authority,
checking every full-frame digest; in-memory replay compares full typed frames.
Mismatch rejects before authority construction. Divergence identifies its ingress
sequence; unsupported schema, truncated data, invalid counts/UTF-8, altered digests,
unknown input kinds and trailing bytes reject clearly. SHA-256 checks reproduction,
not authenticity: these are trusted developer diagnostics, not hostile client uploads.

Archive bounds: 200,000 ingress entries, 4 KiB UTF-8 per string, four actors per facts
batch, seven config versions and 256 MiB overall. `Write(stream, maxBytes)` may lower
the byte limit. Every write checks the remaining budget **before** growing the sink;
read checks the size before parsing. Seekable streams are required and left open.
On an I/O or limit failure, the output is partial and must be discarded; a host file
export should write a temporary file and publish/rename it only after successful
completion. No exporter or automatic disk writing is installed. No voice, audio,
credentials, packet blobs, transport code or microphone access exists in this schema.
Host anchors/reasons should remain bounded stable IDs/reason codes.

## Runtime cost and limitations

Recording is explicitly opt-in. Ordinary unrecorded authority ticks retain their
existing bounded scans; the only added emission branch is a null capture target.
Recording allocates a complete detached observation per ingress, plus copied cue and
state arrays and read-only wrappers. Snapshot capture and export allocate too;
SHA-256 and binary materialization happen on export/import, outside ordinary Steps.
Do not enable this continuously by default without Unity profiling. At 25 Hz a
25–35 minute session produces 37,500–52,500 Step calls; two ingress calls per tick
produce 75,000–105,000 full frames, more with actions/contacts. Retained memory and GC
can therefore be substantial and grow linearly with calls, not just simulated time.
The pre-mutation configurable ingress cap (default/max 200,000) fails clearly before
the next gameplay mutation; it is a diagnostic stop, not silent ring truncation.
A must decide capture scope/cap and user-visible handling before integrating it.
The archive size bound does not bound the recorder's retained object-graph memory.

No target-device allocation/frame-time measurement or Unity/Steam playtest was
performed. In-memory tests run C# 9 production against .NET Standard 2.1, with the
NUnit harness on .NET 11; cross-runtime replay still needs A's pinned Unity build.
There is no save/resume, transport adapter, archival migration, public seed promise,
or real-time replay playback. Full replay needs the original compatible rule objects
and route ledger; the archive binds them and does not embed content or map geometry.

## Evidence and remaining gates

Typed TDD RED: 173 tests, prior 169 passed; four intended replay assertion failures,
zero errors/warnings. Persistence RED: 181 tests, 179 passed/two intended assertion
failures. Executing-build and recording-cap RED: 184 tests, 182 passed/two failures.
Bounded-write RED: 189 tests, 188 passed; a 32-byte budget incorrectly grew to 580
bytes, then passed after pre-write checks. Initial green 173/173; expanded suite
193/193 on both separate runner processes at 09:09:30Z and 09:10:48Z on 2026-12-15,
zero compiler/test warnings/errors. Command:
`python work/module1-runner/run.py work/NightWatchHouse/Assets/NightWatch`.
These are standalone runs, not Unity EditMode execution. The Unity source/metadata
checker reported zero errors and one pre-existing warning for missing top-level
`Assets/NightWatch.meta` (outside B ownership); all new B assets have metadata.

| Boundary | Executed evidence | Remaining environment gate |
| --- | --- | --- |
| Normal play | Actual scheduler, three-night victory for 2/3/4; replay same ordered frames | Three invited sessions per roster, new/returning testers, reference counters |
| Failure | 2/3/4 causal wipe, separate scripted zero-integrity loss; changed last contact avoids wipe | C-readable causal results on packaged clients |
| Actions | All eight economy actions; repair/cancel; physical/lamp inspection; revive/cancel; exact trap contact | A identity/epoch binding; C reach/geometry and input cues |
| Integration edge | Same-tick repair vs strike, four Step variants; false facts retire IDs; roster/grace/expiry/host exit; explicit pump order | A real-time leases, 150 ms RTT and host teardown |
| Capture integrity | Detached capture; 140 private inspection cues beyond ring 128; unchanged queues/sequences; typed archive/digest roundtrip | Long-session memory/GC and actual disk-export failure recovery |
| Determinism | 200 seeds, independent archive bytes and full observations; mismatch/tamper/schema/truncation rejection | Pinned Unity runtime and cross-machine archived replay |
| Fairness/presentation | B tests use labeled synthetic route/stock fixtures | C03 measured routes; muted visual/text cues; recognition/margin/stockout/downtime evidence |

The 200-seed archive aggregate SHA-256 is
`8D67E8BD0276A817153D385D3D604665AF3532DBEB5F17DA893548C496677D46`.
Both separate runner processes above emitted this identical digest; this extends
the independent-authority comparison across process lifetime. Existing Module 7 fixes the RNG and selection/tie ordering. Identical
seed alone does not reproduce nights when actions, contacts or roster decisions
change. Priorities: A review B-to-contract binding and diagnostic privacy/cap policy;
C provide measured route/build ledger and host observations; then packaged sessions
and target-hardware profiling under the acceptance matrix. MVP sign-off remains pending.
