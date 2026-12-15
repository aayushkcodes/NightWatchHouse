using System.Collections.Generic;

namespace NightWatch.Simulation
{
    public enum RunTraceKind { Warning, AttackStarted, Strike, Breach, ThreatEnded, InspectionCompleted, RepairCompleted, DawnEntered }

    /// <summary>B-local diagnostic values, not a replay or shared network contract.</summary>
    public readonly struct RunTraceRecord
    {
        public long Sequence { get; }
        public long Tick { get; }
        public RunTraceKind Kind { get; }
        public int Recipient { get; }
        public long ObligationId { get; }
        public EntryId Target { get; }
        public int Segments { get; }
        public int Integrity { get; }

        internal RunTraceRecord(long sequence, long tick, RunTraceKind kind, int recipient,
            long obligationId, EntryId target, int segments, int integrity)
        {
            Sequence = sequence;
            Tick = tick;
            Kind = kind;
            Recipient = recipient;
            ObligationId = obligationId;
            Target = target;
            Segments = segments;
            Integrity = integrity;
        }
    }

    /// <summary>Fixed-size diagnostic ring: ordinary ticks allocate nothing and history cannot grow indefinitely.</summary>
    internal sealed class RunTrace
    {
        private readonly RunTraceRecord[] records = new RunTraceRecord[128];
        private int count;
        private int next;
        private long sequence;
        internal List<RunTraceRecord> CaptureTarget;

        internal long Add(long tick, RunTraceKind kind, int recipient, long obligationId,
            EntryId target, int segments, int integrity)
        {
            var id = ++sequence;
            records[next] = new RunTraceRecord(id, tick, kind, recipient, obligationId, target, segments, integrity);
            CaptureTarget?.Add(records[next]);
            next = (next + 1) % records.Length;
            if (count < records.Length) count++;
            return id;
        }

        internal RunTraceRecord[] Read(int actor)
        {
            var output = new List<RunTraceRecord>(count);
            var start = (next - count + records.Length) % records.Length;
            for (var i = 0; i < count; i++)
            {
                var record = records[(start + i) % records.Length];
                if (record.Recipient == 0 || record.Recipient == actor) output.Add(record);
            }
            return output.ToArray();
        }
    }
}
