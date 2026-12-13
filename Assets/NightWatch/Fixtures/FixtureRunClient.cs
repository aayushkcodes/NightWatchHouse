using System;
using System.Collections.Generic;
using NightWatch.Contracts;
namespace NightWatch.Fixtures
{
    /// <summary>Local fixture session. One dispatcher drains the authority once and fans out public events.</summary>
    public sealed class FixtureSession
    {
        private readonly List<FixtureRunClient> clients = new List<FixtureRunClient>();
        /// <summary>Creates the sole dispatcher for a fake authority; do not share it with another dispatcher.</summary>
        public FixtureSession(FakeRunAuthority authority) { Authority = authority ?? throw new ArgumentNullException(nameof(authority)); }
        /// <summary>Scripted authority. Production adapters must replace this boundary.</summary>
        public FakeRunAuthority Authority { get; }
        /// <summary>Creates a bound local client; identity is fixture-supplied, without authentication.</summary>
        public FixtureRunClient CreateClient(PlayerId player)
        {
            if (!player.IsValid) throw new ArgumentException("Player is required.", nameof(player));
            var client = new FixtureRunClient(this, player); clients.Add(client); return client;
        }
        /// <summary>Advances one tick, then distributes each public event to every client. Callback exceptions propagate.</summary>
        public void Step(long simulationTick, WorldFacts worldFacts)
        {
            Authority.Step(simulationTick, worldFacts);
            var batch = Authority.DrainEvents();
            foreach (var client in clients.ToArray())
                foreach (var item in batch) client.Deliver(item);
        }
        internal void Send(PlayerId player, CommandEnvelope command) =>
            Authority.Enqueue(new AcceptedIntent(player, Authority.LastAdmissionOrder + 1, command));
    }
    /// <summary>IRunClient implementation for presentation work without Unity, Steam or gameplay logic.</summary>
    public sealed class FixtureRunClient : IRunClient
    {
        private readonly FixtureSession session;
        private readonly PlayerId player;
        private readonly List<Action<RunEvent>> listeners = new List<Action<RunEvent>>();
        internal FixtureRunClient(FixtureSession session, PlayerId player) { this.session = session; this.player = player; }
        /// <inheritdoc />
        public RunSnapshot ReadSnapshot() => session.Authority.ReadSnapshot(player);
        /// <inheritdoc />
        public void SendAction(CommandEnvelope command) => session.Send(player, command);
        /// <inheritdoc />
        public IDisposable Subscribe(Action<RunEvent> onEvent)
        {
            if (onEvent == null) throw new ArgumentNullException(nameof(onEvent));
            listeners.Add(onEvent); return new Subscription(listeners, onEvent);
        }
        internal void Deliver(RunEvent item)
        {
            foreach (var listener in listeners.ToArray()) listener(item);
        }
        private sealed class Subscription : IDisposable
        {
            private List<Action<RunEvent>> listeners;
            private readonly Action<RunEvent> callback;
            internal Subscription(List<Action<RunEvent>> listeners, Action<RunEvent> callback)
            { this.listeners = listeners; this.callback = callback; }
            public void Dispose() { listeners?.Remove(callback); listeners = null; }
        }
    }
}
