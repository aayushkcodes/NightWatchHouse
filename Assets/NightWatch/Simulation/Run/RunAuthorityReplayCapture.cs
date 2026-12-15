using System;
using System.Collections.Generic;
using System.Linq;
namespace NightWatch.Simulation
{
    public sealed partial class RunAuthority
    {
        // Capture around one actual call. Copy new records without consuming A/C result queues or changing sequence counters.
        internal ReplayFrame ApplyRecorded(ReplayInput input, long sequence, int players)
        {
            var t = threatEvents.Count; var r = recoveryEvents.Count; var s = scheduleDecisions.Count;
            var d = dawnResults.Count; var end = terminalResults.Count;
            var inspections = inspectionResults.Select(results => results.Count).ToArray();
            var cues = new List<RunTraceRecord>();
            trace.CaptureTarget = cues;
            try
            {
                var accepted = input.Apply(this);
                var privateResults = new List<InspectionResult>();
                for (var actor = 0; actor < players; actor++) privateResults.AddRange(inspectionResults[actor].Skip(inspections[actor]));
                return new ReplayFrame(this, players, sequence, accepted, cues.ToArray(),
                    threatEvents.Skip(t).ToArray(), recoveryEvents.Skip(r).ToArray(), scheduleDecisions.Skip(s).ToArray(),
                    dawnResults.Skip(d).ToArray(), terminalResults.Skip(end).ToArray(), privateResults.ToArray());
            }
            finally { trace.CaptureTarget = null; }
        }
    }
}
