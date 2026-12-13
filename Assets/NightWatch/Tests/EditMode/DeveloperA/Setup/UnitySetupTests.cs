using System;
using System.Linq;
using NightWatch.Bootstrap;
using NightWatch.Bootstrap.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Profile;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace NightWatch.Tests.DeveloperA
{
    public sealed class UnitySetupTests
    {
        [Test] public void ExactEditorPatch() { Assert.That(Application.unityVersion, Is.EqualTo("6000.3.29f1")); }
        [TestCase("com.unity.render-pipelines.universal", "17.3.0")]
        [TestCase("com.unity.inputsystem", "1.20.1")]
        [TestCase("com.unity.test-framework", "1.6.0")]
        public void ResolvedPackagePins(string name, string version)
        {
            var package = UnityEditor.PackageManager.PackageInfo.GetAllRegisteredPackages().Single(p => p.name == name);
            Assert.That(package.version, Is.EqualTo(version));
        }
        [Test] public void WindowsTargetAndBackend()
        {
            Assert.That(EditorUserBuildSettings.activeBuildTarget, Is.EqualTo(BuildTarget.StandaloneWindows64));
            Assert.That(BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneWindows64), Is.True);
            Assert.That(PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone), Is.EqualTo(ScriptingImplementation.Mono2x));
        }
        [Test] public void NewInputBackendOnly()
        {
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            Assert.Pass();
#else
            Assert.Fail("Restart with Input System only; expected ENABLE_INPUT_SYSTEM without ENABLE_LEGACY_INPUT_MANAGER.");
#endif
        }
        [Test] public void ExistingUrpAssetsKeepGuidsAndQualityBindings()
        {
            var paths = new[] { DevelopmentSetup.PipelinePath, DevelopmentSetup.RendererPath, DevelopmentSetup.GlobalPath, DevelopmentSetup.VolumePath };
            var guids = paths.Select(AssetDatabase.AssetPathToGUID).ToArray();
            Assert.That(guids.All(guid => !string.IsNullOrEmpty(guid)), Is.True);
            DevelopmentSetup.Configure();
            Assert.That(paths.Select(AssetDatabase.AssetPathToGUID), Is.EqualTo(guids), "Repeated configuration must reuse existing URP assets.");
            var expected = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(DevelopmentSetup.PipelinePath);
            Assert.That(expected, Is.Not.Null);
            Assert.That(GraphicsSettings.defaultRenderPipeline, Is.SameAs(expected));
            for (int i = 0; i < QualitySettings.names.Length; i++)
                Assert.That(QualitySettings.GetRenderPipelineAssetAt(i), Is.SameAs(expected), QualitySettings.names[i]);
            Assert.That(AssetDatabase.GetAssetPath(GraphicsSettings.GetSettingsForRenderPipeline<UniversalRenderPipeline>()), Is.EqualTo(DevelopmentSetup.GlobalPath));
            Assert.That(AssetDatabase.LoadAssetAtPath<VolumeProfile>(DevelopmentSetup.VolumePath), Is.Not.Null);
            Assert.That(AssetDatabase.GetDependencies(DevelopmentSetup.GlobalPath, true), Does.Contain(DevelopmentSetup.VolumePath));
        }
        [Test] public void BootstrapSceneContainsOnlyBaselineComposition()
        {
            var scene = SceneManager.GetSceneByPath(ShippingScenePolicy.BootstrapPath);
            bool openedHere = !scene.isLoaded;
            if (openedHere) scene = EditorSceneManager.OpenScene(ShippingScenePolicy.BootstrapPath, OpenSceneMode.Additive);
            try
            {
                Assert.That(scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<BootstrapProbe>()).Count(), Is.EqualTo(1));
                Assert.That(scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Camera>()).Count(), Is.EqualTo(1));
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }
        [Test] public void ShippingListContainsOnlyBootstrap()
        {
            Assert.That(WindowsBuildEntry.GetShippingScenes(), Is.EqualTo(new[] { ShippingScenePolicy.BootstrapPath }));
            Assert.That(EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path), Is.EqualTo(WindowsBuildEntry.GetShippingScenes()));
        }
        [Test] public void FixtureInjectionIsRejected()
        {
            Assert.Throws<InvalidOperationException>(() => ShippingScenePolicy.ValidateSceneList(new[] {
                ShippingScenePolicy.BootstrapPath, "Assets/NightWatch/World/TestScenes/CottageFixture.unity" }));
        }
        [Test] public void EmptySceneListIsRejected() { Assert.Throws<InvalidOperationException>(() => ShippingScenePolicy.ValidateSceneList(Array.Empty<string>())); }
        [Test] public void DuplicateBootstrapIsRejected() { Assert.Throws<InvalidOperationException>(() => ShippingScenePolicy.ValidateSceneList(new[] { ShippingScenePolicy.BootstrapPath, ShippingScenePolicy.BootstrapPath })); }
        [Test] public void CallerCannotMutateSceneAuthority()
        {
            var copy = WindowsBuildEntry.GetShippingScenes(); copy[0] = "unsafe.unity";
            Assert.That(WindowsBuildEntry.GetShippingScenes()[0], Is.EqualTo(ShippingScenePolicy.BootstrapPath));
        }
        [Test] public void GlobalFixtureEntryCannotOverrideExplicitShippingList()
        {
            var original = EditorBuildSettings.scenes;
            try
            {
                EditorBuildSettings.scenes = original.Concat(new[] { new EditorBuildSettingsScene("Assets/NightWatch/World/TestScenes/CottageFixture.unity", true) }).ToArray();
                Assert.That(WindowsBuildEntry.GetShippingScenes(), Is.EqualTo(new[] { ShippingScenePolicy.BootstrapPath }));
            }
            finally { EditorBuildSettings.scenes = original; }
        }
        [Test] public void NoHiddenBuildProfileOverride() { Assert.That(BuildProfile.GetActiveBuildProfile(), Is.Null); }
        [Test] public void BuildCodeIsEditorOnly()
        {
            var assemblies = UnityEditor.Compilation.CompilationPipeline.GetAssemblies(UnityEditor.Compilation.AssembliesType.Player);
            Assert.That(assemblies.Any(a => a.name == "NightWatch.Bootstrap.Editor" || a.name == "NightWatch.DeveloperA.Setup.EditMode.Tests"), Is.False);
        }
    }
}
