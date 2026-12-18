using System;
using System.Collections.Generic;
using NightWatch.Contracts;

namespace NightWatch.Network.Replication
{
    public sealed class SpikeRunClient : IRunClient
    {
        private readonly Action<CommandEnvelope> send;
        private readonly PlayerId player;
        private readonly List<Action<RunEvent>> listeners = new List<Action<RunEvent>>();
        private RunSnapshot snapshot;
        private long watermark;
        public SpikeRunClient(PlayerId player, Action<CommandEnvelope> send) { this.player = player; this.send = send; }
        public RunSnapshot ReadSnapshot() => snapshot;
        public void SendAction(CommandEnvelope command) => send(command);
        public bool Apply(RunSnapshot next)
        {
            if (next.Version != ContractVersion.Current || (next.Private != null && !next.Private.Player.Equals(player))) return false;
            if (snapshot != null && (next.RunId != snapshot.RunId || next.Epoch != snapshot.Epoch || next.Revision < snapshot.Revision ||
                next.SimulationTick < snapshot.SimulationTick || next.LastEventSequence < watermark)) return false;
            snapshot = next; watermark = next.LastEventSequence; return true;
        }
        public bool Deliver(RunEvent e)
        {
            if (snapshot == null || e.Version != ContractVersion.Current || e.RunId != snapshot.RunId || e.Epoch != snapshot.Epoch || e.Sequence <= watermark) return false;
            if (e.Sequence != watermark + 1) throw new InvalidOperationException("Event gap; full snapshot required");
            watermark = e.Sequence;
            foreach (var listener in listeners.ToArray()) listener(e);
            return true;
        }
        public IDisposable Subscribe(Action<RunEvent> onEvent)
        { if (onEvent == null) throw new ArgumentNullException(nameof(onEvent)); listeners.Add(onEvent); return new Subscription(listeners, onEvent); }
        private sealed class Subscription : IDisposable
        {
            private List<Action<RunEvent>> list; private readonly Action<RunEvent> callback;
            public Subscription(List<Action<RunEvent>> list, Action<RunEvent> callback) { this.list = list; this.callback = callback; }
            public void Dispose() { list?.Remove(callback); list = null; }
        }
    }
}
