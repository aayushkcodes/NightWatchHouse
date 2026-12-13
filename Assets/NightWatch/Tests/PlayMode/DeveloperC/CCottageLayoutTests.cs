#if UNITY_EDITOR
using System.Collections;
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
            CheckEntryRoute(entries.Single(entry => entry.Id == "FrontDoor"), routes, "Spawn", "Hall", "FrontEntry");
            EntryAnchor window = entries.Single(entry => entry.Id == "Window");
            CheckEntryRoute(window, routes, "Spawn", "Hall", "SittingRoom");
            CheckEntryRoute(window, routes, "Spawn", "SidePassage", "UtilityHall",
                "SittingRoomAlternate");
            CheckEntryRoute(entries.Single(entry => entry.Id == "Vent"), routes, "Spawn", "SidePassage", "UtilityHall");
            CheckEntryRoute(entries.Single(entry => entry.Id == "CellarHatch"), routes, "Spawn", "SidePassage",
                "UtilityHall", "StairTop", "StairFoot", "LowerLanding", "CellarCorridor");
            CheckRoute(Points(routes, "LowerLanding", "SupplyRoom", "BasementStash"));
        }

        [UnityTest]
        public IEnumerator RecoveryIsReachableWithNoDefenseSightline()
        {
            yield return LoadCottage();

            Transform routes = Root("Routes");
            CheckRoute(Points(routes, "Spawn", "SidePassage", "UtilityHall", "StairTop", "StairFoot",
                "LowerLanding", "RecoveryApproach", "RecoveryTurnOne", "RecoveryTurnTwo",
                "RecoveryThreshold", "SafeRecovery"));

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
            CheckWalkable(waypoints[0]);
            for (int index = 1; index < waypoints.Length; index++)
            {
                Vector3 start = waypoints[index - 1];
                Vector3 end = waypoints[index];
                int steps = Mathf.CeilToInt(Vector3.Distance(start, end) / SampleSpacing);
                for (int step = 1; step <= steps; step++)
                    CheckWalkable(Vector3.Lerp(start, end, (float)step / steps));
            }
        }

        private void CheckWalkable(Vector3 point)
        {
            PhysicsScene physics = _scene.GetPhysicsScene();
            bool supported = physics.Raycast(point + 0.4f * Vector3.up, Vector3.down, out RaycastHit ground,
                0.8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            Assert.That(supported && ground.normal.y >= 0.8f && Mathf.Abs(ground.point.y - point.y) < 0.22f,
                Is.True, $"Missing walkable footing at {point:F2}.");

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
