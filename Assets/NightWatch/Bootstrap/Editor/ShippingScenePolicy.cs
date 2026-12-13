using System;

namespace NightWatch.Bootstrap.Editor
{
    public static class ShippingScenePolicy
    {
        public const string BootstrapPath = "Assets/NightWatch/Bootstrap/Scenes/Bootstrap.unity";
        public static string[] GetShippingScenes() { return new[] { BootstrapPath }; }
        public static void ValidateSceneList(string[] scenes)
        {
            if (scenes == null || scenes.Length != 1 ||
                !string.Equals(scenes[0], BootstrapPath, StringComparison.Ordinal))
                throw new InvalidOperationException("This development build must contain only the A-owned Bootstrap scene. Fixture/test scenes cannot ship.");
        }
    }
}
