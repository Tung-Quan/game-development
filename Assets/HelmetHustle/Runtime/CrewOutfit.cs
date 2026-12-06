using UnityEngine;

namespace HelmetHustle
{
    // Presentation only. Dresses a humanoid body with the CrewOutfit shader: one shared material,
    // colours and the current bone positions passed per renderer and per submesh (body, arms, legs)
    // after the animation and foot IK have run, so collar, cuffs, belt and shoes follow the pose.
    internal sealed class CrewOutfit : MonoBehaviour
    {
        internal struct Palette
        {
            public Color shirt, trousers, skin, shoes, belt;
            public Color shirtAlt, vest, sole;
            public Color strap;   // alpha 1 when wearing a backpack: straps are painted on the shirt
            // x sleeve (0 long, 1 short, 2 tank), y pattern (0 plain, 1 stripes, 2 chest print), z denim (1), w hi-vis vest (1)
            public Vector4 style;
        }

        static readonly int ShirtId = Shader.PropertyToID("_Shirt"), TrousersId = Shader.PropertyToID("_Trousers"),
            SkinId = Shader.PropertyToID("_Skin"), ShoesId = Shader.PropertyToID("_Shoes"), BeltId = Shader.PropertyToID("_Belt"),
            SlotId = Shader.PropertyToID("_Slot"), NeckId = Shader.PropertyToID("_Neck"), HipsId = Shader.PropertyToID("_Hips"),
            HandLId = Shader.PropertyToID("_HandL"), HandRId = Shader.PropertyToID("_HandR"),
            ElbowLId = Shader.PropertyToID("_ElbowL"), ElbowRId = Shader.PropertyToID("_ElbowR"),
            FootLId = Shader.PropertyToID("_FootL"), FootRId = Shader.PropertyToID("_FootR"),
            KneeLId = Shader.PropertyToID("_KneeL"), KneeRId = Shader.PropertyToID("_KneeR"),
            ShirtAltId = Shader.PropertyToID("_ShirtAlt"), VestId = Shader.PropertyToID("_Vest"), SoleId = Shader.PropertyToID("_Sole"),
            StyleId = Shader.PropertyToID("_Style"), ChestId = Shader.PropertyToID("_Chest"),
            ChestRightId = Shader.PropertyToID("_ChestRight"), ChestForwardId = Shader.PropertyToID("_ChestForward"),
            ShoulderLId = Shader.PropertyToID("_ShoulderL"), ShoulderRId = Shader.PropertyToID("_ShoulderR"),
            HipLId = Shader.PropertyToID("_HipL"), HipRId = Shader.PropertyToID("_HipR"), StrapId = Shader.PropertyToID("_Strap");

        static Material shared;
        static bool looked;

        Palette palette;
        SkinnedMeshRenderer[] renderers;
        Transform neck, hips, handL, handR, elbowL, elbowR, footL, footR, kneeL, kneeR, shoulderL, shoulderR, hipL, hipR, chest;
        Vector3 chestRight, chestForward;   // the character's right/forward in the chest bone's own space
        MaterialPropertyBlock block;

        // The outfit material, or null when the shader is missing (callers fall back to plain colours).
        internal static Material Material
        {
            get
            {
                if (looked) return shared;
                looked = true;
                shared = Resources.Load<Material>("CrewOutfit");
                if (shared != null && (shared.shader == null || !shared.shader.isSupported)) shared = null;
                return shared;
            }
        }

        internal void Dress(Animator body, SkinnedMeshRenderer[] skinned, Palette colours)
        {
            palette = colours;
            renderers = skinned;
            block ??= new MaterialPropertyBlock();
            neck = body.GetBoneTransform(HumanBodyBones.Neck) ?? body.GetBoneTransform(HumanBodyBones.Head);
            hips = body.GetBoneTransform(HumanBodyBones.Hips);
            handL = body.GetBoneTransform(HumanBodyBones.LeftHand);
            handR = body.GetBoneTransform(HumanBodyBones.RightHand);
            elbowL = body.GetBoneTransform(HumanBodyBones.LeftLowerArm);
            elbowR = body.GetBoneTransform(HumanBodyBones.RightLowerArm);
            footL = body.GetBoneTransform(HumanBodyBones.LeftFoot);
            footR = body.GetBoneTransform(HumanBodyBones.RightFoot);
            kneeL = body.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            kneeR = body.GetBoneTransform(HumanBodyBones.RightLowerLeg);
            shoulderL = body.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            shoulderR = body.GetBoneTransform(HumanBodyBones.RightUpperArm);
            hipL = body.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
            hipR = body.GetBoneTransform(HumanBodyBones.RightUpperLeg);
            chest = body.GetBoneTransform(HumanBodyBones.UpperChest) ?? body.GetBoneTransform(HumanBodyBones.Chest) ?? hips;
            if (chest != null)
            {
                chestRight = Quaternion.Inverse(chest.rotation) * body.transform.right;
                chestForward = Quaternion.Inverse(chest.rotation) * body.transform.forward;
            }
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                var slots = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (var i = 0; i < slots.Length; i++) slots[i] = Material;
                renderer.sharedMaterials = slots;
            }
            Push();
        }

        void LateUpdate() => Push();

        void OnDisable()
        {
            if (renderers == null) return;
            foreach (var renderer in renderers)
                if (renderer != null) renderer.SetPropertyBlock(null);
        }

        void Push()
        {
            if (renderers == null || neck == null || hips == null || chest == null) return;
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                var count = renderer.sharedMaterials.Length;
                for (var slot = 0; slot < count; slot++)
                {
                    block.Clear();
                    block.SetColor(ShirtId, palette.shirt);
                    block.SetColor(TrousersId, palette.trousers);
                    block.SetColor(SkinId, palette.skin);
                    block.SetColor(ShoesId, palette.shoes);
                    block.SetColor(BeltId, palette.belt);
                    block.SetColor(ShirtAltId, palette.shirtAlt);
                    block.SetColor(VestId, palette.vest);
                    block.SetColor(SoleId, palette.sole);
                    block.SetColor(StrapId, palette.strap);
                    block.SetVector(StyleId, palette.style);
                    block.SetVector(ChestId, chest.position);
                    block.SetVector(ChestRightId, chest.rotation * chestRight);
                    block.SetVector(ChestForwardId, chest.rotation * chestForward);
                    Set(ShoulderLId, shoulderL); Set(ShoulderRId, shoulderR); Set(HipLId, hipL); Set(HipRId, hipR);
                    // Three submeshes in the mannequin: body, arms, legs. A single-part mesh paints as body.
                    block.SetFloat(SlotId, count == 3 ? slot : 0);
                    block.SetVector(NeckId, neck.position);
                    block.SetVector(HipsId, hips.position);
                    Set(HandLId, handL); Set(HandRId, handR); Set(ElbowLId, elbowL); Set(ElbowRId, elbowR);
                    Set(FootLId, footL); Set(FootRId, footR); Set(KneeLId, kneeL); Set(KneeRId, kneeR);
                    renderer.SetPropertyBlock(block, slot);
                }
            }
        }

        void Set(int id, Transform bone)
        {
            if (bone != null) block.SetVector(id, bone.position);
        }
    }
}
