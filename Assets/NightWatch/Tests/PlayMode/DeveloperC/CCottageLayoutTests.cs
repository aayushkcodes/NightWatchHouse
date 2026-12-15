#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NightWatch.CottageMap;
using NightWatch.World;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NightWatch.DeveloperC.Tests
{
    public sealed class CCottageLayoutTests
    {
        private const string ScenePath = "Assets/NightWatch/World/Cottage/Cottage.unity";
        private const string MapPath = "Assets/NightWatch/Content/Maps/CottageMap.asset";
        private const float ProbeRadius = 0.32f;
        private const float ProbeHeight = 1.8f;
        private const float GroundClearance = 0.1f;
        private const float SampleSpacing = 0.15f;
        private const float StandingView = 1.6f;
        private const float CrouchedView = 1.05f;

        private static readonly string[] EntryIds = { "FrontDoor", "Window", "Vent", "CellarHatch" };
        private readonly Collider[] _overlaps = new Collider[1];
        private Scene _scene;

        [UnityTest]
        public IEnumerator FourEntriesFourUniqueSockets()
        {
            yield return LoadCottage();
            CMapCatalog map = AssetDatabase.LoadAssetAtPath<CMapCatalog>(MapPath);
            Assert.That(map, Is.Not.Null, "Cottage needs its authored map manifest.");

            Transform entriesRoot = Root("Entries");
            EntryAnchor[] entries = entriesRoot.GetComponentsInChildren<EntryAnchor>();
            Assert.That(entries.Select(entry => entry.Id), Is.EquivalentTo(EntryIds));
            Assert.That(entries.Select(entry => entry.TrapSocketId),
                Is.EquivalentTo(EntryIds.Select(id => id + "TrapSocket")));
            Collider[] sockets = entries.Select(entry => entry.TrapSocket).ToArray();
            Assert.That(sockets.Length, Is.EqualTo(4));
            Assert.That(sockets, Has.All.Not.Null);
            Assert.That(sockets.Distinct().Count(), Is.EqualTo(4));
            Assert.That(sockets.Select(socket => socket.bounds.center).Distinct().Count(), Is.EqualTo(4));
            Assert.That(entries.Select(entry => map.LabelFor(entry.Id)),
                Is.EquivalentTo(new[] { "Front Door", "Window", "Vent", "Cellar Hatch" }));
            Assert.That(map.LabelFor("BasementStash"), Is.EqualTo("Basement Stash"));
            Assert.That(map.LabelFor("SafeRecovery"), Is.EqualTo("Safe Recovery"));
            foreach (EntryAnchor entry in entries)
                Assert.That(Child(entry.transform, "Label").GetComponent<TextMesh>().text,
                    Is.EqualTo(map.LabelFor(entry.Id)));

            Transform routes = Root("Routes");
            CheckEntryRoute(entries.Single(entry => entry.Id == "FrontDoor"), routes, "Spawn", "FrontHall");
            EntryAnchor window = entries.Single(entry => entry.Id == "Window");
            CheckEntryRoute(window, routes, "Spawn", "FrontHall", "LivingRoom", "WindowApproach");
            CheckEntryRoute(window, routes, "Spawn", "FrontHall", "KitchenHallTurn", "KitchenHallDoor",
                "KitchenDining", "LivingKitchenDoor", "WindowKitchenTurn", "WindowAlternate");
            CheckEntryRoute(entries.Single(entry => entry.Id == "Vent"), routes, "Spawn", "FrontHall",
                "KitchenHallTurn", "BasementHallTurn", "BasementThreshold", "LaundryHallTurn", "LaundryDoor",
                "LaundryApproach", "Laundry");
            CheckEntryRoute(entries.Single(entry => entry.Id == "CellarHatch"), routes, "Spawn", "FrontHall",
                "KitchenHallTurn", "BasementHallTurn", "BasementThreshold", "StairTop", "StairUpperEnd",
                "StairTurn", "StairLowerStart", "StairFoot", "LowerLanding", "CellarCorridor");
            CheckRoute(Points(routes, "LowerLanding", "SupplyRoom", "BasementStash"));
        }

        [UnityTest]
        public IEnumerator GroundFloorLoopAndSeparateBasementRouteAreWalkable()
        {
            yield return LoadCottage();

            Transform routes = Root("Routes");
            CheckRoute(Points(routes, "FrontHall", "LivingRoom", "LivingKitchenDoor", "KitchenDining",
                "KitchenHallDoor", "KitchenHallTurn", "FrontHall"));
            CheckRoute(Points(routes, "FrontHall", "KitchenHallTurn", "BasementHallTurn", "BasementThreshold",
                "LaundryHallTurn", "LaundryDoor", "LaundryApproach", "Laundry"));

            EntryAnchor[] entries = Root("Entries").GetComponentsInChildren<EntryAnchor>();
            CheckEntryRoute(entries.Single(entry => entry.Id == "FrontDoor"), routes, "Spawn", "FrontHall");
            EntryAnchor window = entries.Single(entry => entry.Id == "Window");
            CheckEntryRoute(window, routes, "FrontHall", "LivingRoom", "WindowApproach");
            CheckEntryRoute(window, routes, "FrontHall", "KitchenHallTurn", "KitchenHallDoor", "KitchenDining",
                "LivingKitchenDoor", "WindowKitchenTurn", "WindowAlternate");
            CheckEntryRoute(entries.Single(entry => entry.Id == "Vent"), routes, "BasementThreshold",
                "LaundryHallTurn", "LaundryDoor", "LaundryApproach", "Laundry");

            string[] descent = { "BasementThreshold", "StairTop", "StairUpperEnd", "StairTurn",
                "StairLowerStart", "StairFoot", "LowerLanding" };
            CheckEntryRoute(entries.Single(entry => entry.Id == "CellarHatch"), routes,
                descent.Append("CellarCorridor").ToArray());
            Vector3[] stairPoints = Points(routes, descent);
            CheckRoute(stairPoints);
            CheckRoute(stairPoints.Reverse().ToArray());
            CheckStairHeadroom(stairPoints);
            CheckRoute(Points(routes, "LowerLanding", "SupplyRoom", "BasementStash"));
            CheckRoute(Points(routes, "LowerLanding", "RecoveryApproach", "RecoveryTurnOne", "RecoveryTurnTwo",
                "RecoveryThreshold", "SafeRecovery"));
            Assert.That(Vector3.Distance(Child(routes, "StairFoot").position, new Vector3(13.7f, -3f, 8.6f)),
                Is.LessThanOrEqualTo(0.01f), "The stair must meet the preserved basement route.");
            Assert.That(Vector3.Distance(Child(routes, "LowerLanding").position, new Vector3(13.7f, -3f, 9.62f)),
                Is.LessThanOrEqualTo(0.01f), "The basement landing must stay in place.");

            var defender = new GameObject("Stationary Window defender");
            SceneManager.MoveGameObjectToScene(defender, _scene);
            CapsuleCollider capsule = defender.AddComponent<CapsuleCollider>();
            capsule.radius = ProbeRadius;
            capsule.height = ProbeHeight;
            capsule.center = Vector3.up * (ProbeHeight / 2f);
            foreach (Transform stand in new[] { window.RepairStand, window.TrapStand })
            {
                defender.transform.position = stand.position;
                Physics.SyncTransforms();
                CheckRoute(Points(routes, "FrontHall", "KitchenHallTurn", "KitchenHallDoor", "KitchenDining"));
            }
        }

        [UnityTest]
        public IEnumerator RecoveryIsReachableWithNoDefenseSightline()
        {
            yield return LoadCottage();

            Transform routes = Root("Routes");
            CheckRoute(Points(routes, "Spawn", "FrontHall", "KitchenHallTurn", "BasementHallTurn",
                "BasementThreshold", "StairTop", "StairUpperEnd", "StairTurn", "StairLowerStart", "StairFoot",
                "LowerLanding", "RecoveryApproach", "RecoveryTurnOne", "RecoveryTurnTwo", "RecoveryThreshold",
                "SafeRecovery"));

            Transform[] viewpoints = Root("RecoveryViews").Cast<Transform>().ToArray();
            Assert.That(viewpoints.Length, Is.GreaterThanOrEqualTo(4),
                "Sample the recovery threshold, center, and room edges.");
            foreach (Transform viewpoint in viewpoints)
                CheckRoute(new[] { viewpoint.position });

            Transform shell = Root("Cottage Shell");
            EntryAnchor[] entries = Root("Entries").GetComponentsInChildren<EntryAnchor>();
            Assert.That(entries.Select(entry => entry.Id), Is.EquivalentTo(EntryIds));
            foreach (EntryAnchor entry in entries)
            {
                Collider target = entry.TrapSocket;
                Assert.That(target, Is.Not.Null, $"Sightline target is missing at {entry.Id}.");
                Vector3 control = entry.TrapStand.position + Vector3.up * StandingView;
                Assert.That(FirstHit(control, target.bounds.center).collider, Is.EqualTo(target),
                    $"Expected a clear ray to {entry.Id} from its trap placement approach.");

                foreach (Transform viewpoint in viewpoints)
                {
                    foreach (float height in new[] { StandingView, CrouchedView })
                    {
                        Vector3 eye = viewpoint.position + Vector3.up * height;
                        RaycastHit hit = FirstHit(eye, target.bounds.center);
                        Assert.That(hit.collider, Is.Not.EqualTo(target),
                            $"{viewpoint.name} at eye height {height:F2} m sees {entry.Id}.");
                        Assert.That(hit.collider.transform.IsChildOf(shell), Is.True,
                            $"Expected solid cottage geometry between {viewpoint.name} and {entry.Id}.");
                    }
                }
            }
        }

        private static readonly string[] UpperStairRoute =
        {
            "FrontHall", "UpperStairHallTurn", "UpperStairApproach", "UpperStairThreshold",
            "UpperStairFoot", "UpperStairTop", "UpperStairArrivalTurn", "UpperLandingEast",
            "UpperLanding"
        };

        [UnityTest]
        public IEnumerator UpperRoomsAndUtilityCoverAreReachable()
        {
            yield return LoadCottage();

            Transform routes = Root("Routes");
            CheckRoute(Points(routes, UpperStairRoute));
            CheckRoute(Points(routes, "UpperLanding", "BedroomOne"));
            CheckRoute(Points(routes, "UpperLanding", "BedroomHallSouth", "BedroomHallNorth", "BedroomTwo"));
            CheckRoute(Points(routes, "UpperLanding", "UpperLandingEast", "BathHallTurn", "FullBath"));
            CheckRoute(Points(routes, "UpperLanding", "UpperLandingEast", "BathHallTurn", "WCHallTurn", "WC"));
            CheckRoute(Points(routes, "UpperLanding", "UtilityThreshold", "UtilityInnerDoor",
                "UtilityNearTurn", "UtilityFarTurn", "UtilityHide"));
            CheckRoute(Points(routes, "UpperLanding", "AtticStairThreshold"));

            Vector3 eye = Child(routes, "UpperLanding").position + Vector3.up * StandingView;
            Vector3 target = Child(routes, "UtilityHide").position + Vector3.up * StandingView;
            Assert.That(FirstHit(eye, target).collider.gameObject.name, Is.EqualTo("Utility Sightline Partition"));

            Vector3 threshold = Child(routes, "UtilityThreshold").position + Vector3.up * StandingView;
            Vector3 toThreshold = threshold - eye;
            Assert.That(_scene.GetPhysicsScene().Raycast(eye, toThreshold.normalized, out _,
                toThreshold.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.False);
        }

        [UnityTest]
        public IEnumerator UpperStairHasContinuousFootingAndGuardedEdges()
        {
            yield return LoadCottage();

            Transform routes = Root("Routes");
            Vector3[] stairPoints = Points(routes, UpperStairRoute);
            CheckRoute(stairPoints);
            CheckRoute(stairPoints.Reverse().ToArray());
            CheckStairHeadroom(stairPoints);
            CheckRoute(Points(routes, "FrontHall", "KitchenHallTurn", "BasementHallTurn", "BasementThreshold"));
            Assert.That(Vector3.Distance(Child(routes, "UpperStairThreshold").position,
                Child(routes, "BasementThreshold").position), Is.GreaterThan(1.8f));

            Assert.That(FirstHit(new Vector3(8f, 3.9f, -4f), new Vector3(8f, 3.9f, -5.2f))
                .collider.gameObject.name, Is.EqualTo("North Stair Cutout Guard"));
            Assert.That(FirstHit(new Vector3(8f, 3.9f, -6.82f), new Vector3(8f, 3.9f, -6.1f))
                .collider.gameObject.name, Is.EqualTo("South Stair Cutout Guard"));
            Assert.That(FirstHit(new Vector3(4.5f, 3.9f, -5.65f), new Vector3(5.55f, 3.9f, -5.65f))
                .collider.gameObject.name, Is.EqualTo("West Stair Cutout Guard"));

            CheckUpperLandingPassing(0f, 3.7f, 4.8f);
            CheckUpperLandingPassing(3f, 10.95f, 12.25f);
        }

        private void CheckUpperLandingPassing(float floorY, float westX, float eastX)
        {
            const float southZ = -6.10f;
            const float northZ = -5.20f;
            float middleX = (westX + eastX) / 2f;
            var standIn = new GameObject("Stationary upper stair landing player");
            SceneManager.MoveGameObjectToScene(standIn, _scene);
            var capsule = standIn.AddComponent<CapsuleCollider>();
            capsule.radius = ProbeRadius;
            capsule.height = ProbeHeight;
            capsule.center = Vector3.up * (ProbeHeight / 2f);

            // Check the stationary position before adding its collider to route queries.
            capsule.enabled = false;
            CheckRoute(new[] { new Vector3(middleX, floorY, southZ), new Vector3(middleX, floorY, northZ) });
            capsule.enabled = true;
            standIn.transform.position = new Vector3(middleX, floorY, southZ);
            Physics.SyncTransforms();
            CheckRoute(new[] { new Vector3(westX, floorY, northZ), new Vector3(eastX, floorY, northZ) });

            standIn.transform.position = new Vector3(middleX, floorY, northZ);
            Physics.SyncTransforms();
            CheckRoute(new[] { new Vector3(eastX, floorY, southZ), new Vector3(westX, floorY, southZ) });
            Object.DestroyImmediate(standIn);
        }

        [UnityTest]
        public IEnumerator AtticRouteAndSupplySpotsAreReachable()
        {
            yield return LoadCottage();

            Transform routes = Root("Routes");
            Vector3[] attic = Points(routes, "AtticStairThreshold", "AtticStairFoot", "AtticStairTop",
                "AtticLanding", "AtticLandingTurn", "AtticRidge", "AtticStorage");
            CheckRoute(Points(routes, "UpperLanding", "AtticStairThreshold"));
            CheckRoute(attic);
            CheckRoute(attic.Reverse().ToArray());
            CheckStairHeadroom(attic);

            Transform supplies = Root("SupplySpots");
            CheckRoute(Points(routes, "KitchenDining", "KitchenPantryApproach"));
            CheckRoute(Points(routes, "FullBath", "BathroomCabinetApproach"));
            var markerApproaches = new[]
            {
                (marker: "KitchenPantry", approach: "KitchenPantryApproach"),
                (marker: "BathroomCabinet", approach: "BathroomCabinetApproach"),
                (marker: "AtticCrate", approach: "AtticStorage"),
            };
            foreach (var pair in markerApproaches)
            {
                Transform marker = Child(supplies, pair.marker);
                Vector3 approach = Child(routes, pair.approach).position;
                Assert.That(marker.GetComponents<Component>(), Has.Length.EqualTo(1),
                    $"{marker.name} should remain a passive transform.");
                Assert.That(Vector2.Distance(new Vector2(marker.position.x, marker.position.z),
                    new Vector2(approach.x, approach.z)), Is.LessThanOrEqualTo(1.25f),
                    $"{marker.name} has no adjacent standing position.");
            }

            PhysicsScene physics = _scene.GetPhysicsScene();
            bool guardHit = physics.Raycast(new Vector3(11f, 6.8f, 6.8f), Vector3.left, out RaycastHit guard,
                1.5f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Assert.That(guardHit, Is.True, "The east edge of the loft opening needs a guard.");
            Assert.That(guard.collider.name, Is.EqualTo("Opening East Guard"));

            bool roofHit = physics.Raycast(new Vector3(11.7f, 8.2f, 9.6f), Vector3.up, out RaycastHit roof,
                2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Assert.That(roofHit, Is.True, "The rear pitch should close the loft above the standing route.");
            Assert.That(roof.collider.name, Is.EqualTo("Rear Roof Pitch"));

            CMapCatalog map = AssetDatabase.LoadAssetAtPath<CMapCatalog>(MapPath);
            Assert.That(map, Is.Not.Null);
            SerializedProperty locations = new SerializedObject(map).FindProperty("_locations");
            Assert.That(locations, Is.Not.Null);
            Assert.That(locations.arraySize, Is.EqualTo(6));
            var actual = new System.Collections.Generic.Dictionary<string, string>();
            for (int index = 0; index < locations.arraySize; index++)
            {
                SerializedProperty location = locations.GetArrayElementAtIndex(index);
                actual.Add(location.FindPropertyRelative("_id").stringValue,
                    location.FindPropertyRelative("_label").stringValue);
            }
            var expected = new System.Collections.Generic.Dictionary<string, string>
            {
                ["FrontDoor"] = "Front Door",
                ["Window"] = "Window",
                ["Vent"] = "Vent",
                ["CellarHatch"] = "Cellar Hatch",
                ["BasementStash"] = "Basement Stash",
                ["SafeRecovery"] = "Safe Recovery",
            };
            Assert.That(actual, Is.EquivalentTo(expected));
        }

        [UnityTest]
        public IEnumerator DressingPreservesCirculationAndOccupiedWorkStands()
        {
            yield return LoadCottage();
            Transform dressing = Root("Cottage Interior Dressing");
            CheckDressingIsVisualOnly(dressing);
            foreach (string name in new[] { "FrontHall", "LivingRoom", "KitchenDining", "Laundry", "UpperLanding",
                "BedroomOne", "BedroomTwo", "FullBath", "WC", "Utility", "Attic", "TimberFinishes" })
            {
                Assert.That(Child(dressing, name).GetComponentsInChildren<MeshRenderer>().Any(item => item.enabled),
                    Is.True, $"Dressing group {name} has no visible geometry.");
            }

            Transform routes = Root("Routes");
            EntryAnchor window = Root("Entries").GetComponentsInChildren<EntryAnchor>()
                .Single(entry => entry.Id == "Window");
            string[] alternate = { "FrontHall", "KitchenHallTurn", "KitchenHallDoor", "KitchenDining",
                "LivingKitchenDoor", "WindowKitchenTurn", "WindowAlternate" };
            CheckEntryRoute(window, routes, alternate);

            var defender = new GameObject("Stationary Window defender for dressing");
            SceneManager.MoveGameObjectToScene(defender, _scene);
            CapsuleCollider capsule = defender.AddComponent<CapsuleCollider>();
            capsule.radius = ProbeRadius;
            capsule.height = ProbeHeight;
            capsule.center = Vector3.up * (ProbeHeight / 2f);
            try
            {
                foreach (Transform stand in new[] { window.RepairStand, window.TrapStand })
                {
                    defender.transform.position = stand.position;
                    Physics.SyncTransforms();
                    CheckRoute(Points(routes, "FrontHall", "KitchenHallTurn", "KitchenHallDoor", "KitchenDining"));
                    Transform free = stand == window.RepairStand ? window.TrapStand : window.RepairStand;
                    CheckRoute(Points(routes, alternate).Append(free.position).ToArray());
                }
            }
            finally
            {
                Object.DestroyImmediate(defender);
            }

            MeshRenderer[] renderers = dressing.GetComponentsInChildren<MeshRenderer>();
            foreach (string node in new[] { "FrontHall", "KitchenHallDoor", "LivingKitchenDoor", "LaundryDoor",
                         "UpperStairThreshold", "BasementThreshold", "UpperLanding", "UtilityThreshold",
                         "AtticStairThreshold", "AtticLanding", "AtticRidge" })
            {
                Vector3 ground = Child(routes, node).position;
                Bounds clearance = new Bounds(ground + Vector3.up * 1.28f, new Vector3(0.42f, 1.0f, 0.42f));
                Assert.That(renderers.Where(renderer => renderer.enabled && renderer.bounds.Intersects(clearance))
                    .Select(renderer => renderer.name).ToArray(), Is.Empty, $"Visual obstruction at {node}.");
            }
        }

        [UnityTest]
        public IEnumerator DressingPreservesEntrySightlines()
        {
            yield return LoadCottage();
            MeshRenderer[] dressing = Root("Cottage Interior Dressing").GetComponentsInChildren<MeshRenderer>();
            foreach (EntryAnchor entry in Root("Entries").GetComponentsInChildren<EntryAnchor>())
            {
                Vector3 eye = entry.TrapStand.position + Vector3.up * StandingView;
                Vector3 target = entry.TrapSocket.bounds.center;
                Assert.That(FirstHit(eye, target).collider, Is.EqualTo(entry.TrapSocket), entry.Id);
                CheckDressingSightline(dressing, eye, Child(entry.transform, "Label").position, entry.Id);
            }

            Transform routes = Root("Routes");
            Transform markers = Root("SupplySpots");
            foreach (var pair in new[] { (marker: "KitchenPantry", route: "KitchenPantryApproach"),
                         (marker: "BathroomCabinet", route: "BathroomCabinetApproach"),
                         (marker: "AtticCrate", route: "AtticStorage") })
            {
                Vector3 eye = Child(routes, pair.route).position + Vector3.up * StandingView;
                Vector3 marker = Child(markers, pair.marker).position;
                CheckDressingSightline(dressing, eye, marker + Vector3.up * 0.05f, pair.marker);
            }
        }

        [UnityTest]
        public IEnumerator ExteriorDressingPreservesDefenseAnchors()
        {
            yield return LoadCottage();
            Transform dressing = Root("Cottage Exterior Dressing");
            CheckDressingIsVisualOnly(dressing);
            foreach (string name in new[] { "FrontPorch", "UpperBay", "WestLeanTo", "RoofAndCladdingTrim" })
            {
                Assert.That(Child(dressing, name).GetComponentsInChildren<MeshRenderer>().Any(item => item.enabled),
                    Is.True, $"Exterior group {name} has no visible geometry.");
            }
            EntryAnchor[] entries = Root("Entries").GetComponentsInChildren<EntryAnchor>();
            Assert.That(entries.Select(entry => entry.Id), Is.EquivalentTo(EntryIds));
            Assert.That(entries.Select(entry => entry.TrapSocketId),
                Is.EquivalentTo(EntryIds.Select(id => id + "TrapSocket")));
            foreach (EntryAnchor entry in entries)
            {
                Assert.That(entry.RepairStand, Is.Not.Null, entry.Id);
                Assert.That(entry.TrapStand, Is.Not.Null, entry.Id);
                Assert.That(entry.TrapSocket, Is.Not.Null, entry.Id);
            }

            // Exterior renderers combine several walls in one mesh. Test their triangles
            // instead of interpreting an entire combined renderer bound as solid.
            var probes = new GameObject("Exterior dressing mesh probes");
            SceneManager.MoveGameObjectToScene(probes, _scene);
            try
            {
                var surfaces = new List<MeshCollider>();
                foreach (MeshFilter source in dressing.GetComponentsInChildren<MeshFilter>())
                {
                    Assert.That(source.sharedMesh, Is.Not.Null, source.name);
                    var surface = new GameObject(source.name);
                    surface.transform.SetParent(probes.transform);
                    surface.transform.SetPositionAndRotation(source.transform.position, source.transform.rotation);
                    surface.transform.localScale = source.transform.lossyScale;
                    MeshCollider mesh = surface.AddComponent<MeshCollider>();
                    mesh.sharedMesh = source.sharedMesh;
                    surfaces.Add(mesh);
                }

                Physics.SyncTransforms();
                CapsuleCollider capsule = probes.AddComponent<CapsuleCollider>();
                capsule.radius = ProbeRadius;
                capsule.height = ProbeHeight;
                capsule.center = Vector3.up * (ProbeHeight / 2f);
                foreach (EntryAnchor entry in entries)
                {
                    Vector3 label = Child(entry.transform, "Label").position;
                    foreach (Transform stand in new[] { entry.RepairStand, entry.TrapStand })
                    {
                        Vector3 eye = stand.position + Vector3.up * StandingView;
                        Vector3 view = label - eye;
                        var ray = new Ray(eye, view.normalized);
                        foreach (MeshCollider surface in surfaces)
                        {
                            Assert.That(Physics.ComputePenetration(capsule, stand.position, Quaternion.identity,
                                surface, surface.transform.position, surface.transform.rotation, out _, out _),
                                Is.False, $"{surface.name} overlaps the {entry.Id} work stand.");
                            Assert.That(surface.Raycast(ray, out _, view.magnitude - 0.02f), Is.False,
                                $"{surface.name} blocks the {entry.Id} label.");
                        }
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(probes);
            }
        }

        private static void CheckDressingIsVisualOnly(Transform group)
        {
            Assert.That(group.GetComponentsInChildren<Collider>(true), Is.Empty, group.name);
            Assert.That(group.GetComponentsInChildren<Rigidbody>(true), Is.Empty, group.name);
            Assert.That(group.GetComponentsInChildren<MonoBehaviour>(true), Is.Empty, group.name);
        }

        private static void CheckDressingSightline(IEnumerable<MeshRenderer> renderers, Vector3 eye,
            Vector3 target, string context)
        {
            Vector3 offset = target - eye;
            var ray = new Ray(eye, offset.normalized);
            string[] blockers = renderers.Where(renderer => renderer.enabled &&
                    renderer.bounds.IntersectRay(ray, out float distance) && distance < offset.magnitude - 0.06f)
                .Select(renderer => renderer.name).ToArray();
            Assert.That(blockers, Is.Empty, $"Dressing may hide {context} from its approach.");
        }

        [UnityTest]
        public IEnumerator ExteriorUsesReferenceSurfaceTextures()
        {
            yield return LoadCottage();
            const string directory = "Assets/NightWatch/World/Cottage/Dressing/Exterior/";
            var expected = new[]
            {
                (material: "PaintedTimber", map: "PaintedSiding"),
                (material: "ShedRoofing", map: "SlateShingles"),
                (material: "TrimTimber", map: "PaintedTrim"),
                (material: "ChimneyBrick", map: "ChimneyBrick"),
                (material: "Fieldstone", map: "FoundationStone"),
                (material: "WindowGlazing", map: "WindowGlass"),
            };
            MeshRenderer[] renderers = _scene.GetRootGameObjects()
                .SelectMany(root => root.GetComponentsInChildren<MeshRenderer>()).ToArray();
            foreach (var pair in expected)
            {
                string path = directory + "MAT_CottageExterior_" + pair.material + ".mat";
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                Assert.That(material, Is.Not.Null, path);
                var texture = material.GetTexture("_BaseMap") as Texture2D;
                Assert.That(texture, Is.Not.Null, $"{pair.material} needs a painted reference albedo.");
                string texturePath = directory + "Textures/" + pair.map + ".png";
                Assert.That(AssetDatabase.GetAssetPath(texture), Is.EqualTo(texturePath));
                var importer = AssetImporter.GetAtPath(texturePath) as TextureImporter;
                Assert.That(importer, Is.Not.Null);
                Assert.That(importer.sRGBTexture && importer.mipmapEnabled, Is.True, texturePath);
                Assert.That(texture.width, Is.GreaterThanOrEqualTo(512), texturePath);
                Assert.That(texture.height, Is.GreaterThanOrEqualTo(512), texturePath);
                Assert.That(texture.wrapMode, Is.EqualTo(TextureWrapMode.Repeat), texturePath);
                Assert.That(renderers.Any(renderer => renderer.enabled && renderer.sharedMaterials.Contains(material)),
                    Is.True, $"{pair.material} is unassigned in the cottage.");
            }
        }

        [UnityTest]
        public IEnumerator InteriorUsesReferenceSurfaceTextures()
        {
            yield return LoadCottage();
            const string directory = "Assets/NightWatch/World/Cottage/Dressing/Interior/Textures/";
            var shell = _scene.GetRootGameObjects().Single(root => root.name == "Cottage Shell");
            var dressing = _scene.GetRootGameObjects().Single(root => root.name == "Cottage Interior Dressing");
            Transform basement = shell.transform.Find("Basement");
            Assert.That(basement, Is.Not.Null);
            var basementRenderers = basement.GetComponentsInChildren<MeshRenderer>(true);
            MeshRenderer[] interior = dressing.GetComponentsInChildren<MeshRenderer>()
                .Concat(shell.GetComponentsInChildren<MeshRenderer>()
                    .Where(renderer => !renderer.transform.IsChildOf(basement))).ToArray();
            foreach (string name in new[] {
                "SmokedFloor", "OiledWood", "Limewash", "KitchenBoards", "PatchworkQuilt", "WovenRug"
            })
            {
                string path = directory + name + ".png";
                Texture2D map = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
                Assert.That(map, Is.Not.Null, "Missing interior reference albedo " + name);
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                Assert.That(importer, Is.Not.Null, path);
                Assert.That(importer.sRGBTexture && importer.mipmapEnabled, Is.True, path);
                Assert.That(map.width, Is.GreaterThanOrEqualTo(512), path);
                Assert.That(map.height, Is.GreaterThanOrEqualTo(512), path);
                Assert.That(interior.Any(renderer => renderer.enabled && Uses(renderer, map)), Is.True,
                    name + " is not visible on an interior renderer.");
                Assert.That(basementRenderers.Any(renderer => Uses(renderer, map)), Is.False,
                    name + " was applied inside the protected basement.");
            }

            static bool Uses(MeshRenderer renderer, Texture2D map) => renderer.sharedMaterials.Any(material =>
                material != null && material.HasProperty("_BaseMap") && material.GetTexture("_BaseMap") == map);
        }

        [UnityTearDown]
        public IEnumerator UnloadCottage()
        {
            if (_scene.IsValid() && _scene.isLoaded)
                yield return SceneManager.UnloadSceneAsync(_scene);
        }

        private IEnumerator LoadCottage()
        {
            Assert.That(AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath), Is.Not.Null,
                "The C02 cottage scene does not exist yet.");
            var parameters = new LoadSceneParameters(LoadSceneMode.Additive, LocalPhysicsMode.Physics3D);
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, parameters);
            _scene = SceneManager.GetSceneByPath(ScenePath);
            Assert.That(_scene.isLoaded, Is.True, $"Failed to load {ScenePath}.");
            Physics.SyncTransforms();
        }

        private Transform Root(string name)
        {
            GameObject root = _scene.GetRootGameObjects().SingleOrDefault(candidate => candidate.name == name);
            Assert.That(root, Is.Not.Null, $"Cottage needs a {name} root.");
            return root.transform;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform child = parent.Find(name);
            Assert.That(child, Is.Not.Null, $"{parent.name} is missing {name}.");
            return child;
        }

        private static Vector3[] Points(Transform routes, params string[] waypoints)
        {
            return waypoints.Select(name => Child(routes, name).position).ToArray();
        }

        private void CheckEntryRoute(EntryAnchor entry, Transform routes, params string[] waypoints)
        {
            Vector3[] approach = Points(routes, waypoints);
            Assert.That(entry.RepairStand, Is.Not.Null, $"Repair stand is missing at {entry.Id}.");
            Assert.That(entry.TrapStand, Is.Not.Null, $"Trap stand is missing at {entry.Id}.");
            Vector3 repair = entry.RepairStand.position;
            Vector3 trap = entry.TrapStand.position;
            Assert.That(repair, Is.Not.EqualTo(trap), $"Repair and trap stands overlap at {entry.Id}.");
            CheckRoute(approach.Append(repair).ToArray());
            CheckRoute(approach.Append(trap).ToArray());
            Assert.That(Vector3.Distance(trap, entry.TrapSocket.bounds.center), Is.LessThan(1.5f),
                $"Placement stand is out of reach of {entry.Id}.");
        }

        private void CheckRoute(Vector3[] waypoints)
        {
            foreach (Vector3 point in SampleRoute(waypoints))
                CheckWalkable(point);
        }

        private static IEnumerable<Vector3> SampleRoute(Vector3[] waypoints)
        {
            yield return waypoints[0];
            for (int index = 1; index < waypoints.Length; index++)
            {
                Vector3 start = waypoints[index - 1];
                Vector3 end = waypoints[index];
                int steps = Mathf.CeilToInt(Vector3.Distance(start, end) / SampleSpacing);
                for (int step = 1; step <= steps; step++)
                    yield return Vector3.Lerp(start, end, (float)step / steps);
            }
        }

        private void CheckStairHeadroom(Vector3[] waypoints)
        {
            const float minimumHeadroom = 2.1f;
            PhysicsScene physics = _scene.GetPhysicsScene();
            foreach (Vector3 point in SampleRoute(waypoints))
            {
                bool blocked = physics.Raycast(point + GroundClearance * Vector3.up, Vector3.up,
                    out RaycastHit ceiling, minimumHeadroom - GroundClearance, Physics.DefaultRaycastLayers,
                    QueryTriggerInteraction.Ignore);
                Assert.That(blocked, Is.False,
                    () => $"{ceiling.collider.name} obstructs the {minimumHeadroom:F1} m stair headroom at {point:F2}.");
            }
        }

        private void CheckWalkable(Vector3 point)
        {
            PhysicsScene physics = _scene.GetPhysicsScene();
            bool supported = physics.Raycast(point + 0.4f * Vector3.up, Vector3.down, out RaycastHit ground,
                0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Assert.That(supported && ground.normal.y >= 0.8f && Mathf.Abs(ground.point.y - point.y) < 0.22f,
                Is.True, () => supported
                    ? $"Invalid footing at {point:F2}: {ground.collider.name} at {ground.point:F2}, up normal {ground.normal.y:F2}."
                    : $"Missing walkable footing at {point:F2}.");

            Vector3 foot = ground.point + GroundClearance * Vector3.up;
            Vector3 bottom = foot + ProbeRadius * Vector3.up;
            Vector3 top = foot + (ProbeHeight - ProbeRadius) * Vector3.up;
            int hitCount = physics.OverlapCapsule(bottom, top, ProbeRadius, _overlaps, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            Assert.That(hitCount, Is.Zero,
                () => $"Standing capsule is blocked by {_overlaps[0].name} at {point:F2}.");
        }

        private RaycastHit FirstHit(Vector3 origin, Vector3 destination)
        {
            Vector3 offset = destination - origin;
            Assert.That(_scene.GetPhysicsScene().Raycast(origin, offset.normalized, out RaycastHit hit,
                offset.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True,
                $"A registered barrier or target must intersect the ray from {origin:F2} to {destination:F2}.");
            return hit;
        }
    }
}
#endif
