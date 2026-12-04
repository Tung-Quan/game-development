using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using UnityEngine;
using UnityEngine.AI;

namespace HelmetHustle
{
    // Parking-lot animals, decoration only: no colliders, no NavMeshAgent, no effect on loot or movement.
    // Two cats (white, orange) nap on random bike seats and bolt to another bike when a player or student
    // comes close. Two dogs (white, black) wander the lot. Starting bikes and the dogs' walk come from the
    // round number and the synced round clock, so every client sees the same animals; a cat's escape is
    // played locally from the replicated player positions.
    public sealed class CampusAnimals : MonoBehaviour
    {
        public static CampusAnimals Instance { get; private set; }

        const float FleeRadius = 3.5f, CatRunSpeed = 4.2f, JumpSeconds = .4f, DogSpeed = 1.1f;
        const float LotMinX = -25f, LotMaxX = 25f, LotMinZ = -35f, LotMaxZ = 37f;

        enum CatState { Sleeping, Jumping, Running, Hopping }

        sealed class Rig
        {
            public GameObject body; public Transform pivot, awake, sleeping, head, tail; public Transform[] legs;
        }

        sealed class Cat
        {
            public Rig rig; public CatState state; public int bike = -1, target = -1;
            public Vector3 from, to; public float started; public Vector3[] path; public float along;
        }

        sealed class Walk { public float start, end; public Vector3[] points; public float[] distance; }

        sealed class Dog { public Rig rig; public readonly List<Walk> walks = new List<Walk>(); }

        readonly List<Cat> cats = new List<Cat>();
        readonly List<Dog> dogs = new List<Dog>();
        readonly List<Transform> bikes = new List<Transform>();
        readonly List<Vector3> stands = new List<Vector3>();
        readonly List<Vector3> watchers = new List<Vector3>();
        HustleMatch builtFor;
        int builtRound = -1;
        System.Random local;
        float nextWatchers;

        public IEnumerable<Transform> Cats => cats.Where(c => c.rig.body.activeSelf).Select(c => c.rig.body.transform);
        public IEnumerable<Transform> Dogs => dogs.Where(d => d.rig.body.activeSelf).Select(d => d.rig.body.transform);
        public bool CatIsAsleep(int index) => index >= 0 && index < cats.Count && cats[index].state == CatState.Sleeping;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance == null && FindAnyObjectByType<CampusAnimals>() == null)
                new GameObject("Campus Animals").AddComponent<CampusAnimals>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void Update()
        {
            var match = HustleMatch.Instance;
            if (match == null || !match.IsSpawned || match.Phase.Value != RoundPhase.Playing || match.config == null)
            {
                foreach (var rig in cats.Select(c => c.rig).Concat(dogs.Select(d => d.rig)))
                    if (rig.body != null && rig.body.activeSelf) rig.body.SetActive(false);
                return;
            }
            if (builtFor != match || builtRound != match.RoundNumber.Value) Build(match);

            var clock = (float)(match.config.roundSeconds - (match.Deadline.Value - match.Now));
            if (Time.time >= nextWatchers) { nextWatchers = Time.time + .15f; CollectWatchers(); }
            foreach (var cat in cats) TickCat(cat);
            foreach (var dog in dogs) TickDog(dog, clock);
        }

        void CollectWatchers()
        {
            watchers.Clear();
            foreach (var player in FindObjectsByType<HustlePlayer>(FindObjectsSortMode.None)) watchers.Add(player.transform.position);
            if (CampusStudents.Instance != null) watchers.AddRange(CampusStudents.Instance.ActiveStudents.Select(s => s.position));
        }

        // ---------- Cats ----------

        void TickCat(Cat cat)
        {
            if (!cat.rig.body.activeSelf) cat.rig.body.SetActive(true);
            var t = Time.time - cat.started;
            var body = cat.rig.body.transform;
            switch (cat.state)
            {
                case CatState.Sleeping:
                    Pose(cat.rig, false, 0);
                    cat.rig.sleeping.localScale = new Vector3(1, 1 + Mathf.Sin(Time.time * 1.6f) * .04f, 1); // breathing
                    if (Near(body.position, FleeRadius)) Flee(cat);
                    break;
                case CatState.Jumping:
                case CatState.Hopping:
                {
                    var k = Mathf.Clamp01(t / JumpSeconds);
                    body.position = Vector3.Lerp(cat.from, cat.to, k) + Vector3.up * Mathf.Sin(k * Mathf.PI) * .35f;
                    Face(body, cat.to - cat.from, 30f);
                    Pose(cat.rig, true, 0);
                    if (k < 1) break;
                    if (cat.state == CatState.Hopping) { cat.state = CatState.Sleeping; cat.bike = cat.target; cat.started = Time.time; break; }
                    cat.state = CatState.Running; cat.along = 0; cat.started = Time.time;
                    break;
                }
                case CatState.Running:
                {
                    cat.along += CatRunSpeed * Time.deltaTime;
                    var (position, ahead, done) = Along(cat.path, cat.along);
                    body.position = position;
                    Face(body, ahead - position, 14f);
                    Pose(cat.rig, true, CatRunSpeed);
                    if (!done) break;
                    if (cat.target >= 0 && !Occupied(cat.target, cat))
                    {
                        cat.state = CatState.Hopping; cat.from = body.position; cat.to = SeatTop(cat.target); cat.started = Time.time;
                    }
                    else { cat.state = CatState.Sleeping; cat.bike = -1; cat.started = Time.time; } // nap on the ground
                    break;
                }
            }
        }

        void Flee(Cat cat)
        {
            var body = cat.rig.body.transform;
            var start = cat.bike >= 0 ? stands[cat.bike] : body.position;
            Vector3[] path = null;
            var target = -1;
            for (var attempt = 0; attempt < 12 && path == null; attempt++)
            {
                var candidate = local.Next(bikes.Count);
                var distance = Vector3.Distance(stands[candidate], start);
                if (candidate == cat.bike || distance < 10f || distance > 30f || Occupied(candidate, cat) || Near(stands[candidate], FleeRadius + 2)) continue;
                path = PathBetween(start, stands[candidate]);
                if (path != null) target = candidate;
            }
            if (path == null)
            {
                // Nowhere to go: dash a few metres away from the nearest watcher.
                var away = body.position - Nearest(body.position); away.y = 0;
                var spot = body.position + (away.sqrMagnitude > .01f ? away.normalized : body.forward) * 6f;
                if (NavMesh.SamplePosition(spot, out var hit, 3f, NavMesh.AllAreas)) path = PathBetween(start, hit.position);
            }
            if (path == null) return;
            cat.target = target; cat.path = path;
            cat.state = CatState.Jumping; cat.from = body.position; cat.to = path[0]; cat.started = Time.time;
            cat.bike = -1;
        }

        bool Occupied(int bike, Cat except) => cats.Any(c => c != except && (c.bike == bike || c.target == bike));

        bool Near(Vector3 position, float radius)
        {
            foreach (var watcher in watchers)
            {
                var delta = watcher - position; delta.y = 0;
                if (delta.sqrMagnitude < radius * radius) return true;
            }
            return false;
        }

        Vector3 Nearest(Vector3 position) =>
            watchers.Count == 0 ? position - Vector3.forward : watchers.OrderBy(w => (w - position).sqrMagnitude).First();

        Vector3 SeatTop(int bike)
        {
            var root = bikes[bike];
            var seat = root.Find("Seat hinge");
            var top = root.position.y + .86f;
            if (seat != null)
            {
                var renderers = seat.GetComponentsInChildren<Renderer>();
                if (renderers.Length > 0) top = renderers.Max(r => r.bounds.max.y);
            }
            var point = root.TransformPoint(new Vector3(0, 0, -.38f));
            return new Vector3(point.x, top - .01f, point.z);
        }

        // ---------- Dogs ----------

        void TickDog(Dog dog, float clock)
        {
            var walk = dog.walks.LastOrDefault(w => clock >= w.start) ?? dog.walks.FirstOrDefault();
            if (walk == null) return;
            if (!dog.rig.body.activeSelf) dog.rig.body.SetActive(true);
            var body = dog.rig.body.transform;
            var moving = clock < walk.end && clock >= walk.start;
            var along = moving ? (clock - walk.start) * DogSpeed : float.MaxValue;
            var (position, ahead, _) = Along(walk.points, along, walk.distance);
            body.position = position;
            if (moving) Face(body, ahead - position, 6f);
            Pose(dog.rig, true, moving ? DogSpeed : 0);
            // Sniff the ground while stopped; the tail never stops wagging.
            dog.rig.head.localRotation = Quaternion.Slerp(dog.rig.head.localRotation, Quaternion.Euler(moving ? 0 : 32 + Mathf.Sin(Time.time * 5f) * 6f, 0, 0), 1 - Mathf.Exp(-8 * Time.deltaTime));
            dog.rig.tail.localRotation = Quaternion.Euler(-35, Mathf.Sin(Time.time * (moving ? 9f : 14f)) * 28f, 0);
        }

        // ---------- Shared ----------

        static (Vector3 position, Vector3 ahead, bool done) Along(Vector3[] points, float along, float[] distance = null)
        {
            var total = 0f;
            for (var i = 1; i < points.Length; i++)
            {
                var span = distance != null ? distance[i] - distance[i - 1] : Vector3.Distance(points[i - 1], points[i]);
                if (along <= total + span)
                {
                    var k = span > 0 ? (along - total) / span : 1;
                    return (Vector3.Lerp(points[i - 1], points[i], k), points[i], false);
                }
                total += span;
            }
            var last = points[points.Length - 1];
            return (last, last + (points.Length > 1 ? last - points[points.Length - 2] : Vector3.forward), true);
        }

        static void Face(Transform body, Vector3 direction, float rate)
        {
            direction.y = 0;
            if (direction.sqrMagnitude < .0004f) return;
            body.rotation = Quaternion.Slerp(body.rotation, Quaternion.LookRotation(direction), 1 - Mathf.Exp(-rate * Time.deltaTime));
        }

        static void Pose(Rig rig, bool awake, float speed)
        {
            if (rig.awake.gameObject.activeSelf != awake) rig.awake.gameObject.SetActive(awake);
            if (rig.sleeping != null && rig.sleeping.gameObject.activeSelf == awake) rig.sleeping.gameObject.SetActive(!awake);
            if (!awake) return;
            var stride = speed > 0 ? Mathf.Sin(Time.time * (speed > 2 ? 16f : 7f)) * (speed > 2 ? 38f : 24f) : 0;
            for (var i = 0; i < rig.legs.Length; i++)
            {
                var phase = i == 0 || i == 3 ? 1 : -1; // diagonal pairs move together
                rig.legs[i].localRotation = Quaternion.Slerp(rig.legs[i].localRotation, Quaternion.Euler(stride * phase, 0, 0), 1 - Mathf.Exp(-20 * Time.deltaTime));
            }
            rig.pivot.localPosition = Vector3.up * (speed > 0 ? Mathf.Abs(Mathf.Sin(Time.time * (speed > 2 ? 16f : 7f))) * .02f : 0);
        }

        static Vector3[] PathBetween(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            return NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid && path.corners.Length >= 2
                ? path.corners : null;
        }

        static Vector3 LotPoint(System.Random random)
        {
            for (var attempt = 0; attempt < 10; attempt++)
            {
                var point = new Vector3(Mathf.Lerp(LotMinX, LotMaxX, (float)random.NextDouble()), 0, Mathf.Lerp(LotMinZ, LotMaxZ, (float)random.NextDouble()));
                if (NavMesh.SamplePosition(point, out var hit, 2.5f, NavMesh.AllAreas)) return hit.position;
            }
            return NavMesh.SamplePosition(new Vector3(0, 0, 0), out var center, 10f, NavMesh.AllAreas) ? center.position : Vector3.zero;
        }

        void Build(HustleMatch match)
        {
            Clear();
            builtFor = match;
            builtRound = match.RoundNumber.Value;
            var random = new System.Random(unchecked(builtRound * 7368787 + 99));
            local = new System.Random(unchecked(builtRound * 31 + System.Environment.TickCount));

            foreach (var trunk in FindObjectsByType<CampusInteractable>(FindObjectsInactive.Exclude)
                         .Where(s => s.bikeId >= 0 && s.interaction == InteractionKind.Trunk).OrderBy(s => s.bikeId))
            {
                var bike = trunk.transform.parent != null ? trunk.transform.parent : trunk.transform;
                foreach (var side in new[] { bike.right, -bike.right })
                    if (NavMesh.SamplePosition(bike.position + side * .95f, out var hit, 1.2f, NavMesh.AllAreas))
                    {
                        bikes.Add(bike); stands.Add(hit.position); break;
                    }
            }
            if (bikes.Count < 2) return;

            var white = new Color32(240, 238, 232, 255);
            var catColors = new[] { (white, new Color32(214, 210, 204, 255)), (new Color32(226, 136, 50, 255), new Color32(184, 96, 28, 255)) };
            for (var i = 0; i < catColors.Length; i++)
            {
                var cat = new Cat { rig = BuildCat("Campus Cat " + (i == 0 ? "White" : "Orange"), catColors[i].Item1, catColors[i].Item2, i == 1) };
                do cat.bike = random.Next(bikes.Count); while (cats.Any(c => Vector3.Distance(stands[c.bike], stands[cat.bike]) < 12f));
                cat.rig.body.transform.position = SeatTop(cat.bike);
                cat.rig.body.transform.rotation = Quaternion.LookRotation(Quaternion.AngleAxis(random.Next(2) == 0 ? 90 : -90, Vector3.up) * bikes[cat.bike].forward);
                cat.state = CatState.Sleeping;
                cats.Add(cat);
            }

            var dogColors = new[] { (white, new Color32(196, 150, 104, 255)), (new Color32(36, 36, 40, 255), new Color32(236, 232, 224, 255)) };
            for (var i = 0; i < dogColors.Length; i++)
            {
                var dog = new Dog { rig = BuildDog("Campus Dog " + (i == 0 ? "White" : "Black"), dogColors[i].Item1, dogColors[i].Item2) };
                var at = LotPoint(random);
                var clock = 0f;
                for (var guard = 0; clock < match.config.roundSeconds && guard < 60; guard++)
                {
                    var next = LotPoint(random);
                    var points = PathBetween(at, next);
                    if (points == null) continue;
                    var walk = new Walk { start = clock, points = points, distance = new float[points.Length] };
                    for (var p = 1; p < points.Length; p++) walk.distance[p] = walk.distance[p - 1] + Vector3.Distance(points[p - 1], points[p]);
                    walk.end = clock + walk.distance[points.Length - 1] / DogSpeed;
                    dog.walks.Add(walk);
                    clock = walk.end + 2f + (float)random.NextDouble() * 5f;
                    at = next;
                }
                dog.rig.body.SetActive(false);
                dogs.Add(dog);
            }
        }

        void Clear()
        {
            foreach (var rig in cats.Select(c => c.rig).Concat(dogs.Select(d => d.rig)))
                if (rig.body != null) Destroy(rig.body);
            cats.Clear(); dogs.Clear(); bikes.Clear(); stands.Clear();
        }

        void OnDestroy()
        {
            Clear();
            if (Instance == this) Instance = null;
        }

        // ---------- Models (primitives, Lit default variant, no colliders) ----------

        Rig BuildCat(string name, Color32 fur, Color32 shade, bool stripes)
        {
            var rig = NewRig(name);
            var pink = new Color32(232, 160, 164, 255);
            var eye = new Color32(60, 120, 60, 255);
            // Awake: standing/running cat.
            var a = rig.awake;
            Part(a, PrimitiveType.Capsule, new Vector3(0, .22f, 0), new Vector3(.17f, .21f, .17f), fur, new Vector3(90, 0, 0));
            rig.head = Group(a, "Head", new Vector3(0, .3f, .22f));
            Part(rig.head, PrimitiveType.Sphere, Vector3.zero, new Vector3(.15f, .13f, .13f), fur);
            Part(rig.head, PrimitiveType.Sphere, new Vector3(0, -.025f, .055f), new Vector3(.07f, .05f, .05f), shade);
            Part(rig.head, PrimitiveType.Cube, new Vector3(0, -.01f, .085f), new Vector3(.022f, .016f, .01f), pink);
            for (var s = -1; s <= 1; s += 2)
            {
                Part(rig.head, PrimitiveType.Cube, new Vector3(s * .045f, .075f, 0), new Vector3(.045f, .06f, .02f), fur, new Vector3(0, 0, s * -18));
                Part(rig.head, PrimitiveType.Cube, new Vector3(s * .045f, .072f, .011f), new Vector3(.025f, .035f, .005f), pink, new Vector3(0, 0, s * -18));
                Part(rig.head, PrimitiveType.Sphere, new Vector3(s * .035f, .015f, .06f), new Vector3(.022f, .022f, .012f), eye);
            }
            rig.tail = Group(a, "Tail", new Vector3(0, .28f, -.2f));
            Part(rig.tail, PrimitiveType.Capsule, new Vector3(0, .1f, -.06f), new Vector3(.035f, .12f, .035f), fur, new Vector3(-30, 0, 0));
            rig.legs = new Transform[4];
            for (var i = 0; i < 4; i++)
            {
                var leg = Group(a, "Leg", new Vector3(i % 2 == 0 ? -.05f : .05f, .18f, i < 2 ? .12f : -.12f));
                Part(leg, PrimitiveType.Capsule, new Vector3(0, -.09f, 0), new Vector3(.045f, .09f, .045f), i < 2 ? fur : shade);
                rig.legs[i] = leg;
            }
            if (stripes)
                for (var i = 0; i < 4; i++)
                    Part(a, PrimitiveType.Cube, new Vector3(0, .3f, .12f - i * .08f), new Vector3(.16f, .012f, .025f), shade);
            // Sleeping: a curled loaf with the head tucked in and the tail wrapped round.
            var z = rig.sleeping;
            Part(z, PrimitiveType.Sphere, new Vector3(0, .075f, 0), new Vector3(.3f, .15f, .34f), fur);
            Part(z, PrimitiveType.Sphere, new Vector3(.06f, .1f, .12f), new Vector3(.14f, .11f, .12f), fur);
            for (var s = -1; s <= 1; s += 2)
                Part(z, PrimitiveType.Cube, new Vector3(.06f + s * .04f, .165f, .12f), new Vector3(.04f, .05f, .02f), fur, new Vector3(0, 0, s * -18));
            Part(z, PrimitiveType.Capsule, new Vector3(-.08f, .04f, .1f), new Vector3(.04f, .13f, .04f), shade, new Vector3(90, 30, 0));
            if (stripes)
                for (var i = 0; i < 3; i++)
                    Part(z, PrimitiveType.Cube, new Vector3(0, .145f, -.06f + i * .07f), new Vector3(.24f, .01f, .025f), shade);
            return rig;
        }

        Rig BuildDog(string name, Color32 fur, Color32 accent)
        {
            var rig = NewRig(name);
            var dark = new Color32(30, 28, 28, 255);
            var a = rig.awake;
            Part(a, PrimitiveType.Capsule, new Vector3(0, .42f, 0), new Vector3(.26f, .32f, .26f), fur, new Vector3(90, 0, 0));
            Part(a, PrimitiveType.Sphere, new Vector3(0, .4f, .2f), new Vector3(.2f, .2f, .18f), accent); // chest patch
            rig.head = Group(a, "Head", new Vector3(0, .58f, .34f));
            Part(rig.head, PrimitiveType.Cube, new Vector3(0, 0, 0), new Vector3(.19f, .18f, .19f), fur);
            Part(rig.head, PrimitiveType.Cube, new Vector3(0, -.035f, .13f), new Vector3(.11f, .09f, .12f), accent);
            Part(rig.head, PrimitiveType.Sphere, new Vector3(0, -.005f, .195f), new Vector3(.045f, .035f, .03f), dark);
            for (var s = -1; s <= 1; s += 2)
            {
                Part(rig.head, PrimitiveType.Cube, new Vector3(s * .1f, .03f, -.02f), new Vector3(.04f, .13f, .08f), accent, new Vector3(0, 0, s * 12));
                Part(rig.head, PrimitiveType.Sphere, new Vector3(s * .05f, .04f, .096f), new Vector3(.03f, .03f, .015f), dark);
            }
            rig.tail = Group(a, "Tail", new Vector3(0, .5f, -.3f));
            Part(rig.tail, PrimitiveType.Capsule, new Vector3(0, .09f, -.04f), new Vector3(.05f, .11f, .05f), fur, new Vector3(-20, 0, 0));
            rig.legs = new Transform[4];
            for (var i = 0; i < 4; i++)
            {
                var leg = Group(a, "Leg", new Vector3(i % 2 == 0 ? -.08f : .08f, .32f, i < 2 ? .2f : -.2f));
                Part(leg, PrimitiveType.Capsule, new Vector3(0, -.15f, 0), new Vector3(.075f, .16f, .075f), fur);
                Part(leg, PrimitiveType.Cube, new Vector3(0, -.3f, .02f), new Vector3(.07f, .04f, .09f), accent);
                rig.legs[i] = leg;
            }
            Object.Destroy(rig.sleeping.gameObject);
            rig.sleeping = null;
            return rig;
        }

        Rig NewRig(string name)
        {
            var rig = new Rig { body = new GameObject(name) };
            rig.body.transform.SetParent(transform, false);
            rig.pivot = Group(rig.body.transform, "Pivot", Vector3.zero);
            rig.awake = Group(rig.pivot, "Awake", Vector3.zero);
            rig.sleeping = Group(rig.pivot, "Sleeping", Vector3.zero);
            return rig;
        }

        static Transform Group(Transform parent, string name, Vector3 position)
        {
            var group = new GameObject(name).transform;
            group.SetParent(parent, false);
            group.localPosition = position;
            return group;
        }

        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        static readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();

        static void Part(Transform parent, PrimitiveType shape, Vector3 position, Vector3 scale, Color32 color, Vector3 euler = default)
        {
            if (!meshes.TryGetValue(shape, out var mesh) || mesh == null)
            {
                var sample = GameObject.CreatePrimitive(shape);
                sample.SetActive(false);
                mesh = sample.GetComponent<MeshFilter>().sharedMesh;
                meshes[shape] = mesh;
                Destroy(sample);
            }
            if (!materials.TryGetValue(color, out var material) || material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Animal fur", color = color, enableInstancing = true };
                material.SetFloat("_Smoothness", .15f);
                materials[color] = material;
            }
            var part = new GameObject("Part");
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localEulerAngles = euler;
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }
}
