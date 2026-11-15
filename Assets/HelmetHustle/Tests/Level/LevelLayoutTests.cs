using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HelmetHustle.LevelTests
{
    // Layout contract of the saved campus scene: gate, Shop/Deposit and spawn outside the lot,
    // three guards on the patrol network, and a walkable network inside the fence (GDD 1.4 A, 1.2 D, 1.7).
    public class LevelLayoutTests
    {
        const string ScenePath = "Assets/HelmetHustle/Scenes/CampusLevel1.unity";
        const float LotSouthZ = -40f;
        PatrolWaypoint[] waypoints;
        CampusInteractable[] stations;
        bool opened;

        [OneTimeSetUp]
        public void OpenScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("Save or discard open scene changes before running the level layout tests.");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            opened = true;
            foreach (var surface in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Exclude)) surface.AddData();
            Physics.SyncTransforms();
            waypoints = Object.FindObjectsByType<PatrolWaypoint>(FindObjectsInactive.Include);
            stations = Object.FindObjectsByType<CampusInteractable>(FindObjectsInactive.Include);
        }

        // Leaves the user's scene alone when setup was skipped by the dirty-scene guard.
        [OneTimeTearDown]
        public void CloseScene()
        {
            if (!opened) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        static float Flat(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

        CampusInteractable Station(InteractionKind kind) => stations.Single(s => s.interaction == kind);

        static HustleConfig RoundConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<HustleConfig>("Assets/HelmetHustle/Settings/MvpRoundConfig.asset");
            Assert.That(config, Is.Not.Null, "MvpRoundConfig");
            return config;
        }

        // Player-sized capsule swept along the ground from `from` in `direction`.
        static bool CapsuleBlocked(Vector3 from, Vector3 direction, float distance)
        {
            const float radius = .35f;
            return Physics.CapsuleCast(new Vector3(from.x, .1f + radius, from.z), new Vector3(from.x, 1.8f - radius, from.z), radius,
                direction, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        static bool CapsuleBlocked(float x) => CapsuleBlocked(new Vector3(x, 0, -36), Vector3.back, 8);

        // World bounds from the mesh itself: most authored renderers are disabled in favour of the batched meshes.
        static Bounds MeshBounds(Renderer renderer)
        {
            if (!renderer.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null) return renderer.bounds;
            var local = filter.sharedMesh.bounds;
            var t = renderer.transform;
            var world = new Bounds(t.TransformPoint(local.min), Vector3.zero);
            for (int i = 1; i < 8; i++)
                world.Encapsulate(t.TransformPoint(new Vector3((i & 1) == 0 ? local.min.x : local.max.x,
                    (i & 2) == 0 ? local.min.y : local.max.y, (i & 4) == 0 ? local.min.z : local.max.z)));
            return world;
        }

        [Test] public void HeistBikesStayInFourClustersOf24()
        {
            var trunks = stations.Where(s => s.interaction == InteractionKind.Trunk).ToArray();
            Assert.That(trunks.Length, Is.EqualTo(96));
            Assert.That(trunks.GroupBy(t => t.clusterId).Select(g => g.Count()), Is.EquivalentTo(new[] { 24, 24, 24, 24 }));
            Assert.That(stations.Select(s => s.id).Distinct().Count(), Is.EqualTo(stations.Length), "station ids must be unique");
        }

        [Test] public void NetworkHasFiveWaypointsPerClusterAndFourAisle()
        {
            Assert.That(waypoints.Length, Is.EqualTo(24));
            foreach (var zone in new[] { PatrolZone.A, PatrolZone.B, PatrolZone.C, PatrolZone.D })
                Assert.That(waypoints.Count(w => w.zone == zone), Is.EqualTo(5), zone.ToString());
            Assert.That(waypoints.Count(w => w.zone == PatrolZone.Aisle), Is.EqualTo(4));
        }

        [Test] public void LinksAreSymmetricBoundedAndConnected()
        {
            foreach (var w in waypoints)
            {
                Assert.That(w.links, Is.Not.Null.And.All.Not.Null, w.name);
                Assert.That(w.links, Has.No.Member(w), w.name + " links to itself");
                Assert.That(w.links.Distinct().Count(), Is.EqualTo(w.links.Length), w.name + " has duplicate links");
                Assert.That(w.links.Length, Is.InRange(2, 6), w.name + " degree");
                foreach (var other in w.links) Assert.That(other.links, Has.Member(w), w.name + " -> " + other.name + " is one-way");
            }
            var seen = new HashSet<PatrolWaypoint> { waypoints[0] };
            var queue = new Queue<PatrolWaypoint>(seen);
            while (queue.Count > 0) foreach (var next in queue.Dequeue().links) if (seen.Add(next)) queue.Enqueue(next);
            Assert.That(seen.Count, Is.EqualTo(waypoints.Length), "patrol network is not connected");

            var aisles = waypoints.Where(w => w.zone == PatrolZone.Aisle).ToArray();
            foreach (var a in aisles) Assert.That(a.links.Count(o => o.zone == PatrolZone.Aisle), Is.EqualTo(2), a.name + " is not in the aisle ring");
            foreach (var zone in new[] { PatrolZone.A, PatrolZone.B, PatrolZone.C, PatrolZone.D })
                Assert.That(waypoints.Count(w => w.zone == zone && w.links.Any(o => o.zone == PatrolZone.Aisle)), Is.GreaterThanOrEqualTo(2), zone + " aisle exits");
        }

        [Test] public void WaypointsAndLinksLieOnTheNavMesh()
        {
            var path = new NavMeshPath();
            foreach (var w in waypoints)
            {
                Assert.That(NavMesh.SamplePosition(w.transform.position, out _, .3f, NavMesh.AllAreas), Is.True, w.name + " is off the NavMesh");
                foreach (var other in w.links.Where(o => string.CompareOrdinal(w.name, o.name) < 0))
                {
                    NavMesh.CalculatePath(w.transform.position, other.transform.position, NavMesh.AllAreas, path);
                    Assert.That(path.status, Is.EqualTo(NavMeshPathStatus.PathComplete), w.name + " -> " + other.name);
                }
            }
        }

        // GDD 1.4 A / 1.2 D: each cluster has waypoints in the aisles between its bike rows, not only on the end walkways.
        [Test] public void EachClusterHasWaypointsInItsAisles()
        {
            foreach (var zone in new[] { PatrolZone.A, PatrolZone.B, PatrolZone.C, PatrolZone.D })
            {
                var trunks = stations.Where(s => s.interaction == InteractionKind.Trunk && s.clusterId == (int)zone).Select(s => s.transform.position).ToArray();
                Assert.That(trunks, Is.Not.Empty, zone.ToString());
                float minX = trunks.Min(p => p.x), maxX = trunks.Max(p => p.x);
                // Trunks of one row differ by a few centimetres; rows are 2.4 m apart.
                var rows = new List<List<float>>();
                foreach (var z in trunks.Select(p => p.z).OrderBy(z => z))
                    if (rows.Count > 0 && z - rows[rows.Count - 1].Last() < 1f) rows[rows.Count - 1].Add(z);
                    else rows.Add(new List<float> { z });
                var rowZ = rows.Select(r => r.Average()).ToArray();
                Assert.That(rowZ.Length, Is.GreaterThanOrEqualTo(2), zone + " bike rows");

                var inAisles = waypoints.Where(w => w.zone == zone).Where(w =>
                {
                    var p = w.transform.position;
                    return p.x >= minX && p.x <= maxX && Enumerable.Range(0, rowZ.Length - 1).Any(i => p.z > rowZ[i] && p.z < rowZ[i + 1]);
                }).ToArray();
                Assert.That(inAisles.Length, Is.GreaterThanOrEqualTo(2), zone + " waypoints between adjacent bike rows within the trunk x range");
                foreach (var w in inAisles)
                {
                    Assert.That(NavMesh.FindClosestEdge(w.transform.position, out var edge, NavMesh.AllAreas), Is.True, w.name);
                    Assert.That(edge.distance, Is.GreaterThanOrEqualTo(.25f), w.name + " is too close to the NavMesh edge");
                }
            }
        }

        [Test] public void ClusterWaypointZonesMatchNearestTrunk()
        {
            var trunks = stations.Where(s => s.interaction == InteractionKind.Trunk).ToArray();
            foreach (var w in waypoints.Where(w => w.zone != PatrolZone.Aisle))
            {
                var nearest = trunks.OrderBy(t => Flat(t.transform.position, w.transform.position)).First();
                Assert.That(nearest.clusterId, Is.EqualTo((int)w.zone), w.name);
            }
        }

        [Test] public void NavMeshStaysInsideTheLot()
        {
            var vertices = NavMesh.CalculateTriangulation().vertices;
            Assert.That(vertices, Is.Not.Empty);
            Assert.That(vertices.Min(v => v.z), Is.GreaterThan(LotSouthZ - .3f), "guards could path through the gate");
            Assert.That(vertices.Max(v => Mathf.Abs(v.x)), Is.LessThan(27.8f));
        }

        [Test] public void ShopAndDepositSitOutsideTheGateOffTheNavMesh()
        {
            Assert.That(stations.Count(s => s.interaction == InteractionKind.Shop), Is.EqualTo(1));
            Assert.That(stations.Count(s => s.interaction == InteractionKind.Deposit), Is.EqualTo(1));
            foreach (var station in new[] { Station(InteractionKind.Shop), Station(InteractionKind.Deposit) })
            {
                Assert.That(station.gameObject.activeInHierarchy, Is.True, station.name);
                Assert.That(station.transform.position.z, Is.LessThan(LotSouthZ), station.name);
                Assert.That(NavMesh.SamplePosition(station.transform.position, out _, 1f, NavMesh.AllAreas), Is.False, station.name + " is reachable by guards");
            }
        }

        [Test] public void GateIsPassableAndWallsBlockElsewhere()
        {
            Assert.That(CapsuleBlocked(-7), Is.False, "main gate");
            Assert.That(CapsuleBlocked(0), Is.False, "pedestrian gap beside the east pier");
            Assert.That(CapsuleBlocked(15), Is.True, "south wall east of the gate");
            Assert.That(CapsuleBlocked(-20), Is.True, "south wall west of the gate");
        }

        // The west outer lane (WP A1 - WP C1, x = -22.6) must detour around the attendant cabin instead of walking through it.
        [Test] public void AttendantCabinIsSolid()
        {
            Assert.That(CapsuleBlocked(new Vector3(-22.6f, 0, 2), Vector3.forward, 5), Is.True, "Parking attendant cabin");
            Assert.That(NavMesh.SamplePosition(new Vector3(-23.8f, 0, 5), out _, .5f, NavMesh.AllAreas), Is.False, "NavMesh island inside the cabin");
            Assert.That(NavMesh.SamplePosition(new Vector3(-23.8f, 2.2f, 5), out _, .5f, NavMesh.AllAreas), Is.False, "NavMesh island on the cabin roof");
        }

        // The east lane (WP B5 - WP D5, x = 22.6) runs along the lab wing facade; nothing may walk into or onto the wing.
        [Test] public void LabWingIsSolid()
        {
            Assert.That(CapsuleBlocked(new Vector3(22.6f, 0, 0), Vector3.right, 2), Is.True, "Low laboratory wing facade");
            Assert.That(NavMesh.SamplePosition(new Vector3(25.5f, 0, 0), out _, .5f, NavMesh.AllAreas), Is.False, "NavMesh island inside the lab wing");
            var lab = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Single(t => t.name == "Low laboratory wing");
            var renderers = lab.GetComponentsInChildren<Renderer>(true);
            Assert.That(renderers, Is.Not.Empty);
            float roofTop = renderers.Max(r => MeshBounds(r).max.y);
            Assert.That(roofTop, Is.GreaterThan(4f), "lab roof height");
            Assert.That(NavMesh.SamplePosition(new Vector3(25.5f, roofTop, 0), out _, 1f, NavMesh.AllAreas), Is.False, "NavMesh island on the lab roof");
            var guards = Object.FindObjectsByType<CampusGuard>(FindObjectsInactive.Include);
            foreach (var r in renderers)
            {
                var bounds = MeshBounds(r);
                Assert.That(bounds.size.x, Is.GreaterThan(0f), r.name + " has empty bounds");
                bounds.Expand(-.1f);
                foreach (var w in waypoints) Assert.That(bounds.Contains(w.transform.position), Is.False, w.name + " inside " + r.name);
                foreach (var g in guards) Assert.That(bounds.Contains(g.transform.position), Is.False, g.name + " inside " + r.name);
            }
        }

        [Test] public void SpawnSlotsSitOutsideTheLotApartFromStations()
        {
            var areas = Object.FindObjectsByType<PlayerSpawnArea>(FindObjectsInactive.Include);
            Assert.That(areas.Length, Is.EqualTo(1));
            var property = new SerializedObject(areas[0]).FindProperty("slots");
            var slots = Enumerable.Range(0, property.arraySize).Select(i => property.GetArrayElementAtIndex(i).objectReferenceValue as Transform).ToArray();
            Assert.That(slots.Length, Is.EqualTo(4));
            Assert.That(slots, Is.All.Not.Null);
            var shop = Station(InteractionKind.Shop).transform.position;
            var deposit = Station(InteractionKind.Deposit).transform.position;
            for (int i = 0; i < slots.Length; i++)
            {
                var p = slots[i].position;
                Assert.That(p.z, Is.LessThan(LotSouthZ), slots[i].name);
                Assert.That(Flat(p, shop), Is.GreaterThanOrEqualTo(3.7f), slots[i].name + " inside Shop reach");
                Assert.That(Flat(p, deposit), Is.GreaterThanOrEqualTo(4f), slots[i].name + " inside the Deposit queue");
                Assert.That(Physics.Raycast(p + Vector3.up, Vector3.down, 2f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.True, slots[i].name + " has no ground");
                for (int j = i + 1; j < slots.Length; j++)
                    Assert.That(Flat(p, slots[j].position), Is.GreaterThanOrEqualTo(1.5f), slots[i].name + " / " + slots[j].name);
            }
        }

        [Test] public void SpawnSlotsAreServedByClientId()
        {
            var area = Object.FindObjectsByType<PlayerSpawnArea>(FindObjectsInactive.Include).Single();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(PlayerSpawnArea).GetMethod("OnEnable", flags).Invoke(area, null);
            try
            {
                var property = new SerializedObject(area).FindProperty("slots");
                for (ulong id = 0; id < 6; id++)
                {
                    Assert.That(PlayerSpawnArea.TryGetSlot(id, out var position), Is.True);
                    var expected = ((Transform)property.GetArrayElementAtIndex((int)(id % 4)).objectReferenceValue).position;
                    Assert.That(position, Is.EqualTo(expected));
                }
            }
            finally { typeof(PlayerSpawnArea).GetMethod("OnDisable", flags).Invoke(area, null); }
            Assert.That(PlayerSpawnArea.TryGetSlot(0, out _), Is.False);
        }

        [Test] public void ExactlyThreeGuardsPatrolTheNetwork()
        {
            var guards = Object.FindObjectsByType<CampusGuard>(FindObjectsInactive.Include);
            Assert.That(guards.Length, Is.EqualTo(3));
            foreach (var guard in guards)
            {
                Assert.That(guard.patrolPoints, Is.Not.Null.And.Not.Empty, guard.name);
                foreach (var point in guard.patrolPoints)
                    Assert.That(point != null && point.GetComponent<PatrolWaypoint>() != null, Is.True, guard.name + " patrols a point outside the network");
                Assert.That(NavMesh.SamplePosition(guard.transform.position, out _, .3f, NavMesh.AllAreas), Is.True, guard.name + " starts off the NavMesh");
            }
        }

        [Test] public void GuardLoopsFollowNetworkLinks()
        {
            foreach (var guard in Object.FindObjectsByType<CampusGuard>(FindObjectsInactive.Include))
            {
                var points = guard.patrolPoints;
                Assert.That(points, Is.Not.Null.And.Not.Empty, guard.name);
                for (int i = 0; i < points.Length; i++)
                {
                    int j = (i + 1) % points.Length;
                    PatrolWaypoint from = null, to = null;
                    bool hasFrom = points[i] != null && points[i].TryGetComponent(out from);
                    bool hasTo = points[j] != null && points[j].TryGetComponent(out to);
                    Assert.That(hasFrom, Is.True, guard.name + " point " + i + " is not a patrol waypoint");
                    Assert.That(hasTo, Is.True, guard.name + " point " + j + " is not a patrol waypoint");
                    Assert.That(from.links, Has.Member(to), guard.name + ": " + from.name + " -> " + to.name + " is not a network link");
                }
            }
        }

        [Test] public void DepositSignHangsOverTheDepositBooth()
        {
            var sign = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Single(t => t.name == "Deposit queue sign");
            var deposit = Station(InteractionKind.Deposit).transform;
            Assert.That(Flat(sign.position, deposit.position), Is.LessThanOrEqualTo(1f));
            // TextMeshPro reads correctly when viewed along its forward axis, so -forward must point at the gate (+Z).
            Assert.That(sign.forward.z, Is.LessThan(-.9f), "sign reads mirrored from the gate side");
            var boothTop = deposit.GetComponentsInChildren<Renderer>(true).Max(r => MeshBounds(r).max.y);
            Assert.That(sign.position.y, Is.GreaterThan(boothTop), "sign is not above the booth");
        }

        // Players arrive from the gate (north), so both counters sit on the booth's north face.
        [Test] public void ShopAndDepositCountersFaceTheGate()
        {
            foreach (var (kind, counter) in new[] { (InteractionKind.Shop, "Kiosk counter"), (InteractionKind.Deposit, "Counter ledge") })
            {
                var station = Station(kind).transform;
                var front = station.GetComponentsInChildren<Transform>(true).Single(t => t.name == counter);
                Assert.That(front.position.z - station.position.z, Is.GreaterThan(.3f), station.name + " counter faces away from the gate");
            }
        }

        // The Shop label sits in front of the kiosk on the gate side, on its raised board, and reads from the gate.
        [Test] public void ShopLabelSitsOnTheGateSideOfTheKiosk()
        {
            var art = Station(InteractionKind.Shop).GetComponentsInChildren<Transform>(true);
            var kiosk = MeshBounds(art.Single(t => t.name == "Supply kiosk").GetComponent<Renderer>());
            var board = MeshBounds(art.Single(t => t.name == "Instruction sign").GetComponent<Renderer>());
            var rules = (RectTransform)art.Single(t => t.name == "Rules");
            var centre = rules.TransformPoint(rules.rect.center);
            Assert.That(kiosk.Contains(centre), Is.False, "Shop label is buried in the kiosk");
            Assert.That(centre.z, Is.GreaterThan(kiosk.max.z), "Shop label is not on the gate side of the kiosk");
            Assert.That(centre.z, Is.GreaterThan(board.max.z), "Shop label is behind its board");
            Assert.That(centre.y, Is.InRange(board.min.y, board.max.y), "Shop label is off its board");
            Assert.That(board.min.y, Is.GreaterThanOrEqualTo(kiosk.max.y), "Shop board is hidden by the kiosk");
            Assert.That(rules.forward.z, Is.LessThan(-.9f), "Shop label reads mirrored from the gate side");
        }

        // A player at a lane's far end must still count as queued: HustleMatch.InDepositArea is a planar radius around the Deposit pivot.
        [Test] public void DepositLanesEndInsideTheDepositArea()
        {
            float radius = RoundConfig().depositQueueRadius;
            var deposit = Station(InteractionKind.Deposit).transform.position;
            var lanes = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Where(t => t.name == "Deposit queue lane").ToArray();
            Assert.That(lanes.Length, Is.EqualTo(3));
            foreach (var lane in lanes)
            {
                var half = lane.forward * lane.lossyScale.z / 2f;
                var far = new[] { lane.position + half, lane.position - half }.OrderByDescending(p => Flat(p, deposit)).First();
                Assert.That(Flat(far, deposit), Is.LessThanOrEqualTo(radius - .2f), "lane at x " + lane.position.x.ToString("0.##") + " ends outside the Deposit area");
            }
        }

        // Players cannot walk through the Shop kiosk or the Deposit booth, and the E ray from the counter still resolves the station.
        [Test] public void StationBodiesAreSolidAndTargetable()
        {
            var config = RoundConfig();
            foreach (var (kind, body, reach) in new[] { (InteractionKind.Shop, "Supply kiosk", config.interactionRange), (InteractionKind.Deposit, "Deposit booth", config.depositQueueRadius) })
            {
                var station = Station(kind);
                var collider = station.GetComponentsInChildren<BoxCollider>(true).Single(c => c.name == body);
                Assert.That(collider.isTrigger, Is.False, body);
                var bounds = collider.bounds;
                var stand = new Vector3(station.transform.position.x, station.transform.position.y, bounds.max.z + .6f);
                Assert.That(CapsuleBlocked(stand, Vector3.back, 2), Is.True, body + " can be walked through");
                Assert.That(Flat(stand, station.transform.position), Is.LessThanOrEqualTo(reach), body + " counter is out of reach");
                var eye = stand + Vector3.up * 1.55f;
                Assert.That(Physics.Raycast(eye, (bounds.center - eye).normalized, out var hit, 3.2f, ~0, QueryTriggerInteraction.Ignore), Is.True, body + " E ray misses");
                Assert.That(hit.collider.GetComponentInParent<CampusInteractable>(), Is.EqualTo(station), body + " E ray does not resolve the station");
            }
        }

        [Test] public void ExactlyOneGuardRoomPoint()
        {
            Assert.That(Object.FindObjectsByType<Transform>(FindObjectsInactive.Include).Count(t => t.name == "Gdd33 Guard Room Point"), Is.EqualTo(1));
        }

        [Test] public void SlipperyAreasAreUnique()
        {
            var areas = Object.FindObjectsByType<CampusSlipperyArea>(FindObjectsInactive.Include);
            Assert.That(areas, Is.Not.Empty);
            Assert.That(areas.Select(a => a.transform.position).Distinct().Count(), Is.EqualTo(areas.Length), "duplicate slippery area positions");
            Assert.That(areas.Select(a => a.areaId).Distinct().Count(), Is.EqualTo(areas.Length), "duplicate slippery area ids");
        }
    }
}
