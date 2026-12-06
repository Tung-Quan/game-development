using System.Collections.Generic;
using HelmetHustle.Domain;
using UnityEngine;
using UnityEngine.Rendering;

namespace HelmetHustle
{
    // Presentation only, local player only. Two arms (sleeve, cuff, hand, fingers) attached to the
    // first-person camera. They sway with walking and looking, pump when sprinting, and show what the
    // player is doing: a lockpick and tension wrench on a trunk, a wrench on a mirror, reaching and
    // grabbing when searching or stealing, lifting a trunk lid, hands up when caught.
    internal sealed class FirstPersonHands : MonoBehaviour
    {
        enum Mode { Idle, Lockpick, Wrench, Search, Steal, Press, Lift, Caught, Slip }

        struct Target
        {
            public Vector3 position, euler;
            public float grip;
            public Target(Vector3 position, Vector3 euler, float grip) { this.position = position; this.euler = euler; this.grip = grip; }
        }

        sealed class Arm
        {
            public Transform root;
            public readonly List<Transform> fingers = new List<Transform>();
            public readonly List<Transform> middles = new List<Transform>();
            public Transform thumb;
            public float grip;
            public int side;   // +1 right, -1 left
        }

        static readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();

        Transform owner;
        HustlePlayer player;
        CrewOutfit.Palette palette;
        Arm right, left;
        GameObject lockpick, tension, wrench;
        Camera view;
        Quaternion lastView;
        Vector2 sway;
        float walkPhase, speed, visible = 1f;
        bool sprinting;
        CrewPose action;
        double now, started;

        internal static FirstPersonHands Create(Transform owner, CrewOutfit.Palette palette)
        {
            var go = new GameObject("First-person hands");
            var hands = go.AddComponent<FirstPersonHands>();
            hands.owner = owner;
            hands.player = owner.GetComponent<HustlePlayer>();
            hands.palette = palette;
            hands.Build();
            return hands;
        }

        // Called by the rig every frame with the synced pose and the measured ground speed.
        internal void Tick(CrewPose pose, double time, double poseStarted, bool sprint, float groundSpeed)
        {
            action = pose; now = time; started = poseStarted; sprinting = sprint; speed = groundSpeed;
        }

        void Build()
        {
            var sleeve = (Color32)palette.shirt;
            var skin = (Color32)palette.skin;
            right = BuildArm(+1, sleeve, skin);
            left = BuildArm(-1, sleeve, skin);

            // Lockpick: dark grip with a thin steel pick and a hooked tip.
            lockpick = Group(right.root, "Lockpick", new Vector3(0, -.03f, .07f), new Vector3(-20, 0, 0));
            Part(lockpick.transform, "Grip", PrimitiveType.Cube, new Vector3(0, 0, 0), new Vector3(.016f, .012f, .07f), Tint(196, 52, 44));
            Part(lockpick.transform, "Pick", PrimitiveType.Cylinder, new Vector3(0, 0, .075f), new Vector3(.005f, .04f, .005f), Tint(206, 210, 216)).localEulerAngles = new Vector3(90, 0, 0);
            Part(lockpick.transform, "Hook", PrimitiveType.Cylinder, new Vector3(0, .007f, .113f), new Vector3(.005f, .008f, .005f), Tint(206, 210, 216));
            // Tension wrench: small L in the left hand.
            tension = Group(left.root, "Tension wrench", new Vector3(0, -.028f, .07f), new Vector3(-20, 0, 0));
            Part(tension.transform, "Arm", PrimitiveType.Cube, new Vector3(0, 0, .04f), new Vector3(.006f, .006f, .09f), Tint(170, 176, 184));
            Part(tension.transform, "Foot", PrimitiveType.Cube, new Vector3(0, -.012f, .083f), new Vector3(.006f, .026f, .006f), Tint(170, 176, 184));
            // Spanner: steel handle with an open jaw.
            wrench = Group(right.root, "Wrench", new Vector3(0, -.03f, .06f), new Vector3(-15, 0, 90));   // flat side to the camera
            var steel = Tint(140, 146, 156);
            Part(wrench.transform, "Handle", PrimitiveType.Cube, new Vector3(0, 0, .03f), new Vector3(.022f, .008f, .17f), steel);
            Part(wrench.transform, "Head", PrimitiveType.Cylinder, new Vector3(0, 0, .125f), new Vector3(.048f, .005f, .048f), steel);
            Part(wrench.transform, "Jaw L", PrimitiveType.Cube, new Vector3(-.014f, 0, .15f), new Vector3(.012f, .009f, .03f), steel);
            Part(wrench.transform, "Jaw R", PrimitiveType.Cube, new Vector3(.014f, 0, .15f), new Vector3(.012f, .009f, .03f), steel);
            lockpick.SetActive(false); tension.SetActive(false); wrench.SetActive(false);
        }

        Arm BuildArm(int side, Color32 sleeve, Color32 skin)
        {
            var arm = new Arm { side = side };
            arm.root = new GameObject(side > 0 ? "Right hand" : "Left hand").transform;
            arm.root.SetParent(transform, false);
            // Forearm in the sleeve runs back from the wrist (root) along -z, off the bottom of the screen.
            Part(arm.root, "Sleeve", PrimitiveType.Capsule, new Vector3(0, -.004f, -.19f), new Vector3(.076f, .17f, .07f), sleeve).localEulerAngles = new Vector3(90, 0, 0);
            Part(arm.root, "Cuff", PrimitiveType.Cylinder, new Vector3(0, 0, -.032f), new Vector3(.074f, .014f, .068f), Shade(sleeve)).localEulerAngles = new Vector3(90, 0, 0);
            Part(arm.root, "Wrist", PrimitiveType.Capsule, new Vector3(0, 0, -.005f), new Vector3(.048f, .034f, .04f), skin).localEulerAngles = new Vector3(90, 0, 0);
            Part(arm.root, "Palm", PrimitiveType.Sphere, new Vector3(0, -.002f, .045f), new Vector3(.078f, .03f, .088f), skin);
            Part(arm.root, "Back of hand", PrimitiveType.Sphere, new Vector3(0, .006f, .04f), new Vector3(.072f, .022f, .07f), skin);
            // Four fingers, each hinged at the knuckle so they curl into a grip.
            for (var i = 0; i < 4; i++)
            {
                var x = (i - 1.5f) * .018f * side;
                var length = i == 1 || i == 2 ? .062f : .052f;
                if (i == 3) length = .044f;
                var knuckle = new GameObject("Finger " + i).transform;
                knuckle.SetParent(arm.root, false);
                knuckle.localPosition = new Vector3(x, 0, .082f);
                var near = length * .5f;
                Part(knuckle, "Segment", PrimitiveType.Capsule, new Vector3(0, 0, near * .5f), new Vector3(.018f, near * .5f + .008f, .017f), skin).localEulerAngles = new Vector3(90, 0, 0);
                var middle = new GameObject("Joint").transform;
                middle.SetParent(knuckle, false);
                middle.localPosition = new Vector3(0, 0, near);
                var far = length * .5f;
                Part(middle, "Segment", PrimitiveType.Capsule, new Vector3(0, 0, far * .5f), new Vector3(.016f, far * .5f + .007f, .015f), skin).localEulerAngles = new Vector3(90, 0, 0);
                Part(middle, "Nail", PrimitiveType.Sphere, new Vector3(0, .006f, far - .004f), new Vector3(.011f, .004f, .012f), Tint(232, 186, 160));
                arm.fingers.Add(knuckle);
                arm.middles.Add(middle);
            }
            arm.thumb = new GameObject("Thumb").transform;
            arm.thumb.SetParent(arm.root, false);
            arm.thumb.localPosition = new Vector3(-.035f * side, -.004f, .03f);
            arm.thumb.localEulerAngles = new Vector3(0, -35f * side, 0);
            Part(arm.thumb, "Segment", PrimitiveType.Capsule, new Vector3(0, 0, .026f), new Vector3(.02f, .028f, .019f), skin).localEulerAngles = new Vector3(90, 0, 0);
            return arm;
        }

        void LateUpdate()
        {
            if (view == null || !view.isActiveAndEnabled)
            {
                view = Camera.main;
                if (view == null) return;
                transform.SetParent(view.transform, false);
                transform.localPosition = Vector3.zero;
                transform.localRotation = Quaternion.identity;
                lastView = view.transform.rotation;
            }

            var dt = Time.deltaTime;
            var match = HustleMatch.Instance;
            var mode = CurrentMode(match);
            var t = Mathf.Max(0f, (float)(now - started));

            // Look sway: the hands lag a little behind fast turns.
            var turn = Quaternion.Inverse(lastView) * view.transform.rotation;
            lastView = view.transform.rotation;
            var euler = turn.eulerAngles;
            var yaw = Mathf.DeltaAngle(0, euler.y); var pitch = Mathf.DeltaAngle(0, euler.x);
            sway = Vector2.Lerp(sway, new Vector2(Mathf.Clamp(-yaw * .004f, -.03f, .03f), Mathf.Clamp(pitch * .004f, -.03f, .03f)), 1f - Mathf.Exp(-10f * dt));

            // Walk bob, and an arm pump while sprinting.
            var moving = speed > .3f && mode == Mode.Idle;
            walkPhase += dt * (sprinting ? 13f : 8.5f) * (moving ? 1f : 0f);
            var stride = Mathf.Sin(walkPhase);
            var bob = moving ? Mathf.Abs(Mathf.Cos(walkPhase)) * (sprinting ? .018f : .009f) : Mathf.Sin(Time.time * 1.6f) * .002f;

            Target r, l;
            switch (mode)
            {
                case Mode.Lockpick:
                    var jiggle = Mathf.Sin(t * 19f) * .004f + Mathf.Sin(t * 7.3f) * .003f;
                    r = new Target(new Vector3(.07f + jiggle, -.15f, .36f), new Vector3(-28, -22, -55 + Mathf.Sin(t * 11f) * 8f), 1f);
                    l = new Target(new Vector3(-.06f, -.16f, .37f), new Vector3(-28, 22, 55), .95f);
                    break;
                case Mode.Wrench:
                    var turnAngle = Mathf.Repeat(t * 1.4f, 1f) < .7f ? Mathf.Lerp(-35f, 40f, Mathf.Repeat(t * 1.4f, 1f) / .7f) : Mathf.Lerp(40f, -35f, (Mathf.Repeat(t * 1.4f, 1f) - .7f) / .3f);
                    r = new Target(new Vector3(.08f, -.15f, .38f), new Vector3(-22, -16, -70 + turnAngle), 1f);
                    l = new Target(new Vector3(-.15f, -.2f, .36f), new Vector3(-25, 22, 45), .5f);
                    break;
                case Mode.Search:
                    var rummage = Mathf.Sin(t * 6f);
                    r = new Target(new Vector3(.1f + rummage * .02f, -.2f + Mathf.Abs(rummage) * .02f, .44f), new Vector3(12, -12, -35), .3f + .65f * Mathf.Max(0, rummage));
                    l = new Target(new Vector3(-.11f - rummage * .015f, -.21f, .43f), new Vector3(12, 12, 35), .3f + .65f * Mathf.Max(0, -rummage));
                    break;
                case Mode.Steal:
                    var reach = Mathf.SmoothStep(0, 1, Mathf.Repeat(t, 1.2f) / .6f);
                    r = new Target(new Vector3(.08f, -.22f, .36f + .12f * reach), new Vector3(8, -8, -50), reach > .9f ? 1f : .15f);
                    l = Rest(-1, bob);
                    break;
                case Mode.Press:
                    r = new Target(new Vector3(.08f, -.13f, .44f), new Vector3(-18, -10, -60), .35f);
                    l = Rest(-1, bob);
                    break;
                case Mode.Lift:
                    var lift = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .6f));
                    r = new Target(new Vector3(.13f, -.17f + .14f * lift, .42f), new Vector3(-35 - 25 * lift, -12, -80), .85f);
                    l = new Target(new Vector3(-.13f, -.17f + .14f * lift, .42f), new Vector3(-35 - 25 * lift, 12, 80), .85f);
                    break;
                case Mode.Caught:
                    r = new Target(new Vector3(.17f, .05f, .32f), new Vector3(-75, -10, -5), 0f);
                    l = new Target(new Vector3(-.17f, .05f, .32f), new Vector3(-75, 10, 5), 0f);
                    break;
                case Mode.Slip:
                    var flail = Mathf.Sin(t * 14f);
                    r = new Target(new Vector3(.24f, .02f + flail * .04f, .3f), new Vector3(-50, -30, -60), .1f);
                    l = new Target(new Vector3(-.24f, .04f - flail * .04f, .3f), new Vector3(-50, 30, 60), .1f);
                    break;
                default:
                    r = Rest(+1, bob);
                    l = Rest(-1, bob);
                    if (moving)
                    {
                        var pump = sprinting ? .045f : .012f;
                        r.position += new Vector3(0, stride * pump * .5f, stride * pump);
                        l.position += new Vector3(0, -stride * pump * .5f, -stride * pump);
                        if (sprinting) { r.grip = .95f; l.grip = .95f; r.euler.x -= 10; l.euler.x -= 10; }
                    }
                    break;
            }

            lockpick.SetActive(mode == Mode.Lockpick);
            tension.SetActive(mode == Mode.Lockpick);
            wrench.SetActive(mode == Mode.Wrench);

            // Hide while the round is not being played (menus, results) or there is no local player.
            var show = match != null && match.Phase.Value == RoundPhase.Playing && player != null;
            visible = Mathf.MoveTowards(visible, show ? 1f : 0f, dt * 4f);
            var hidden = new Vector3(0, -.35f, -.05f) * (1f - visible);
            var offset = new Vector3(sway.x, sway.y, 0) + hidden;
            Apply(right, r, offset, dt);
            Apply(left, l, offset, dt);
            var active = visible > .01f;
            if (right.root.gameObject.activeSelf != active) { right.root.gameObject.SetActive(active); left.root.gameObject.SetActive(active); }
        }

        static Target Rest(int side, float bob) =>
            new Target(new Vector3(.18f * side, -.22f + bob, .35f), new Vector3(-28, -16 * side, -40 * side), .5f);

        Mode CurrentMode(HustleMatch match)
        {
            switch (action)
            {
                case CrewPose.Caught: return Mode.Caught;
                case CrewPose.Slip: return Mode.Slip;
                case CrewPose.TrunkOpen: return Mode.Lift;
            }
            if (match == null) return Mode.Idle;
            if (match.LocalStealing || action == CrewPose.Pickpocket) return Mode.Steal;
            if (!match.LocalInteracting) return Mode.Idle;
            var target = player != null ? player.Target : null;
            if (target == null) return Mode.Search;
            switch (target.interaction)
            {
                case InteractionKind.Trunk: return target.IsOpen ? Mode.Search : Mode.Lockpick;
                case InteractionKind.Mirror: return Mode.Wrench;
                case InteractionKind.Item:
                case InteractionKind.Locker:
                case InteractionKind.Raincoat: return Mode.Search;
                default: return Mode.Press;
            }
        }

        void Apply(Arm arm, Target target, Vector3 offset, float dt)
        {
            var blend = 1f - Mathf.Exp(-14f * dt);
            arm.root.localPosition = Vector3.Lerp(arm.root.localPosition, target.position + offset, blend);
            arm.root.localRotation = Quaternion.Slerp(arm.root.localRotation, Quaternion.Euler(target.euler), blend);
            arm.grip = Mathf.Lerp(arm.grip, target.grip, 1f - Mathf.Exp(-12f * dt));
            // Curl at the knuckle and the middle joint, little finger slightly more than the index.
            for (var i = 0; i < arm.fingers.Count; i++)
            {
                arm.fingers[i].localRotation = Quaternion.Euler(Mathf.Lerp(6f, 70f, arm.grip) + i * 4f * arm.grip, (i - 1.5f) * -3f * arm.side * (1f - arm.grip), 0);
                arm.middles[i].localRotation = Quaternion.Euler(Mathf.Lerp(8f, 85f, arm.grip), 0, 0);
            }
            arm.thumb.localRotation = Quaternion.Euler(Mathf.Lerp(5f, 40f, arm.grip), -35f * arm.side * (1f - arm.grip * .6f), 0);
        }

        static GameObject Group(Transform parent, string name, Vector3 position, Vector3 euler)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localEulerAngles = euler;
            return go;
        }

        static Transform Part(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 scale, Color32 color)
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
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Hands", color = color };
                material.SetFloat("_Smoothness", .3f);
                materials[color] = material;
            }
            var part = new GameObject(name).transform;
            part.SetParent(parent, false);
            part.localPosition = position;
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return part;
        }

        static Color32 Tint(byte r, byte g, byte b) => new Color32(r, g, b, 255);
        static Color32 Shade(Color32 c) => new Color32((byte)(c.r * .8f), (byte)(c.g * .8f), (byte)(c.b * .8f), 255);
    }
}
