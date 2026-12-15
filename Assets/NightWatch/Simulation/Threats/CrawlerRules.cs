namespace NightWatch.Simulation
{
    /// <summary>SRS §5.1: same physical strike/breach rules, distinct learned tell and target set.</summary>
    public static class CrawlerRules
    {
        public static bool Eligible(int night, EntryId target) => night >= 2 && (target == EntryId.Vent || target == EntryId.CellarHatch);
    }
}
