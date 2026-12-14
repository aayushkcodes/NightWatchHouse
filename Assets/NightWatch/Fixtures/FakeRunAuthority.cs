using System;
using System.Collections.Generic;
using NightWatch.Contracts;
namespace NightWatch.Fixtures
{
    /// <summary>Single-threaded scripted authority for B/C integration; never a production validator.</summary>
    /// <remarks>Commands acknowledge ordering only. They do not repair, spend, damage or advance phases.</remarks>
    public sealed class FakeRunAuthority : IRunAuthority
    {
        private readonly SortedDictionary<long, FixtureFrame> script = new SortedDictionary<long, FixtureFrame>();
        private readonly Dictionary<PlayerId, long> sequences = new Dictionary<PlayerId, long>();
        private readonly SortedDictionary<string, RosterMember> roster = new SortedDictionary<string, RosterMember>(StringComparer.Ordinal);
        private readonly List<PendingAdmission> pending = new List<PendingAdmission>();
        private readonly List<RunEvent> events = new List<RunEvent>();
        private readonly List<AcceptedIntent> applied = new List<AcceptedIntent>();
        private FixtureFrame frame;
        private long tick;
        private long revision;
        private long eventSequence;
        /// <summary>Creates a new immutable run/epoch stream, starting at tick, revision and event sequence zero.</summary>
        public FakeRunAuthority(Guid runId, long epoch, IEnumerable<FixtureFrame> frames = null)
        {
            if (runId == Guid.Empty) throw new ArgumentException("Run ID is required.", nameof(runId));
            if (epoch < 0) throw new ArgumentOutOfRangeException(nameof(epoch));
            RunId = runId; Epoch = epoch;
            if (frames != null)
                foreach (var item in frames)
                {
                    if (item == null) throw new ArgumentException("Null script frame.", nameof(frames));
                    script.Add(item.SimulationTick, item);
                }
        }
        /// <summary>Fixed run identity.</summary>
        public Guid RunId { get; }
        /// <summary>Fixed stream generation. Recreate the fixture to begin a new generation.</summary>
        public long Epoch { get; }
        /// <summary>Last admitted global order, including queued commands and roster changes.</summary>
        public long LastAdmissionOrder { get; private set; }
        /// <summary>Copied acknowledgement history for tests; no gameplay state is derived from it.</summary>
        public IReadOnlyList<AcceptedIntent> AppliedIntents => new List<AcceptedIntent>(applied).AsReadOnly();
        /// <inheritdoc />
        public void Enqueue(AcceptedIntent intent)
        {
            if (intent == null) throw new ArgumentNullException(nameof(intent));
            var command = intent.Command;
            CheckStream(command.Version, command.RunId, command.Epoch);
            sequences.TryGetValue(intent.Player, out var previous);
            if (command.Sequence <= previous) return; // includes retries before Step; never consumes host order
            if (command.Sequence != previous + 1) throw new InvalidOperationException("Per-player sequence gap; retry the missing command first.");
            CheckOrder(intent.AuthorityOrder);
            pending.Add(new PendingAdmission(intent, null));
            sequences[intent.Player] = command.Sequence;
            LastAdmissionOrder = intent.AuthorityOrder;
        }
        /// <inheritdoc />
        public void ApplyRoster(RosterEvent rosterEvent)
        {
            if (rosterEvent == null) throw new ArgumentNullException(nameof(rosterEvent));
            CheckStream(rosterEvent.Version, rosterEvent.RunId, rosterEvent.Epoch);
            if (!rosterEvent.Player.IsValid) throw new ArgumentException("Player is required.", nameof(rosterEvent));
            CheckOrder(rosterEvent.AuthorityOrder);
            pending.Add(new PendingAdmission(null, rosterEvent));
            LastAdmissionOrder = rosterEvent.AuthorityOrder;
        }
        private void CheckStream(int version, Guid runId, long epoch)
        {
            if (version != ContractVersion.Current) throw new ArgumentException("Unsupported contract version.");
            if (runId != RunId) throw new ArgumentException("Wrong run.");
            if (epoch != Epoch) throw new ArgumentException("Wrong epoch.");
        }
        private void CheckOrder(long order)
        {
            if (order != LastAdmissionOrder + 1) throw new InvalidOperationException("Global admission order must be contiguous.");
        }
        /// <inheritdoc />
        public void Step(long simulationTick, WorldFacts worldFacts)
        {
            if (worldFacts == null) throw new ArgumentNullException(nameof(worldFacts));
            if (simulationTick != tick + 1) throw new InvalidOperationException("Step must advance exactly one tick, starting at one.");
            if (worldFacts.SimulationTick != simulationTick) throw new ArgumentException("WorldFacts tick mismatch.", nameof(worldFacts));
            tick = simulationTick;
            foreach (var admission in pending)
            {
                if (admission.Intent != null)
                {
                    applied.Add(admission.Intent);
                    Emit("Fixture.IntentAccepted", admission.Intent.Command.Target, admission.Intent.AuthorityOrder);
                }
                else
                {
                    var change = admission.Roster;
                    roster[change.Player.Value] = new RosterMember(change.Player, change.Connected, "Fixture.Roster");
                    Emit("Fixture.RosterApplied", default, change.AuthorityOrder);
                }
            }
            pending.Clear();
            if (script.TryGetValue(tick, out var next))
            {
                frame = next;
                foreach (var cue in frame.Cues) Emit(cue.Kind, cue.Target, null);
            }
            revision++;
        }
        private void Emit(string kind, LocationId target, long? order) => events.Add(new RunEvent(
            ContractVersion.Current, RunId, Epoch, ++eventSequence, tick, kind, target, order));
        /// <inheritdoc />
        public RunSnapshot ReadSnapshot(PlayerId player)
        {
            if (!player.IsValid) throw new ArgumentException("Recipient is required.", nameof(player));
            PlayerView privateView = null;
            if (frame != null) frame.PrivateViews.TryGetValue(player, out privateView);
            return new RunSnapshot(ContractVersion.Current, RunId, Epoch, revision, tick, eventSequence,
                frame?.Phase ?? "Fixture.Idle", frame?.DeadlineTick, frame?.Integrity ?? 0,
                new List<RosterMember>(roster.Values), frame?.Entries ?? Array.Empty<EntryState>(),
                frame?.Stash ?? Array.Empty<ItemStack>(), frame?.Threats ?? Array.Empty<ThreatStatus>(), privateView);
        }
        /// <inheritdoc />
        public IReadOnlyList<RunEvent> DrainEvents()
        {
            var batch = events.ToArray(); events.Clear(); return Array.AsReadOnly(batch);
        }
        private sealed class PendingAdmission
        {
            internal PendingAdmission(AcceptedIntent intent, RosterEvent roster) { Intent = intent; Roster = roster; }
            internal AcceptedIntent Intent { get; }
            internal RosterEvent Roster { get; }
        }
    }
}
