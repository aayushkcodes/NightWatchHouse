using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.Rendering;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NightWatch.Bootstrap.Editor
{
    public static class DevelopmentSetup
    {
        public const string RenderingFolder = "Assets/NightWatch/Bootstrap/Rendering";
        public const string PipelinePath = RenderingFolder + "/NightWatchPipeline.asset";
        public const string RendererPath = RenderingFolder + "/NightWatchRenderer.asset";
        // Unity may create these during URP import, before Configure executes.
        // Keep its standard locations and GUIDs; A owns these project settings.
        public const string GlobalPath = "Assets/UniversalRenderPipelineGlobalSettings.asset";
        public const string VolumePath = "Assets/DefaultVolumeProfile.asset";

        public static void ConfigureAndVerifyRepeatability()
        {
            Configure();
            var paths = new[] { PipelinePath, RendererPath, GlobalPath, VolumePath };
            var guids = paths.Select(AssetDatabase.AssetPathToGUID).ToArray();
            if (guids.Any(string.IsNullOrEmpty)) throw new InvalidOperationException("Setup did not create all rendering asset GUIDs.");
            Configure();
            if (!paths.Select(AssetDatabase.AssetPathToGUID).SequenceEqual(guids))
                throw new InvalidOperationException("Repeated setup changed existing rendering asset GUIDs.");
            Debug.Log("[NightWatchBaseline] Repeat configuration preserved asset GUIDs.");
        }

        public static void Configure()
        {
            if (Application.unityVersion != "6000.3.29f1") throw new InvalidOperationException("Wrong Editor patch.");
            if (BuildProfile.GetActiveBuildProfile() != null) throw new InvalidOperationException("Baseline requires no active Build Profile override.");
            EnsureFolder(RenderingFolder);
            EnsureFolder("Assets/NightWatch/Bootstrap/Scenes");
            EditorSettings.serializationMode = SerializationMode.ForceText;
            VersionControlSettings.mode = "Visible Meta Files";
            PlayerSettings.productName = "Night Watch House";
            PlayerSettings.companyName = "NightWatch House Development Studio";
            PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { GraphicsDeviceType.Direct3D11 });
            var playerSettings = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]);
            var handling = playerSettings.FindProperty("activeInputHandler");
            if (handling == null) throw new InvalidOperationException("Input backend setting was not found.");
            handling.intValue = 1;
            playerSettings.ApplyModifiedPropertiesWithoutUndo();
            EnsureRendering();
            EnsureScene();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ShippingScenePolicy.BootstrapPath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[NightWatchBaseline] Configuration saved. Restart Editor to verify input backend.");
        }

        static void EnsureRendering()
        {
            const string package = "Packages/com.unity.render-pipelines.universal";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer == null)
            {
                RequireNewPath(RendererPath);
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(package + "/Runtime/Data/PostProcessData.asset");
                if (renderer.postProcessData == null) throw new InvalidOperationException("Missing URP PostProcessData.");
                AssetDatabase.CreateAsset(renderer, RendererPath);
                ResourceReloader.ReloadAllNullIn(renderer, package);
                EditorUtility.SetDirty(renderer);
            }
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                RequireNewPath(PipelinePath);
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            // URP17.3's concrete global-settings type is internal. Its public,
            // non-generic factory accepts Type and returns the public base type.
            // Discover metadata only; do not invoke non-public methods.
            const string globalsTypeName = "UnityEngine.Rendering.Universal.UniversalRenderPipelineGlobalSettings";
            var globals = AssetDatabase.LoadAssetAtPath<RenderPipelineGlobalSettings>(GlobalPath);
            if (globals == null)
            {
                RequireNewPath(GlobalPath); RequireNewPath(VolumePath);
                var type = typeof(UniversalRenderPipelineAsset).Assembly.GetType(globalsTypeName, true);
                globals = RenderPipelineGlobalSettingsUtils.Create(type, GlobalPath);
                if (globals == null || AssetDatabase.GetAssetPath(globals) != GlobalPath)
                    throw new InvalidOperationException("URP global settings factory did not create the intended asset.");
                if (AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath) == null)
                    throw new InvalidOperationException("URP factory did not generate its default volume profile.");
            }
            if (globals.GetType().FullName != globalsTypeName || AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumePath) == null)
                throw new InvalidOperationException("A-owned URP global settings/profile are incomplete; review existing assets.");
            if (!AssetDatabase.GetDependencies(GlobalPath, true).Contains(VolumePath))
                throw new InvalidOperationException("URP global settings do not reference the expected default volume profile.");
            EditorGraphicsSettings.SetRenderPipelineGlobalSettingsAsset<UniversalRenderPipeline>(globals);
            GraphicsSettings.defaultRenderPipeline = pipeline;
            QualitySettings.ForEach(() => QualitySettings.renderPipeline = pipeline);
        }

        static void EnsureScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ShippingScenePolicy.BootstrapPath) != null) return;
            RequireNewPath(ShippingScenePolicy.BootstrapPath);
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject("Night Watch Development Bootstrap");
            root.AddComponent<BootstrapProbe>();
            var camera = new GameObject("Bootstrap Camera").AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.02f, 0.025f, 0.03f);
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            if (!EditorSceneManager.SaveScene(scene, ShippingScenePolicy.BootstrapPath))
                throw new InvalidOperationException("Could not save Bootstrap scene.");
        }

        static void RequireNewPath(string path)
        {
            if (File.Exists(path) || File.Exists(path + ".meta")) throw new InvalidOperationException("Unexpected asset or metadata at " + path + "; review it instead of overwriting.");
        }
        static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            var parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        [Serializable] sealed class Configuration
        {
            public string unityVersion, activeBuildTarget, renderPipeline, inputBackend, scriptingBackend;
            public string[] shippingScenes, packages;
        }
        public static void Report()
        {
            var report = new Configuration
            {
                unityVersion = Application.unityVersion,
                activeBuildTarget = EditorUserBuildSettings.activeBuildTarget.ToString(),
                renderPipeline = AssetDatabase.GetAssetPath(GraphicsSettings.defaultRenderPipeline),
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
                inputBackend = "Input System only",
#else
                inputBackend = "Unexpected compile symbols",
#endif
                scriptingBackend = PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone).ToString(),
                shippingScenes = WindowsBuildEntry.GetShippingScenes(),
                packages = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages()
                    .Where(p => p.name == "com.unity.inputsystem" || p.name == "com.unity.render-pipelines.universal" || p.name == "com.unity.test-framework")
                    .Select(p => p.name + "@" + p.version).OrderBy(p => p).ToArray()
            };
            var directory = Environment.GetEnvironmentVariable("NWH_BASELINE_EVIDENCE_DIR");
            if (string.IsNullOrEmpty(directory)) throw new InvalidOperationException("Set NWH_BASELINE_EVIDENCE_DIR.");
            Directory.CreateDirectory(directory);
            File.WriteAllText(Path.Combine(directory, "configuration.json"), JsonUtility.ToJson(report, true));
            Debug.Log("[NightWatchBaseline] Configuration report written.");
        }
    }
}
