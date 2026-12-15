using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightWatch.Blackpine
{
    public static class BlackpineAssembly
    {
        private const string Root = "Assets/NightWatch/World/Blackpine";
        private const string Model = Root + "/Model";
        private const string ScenePath = Root + "/BlackpineWalkthrough.unity";

        [Serializable] private sealed class Data { public Surface[] materials; public Interaction[] targets; public int colliderCount; public int visualCount; }
        [Serializable] private sealed class Surface { public string name, texture; public float[] color, emission; public float intensity, metallic, roughness; public bool glass; }
        [Serializable] private sealed class Interaction { public string marker, visual, label, kind; }

        [MenuItem("Night Watch/Blackpine/Assemble walkthrough")]
        public static void Assemble()
        {
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(Model + "/BlackpineData.json"));
            var path = Model + "/Blackpine_v05.fbx";
            var importer = (ModelImporter)AssetImporter.GetAtPath(path);
            importer.preserveHierarchy = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            importer.importCameras = false;
            importer.importLights = true;
            importer.SaveAndReimport();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var cottage = (GameObject)PrefabUtility.InstantiatePrefab(asset, scene);
            PrefabUtility.UnpackPrefabInstance(cottage, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            var nodes = cottage.GetComponentsInChildren<Transform>(true)
                .GroupBy(t => t.name).ToDictionary(g => g.Key, g => g.First());
            var materials = Materials(data);
            int colliders = 0, visuals = 0;
            foreach (var mesh in cottage.GetComponentsInChildren<MeshFilter>(true))
            {
                var renderer = mesh.GetComponent<MeshRenderer>();
                if (mesh.name.StartsWith("BP_COLLIDER__", StringComparison.Ordinal))
                {
                    if (renderer != null) renderer.enabled = false;
                    if (mesh.sharedMesh != null) mesh.gameObject.AddComponent<MeshCollider>().sharedMesh = mesh.sharedMesh;
                    colliders++;
                }
                else if (renderer != null)
                {
                    renderer.sharedMaterials = renderer.sharedMaterials.Select(m =>
                        m != null && materials.TryGetValue(m.name, out var replacement) ? replacement : m).ToArray();
                    visuals++;
                }
            }

            var lamps = cottage.GetComponentsInChildren<Light>(true);
            foreach (var lamp in lamps)
            {
                lamp.intensity = Mathf.Clamp(lamp.intensity, .45f, 9f);
                if (lamp.type != LightType.Directional) lamp.range = Mathf.Clamp(lamp.range, 3f, 9f);
                lamp.shadows = LightShadows.None;
            }
            int targets = 0, doors = 0;
            foreach (var info in data.targets)
            {
                if (!nodes.TryGetValue(info.marker, out var marker) || !nodes.TryGetValue(info.visual, out var visual))
                    continue;
                bool isDoor = info.kind == "door";
                bool lampItem = !isDoor && (info.label.Contains("Lantern") || info.label.Contains("Lamp") || info.label.Contains("Candle"));
                var practical = lampItem ? lamps.Where(l => Vector3.Distance(l.transform.position, marker.position) < 1.1f)
                    .OrderBy(l => Vector3.Distance(l.transform.position, marker.position)).FirstOrDefault() : null;
                Transform hinge = isDoor ? ConfigureDoor(visual, marker) : null;
                var sphere = marker.gameObject.AddComponent<SphereCollider>();
                sphere.radius = .32f / Mathf.Max(.0001f, Mathf.Abs(marker.lossyScale.x));
                sphere.isTrigger = true;
                marker.gameObject.AddComponent<BlackpineTarget>().Configure(Label(info.label), isDoor ? "Open" : practical != null ? "Toggle light" : "Inspect", hinge, practical);
                targets++;
                if (isDoor) doors++;
            }

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(.29f, .34f, .45f);
            RenderSettings.skybox = null;
            var moon = new GameObject("Moonlight").AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(.58f, .70f, 1f);
            moon.intensity = .45f;
            moon.transform.rotation = Quaternion.Euler(47f, -35f, 0f);

            var start = nodes["BP_START"];
            var heading = nodes["BP_LOOK"].position - start.position;
            heading.y = 0f;
            var player = new GameObject("Walkthrough player");
            player.transform.SetPositionAndRotation(start.position, Quaternion.LookRotation(heading));
            var body = player.AddComponent<CharacterController>();
            body.height = 1.76f;
            body.center = Vector3.up * .88f;
            body.radius = .27f;
            body.stepOffset = .31f;
            body.slopeLimit = 55f;
            var camera = new GameObject("Walkthrough view").AddComponent<Camera>();
            camera.gameObject.tag = "MainCamera";
            camera.transform.SetParent(player.transform, false);
            camera.transform.localPosition = Vector3.up * 1.60f;
            camera.nearClipPlane = .04f;
            camera.fieldOfView = 65f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(.045f, .065f, .10f);
            camera.gameObject.AddComponent<AudioListener>();
            var flashlight = new GameObject("Flashlight").AddComponent<Light>();
            flashlight.type = LightType.Spot;
            flashlight.intensity = 7f;
            flashlight.range = 14f;
            flashlight.spotAngle = 64f;
            flashlight.transform.SetParent(camera.transform, false);
            flashlight.color = new Color(1f, .91f, .76f);
            player.AddComponent<BlackpineWalkthrough>().Configure(camera, flashlight);
            Physics.SyncTransforms();
            if (!Physics.Raycast(start.position + Vector3.up * .45f, Vector3.down, out var ground, 1.1f, ~0, QueryTriggerInteraction.Ignore))
                throw new InvalidOperationException("No authored collision under walkthrough spawn.");
            player.transform.position = new Vector3(start.position.x, ground.point.y + .06f, start.position.z);
            if (visuals < 900 || colliders != data.colliderCount || targets != data.targets.Length || doors < 10)
                throw new InvalidOperationException($"Import incomplete: {visuals} visuals, {colliders}/{data.colliderCount} collision proxies, {targets}/{data.targets.Length} targets, {doors} doors.");
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ScenePath)) throw new IOException("Scene save failed.");
            AssetDatabase.SaveAssets();
            Debug.Log($"BLACKPINE READY visuals={visuals} colliders={colliders} targets={targets} doors={doors} spawn={player.transform.position}");
        }

        private static Transform ConfigureDoor(Transform visual, Transform marker)
        {
            var parent = visual.parent;
            var pivot = new GameObject(visual.name + " hinge").transform;
            pivot.SetParent(parent, false);
            pivot.position = visual.position;
            pivot.rotation = Quaternion.identity;
            visual.SetParent(pivot, true);
            marker.SetParent(visual, true);
            var filter = visual.GetComponent<MeshFilter>();
            if (filter != null && filter.sharedMesh != null)
            {
                var box = visual.gameObject.AddComponent<BoxCollider>();
                box.center = filter.sharedMesh.bounds.center;
                box.size = filter.sharedMesh.bounds.size;

            }
            return pivot;
        }

        private static string Label(string text)
        {
            foreach (var prefix in new[] { "DOOR_", "WIN_", "SM_" })
                if (text.StartsWith(prefix, StringComparison.Ordinal))
                {
                    var name = text.Substring(prefix.Length).Split('.')[0].Replace('_', ' ');
                    return prefix == "WIN_" ? name + " window" : prefix == "DOOR_" ? name + " door" : name;
                }
            return text.Replace('_', ' ');
        }

        private static Dictionary<string, Material> Materials(Data data)
        {
            const string folder = Root + "/Materials";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Root, "Materials");
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new InvalidOperationException("URP Lit shader is missing.");
            var result = new Dictionary<string, Material>();
            foreach (var item in data.materials)
            {
                var path = $"{folder}/{item.name}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null)
                {
                    m = new Material(shader);
                    AssetDatabase.CreateAsset(m, path);
                }
                var texture = string.IsNullOrEmpty(item.texture) ? null :
                    AssetDatabase.LoadAssetAtPath<Texture2D>(Model + "/Textures/" + item.texture);
                m.SetTexture("_BaseMap", texture);
                m.SetColor("_BaseColor", texture != null ? Color.white : new Color(item.color[0], item.color[1], item.color[2], item.glass ? .33f : 1f));
                m.SetFloat("_Metallic", item.metallic);
                m.SetFloat("_Smoothness", 1f - item.roughness);
                if (item.intensity > 0f)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", new Color(item.emission[0], item.emission[1], item.emission[2]) * Mathf.Min(4f, item.intensity));
                }
                if (item.glass)
                {
                    var tint = m.GetColor("_BaseColor");
                    tint.a = .33f;
                    m.SetColor("_BaseColor", tint);
                    m.SetFloat("_Surface", 1);
                    m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                    m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    m.SetFloat("_ZWrite", 0f);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.renderQueue = (int)RenderQueue.Transparent;
                }
                EditorUtility.SetDirty(m);
                result[item.name] = m;
            }
            return result;
        }

        [MenuItem("Night Watch/Blackpine/Build Windows walkthrough")]
        public static void Build()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-blackpineOutput");
            var output = index >= 0 ? args[index + 1] : "Builds/Blackpine/Blackpine.exe";
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var build = BuildPipeline.BuildPlayer(new[] { ScenePath }, output, BuildTarget.StandaloneWindows64, BuildOptions.None);
            if (build.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Blackpine Windows build failed: " + build.summary.result);
            Debug.Log("BLACKPINE PLAYER READY " + output);
        }
    }
}