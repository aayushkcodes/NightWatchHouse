using System;
using NUnit.Framework;
using NightWatch.Bootstrap.Editor;
using NightWatch.Tests.DeveloperA;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// Dependency doubles exercise the real validation method's behavior outside
// Unity. They are not evidence of native Editor or render-pipeline execution.
namespace UnityEngine {
    public class Object {}
    public static class QualitySettings {
        public static string[] names = {"Low", "High"};
        public static Object[] tiers;
        public static Object GetRenderPipelineAssetAt(int i) { return tiers[i]; }
    }
}
namespace UnityEngine.Rendering {
    public class VolumeProfile : Object {}
    public static class GraphicsSettings {
        public static Object defaultRenderPipeline;
        public static T GetSettingsForRenderPipeline<T>() where T : class { return State.Globals as T; }
    }
}
namespace UnityEngine.Rendering.Universal {
    public class UniversalRenderPipelineAsset : Object {}
    public class UniversalRenderPipeline : Object {}
}
namespace UnityEditor {
    public class EditorBuildSettingsScene { public bool enabled; public string path; public EditorBuildSettingsScene(string value,bool include){path=value;enabled=include;} }
    public static class EditorBuildSettings { public static EditorBuildSettingsScene[] scenes; }
    public static class AssetDatabase {
        public static string AssetPathToGUID(string path) { return "stable-"+path; }
        public static T LoadAssetAtPath<T>(string path) where T : class {
            return (path==DevelopmentSetup.PipelinePath ? (object)State.Pipeline : (object)State.Volume) as T;
        }
        public static string GetAssetPath(object value) { return DevelopmentSetup.GlobalPath; }
        public static string[] GetDependencies(string path, bool recursive) { return new[]{DevelopmentSetup.VolumePath}; }
    }
}
namespace NightWatch.Bootstrap.Editor {
    public static class ShippingScenePolicy { public const string BootstrapPath="Bootstrap.unity"; }
    public static class WindowsBuildEntry { public static string[] GetShippingScenes(){return new[]{ShippingScenePolicy.BootstrapPath};} }
    public static class DevelopmentSetup {
        public const string PipelinePath="pipeline", RendererPath="renderer", GlobalPath="globals", VolumePath="volume";
        public static void Configure() { State.ConfigurationCalls++; State.ApplyBindings(); }
    }
}
public static class State {
    public static UniversalRenderPipelineAsset Pipeline = new UniversalRenderPipelineAsset();
    public static UniversalRenderPipeline Globals = new UniversalRenderPipeline();
    public static VolumeProfile Volume = new VolumeProfile();
    public static int ConfigurationCalls;
    public static void ApplyBindings() { GraphicsSettings.defaultRenderPipeline=Pipeline; QualitySettings.tiers=new UnityEngine.Object[]{Pipeline,Pipeline}; EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ShippingScenePolicy.BootstrapPath,true)}; }
    public static void Reset() {ConfigurationCalls=0;ApplyBindings();}
}
public static class ValidationReadOnlyChecks {
    static int failed;
    static void Check(string name, Action action) { State.Reset(); try {action();Console.WriteLine("PASS "+name);}catch(Exception e){failed++;Console.WriteLine("FAIL "+name+": "+e.Message);} }
    static void Require(bool condition,string reason){if(!condition)throw new Exception(reason);}
    static void Validate() { new UnitySetupTests().ExistingUrpAssetsKeepGuidsAndQualityBindings(); }
    public static int Main() {
        Check("valid saved bindings require no setup writes",()=>{Validate();Require(State.ConfigurationCalls==0,"Validation invoked project configuration.");});
        Check("incorrect quality binding fails and remains incorrect",()=>{
            QualitySettings.tiers[1]=null;bool rejected=false;try{Validate();}catch(AssertionException){rejected=true;}
            Require(rejected,"Validation silently repaired a wrong quality binding.");Require(QualitySettings.tiers[1]==null && State.ConfigurationCalls==0,"Validation changed the saved binding.");
        });
        Check("incorrect default pipeline fails without repair",()=>{
            GraphicsSettings.defaultRenderPipeline=null;bool rejected=false;try{Validate();}catch(AssertionException){rejected=true;}
            Require(rejected,"Validation silently repaired a wrong default pipeline.");Require(GraphicsSettings.defaultRenderPipeline==null && State.ConfigurationCalls==0,"Validation changed the default pipeline.");
        });
        Check("extra enabled scene fails after URP validation without repair",()=>{
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ShippingScenePolicy.BootstrapPath,true),new EditorBuildSettingsScene("CottageFixture.unity",true)};
            bool rejected=false;try{Validate();new UnitySetupTests().ShippingListContainsOnlyBootstrap();}catch(AssertionException){rejected=true;}
            Require(rejected,"Earlier validation silently removed the extra enabled scene.");Require(EditorBuildSettings.scenes.Length==2 && State.ConfigurationCalls==0,"Validation rewrote the scene list.");
        });
        Console.WriteLine((4-failed)+"/4 read-only validation checks passed (stubbed Unity dependencies, actual validation methods).");return failed==0?0:1;
    }
}
