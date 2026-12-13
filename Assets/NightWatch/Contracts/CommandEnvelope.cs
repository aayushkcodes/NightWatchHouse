using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
namespace NightWatch.Contracts
{
    /// <summary>Untrusted intent data. The host binds identity and validates schema, action, reach and permissions.</summary>
    public sealed class CommandEnvelope
    {
        /// <summary>Copies command data. Sequence starts at one per player/run/epoch and never resets on reconnect.</summary>
        public CommandEnvelope(int version, Guid runId, long epoch, long sequence,
            string action, LocationId target, IReadOnlyDictionary<string, string> args)
        {
            if (version < 1) throw new ArgumentOutOfRangeException(nameof(version));
            if (runId == Guid.Empty) throw new ArgumentException("Run ID is required.", nameof(runId));
            if (epoch < 0) throw new ArgumentOutOfRangeException(nameof(epoch));
            if (sequence < 1) throw new ArgumentOutOfRangeException(nameof(sequence));
            if (!target.IsValid) throw new ArgumentException("Target is required.", nameof(target));
            if (args == null) throw new ArgumentNullException(nameof(args));
            Version = version; RunId = runId; Epoch = epoch; Sequence = sequence;
            Action = ContractCopy.Text(action, nameof(action)); Target = target;
            var copy = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var pair in args) copy.Add(pair.Key, pair.Value);
            Args = new ReadOnlyDictionary<string, string>(copy);
        }
        /// <summary>Schema version, checked before admission.</summary>
        public int Version { get; }
        /// <summary>Run stream identity.</summary>
        public Guid RunId { get; }
        /// <summary>Host-issued stream generation; stale generations are rejected.</summary>
        public long Epoch { get; }
        /// <summary>Per-player intent sequence. Retries must keep the same envelope.</summary>
        public long Sequence { get; }
        /// <summary>Proposed action key. B owns the eventual allowlist and argument schemas.</summary>
        public string Action { get; }
        /// <summary>Map anchor or socket targeted by the action.</summary>
        public LocationId Target { get; }
        /// <summary>Copied scalar arguments. No audio, voice data or arbitrary serialized objects.</summary>
        public IReadOnlyDictionary<string, string> Args { get; }
    }
    /// <summary>Host-bound, validated intent. Construction alone does not prove authorization.</summary>
    public sealed class AcceptedIntent
    {
        /// <summary>Creates the trusted adapter-to-authority handoff; never deserialize this from a peer.</summary>
        public AcceptedIntent(PlayerId player, long authorityOrder, CommandEnvelope command)
        {
            if (!player.IsValid) throw new ArgumentException("Player is required.", nameof(player));
            if (authorityOrder < 1) throw new ArgumentOutOfRangeException(nameof(authorityOrder));
            Player = player; AuthorityOrder = authorityOrder;
            Command = command ?? throw new ArgumentNullException(nameof(command));
        }
        /// <summary>Authenticated sender assigned by the host adapter.</summary>
        public PlayerId Player { get; }
        /// <summary>Contiguous global order shared with roster admissions, starting at one.</summary>
        public long AuthorityOrder { get; }
        /// <summary>Validated original envelope; still subject to B's execution-time rules.</summary>
        public CommandEnvelope Command { get; }
    }
}
