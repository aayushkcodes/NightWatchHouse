using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace NightWatch.Bootstrap
{
    // Development baseline only. Networking/gameplay composition lands later.
    public sealed class BootstrapProbe : MonoBehaviour
    {
        [Serializable] public sealed class Result
        {
            public string editorVersion;
            public string platform;
            public string scene;
            public string renderPipeline;
            public string graphicsDevice;
            public bool inputSystem;
            public bool legacyInput;
        }

        IEnumerator Start()
        {
            Debug.Log("[NightWatchBootstrap] Development baseline; gameplay and Steam are not initialized.");
            string output = null;
            var args = Environment.GetCommandLineArgs();
            for (int i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-baselineSmokeResult") output = args[i + 1];
            if (string.IsNullOrEmpty(output)) yield break;
            yield return null;
            yield return null;
            var result = new Result
            {
                editorVersion = Application.unityVersion,
                platform = Application.platform.ToString(),
                scene = SceneManager.GetActiveScene().path,
                renderPipeline = GraphicsSettings.currentRenderPipeline == null ? "Built-in" : GraphicsSettings.currentRenderPipeline.GetType().FullName,
                graphicsDevice = SystemInfo.graphicsDeviceType.ToString(),
#if ENABLE_INPUT_SYSTEM
                inputSystem = true,
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
                legacyInput = true,
#endif
            };
            File.WriteAllText(output, JsonUtility.ToJson(result, true));
            Application.Quit(0);
        }
    }
}
