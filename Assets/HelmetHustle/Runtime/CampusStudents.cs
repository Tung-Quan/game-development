using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using UnityEngine;
using UnityEngine.AI;

namespace HelmetHustle
{
    // Ambient students who walk in through the campus gate, collect their own motorbike and leave
    // (GDD extension "Student Witness"). Every client simulates the same schedule from the round number
    // and the synced round clock, so the students need no network traffic of their own. Only the host
    // checks what they see: a student who spots a thief at work shouts, and the nearest free guard comes
    // (HustleMatch.StudentWitness). Otherwise they are decoration: no colliders, no NavMeshAgent and no
    // effect on loot, bikes or player movement.
    public sealed class CampusStudents : MonoBehaviour
    {
        public static CampusStudents Instance { get; private set; }

        const float ShoutSeconds = 2.5f, ScanSeconds = .2f, EyeHeight = 1.5f, ActorCooldown = 6f;
        // The parking gateway is at z = -39.75 between x = -12 and -2. The plaza outside has no NavMesh, so
        // students cross it in a straight line from either side (off-screen from the spawn) to the gate.
        static readonly Vector3 GateInside = new Vector3(-7f, 0, -37f);
        const float GateOutsideZ = -41.5f, PlazaZ = -44f, PlazaLeftX = -24f, PlazaRightX = 12f;

        sealed class Leg { public Vector3[] points; public float[] distance; public float length; }
        sealed class Trip { public float start, arrive, leave, end; public Leg inbound, outbound; public Vector3 bike; }
        sealed class Student
        {
            public GameObject body; public CrewRig rig; public GameObject shout;
            public readonly List<Trip> trips = new List<Trip>();
            public float shoutUntil, pace = 1; public double nextShout;
        }

        readonly List<Student> students = new List<Student>();
        readonly Dictionary<ulong, double> actorNext = new Dictionary<ulong, double>();
        HustleMatch builtFor;
        int builtRound = -1;
        double nextScan;

        public int ActiveCount => students.Count(s => s.body != null && s.body.activeSelf);
        public IEnumerable<Transform> ActiveStudents => students.Where(s => s.body != null && s.body.activeSelf).Select(s => s.body.transform);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance == null && FindAnyObjectByType<CampusStudents>() == null)
                new GameObject("Campus Students").AddComponent<CampusStudents>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnEnable() { HustleMatch.StudentShouted += OnShout; }
        void OnDisable() { HustleMatch.StudentShouted -= OnShout; }

        void OnShout(int index)
        {
            if (index >= 0 && index < students.Count) students[index].shoutUntil = Time.time + ShoutSeconds;
        }

        void Update()
        {
            var match = HustleMatch.Instance;
            if (match == null || !match.IsSpawned || match.Phase.Value != RoundPhase.Playing || match.config == null)
            {
                HideAll();
                return;
            }
            if (builtFor != match || builtRound != match.RoundNumber.Value) Build(match);

            var clock = (float)(match.config.roundSeconds - (match.Deadline.Value - match.Now));
            for (var i = 0; i < students.Count; i++) Place(students[i], clock, match);
            if (match.IsServer && match.Now >= nextScan)
            {
                nextScan = match.Now + ScanSeconds;
                Scan(match);
            }
        }

        void Place(Student student, float clock, HustleMatch match)
        {
            var trip = student.trips.FirstOrDefault(t => clock >= t.start && clock < t.end);
            var active = trip != null;
            if (student.body.activeSelf != active) student.body.SetActive(active);
            if (!active) return;

            Vector3 position, ahead;
            var atBike = clock >= trip.arrive && clock < trip.leave;
            var speed = match.config.studentWalkSpeed * student.pace;
            if (clock < trip.arrive) { position = Sample(trip.inbound, (clock - trip.start) * speed); ahead = Sample(trip.inbound, (clock - trip.start) * speed + .5f); }
            else if (atBike) { position = trip.inbound.points[trip.inbound.points.Length - 1]; ahead = trip.bike; }
            else { position = Sample(trip.outbound, (clock - trip.leave) * speed); ahead = Sample(trip.outbound, (clock - trip.leave) * speed + .5f); }

            var transformRef = student.body.transform;
            transformRef.position = position;
            var facing = ahead - position; facing.y = 0;
            if (facing.sqrMagnitude > .0004f)
                transformRef.rotation = Quaternion.Slerp(transformRef.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-10f * Time.deltaTime));
            student.rig.Tick(atBike ? CrewPose.Interact : CrewPose.Idle, match.Now, match.Now - (clock - trip.arrive), false);
            var shouting = Time.time < student.shoutUntil;
            if (student.shout.activeSelf != shouting) student.shout.SetActive(shouting);
        }

        // Host only. A student who sees a thief in the middle of a suspicious action shouts for a guard.
        void Scan(HustleMatch match)
        {
            if (match.Model == null) return;
            var config = match.config;
            for (var i = 0; i < students.Count; i++)
            {
                var student = students[i];
                if (!student.body.activeSelf || match.Now < student.nextShout) continue;
                var body = student.body.transform;
                var eye = body.position + Vector3.up * EyeHeight;
                foreach (var state in match.Model.Players.Values)
                {
                    var player = match.Player(state.Id);
                    if (player == null || !match.IsSuspiciousAction(state.Id) || match.Now < player.ProtectedUntil.Value ||
                        match.IsQueueProtected(state.Id)) continue;
                    if (actorNext.TryGetValue(state.Id, out var next) && match.Now < next) continue;
                    if (!match.CanSeeInFov(body, eye, player.Eye, config.studentViewRange, config.studentFov, player.transform)) continue;
                    student.nextShout = match.Now + config.studentShoutCooldown;
                    actorNext[state.Id] = match.Now + ActorCooldown;
                    match.StudentWitness(i, state.Id, player.transform.position);
                    break;
                }
            }
        }

        void Build(HustleMatch match)
        {
            Clear();
            builtFor = match;
            builtRound = match.RoundNumber.Value;
            actorNext.Clear();
            nextScan = 0;
            var config = match.config;
            var bikes = FindObjectsByType<CampusInteractable>(FindObjectsInactive.Exclude)
                .Where(s => s.bikeId >= 0 && s.interaction == InteractionKind.Trunk).OrderBy(s => s.bikeId)
                .Select(s => s.transform.parent != null ? s.transform.parent : s.transform).ToArray();
            var stops = new List<(Vector3 stand, Vector3 bike)>();
            foreach (var bike in bikes)
                foreach (var side in new[] { bike.right, -bike.right })
                    if (NavMesh.SamplePosition(bike.position + side * .95f, out var hit, 1.2f, NavMesh.AllAreas)) { stops.Add((hit.position, bike.position)); break; }
            if (stops.Count == 0 || config.studentCount <= 0) return;

            var random = new System.Random(unchecked(builtRound * 1000003 + 4242));
            for (var k = 0; k < config.studentCount; k++)
            {
                var student = new Student();
                student.body = new GameObject("Campus Student " + k);
                student.body.transform.SetParent(transform, false);
                student.rig = CrewRig.Student(student.body.transform, random.Next(1 << 20));
                student.shout = BuildShout(student.body.transform);
                student.pace = .85f + (float)random.NextDouble() * .3f;
                var speed = config.studentWalkSpeed * student.pace;
                var clock = (float)(k * 4.5 + random.NextDouble() * 4);
                for (var guard = 0; clock < config.roundSeconds && guard < 40; guard++)
                {
                    var stop = stops[random.Next(stops.Count)];
                    var (enterFrom, enterGate) = Entry(random);
                    var (leaveTo, leaveGate) = Entry(random);
                    var inbound = Join(new[] { enterFrom, enterGate }, PathBetween(Inside(random), stop.stand));
                    var outbound = Join(PathBetween(stop.stand, Inside(random)), new[] { leaveGate, leaveTo });
                    if (inbound == null || outbound == null) { clock += 2; continue; }
                    var trip = new Trip { start = clock, inbound = inbound, outbound = outbound, bike = stop.bike };
                    trip.arrive = trip.start + inbound.length / speed;
                    trip.leave = trip.arrive + 4f + (float)random.NextDouble() * 4f;
                    trip.end = trip.leave + outbound.length / speed;
                    student.trips.Add(trip);
                    clock = trip.end + 3f + (float)random.NextDouble() * 9f;
                }
                student.body.SetActive(false);
                students.Add(student);
            }
        }

        // A plaza edge point (left or right of the spawn) and the matching point just outside the gate.
        static (Vector3 edge, Vector3 gate) Entry(System.Random random)
        {
            var x = random.Next(2) == 0 ? PlazaLeftX : PlazaRightX;
            var edge = Ground(new Vector3(x + (float)(random.NextDouble() * 4 - 2), 0, PlazaZ + (float)(random.NextDouble() * 2 - 1)));
            var gate = Ground(new Vector3(-7f + (float)(random.NextDouble() * 4 - 2), 0, GateOutsideZ));
            return (edge, gate);
        }

        static Vector3 Inside(System.Random random)
        {
            var point = GateInside + new Vector3((float)(random.NextDouble() * 4 - 2), 0, 0);
            return NavMesh.SamplePosition(point, out var hit, 3f, NavMesh.AllAreas) ? hit.position : point;
        }

        // The plaza is flat at y = 0 (Player Spawn Area); no raycast, so tree canopies and players never lift the path.
        static Vector3 Ground(Vector3 point) => new Vector3(point.x, 0f, point.z);

        static Vector3[] PathBetween(Vector3 from, Vector3 to)
        {
            var path = new NavMeshPath();
            if (!NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) || path.status == NavMeshPathStatus.PathInvalid || path.corners.Length < 2) return null;
            return path.corners;
        }

        static Leg Join(Vector3[] first, Vector3[] second)
        {
            if (first == null || second == null) return null;
            var points = first.Concat(second).ToArray();
            var leg = new Leg { points = points, distance = new float[points.Length] };
            for (var i = 1; i < points.Length; i++) leg.distance[i] = leg.distance[i - 1] + Vector3.Distance(points[i - 1], points[i]);
            leg.length = leg.distance[points.Length - 1];
            return leg.length > .5f ? leg : null;
        }

        static Vector3 Sample(Leg leg, float along)
        {
            if (along <= 0) return leg.points[0];
            for (var i = 1; i < leg.points.Length; i++)
                if (along <= leg.distance[i])
                {
                    var span = leg.distance[i] - leg.distance[i - 1];
                    return Vector3.Lerp(leg.points[i - 1], leg.points[i], span > 0 ? (along - leg.distance[i - 1]) / span : 1);
                }
            return leg.points[leg.points.Length - 1];
        }

        // A yellow "!" above the head while the student shouts for a guard.
        static GameObject BuildShout(Transform parent)
        {
            var root = new GameObject("Shout");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = new Vector3(0, 2.25f, 0);
            Block(root.transform, new Vector3(0, .12f, 0), new Vector3(.09f, .3f, .09f));
            Block(root.transform, new Vector3(0, -.12f, 0), new Vector3(.1f, .1f, .1f));
            root.SetActive(false);
            return root;
        }

        static Mesh cube;
        static Material shoutMaterial;

        static void Block(Transform parent, Vector3 position, Vector3 scale)
        {
            if (cube == null)
            {
                var sample = GameObject.CreatePrimitive(PrimitiveType.Cube);
                sample.SetActive(false);
                cube = sample.GetComponent<MeshFilter>().sharedMesh;
                Destroy(sample);
            }
            if (shoutMaterial == null)
                shoutMaterial = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Student shout", color = new Color(1f, .78f, .16f) };
            var block = new GameObject("Shout block");
            block.transform.SetParent(parent, false);
            block.transform.localPosition = position;
            block.transform.localScale = scale;
            block.AddComponent<MeshFilter>().sharedMesh = cube;
            var renderer = block.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = shoutMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        void HideAll()
        {
            foreach (var student in students)
                if (student.body != null && student.body.activeSelf) student.body.SetActive(false);
        }

        void Clear()
        {
            foreach (var student in students)
            {
                student.rig?.Dispose();
                if (student.body != null) Destroy(student.body);
            }
            students.Clear();
        }

        void OnDestroy()
        {
            Clear();
            if (Instance == this) Instance = null;
        }
    }
}
