using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HelmetHustle
{
    internal enum CrewRole { Runner, Technician, Carrier, Guard }
    internal enum CrewPose : byte { Idle, Walk, Sprint, Interact, TrunkOpen, Pickpocket, Robbed, Slip, Caught, GuardWarning, GuardCapture }

    // An articulated cosmetic rig. Joints move locally; the player motor, camera and guard agent
    // keep control of world position. Host timestamps keep one-shot poses in step across observers.
    internal sealed class CrewRig
    {
        static readonly Dictionary<Color32, Material> materials = new Dictionary<Color32, Material>();
        static readonly Dictionary<PrimitiveType, Mesh> meshes = new Dictionary<PrimitiveType, Mesh>();
        readonly Transform owner, root, torso, head, leftArm, rightArm, leftElbow, rightElbow, leftLeg, rightLeg, leftKnee, rightKnee;
        readonly (Renderer renderer, bool hidden)[] originals;
        Vector3 previousPosition;
        float speed;

        CrewRig(Transform owner, CrewRole role, bool local, Renderer[] oldRenderers)
        {
            this.owner = owner;
            previousPosition = owner.position;
            originals = new (Renderer, bool)[oldRenderers.Length];
            for (var i = 0; i < oldRenderers.Length; i++)
            {
                var renderer = oldRenderers[i];
                originals[i] = (renderer, renderer.forceRenderingOff);
                renderer.forceRenderingOff = true;
            }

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

            var guard = role == CrewRole.Guard;
            var jacket = role switch
            {
                CrewRole.Runner => Tint(36, 106, 132),
                CrewRole.Technician => Tint(129, 64, 49),
                CrewRole.Carrier => Tint(75, 99, 62),
                _ => Tint(39, 59, 78)
            };
            var accent = role switch
            {
                CrewRole.Runner => Tint(116, 221, 203),
                CrewRole.Technician => Tint(249, 183, 92),
                CrewRole.Carrier => Tint(208, 175, 104),
                _ => Tint(209, 235, 48)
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
            Part(head, "Face", guard ? sphere : box, Vector3.zero, new Vector3(.215f, .235f, .195f), skin, local);
            Part(head, "Hair", guard ? sphere : box, new Vector3(0, .092f, -.016f), new Vector3(.226f, .080f, .216f), hair, local);
            for (var sign = -1; sign <= 1; sign += 2)
            {
                Part(head, "Eye", box, new Vector3(sign * .052f, .018f, .099f), new Vector3(.028f, .024f, .008f), hair, local);
                Part(head, "Ear", sphere, new Vector3(sign * .107f, -.015f, -.012f), new Vector3(.046f, .059f, .044f), skin, local);
                var arm = sign < 0 ? leftArm : rightArm;
                var elbow = sign < 0 ? leftElbow : rightElbow;
                var leg = sign < 0 ? leftLeg : rightLeg;
                var knee = sign < 0 ? leftKnee : rightKnee;
                Part(arm, "Sleeve", guard ? sphere : box, new Vector3(0, -.115f, 0), new Vector3(.126f, .275f, .132f), jacket, local);
                Part(elbow, "Forearm", guard ? sphere : box, new Vector3(0, -.099f, 0), new Vector3(.094f, .208f, .103f), guard ? jacket : skin, local);
                Part(elbow, "Hand", sphere, new Vector3(0, -.222f, .005f), new Vector3(.106f, .121f, .106f), skin, local);
                Part(leg, "Trousers", guard ? sphere : box, new Vector3(0, -.18f, 0), new Vector3(.162f, .402f, .174f), dark, local);
                Part(knee, "Shin", guard ? sphere : box, new Vector3(0, -.178f, 0), new Vector3(.13f, .376f, .141f), dark, local);
                Part(knee, "Shoe", guard ? sphere : box, new Vector3(0, -.407f, .047f), new Vector3(.157f, .13f, .25f), guard ? dark : accent, local);
            }

            if (guard || role == CrewRole.Runner)
            {
                Part(head, "Cap", guard ? sphere : box, new Vector3(0, .132f, .008f), new Vector3(.244f, .078f, .229f), jacket, local);
                Part(head, "Cap bill", guard ? sphere : box, new Vector3(0, .106f, .125f), new Vector3(.224f, .023f, .139f), guard ? dark : accent, local);
            }
            if (guard)
            {
                var reflective = Tint(211, 224, 222);
                Part(torso, "Safety vest", box, new Vector3(0, .25f, .005f), new Vector3(.382f, .40f, .25f), accent, local);
                Part(torso, "Reflective waist", box, new Vector3(0, .14f, .005f), new Vector3(.389f, .042f, .257f), reflective, local);
                for (int side = -1; side <= 1; side += 2)
                {
                    Part(torso, "Reflective shoulder", box, new Vector3(side * .12f, .32f, .005f), new Vector3(.035f, .25f, .26f), reflective, local);
                    Part(head, "Eye white", sphere, new Vector3(side * .052f, .023f, .092f), new Vector3(.041f, .037f, .024f), Tint(245,245,235), local);
                    Part(head, "Pupil", sphere, new Vector3(side * .052f, .023f, .107f), new Vector3(.019f, .023f, .012f), hair, local);
                    Part(head, "Moustache", sphere, new Vector3(side * .025f, -.045f, .095f), new Vector3(.060f, .021f, .035f), hair, local);
                }
                Part(head, "Nose", sphere, new Vector3(0, -.014f, .102f), new Vector3(.052f, .064f, .067f), skin, local);
                Part(torso, "Vest zip", box, new Vector3(0, .27f, .134f), new Vector3(.016f, .34f, .009f), dark, local);
                Part(torso, "Badge", box, new Vector3(-.10f, .38f, .121f), new Vector3(.071f, .075f, .017f), accent, local);
                Part(torso, "Radio", box, new Vector3(.115f, .355f, .125f), new Vector3(.07f, .136f, .045f), dark, local);
                Part(torso, "Antenna", box, new Vector3(.134f, .462f, .127f), new Vector3(.018f, .101f, .025f), dark, local);
            }
            else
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

        public static CrewRig Replace(Transform owner, CrewRole role, bool local)
        {
            // Player accessories and the physics prefab retain their normal hierarchy and components.
            // Scene guards also retain their authored collision and NavMeshAgent.
            Renderer[] oldRenderers = role == CrewRole.Guard
                ? owner.GetComponentsInChildren<MeshRenderer>(true)
                : owner.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            return new CrewRig(owner, role, local, oldRenderers);
        }

        public void Dispose()
        {
            foreach (var (renderer, hidden) in originals)
                if (renderer != null) renderer.forceRenderingOff = hidden;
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

            var pose = action;
            if (pose == CrewPose.Idle && speed > .19f) pose = sprinting || speed > 2.55f ? CrewPose.Sprint : CrewPose.Walk;
            var t = Mathf.Max(0, (float)(now - started));
            var reaction = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / .55f));
            var idle = (float)Math.Sin(now * 3.1);
            var bend = 0f; var roll = 0f; var yaw = 0f; var bob = idle * .012f;
            var look = 0f; var armL = 0f; var armR = 0f; var elbowL = 14f; var elbowR = 14f;
            var legL = 0f; var legR = 0f; var kneeL = 0f; var kneeR = 0f;

            switch (pose)
            {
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
            Rotate(leftArm, armL, 0, -9, blend); Rotate(rightArm, armR, 0, 9, blend);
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

        static void Part(Transform parent, string name, PrimitiveType shape, Vector3 position, Vector3 scale, Color32 color, bool local)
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
        }
    }
}
