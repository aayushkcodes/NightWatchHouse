using System;
namespace NightWatch.Contracts
{
    /// <summary>C's presentation boundary. The adapter binds the local player; no authority or transport types leak through.</summary>
    public interface IRunClient
    {
        /// <summary>Reads the current full local-recipient view. Repeated reads may return the same revision.</summary>
        RunSnapshot ReadSnapshot();
        /// <summary>Sends an untrusted intent. Return does not imply gameplay success; observe state/events.</summary>
        void SendAction(CommandEnvelope command);
        /// <summary>Subscribes to ordered public events. Dispose the token to unsubscribe; callbacks run on the adapter thread.</summary>
        IDisposable Subscribe(Action<RunEvent> onEvent);
    }
}
