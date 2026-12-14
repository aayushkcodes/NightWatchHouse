namespace NightWatch.Contracts
{
    /// <summary>Proposed initial map anchor IDs. Trap sockets need separate C-authored IDs.</summary>
    public static class InitialAnchors
    {
        /// <summary>Window entry anchor.</summary>
        public static readonly LocationId Window = new LocationId("Window");
        /// <summary>Front door entry anchor.</summary>
        public static readonly LocationId FrontDoor = new LocationId("FrontDoor");
        /// <summary>Vent entry anchor.</summary>
        public static readonly LocationId Vent = new LocationId("Vent");
        /// <summary>Cellar hatch entry anchor.</summary>
        public static readonly LocationId CellarHatch = new LocationId("CellarHatch");
        /// <summary>Basement shared stash anchor.</summary>
        public static readonly LocationId BasementStash = new LocationId("BasementStash");
        /// <summary>Safe recovery anchor.</summary>
        public static readonly LocationId SafeRecovery = new LocationId("SafeRecovery");
    }
}
