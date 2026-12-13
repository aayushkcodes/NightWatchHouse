namespace NightWatch.Simulation
{
    internal static class StockTransactions
    {
        // Single host thread only: recheck both current values before either mutation.
        internal static bool TryRepair(ref int planks, EntryState entry)
        {
            if (planks <= 0 || entry.Segments >= EntryState.Capacity) return false;
            planks--;
            entry.Segments++;
            return true;
        }
    }
}
