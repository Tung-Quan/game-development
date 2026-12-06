using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HelmetHustle
{
    internal enum CrewRole { Runner, Technician, Carrier, Guard, Student }
    internal enum CrewPose : byte { Idle, Walk, Sprint, Interact, TrunkOpen, Pickpocket, Robbed, Slip, Caught, GuardWarning, GuardCapture }

    // An articulated cosmetic rig. Joints move locally; the player motor, camera and guard agent
    // keep control of world position. Host timestamps keep one-shot poses in step across observers.
    internal sealed partial class CrewRig
    {
        static readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        readonly Transform owner, root, torso, head, leftArm, rightArm, leftElbow, rightElbow, leftLeg, rightLeg, leftKnee, rightKnee;
        readonly (Renderer renderer, bool hidden)[] originals;
        readonly bool guard;
        // Humanoid body (see CrewRig.Humanoid.cs); null for the box figure.
        readonly Animator body;
        readonly (SkinnedMeshRenderer renderer, ShadowCastingMode shadows, Material[] materials)[] bodyRenderers;
        readonly bool copied;
        Vector3 previousPosition;
        float speed;

        CrewRig(Transform owner, CrewRole role, bool local, Renderer[] oldRenderers, int look = 0, Animator humanoid = null)
        {
            this.owner = owner;
            previousPosition = owner.position;
            if (humanoid != null)
            {
                body = humanoid;
                guard = role == CrewRole.Guard;
                // Guards and students get a private copy of the body (their old visuals are hidden);
                // players keep their own body, animated and synced by CoreAnimator.
                copied = role is CrewRole.Guard or CrewRole.Student;
                originals = copied ? Hide(oldRenderers) : Array.Empty<(Renderer, bool)>();
                var skinned = humanoid.GetComponentsInChildren<SkinnedMeshRenderer>(true);
                bodyRenderers = new (SkinnedMeshRenderer, ShadowCastingMode, Material[])[skinned.Length];
                for (var i = 0; i < skinned.Length; i++) bodyRenderers[i] = (skinned[i], skinned[i].shadowCastingMode, skinned[i].sharedMaterials);
                root = copied ? humanoid.transform : Joint(owner, "Crew " + role + " (humanoid)", Vector3.zero);
                BuildOnBody(role, local, look);
                return;
            }
            originals = Hide(oldRenderers);
            root = Joint(owner, "Crew " + role, Vector3.zero);
            torso = Joint(root, "Torso", new Vector3(0, .87f, 0));
            head = Joint(torso, "Head", new Vector3(0, .60f, 0));
            leftArm = Joint(torso, "Left shoulder", new Vector3(-.24f, .44f, 0));
            rightArm = Joint(torso, "Right shoulder", new Vector3(.24f, .44f, 0));
            leftElbow = Joint(leftArm, "Left elbow", new Vector3(0, -.26f, 0));
            rightElbow = Joint(rightArm, "Right elbow", new Vector3(0, -.26f, 0));
            leftLeg = Joint(root, "Left hip", new Vector3(-.105f, .88f, 0));
            rightLeg = Joint(root, "Right hip", new Vector3(.105f, .88f, 0));
            leftKnee = Joint(leftLeg, "Left knee", new Vector3(0, -.39f, 0));
            rightKnee = Joint(rightLeg, "Right knee", new Vector3(0, -.39f, 0));

            guard = role == CrewRole.Guard;
            if (guard) { BuildGuard(); return; }
            if (role == CrewRole.Student) { BuildStudent(look); return; }
            var jacket = role switch
            {
                CrewRole.Runner => Tint(36, 106, 132),
                CrewRole.Technician => Tint(129, 64, 49),
                _ => Tint(75, 99, 62)
            };
            var accent = role switch
            {
                CrewRole.Runner => Tint(116, 221, 203),
                CrewRole.Technician => Tint(249, 183, 92),
                _ => Tint(208, 175, 104)
            };
            var dark = Tint(38, 43, 52);
            var skin = role == CrewRole.Carrier ? Tint(161, 106, 76) : Tint(208, 147, 104);
            var hair = Tint(36, 31, 29);
            var box = PrimitiveType.Cube;
            var sphere = PrimitiveType.Sphere;
            var width = role == CrewRole.Carrier ? .42f : .37f;
            Part(torso, "Jacket", box, new Vector3(0, .24f, 0), new Vector3(width, .48f, .23f), jacket, local);
            Part(torso, "Hem", box, new Vector3(0, .025f, .005f), new Vector3(width + .012f, .065f, .244f), dark, local);
            Part(torso, "Collar", box, new Vector3(0, .47f, .01f), new Vector3(.20f, .07f, .19f), accent, local);
            Part(head, "Face", box, Vector3.zero, new Vector3(.215f, .235f, .195f), skin, local);
            Part(head, "Hair", box, new Vector3(0, .092f, -.016f), new Vector3(.226f, .080f, .216f), hair, local);
            for (var sign = -1; sign <= 1; sign += 2)
            {
                Part(head, "Eye", box, new Vector3(sign * .052f, .018f, .099f), new Vector3(.028f, .024f, .008f), hair, local);
                Part(head, "Ear", sphere, new Vector3(sign * .107f, -.015f, -.012f), new Vector3(.046f, .059f, .044f), skin, local);
                var arm = sign < 0 ? leftArm : rightArm;
                var elbow = sign < 0 ? leftElbow : rightElbow;
                var leg = sign < 0 ? leftLeg : rightLeg;
                var knee = sign < 0 ? leftKnee : rightKnee;
                Part(arm, "Sleeve", box, new Vector3(0, -.115f, 0), new Vector3(.126f, .275f, .132f), jacket, local);
                Part(elbow, "Forearm", box, new Vector3(0, -.099f, 0), new Vector3(.094f, .208f, .103f), skin, local);
                Part(elbow, "Hand", sphere, new Vector3(0, -.222f, .005f), new Vector3(.106f, .121f, .106f), skin, local);
                Part(leg, "Trousers", box, new Vector3(0, -.18f, 0), new Vector3(.162f, .402f, .174f), dark, local);
                Part(knee, "Shin", box, new Vector3(0, -.178f, 0), new Vector3(.13f, .376f, .141f), dark, local);
                Part(knee, "Shoe", box, new Vector3(0, -.407f, .047f), new Vector3(.157f, .13f, .25f), accent, local);
            }

            if (role == CrewRole.Runner)
            {
                Part(head, "Cap", box, new Vector3(0, .132f, .008f), new Vector3(.244f, .078f, .229f), jacket, local);
                Part(head, "Cap bill", box, new Vector3(0, .106f, .125f), new Vector3(.224f, .023f, .139f), accent, local);
            }
            {
                var packWidth = role == CrewRole.Carrier ? .41f : .31f;
                var packDepth = role == CrewRole.Carrier ? .23f : .15f;
                Part(torso, "Backpack", box, new Vector3(0, .25f, -.11f - packDepth * .5f), new Vector3(packWidth, .37f, packDepth), dark, local);
                Part(torso, "Bag patch", box, new Vector3(0, .28f, -.118f - packDepth), new Vector3(packWidth * .68f, .089f, .014f), accent, local);
                Part(torso, "Strap L", box, new Vector3(-.106f, .27f, .123f), new Vector3(.04f, .394f, .025f), dark, local);
                Part(torso, "Strap R", box, new Vector3(.106f, .27f, .123f), new Vector3(.04f, .394f, .025f), dark, local);
                if (role == CrewRole.Technician)
                    Part(head, "Safety glasses", box, new Vector3(0, .024f, .108f), new Vector3(.218f, .056f, .027f), accent, local);
            }
        }

        // Parking guard: light-blue uniform shirt, navy trousers, belt, peaked cap and an open hi-vis vest.
        // Capsule limbs overlap across the joints so the silhouette reads as one figure instead of beads.
        void BuildGuard()
        {
            var shirt = Tint(146, 178, 204);
            var shirtShade = Tint(118, 150, 180);
            var trousers = Tint(37, 49, 72);
            var capNavy = Tint(31, 42, 64);
            var black = Tint(27, 28, 31);
            var belt = Tint(43, 34, 28);
            var brass = Tint(201, 164, 76);
            var vest = Tint(202, 222, 70);
            var reflective = Tint(214, 224, 222);
            var skin = Tint(204, 145, 104);
            var hair = Tint(36, 31, 29);
            var box = PrimitiveType.Cube;
            var sphere = PrimitiveType.Sphere;
            var capsule = PrimitiveType.Capsule;
            var cylinder = PrimitiveType.Cylinder;

            // Torso tapers from shoulders to waist; the shoulder capsule rounds the top corners.
            Part(torso, "Pelvis", box, new Vector3(0, .02f, 0), new Vector3(.33f, .16f, .205f), trousers, false);
            Part(torso, "Belt", box, new Vector3(0, .09f, 0), new Vector3(.345f, .05f, .215f), belt, false);
            Part(torso, "Buckle", box, new Vector3(0, .09f, .109f), new Vector3(.06f, .038f, .008f), brass, false);
            Part(torso, "Shirt waist", box, new Vector3(0, .21f, 0), new Vector3(.335f, .20f, .205f), shirt, false);
            Part(torso, "Shirt chest", box, new Vector3(0, .36f, 0), new Vector3(.385f, .19f, .23f), shirt, false);
            Part(torso, "Shoulders", capsule, new Vector3(0, .435f, 0), new Vector3(.15f, .235f, .15f), shirt, false).localEulerAngles = new Vector3(0, 0, 90);
            Part(torso, "Collar", box, new Vector3(0, .495f, .012f), new Vector3(.17f, .05f, .15f), shirtShade, false);
            Part(torso, "Baton", capsule, new Vector3(-.19f, 0, .05f), new Vector3(.038f, .12f, .038f), black, false);

            // Open vest: two front panels, sides and back, with reflective bands.
            for (var side = -1; side <= 1; side += 2)
            {
                Part(torso, "Vest front", box, new Vector3(side * .11f, .30f, .118f), new Vector3(.15f, .31f, .012f), vest, false);
                Part(torso, "Vest side", box, new Vector3(side * .2f, .30f, 0), new Vector3(.012f, .31f, .235f), vest, false);
                Part(torso, "Vest band", box, new Vector3(side * .11f, .22f, .125f), new Vector3(.15f, .03f, .004f), reflective, false);
                Part(torso, "Vest brace", box, new Vector3(side * .11f, .37f, .125f), new Vector3(.03f, .13f, .004f), reflective, false);
            }
            Part(torso, "Vest back", box, new Vector3(0, .30f, -.118f), new Vector3(.40f, .31f, .012f), vest, false);
            Part(torso, "Vest back band", box, new Vector3(0, .22f, -.125f), new Vector3(.40f, .03f, .004f), reflective, false);
            Part(torso, "Badge", box, new Vector3(-.11f, .40f, .126f), new Vector3(.045f, .055f, .006f), brass, false);
            Part(torso, "Radio", box, new Vector3(.12f, .40f, .135f), new Vector3(.052f, .09f, .034f), black, false);
            Part(torso, "Antenna", cylinder, new Vector3(.135f, .47f, .135f), new Vector3(.012f, .035f, .012f), black, false);

            // Head, neck and peaked cap.
            Part(head, "Neck", cylinder, new Vector3(0, -.10f, -.005f), new Vector3(.09f, .05f, .09f), skin, false);
            Part(head, "Face", sphere, Vector3.zero, new Vector3(.20f, .235f, .205f), skin, false);
            Part(head, "Hair", sphere, new Vector3(0, .035f, -.035f), new Vector3(.205f, .17f, .19f), hair, false);
            Part(head, "Nose", sphere, new Vector3(0, -.012f, .1f), new Vector3(.042f, .052f, .05f), skin, false);
            Part(head, "Moustache", box, new Vector3(0, -.047f, .096f), new Vector3(.08f, .017f, .02f), hair, false);
            for (var side = -1; side <= 1; side += 2)
            {
                Part(head, "Ear", sphere, new Vector3(side * .1f, -.012f, -.01f), new Vector3(.04f, .055f, .04f), skin, false);
                Part(head, "Eye white", sphere, new Vector3(side * .045f, .02f, .09f), new Vector3(.034f, .026f, .02f), Tint(242, 240, 230), false);
                Part(head, "Pupil", sphere, new Vector3(side * .045f, .02f, .1f), new Vector3(.016f, .02f, .01f), hair, false);
                Part(head, "Brow", box, new Vector3(side * .046f, .052f, .097f), new Vector3(.048f, .011f, .012f), hair, false);
            }
            Part(head, "Cap band", cylinder, new Vector3(0, .098f, 0), new Vector3(.218f, .03f, .218f), black, false);
            Part(head, "Cap crown", cylinder, new Vector3(0, .135f, .01f), new Vector3(.25f, .018f, .262f), capNavy, false);
            Part(head, "Cap bill", box, new Vector3(0, .082f, .118f), new Vector3(.19f, .012f, .095f), black, false).localEulerAngles = new Vector3(14, 0, 0);
            Part(head, "Cap badge", box, new Vector3(0, .108f, .11f), new Vector3(.04f, .032f, .008f), brass, false);

            for (var sign = -1; sign <= 1; sign += 2)
            {
                var arm = sign < 0 ? leftArm : rightArm;
                var elbow = sign < 0 ? leftElbow : rightElbow;
                var leg = sign < 0 ? leftLeg : rightLeg;
                var knee = sign < 0 ? leftKnee : rightKnee;
                Part(arm, "Upper arm", capsule, new Vector3(0, -.12f, 0), new Vector3(.12f, .15f, .12f), shirt, false);
                Part(elbow, "Forearm", capsule, new Vector3(0, -.095f, 0), new Vector3(.1f, .12f, .1f), shirt, false);
                Part(elbow, "Cuff", cylinder, new Vector3(0, -.175f, 0), new Vector3(.104f, .014f, .104f), shirtShade, false);
                Part(elbow, "Hand", sphere, new Vector3(0, -.225f, .005f), new Vector3(.088f, .105f, .095f), skin, false);
                Part(leg, "Thigh", capsule, new Vector3(0, -.19f, 0), new Vector3(.165f, .22f, .165f), trousers, false);
                Part(knee, "Shin", capsule, new Vector3(0, -.19f, 0), new Vector3(.13f, .21f, .13f), trousers, false);
                Part(knee, "Shoe", box, new Vector3(0, -.43f, .03f), new Vector3(.115f, .08f, .2f), black, false);
                Part(knee, "Toe cap", sphere, new Vector3(0, -.43f, .125f), new Vector3(.115f, .08f, .09f), black, false);
            }
        }

        // Ambient campus student: casual clothes picked from a palette by look, so every client dresses them alike.
        public static CrewRig Student(Transform owner, int look) =>
            new CrewRig(owner, CrewRole.Student, false, Array.Empty<Renderer>(), look, UseHumanoidStudents ? CloneHumanoid(owner, "Crew Student") : null);

        static readonly Color32[] StudentShirts =
        {
            Tint(236, 236, 228), Tint(44, 88, 160), Tint(196, 62, 54), Tint(232, 190, 60), Tint(72, 140, 94),
            Tint(122, 126, 134), Tint(218, 140, 162), Tint(70, 170, 190)
        };
        static readonly Color32[] StudentTrousers = { Tint(54, 78, 120), Tint(35, 37, 42), Tint(170, 150, 112), Tint(92, 96, 104) };
        static readonly Color32[] StudentSkins = { Tint(222, 172, 130), Tint(206, 148, 106), Tint(176, 120, 86) };
        static readonly Color32[] StudentBags = { Tint(38, 43, 52), Tint(160, 50, 46), Tint(48, 92, 70), Tint(220, 200, 170) };
        static readonly Color32[] StudentHelmets = { Tint(240, 240, 236), Tint(214, 52, 48), Tint(36, 60, 120), Tint(238, 196, 40) };

        void BuildStudent(int look)
        {
            var random = new System.Random(look * 7919 + 13);
            Color32 Pick(Color32[] palette) => palette[random.Next(palette.Length)];
            var shirt = Pick(StudentShirts);
            var trousers = Pick(StudentTrousers);
            var skin = Pick(StudentSkins);
            var bag = Pick(StudentBags);
            var hair = random.Next(4) == 0 ? Tint(84, 56, 40) : Tint(30, 27, 26);
            var shoe = random.Next(2) == 0 ? Tint(240, 240, 236) : Tint(40, 42, 48);
            var longHair = random.Next(2) == 0;
            var carriesHelmet = random.Next(3) > 0;
            var box = PrimitiveType.Cube;
            var sphere = PrimitiveType.Sphere;
            var capsule = PrimitiveType.Capsule;

            Part(torso, "Shirt", box, new Vector3(0, .24f, 0), new Vector3(.35f, .48f, .21f), shirt, false);
            Part(torso, "Shirt hem", box, new Vector3(0, .02f, 0), new Vector3(.355f, .05f, .215f), Shade(shirt), false);
            Part(torso, "Neck", capsule, new Vector3(0, .5f, 0), new Vector3(.08f, .05f, .08f), skin, false);
            Part(head, "Face", box, Vector3.zero, new Vector3(.205f, .23f, .19f), skin, false);
            Part(head, "Hair", box, new Vector3(0, .09f, -.016f), new Vector3(.218f, .078f, .21f), hair, false);
            if (longHair) Part(head, "Long hair", box, new Vector3(0, -.03f, -.085f), new Vector3(.214f, .22f, .05f), hair, false);
            for (var sign = -1; sign <= 1; sign += 2)
            {
                Part(head, "Eye", box, new Vector3(sign * .05f, .018f, .096f), new Vector3(.026f, .022f, .008f), Tint(30, 27, 26), false);
                var arm = sign < 0 ? leftArm : rightArm;
                var elbow = sign < 0 ? leftElbow : rightElbow;
                var leg = sign < 0 ? leftLeg : rightLeg;
                var knee = sign < 0 ? leftKnee : rightKnee;
                Part(arm, "Sleeve", capsule, new Vector3(0, -.1f, 0), new Vector3(.115f, .12f, .115f), shirt, false);
                Part(elbow, "Forearm", capsule, new Vector3(0, -.09f, 0), new Vector3(.085f, .11f, .085f), skin, false);
                Part(elbow, "Hand", sphere, new Vector3(0, -.21f, .005f), new Vector3(.085f, .1f, .09f), skin, false);
                Part(leg, "Trousers", capsule, new Vector3(0, -.19f, 0), new Vector3(.15f, .21f, .15f), trousers, false);
                Part(knee, "Shin", capsule, new Vector3(0, -.19f, 0), new Vector3(.125f, .2f, .125f), trousers, false);
                Part(knee, "Shoe", box, new Vector3(0, -.42f, .04f), new Vector3(.12f, .09f, .23f), shoe, false);
            }
            Part(torso, "Backpack", box, new Vector3(0, .26f, -.18f), new Vector3(.29f, .34f, .13f), bag, false);
            Part(torso, "Strap L", box, new Vector3(-.1f, .27f, .112f), new Vector3(.035f, .38f, .02f), bag, false);
            Part(torso, "Strap R", box, new Vector3(.1f, .27f, .112f), new Vector3(.035f, .38f, .02f), bag, false);
            if (carriesHelmet)
            {
                var helmet = Pick(StudentHelmets);
                Part(leftElbow, "Carried helmet", sphere, new Vector3(-.02f, -.3f, .04f), new Vector3(.24f, .2f, .26f), helmet, false);
                Part(leftElbow, "Carried visor", box, new Vector3(-.02f, -.31f, .16f), new Vector3(.17f, .07f, .02f), Tint(40, 54, 70), false);
            }
        }

        static Color32 Shade(Color32 c) => new Color32((byte)(c.r * .8f), (byte)(c.g * .8f), (byte)(c.b * .8f), 255);

        public static CrewRig Replace(Transform owner, CrewRole role, bool local)
        {
            // Player accessories and the physics prefab retain their normal hierarchy and components.
            // Scene guards also retain their authored collision and NavMeshAgent.
            Renderer[] oldRenderers = role == CrewRole.Guard
                ? owner.GetComponentsInChildren<MeshRenderer>(true)
                : owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var humanoid = role == CrewRole.Guard ? (UseHumanoidGuard ? CloneHumanoid(owner, "Crew Guard") : null)
                : UseHumanoidCrew ? HumanoidBody(owner) : null;
            return new CrewRig(owner, role, local, oldRenderers, 0, humanoid);
        }

        public void Dispose()
        {
            foreach (var (renderer, hidden) in originals)
                if (renderer != null) renderer.forceRenderingOff = hidden;
            if (bodyRenderers != null)
                foreach (var (renderer, shadows, materials) in bodyRenderers)
                    if (renderer != null) { renderer.shadowCastingMode = shadows; renderer.sharedMaterials = materials; }
            if (footIK != null) UnityEngine.Object.Destroy(footIK);
            if (outfit != null) UnityEngine.Object.Destroy(outfit);
            if (hands != null) UnityEngine.Object.Destroy(hands.gameObject);
            foreach (var anchor in anchors)
                if (anchor != null) UnityEngine.Object.Destroy(anchor.gameObject);
            anchors.Clear();
            if (root == null) return;
            root.gameObject.SetActive(false);
            root.SetParent(null);
            UnityEngine.Object.Destroy(root.gameObject);
        }

        public void Tick(CrewPose action, double now, double started, bool sprinting)
        {
            var dt = Time.deltaTime;
            var delta = owner.position - previousPosition;
            previousPosition = owner.position;
            var planar = new Vector2(delta.x, delta.z).magnitude;
            var instant = dt > 0 && planar < .90f ? Mathf.Min(6f, planar / dt) : 0;
            speed = Mathf.Lerp(speed, instant, 1f - Mathf.Exp(-18f * dt));
            if (hands != null) hands.Tick(action, now, started, sprinting, speed);
            // Players: CoreAnimator already plays and syncs locomotion on their own body.
            if (body != null) { if (copied) DriveCopiedBody(action); return; }

            var pose = action;
            if (pose == CrewPose.Idle && speed > .19f) pose = sprinting || speed > 2.55f ? CrewPose.Sprint : CrewPose.Walk;
            var t = Mathf.Max(0, (float)(now - started));
            var reaction = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .55f));
            var idle = (float)Math.Sin(now * 3.1);
            var bend = 0f; var roll = 0f; var yaw = 0f; var bob = idle * .012f;
            var look = 0f; var armL = 0f; var armR = 0f; var elbowL = 14f; var elbowR = 14f;
            var legL = 0f; var legR = 0f; var kneeL = 0f; var kneeR = 0f;
            var spread = 9f;

            switch (pose)
            {
                case CrewPose.Idle when guard:
                    // On duty: thumbs at the belt, slow weight shift from foot to foot.
                    var shift = (float)Math.Sin(now * .8);
                    armL = armR = -5f; spread = 16f; elbowL = elbowR = 52f;
                    roll = shift * 1.6f; kneeL = Mathf.Max(0, shift) * 7f; kneeR = Mathf.Max(0, -shift) * 7f;
                    bob = idle * .006f - Mathf.Abs(shift) * .006f;
                    break;
                case CrewPose.Walk:
                case CrewPose.Sprint:
                    var fast = pose == CrewPose.Sprint;
                    var stride = (float)Math.Sin(now * (fast ? 13d : 8.5d));
                    var amplitude = fast ? 43f : 26f;
                    legL = stride * amplitude; legR = -legL;
                    armL = -stride * amplitude * .76f; armR = -armL;
                    elbowL = elbowR = fast ? 72f : 18f;
                    kneeL = Mathf.Max(0, -stride) * 43f; kneeR = Mathf.Max(0, stride) * 43f;
                    bend = fast ? 13f : 4f;
                    bob = Mathf.Abs(stride) * (fast ? .074f : .040f);
                    break;
                case CrewPose.Interact:
                    bend = 27f; look = 14f; bob = -.10f;
                    armL = -42f; armR = -57f + Mathf.Sin(t * 10f) * 13f;
                    elbowL = 42f; elbowR = 58f;
                    legL = -11f; legR = -15f; kneeL = kneeR = 24f;
                    break;
                case CrewPose.TrunkOpen:
                    bend = Mathf.Lerp(28f, 8f, Mathf.Clamp01(t / .38f)); look = 12f;
                    armL = -57f - 48f * reaction; armR = armL;
                    elbowL = elbowR = 34f; bob = -.06f;
                    break;
                case CrewPose.Pickpocket:
                    bend = 19f; look = 10f; bob = -.065f; yaw = 8f;
                    armL = -23f; armR = -62f - Mathf.Sin(t * 5f) * 12f;
                    elbowR = 42f; legR = -14f; kneeR = 25f;
                    break;
                case CrewPose.Robbed:
                    yaw = 29f * reaction; look = 22f * reaction; armL = 26f; armR = -24f;
                    break;
                case CrewPose.Slip:
                    var fall = Mathf.SmoothStep(0, 1, t / .25f) * (1 - Mathf.SmoothStep(0, 1, (t - .60f) / .58f));
                    bend = -52f * fall; roll = 32f * fall; bob = -.48f * fall;
                    armL = -104f * fall; armR = -89f * fall; legL = 43f * fall; legR = -38f * fall;
                    break;
                case CrewPose.Caught:
                    bend = 20f; bob = -.12f; look = 15f; armL = -32f; armR = -32f;
                    elbowL = elbowR = 68f; legL = legR = -12f; kneeL = kneeR = 24f;
                    break;
                case CrewPose.GuardWarning:
                    bend = 8f; armR = -90f; elbowR = 5f; elbowL = 35f;
                    look = -8f; break;
                case CrewPose.GuardCapture:
                    bend = 23f * reaction; armL = -72f; armR = -67f;
                    elbowL = elbowR = 33f; legR = -16f; kneeR = 28f;
                    break;
            }

            var blend = 1f - Mathf.Exp(-23f * dt);
            root.localPosition = Vector3.Lerp(root.localPosition, Vector3.up * bob, blend);
            Rotate(torso, bend, yaw, roll, blend);
            Rotate(head, look, -yaw * .55f, 0, blend);
            Rotate(leftArm, armL, 0, -spread, blend); Rotate(rightArm, armR, 0, spread, blend);
            Rotate(leftElbow, -elbowL, 0, 0, blend); Rotate(rightElbow, -elbowR, 0, 0, blend);
            Rotate(leftLeg, legL, 0, 0, blend); Rotate(rightLeg, legR, 0, 0, blend);
            Rotate(leftKnee, kneeL, 0, 0, blend); Rotate(rightKnee, kneeR, 0, 0, blend);
        }

        static void Rotate(Transform joint, float x, float y, float z, float blend) =>
            joint.localRotation = Quaternion.Slerp(joint.localRotation, Quaternion.Euler(x, y, z), blend);

        static Color32 Tint(byte r, byte g, byte b) => new Color32(r, g, b, 255);

        static Transform Joint(Transform parent, string name, Vector3 position)
        {
            var joint = new GameObject(name).transform;
            joint.SetParent(parent, false);
            joint.localPosition = position;
            return joint;
        }

        static Transform Part(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 scale, Color32 color, bool local)
        {
            if (!meshes.TryGetValue(shape, out var mesh) || mesh == null)
            {
                var sample = GameObject.CreatePrimitive(shape);
                sample.SetActive(false);
                mesh = sample.GetComponent<MeshFilter>().sharedMesh;
                meshes[shape] = mesh;
                UnityEngine.Object.Destroy(sample);
            }
            if (!materials.TryGetValue(color, out var material) || material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                material = new Material(shader) { name = "Crew outfit", color = color, enableInstancing = true };
                material.SetFloat("_Smoothness", .16f);
                materials[color] = material;
            }

            var part = Joint(parent, name, position);
            part.localScale = scale;
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            if (local) renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            return part;
        }
    }
}
