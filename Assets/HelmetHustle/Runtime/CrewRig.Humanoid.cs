using System.Collections.Generic;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;

namespace HelmetHustle
{
    // Humanoid bodies for every character. Players keep their own networked body (CoreAnimator plays
    // and syncs its locomotion); guards and students get a local copy of the same body animated from
    // their synced movement. Clothes are painted by the CrewOutfit shader, accessories hang on bones,
    // feet are planted by CrewFootIK, and the local player also gets first-person hands.
    internal sealed partial class CrewRig
    {
        // Switches: turn off to bring back the box figures.
        internal static bool UseHumanoidCrew = true;
        internal static bool UseHumanoidGuard = true;
        internal static bool UseHumanoidStudents = true;

        static readonly int SpeedId = Animator.StringToHash("Speed");
        static readonly int MotionSpeedId = Animator.StringToHash("MotionSpeed");
        static readonly int GroundedId = Animator.StringToHash("Grounded");
        static readonly int FreeFallId = Animator.StringToHash("FreeFall");
        const float WalkClipSpeed = 2f;   // CoreAnimator blend: 0 idle, 2 walk, 6 run

        // Mannequin proportions measured from the mesh, in bone-anchor space (x right, y up, z forward).
        // Measured from captures: head bone at the skull base, chin ~6 cm below it, crown ~15 cm above.
        static readonly Vector3 HeadCenter = new Vector3(0, .045f, .02f);
        static readonly Vector3 HeadSize = new Vector3(.17f, .21f, .2f);
        static readonly Vector3 ChestCenter = new Vector3(0, .05f, 0);
        static readonly Vector3 ChestSize = new Vector3(.32f, .3f, .2f);

        CrewFootIK footIK;
        CrewOutfit outfit;
        FirstPersonHands hands;
        readonly List<Transform> anchors = new List<Transform>();

        static (Renderer, bool)[] Hide(Renderer[] renderers)
        {
            var hidden = new (Renderer, bool)[renderers.Length];
            for (var i = 0; i < renderers.Length; i++)
            {
                hidden[i] = (renderers[i], renderers[i].forceRenderingOff);
                renderers[i].forceRenderingOff = true;
            }
            return hidden;
        }

        static Animator HumanoidBody(Transform owner)
        {
            foreach (var animator in owner.GetComponentsInChildren<Animator>(true))
                if (animator.isHuman && animator.avatar != null && animator.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                    return animator;
            return null;
        }

        // Copies the player's humanoid (mesh, avatar, CoreAnimator controller) without its network and
        // audio scripts. Every client builds the same copy, so everyone sees the same guard or student.
        internal static Animator CloneHumanoid(Transform owner, string name, GameObject playerPrefab = null)
        {
            if (playerPrefab == null && NetworkManager.Singleton != null) playerPrefab = NetworkManager.Singleton.NetworkConfig?.PlayerPrefab;
            var source = playerPrefab != null ? HumanoidBody(playerPrefab.transform) : null;
            if (source == null) return null;
            var holder = new GameObject(name + " (building)");
            holder.SetActive(false);   // keeps the copied scripts from waking up before they are removed
            var copy = Object.Instantiate(source.gameObject, holder.transform, false);
            foreach (var script in copy.GetComponentsInChildren<MonoBehaviour>(true)) Object.DestroyImmediate(script);
            foreach (var audio in copy.GetComponentsInChildren<AudioSource>(true)) Object.DestroyImmediate(audio);
            copy.name = name;
            copy.transform.SetParent(owner, false);
            copy.transform.localPosition = playerPrefab.transform.InverseTransformPoint(source.transform.position);
            copy.transform.localRotation = Quaternion.Inverse(playerPrefab.transform.rotation) * source.transform.rotation;
            copy.transform.localScale = source.transform.lossyScale;
            Object.Destroy(holder);
            var animator = copy.GetComponent<Animator>();
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            return animator;
        }

        void DriveCopiedBody(CrewPose action)
        {
            // Below the walk clip's own pace, keep the walk pose and slow its playback so feet don't skate.
            var moving = speed > .15f && action == CrewPose.Idle;
            body.SetFloat(SpeedId, moving ? Mathf.Max(WalkClipSpeed, speed) : 0f);
            body.SetFloat(MotionSpeedId, moving ? Mathf.Clamp(speed / WalkClipSpeed, .5f, 1f) : 1f);
            body.SetBool(GroundedId, true);
            body.SetBool(FreeFallId, false);
            if (footIK == null) return;
            footIK.pointTarget = action == CrewPose.GuardWarning ? 1f : 0f;
            footIK.grabTarget = action is CrewPose.GuardCapture or CrewPose.Interact ? 1f : 0f;
            footIK.crouchTarget = action == CrewPose.Interact ? 1f : 0f;
        }

        void BuildOnBody(CrewRole role, bool local, int look)
        {
            switch (role)
            {
                case CrewRole.Guard: BuildGuardOnBody(); break;
                case CrewRole.Student: BuildStudentOnBody(look); break;
                default: BuildCrewOnBody(role, local); break;
            }
            footIK = body.gameObject.AddComponent<CrewFootIK>();
            footIK.ignore = owner;
            if (local && role is CrewRole.Runner or CrewRole.Technician or CrewRole.Carrier)
                hands = FirstPersonHands.Create(owner, Outfit(role));
        }

        // Style: x sleeve (0 long, 1 short, 2 tank), y pattern (0 plain, 1 stripes, 2 chest print), z denim, w hi-vis vest.
        internal static CrewOutfit.Palette Outfit(CrewRole role) => role switch
        {
            // Work jacket over dark work trousers and brown boots.
            CrewRole.Technician => Palette(Tint(129, 64, 49), Tint(249, 183, 92), Tint(52, 56, 62), Tint(198, 140, 100), Tint(74, 54, 38), Tint(50, 40, 32), new Vector4(0, 2, 0, 0)),
            // Striped tee, chinos and dark sneakers.
            CrewRole.Carrier => Palette(Tint(75, 99, 62), Tint(208, 175, 104), Tint(150, 132, 98), Tint(161, 106, 76), Tint(40, 42, 48), Tint(230, 228, 220), new Vector4(1, 1, 0, 0)),
            // Short-sleeved uniform shirt under an open hi-vis vest, navy trousers, black shoes.
            CrewRole.Guard => Palette(Tint(146, 178, 204), Tint(146, 178, 204), Tint(37, 49, 72), Tint(204, 145, 104), Tint(27, 28, 31), Tint(22, 22, 24), new Vector4(1, 0, 0, 1)),
            // Runner: teal jacket with a chest print, jeans and white sneakers.
            _ => Palette(Tint(36, 106, 132), Tint(116, 221, 203), Tint(48, 66, 102), Tint(208, 147, 104), Tint(226, 232, 230), Tint(245, 245, 240), new Vector4(0, 2, 1, 0))
        };

        static CrewOutfit.Palette Palette(Color32 shirt, Color32 alt, Color32 trousers, Color32 skin, Color32 shoes, Color32 sole, Vector4 style) =>
            new CrewOutfit.Palette
            {
                shirt = shirt, shirtAlt = alt, trousers = trousers, skin = skin, shoes = shoes, sole = sole, style = style,
                belt = (Color)Tint(34, 28, 24), vest = (Color)Tint(202, 222, 70)
            };

        // Paints the body. Without the outfit shader, falls back to one colour per mesh part.
        void Dress(CrewOutfit.Palette palette, bool local, Color32? straps = null)
        {
            if (straps.HasValue) palette.strap = (Color)straps.Value;
            var skinned = new SkinnedMeshRenderer[bodyRenderers.Length];
            for (var i = 0; i < skinned.Length; i++) skinned[i] = bodyRenderers[i].renderer;
            if (CrewOutfit.Material != null)
            {
                outfit = body.gameObject.AddComponent<CrewOutfit>();
                outfit.Dress(body, skinned, palette);
            }
            else
            {
                var plain = new[] { OutfitMaterial(palette.shirt), OutfitMaterial(palette.shirt), OutfitMaterial(palette.trousers) };
                foreach (var renderer in skinned)
                {
                    if (renderer == null) continue;
                    var slots = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                    for (var i = 0; i < slots.Length; i++) slots[i] = plain[Mathf.Min(i, plain.Length - 1)];
                    renderer.sharedMaterials = slots;
                }
            }
            foreach (var renderer in skinned)
                if (renderer != null) renderer.shadowCastingMode = local ? ShadowCastingMode.ShadowsOnly : ShadowCastingMode.On;
        }

        // Eyes, brows and hair (short or long) on the head anchor.
        void Face(Transform head, Color32 hair, bool longHair, bool hairOnTop, bool local)
        {
            var c = HeadCenter; var s = HeadSize;
            var front = c.z + s.z * .5f;
            var eyeY = c.y + s.y * .06f;
            var dark = Tint(32, 26, 24);
            for (var side = -1; side <= 1; side += 2)
            {
                Part(head, "Eye", PrimitiveType.Sphere, new Vector3(side * s.x * .2f, eyeY, front - .012f), new Vector3(.024f, .02f, .014f), dark, local);
                Part(head, "Brow", PrimitiveType.Cube, new Vector3(side * s.x * .2f, eyeY + .03f, front - .008f), new Vector3(.042f, .009f, .012f), hair, local)
                    .localEulerAngles = new Vector3(0, 0, side * -6f);
            }
            if (hairOnTop)
                Part(head, "Hair", PrimitiveType.Sphere, new Vector3(0, c.y + s.y * .14f, c.z - s.z * .05f), new Vector3(s.x * 1.07f, s.y * .82f, s.z * 1.04f), hair, local);
            else
                Part(head, "Hair (back)", PrimitiveType.Sphere, new Vector3(0, c.y + s.y * .05f, c.z - s.z * .12f), new Vector3(s.x * 1.04f, s.y * .78f, s.z * .9f), hair, local);
            if (longHair)
                Part(head, "Long hair", PrimitiveType.Capsule, new Vector3(0, c.y - s.y * .2f, c.z - s.z * .38f), new Vector3(s.x * .95f, s.y * .5f, .07f), hair, local);
        }

        // Soft baseball cap with a curved-looking bill (two layered slabs).
        void Cap(Transform head, Color32 crown, Color32 bill, bool local)
        {
            var c = HeadCenter; var s = HeadSize;
            var top = c.y + s.y * .5f;
            Part(head, "Cap", PrimitiveType.Sphere, new Vector3(0, top - s.y * .2f, c.z - .004f), new Vector3(s.x * 1.1f, s.y * .55f, s.z * 1.08f), crown, local);
            Part(head, "Cap bill", PrimitiveType.Cylinder, new Vector3(0, top - s.y * .36f, c.z + s.z * .56f), new Vector3(s.x * .9f, .008f, s.z * .62f), Shade(crown), local)
                .localEulerAngles = new Vector3(8, 0, 0);
            Part(head, "Cap button", PrimitiveType.Sphere, new Vector3(0, top + .006f, c.z), new Vector3(.025f, .015f, .025f), bill, local);
        }

        // A soft, stuffed backpack: rounded body and front pocket (its straps are painted on the shirt).
        void Backpack(Transform chest, Color32 bag, Color32 accent, float width, float height, float depth, bool local)
        {
            var c = ChestCenter; var s = ChestSize;
            var back = c.z - s.z * .5f - .045f;   // outside the loose shirt
            var centre = new Vector3(0, c.y - .03f, back - depth * .5f + .02f);
            Part(chest, "Backpack", PrimitiveType.Sphere, centre, new Vector3(width, height, depth), bag, local);
            Part(chest, "Backpack top", PrimitiveType.Capsule, centre + new Vector3(0, height * .36f, .01f), new Vector3(depth * .8f, width * .42f, depth * .8f), bag, local)
                .localEulerAngles = new Vector3(0, 0, 90);
            Part(chest, "Bag pocket", PrimitiveType.Sphere, centre + new Vector3(0, -height * .18f, -depth * .42f), new Vector3(width * .7f, height * .45f, depth * .45f), Shade(bag), local);
            Part(chest, "Bag patch", PrimitiveType.Cube, centre + new Vector3(0, -height * .12f, -depth * .64f), new Vector3(width * .3f, .04f, .006f), accent, local);
        }

        void BuildCrewOnBody(CrewRole role, bool local)
        {
            var palette = Outfit(role);
            Dress(palette, local, Shade(role switch { CrewRole.Technician => Tint(52, 48, 44), CrewRole.Carrier => Tint(60, 66, 52), _ => Tint(38, 43, 52) }));
            var head = Anchor(HumanBodyBones.Head, "Head anchor");
            var chest = Anchor(HumanBodyBones.UpperChest, "Chest anchor", HumanBodyBones.Chest);
            var hips = Anchor(HumanBodyBones.Hips, "Hips anchor");
            var hair = Tint(36, 31, 29);
            switch (role)
            {
                case CrewRole.Runner:
                    var accent = Tint(116, 221, 203);
                    if (head != null) { Face(head, hair, false, false, local); Cap(head, Tint(28, 84, 106), accent, local); }
                    if (chest != null) Backpack(chest, Tint(38, 43, 52), accent, .28f, .34f, .13f, local);
                    break;
                case CrewRole.Technician:
                    var orange = Tint(249, 183, 92);
                    if (head != null)
                    {
                        Face(head, hair, false, true, local);
                        var c = HeadCenter; var s = HeadSize;
                        Part(head, "Safety glasses", PrimitiveType.Cube, new Vector3(0, c.y + s.y * .07f, c.z + s.z * .5f + .006f), new Vector3(s.x * .92f, .04f, .012f), orange, local);
                        for (var side = -1; side <= 1; side += 2)
                            Part(head, "Glasses arm", PrimitiveType.Cube, new Vector3(side * s.x * .5f, c.y + s.y * .08f, c.z + s.z * .2f), new Vector3(.008f, .012f, s.z * .6f), Tint(40, 40, 44), local);
                    }
                    if (chest != null) Backpack(chest, Tint(52, 48, 44), orange, .26f, .3f, .12f, local);
                    if (hips != null)
                    {
                        Part(hips, "Tool pouch", PrimitiveType.Cube, new Vector3(.17f, -.02f, .02f), new Vector3(.06f, .13f, .11f), Tint(96, 70, 44), local);
                        Part(hips, "Wrench handle", PrimitiveType.Cube, new Vector3(.17f, .07f, .045f), new Vector3(.018f, .09f, .01f), Tint(170, 176, 182), local);
                    }
                    break;
                default: // Carrier
                    if (head != null)
                    {
                        Face(head, hair, false, false, local);
                        var c = HeadCenter; var s = HeadSize;
                        Part(head, "Beanie", PrimitiveType.Sphere, new Vector3(0, c.y + s.y * .2f, c.z - .005f), new Vector3(s.x * 1.1f, s.y * .7f, s.z * 1.08f), Tint(208, 175, 104), local);
                        Part(head, "Beanie cuff", PrimitiveType.Cylinder, new Vector3(0, c.y + s.y * .08f, c.z - .005f), new Vector3(s.x * 1.13f, .025f, s.z * 1.1f), Tint(176, 146, 84), local);
                    }
                    if (chest != null) Backpack(chest, Tint(60, 66, 52), Tint(208, 175, 104), .38f, .44f, .2f, local);
                    break;
            }
        }

        // Parking guard: light-blue shirt, navy trousers, peaked cap, open hi-vis vest, badge, radio, baton.
        void BuildGuardOnBody()
        {
            Dress(Outfit(CrewRole.Guard), false);
            var capNavy = Tint(31, 42, 64);
            var black = Tint(27, 28, 31);
            var brass = Tint(201, 164, 76);
            var box = PrimitiveType.Cube;
            var cylinder = PrimitiveType.Cylinder;
            var head = Anchor(HumanBodyBones.Head, "Head anchor");
            var chest = Anchor(HumanBodyBones.UpperChest, "Chest anchor", HumanBodyBones.Chest);
            var hips = Anchor(HumanBodyBones.Hips, "Hips anchor");
            if (head != null)
            {
                Face(head, Tint(36, 31, 29), false, false, false);
                var c = HeadCenter; var s = HeadSize;
                var top = c.y + s.y * .5f;
                Part(head, "Moustache", box, new Vector3(0, c.y - s.y * .17f, c.z + s.z * .5f - .004f), new Vector3(.07f, .014f, .016f), Tint(36, 31, 29), false);
                Part(head, "Cap band", cylinder, new Vector3(0, top - s.y * .22f, c.z), new Vector3(s.x * 1.08f, .026f, s.z * 1.04f), black, false);
                Part(head, "Cap crown", cylinder, new Vector3(0, top - s.y * .06f, c.z + .01f), new Vector3(s.x * 1.25f, .022f, s.z * 1.24f), capNavy, false);
                Part(head, "Cap bill", box, new Vector3(0, top - s.y * .3f, c.z + s.z * .58f), new Vector3(s.x * .9f, .01f, .085f), black, false).localEulerAngles = new Vector3(14, 0, 0);
                Part(head, "Cap badge", box, new Vector3(0, top - s.y * .16f, c.z + s.z * .53f), new Vector3(.034f, .028f, .008f), brass, false);
            }
            if (chest != null)
            {
                // The open hi-vis vest itself is cloth (CrewOutfit shader); badge and radio clip onto it.
                var c = ChestCenter; var s = ChestSize;
                var front = c.z + s.z * .5f + .055f;
                Part(chest, "Badge", PrimitiveType.Sphere, new Vector3(-s.x * .3f, c.y + s.y * .2f, front), new Vector3(.04f, .048f, .01f), brass, false);
                Part(chest, "Radio", PrimitiveType.Capsule, new Vector3(s.x * .3f, c.y + s.y * .2f, front + .012f), new Vector3(.046f, .045f, .026f), black, false);
                Part(chest, "Antenna", cylinder, new Vector3(s.x * .33f, c.y + s.y * .2f + .07f, front + .012f), new Vector3(.01f, .03f, .01f), black, false);
            }
            if (hips != null)
            {
                Part(hips, "Baton", PrimitiveType.Capsule, new Vector3(-.17f, -.05f, .03f), new Vector3(.034f, .12f, .034f), black, false);
                Part(hips, "Holster pouch", box, new Vector3(.17f, -.01f, .02f), new Vector3(.05f, .09f, .08f), black, false);
            }
        }

        static readonly Color32[] StudentAlts = { Tint(240, 240, 236), Tint(30, 30, 34), Tint(150, 90, 190), Tint(232, 190, 60), Tint(200, 60, 60), Tint(60, 140, 200) };
        static readonly Color32[] StudentDenims = { Tint(48, 66, 102), Tint(70, 92, 128), Tint(34, 38, 48) };

        // Casual campus clothes: tee / long sleeve / tank, plain, striped or printed, jeans or chinos,
        // sneakers with light soles; maybe a backpack, maybe a helmet in hand. Seeded, so every client agrees.
        void BuildStudentOnBody(int look)
        {
            var random = new System.Random(look * 7919 + 13);
            Color32 Pick(Color32[] palette) => palette[random.Next(palette.Length)];
            var shirt = Pick(StudentShirts);
            var alt = Pick(StudentAlts);
            if (Mathf.Abs(((Color)alt).grayscale - ((Color)shirt).grayscale) < .18f) alt = ((Color)shirt).grayscale > .5f ? Tint(30, 30, 34) : Tint(240, 240, 236);
            var denim = random.Next(5) < 3;
            var trousers = denim ? Pick(StudentDenims) : Pick(StudentTrousers);
            var skin = Pick(StudentSkins);
            var bag = Pick(StudentBags);
            var hair = random.Next(4) == 0 ? Tint(84, 56, 40) : Tint(30, 27, 26);
            var shoe = random.Next(3) == 0 ? Tint(240, 240, 236) : Pick(new[] { Tint(40, 42, 48), Tint(150, 90, 190), Tint(60, 64, 72), Tint(196, 62, 54) });
            var sleeve = random.Next(10) switch { < 2 => 0, < 8 => 1, _ => 2 };
            var pattern = random.Next(3);
            var longHair = random.Next(2) == 0;
            var carriesHelmet = random.Next(3) > 0;
            var backpack = random.Next(3) > 0;
            Dress(new CrewOutfit.Palette
            {
                shirt = (Color)shirt, shirtAlt = (Color)alt, trousers = (Color)trousers, skin = (Color)skin, shoes = (Color)shoe,
                sole = (Color)Tint(236, 236, 230), belt = (Color)Shade(trousers), vest = Color.clear,
                style = new Vector4(sleeve, pattern, denim ? 1 : 0, 0)
            }, false, backpack ? Shade(bag) : (Color32?)null);

            var head = Anchor(HumanBodyBones.Head, "Head anchor");
            var chest = Anchor(HumanBodyBones.UpperChest, "Chest anchor", HumanBodyBones.Chest);
            var hand = Anchor(HumanBodyBones.LeftHand, "Hand anchor");
            if (head != null)
            {
                Face(head, hair, longHair, true, false);
                if (!longHair && random.Next(3) == 0) Cap(head, Pick(StudentAlts), Pick(StudentAlts), false);
            }
            if (chest != null && backpack) Backpack(chest, bag, Shade(bag), .27f, .32f, .13f, false);
            if (carriesHelmet && hand != null)
            {
                var helmet = Pick(StudentHelmets);
                Part(hand, "Carried helmet", PrimitiveType.Sphere, new Vector3(-.03f, -.13f, .02f), new Vector3(.24f, .21f, .27f), helmet, false);
                Part(hand, "Carried visor", PrimitiveType.Sphere, new Vector3(-.03f, -.15f, .13f), new Vector3(.18f, .08f, .06f), Tint(40, 54, 70), false);
            }
        }

        // A child of the bone that starts aligned with the character, so accessory offsets read as
        // right/up/forward regardless of how the bone's own axes point. Dispose removes it.
        Transform Anchor(HumanBodyBones bone, string name, HumanBodyBones fallback = HumanBodyBones.LastBone)
        {
            var transform = body.GetBoneTransform(bone);
            if (transform == null && fallback != HumanBodyBones.LastBone) transform = body.GetBoneTransform(fallback);
            if (transform == null) return null;
            var anchor = new GameObject(name).transform;
            anchor.SetPositionAndRotation(transform.position, owner.rotation);
            anchor.SetParent(transform, true);
            anchors.Add(anchor);
            return anchor;
        }

        static Material OutfitMaterial(Color color) => OutfitMaterial((Color32)color);

        static Material OutfitMaterial(Color32 color)
        {
            if (!materials.TryGetValue(color, out var material) || material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Crew outfit", color = color, enableInstancing = true };
                material.SetFloat("_Smoothness", .16f);
                materials[color] = material;
            }
            return material;
        }
    }
}
