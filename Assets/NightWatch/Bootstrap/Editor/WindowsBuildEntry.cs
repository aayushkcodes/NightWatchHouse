using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace NightWatch.Bootstrap.Editor
{
    public static class WindowsBuildEntry
    {
        public static string[] GetShippingScenes() { return ShippingScenePolicy.GetShippingScenes(); }

        [MenuItem("Night Watch/Build Windows Development Baseline")]
        public static void BuildWindows()
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.StandaloneWindows64)
                throw new InvalidOperationException("Launch the pinned Editor with -buildTarget Win64.");
            var scenes = GetShippingScenes();
            ShippingScenePolicy.ValidateSceneList(scenes);
            foreach (var scene in scenes)
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene) == null)
                    throw new InvalidOperationException("Missing shipping scene: " + scene);
            var output = Environment.GetEnvironmentVariable("NWH_BASELINE_BUILD_PATH");
            if (string.IsNullOrEmpty(output)) output = Path.GetFullPath("Builds/Windows/NightWatchHouse.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes, target = BuildTarget.StandaloneWindows64,
                locationPathName = output, options = BuildOptions.None
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + report.summary.result + "; errors=" + report.summary.totalErrors);
            Debug.Log("[NightWatchBaseline] Windows build succeeded; scene allowlist=" + string.Join(",", scenes));
        }
    }
}
