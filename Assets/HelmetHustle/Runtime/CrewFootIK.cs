using UnityEngine;

namespace HelmetHustle
{
    // Presentation only: plants the humanoid's feet on the ground under them (kerbs, steps, slopes)
    // and lowers the hips when one foot stands lower. The CharacterController still owns position;
    // this only bends the legs of the animated pose. Runs on every client for every visible body.
    [RequireComponent(typeof(Animator))]
    internal sealed class CrewFootIK : MonoBehaviour
    {
        const float RayAbove = .5f;      // start the probe this far above the animated foot
        const float RayBelow = .9f;      // and look this far below it
        const float MaxHipDrop = .35f;
        const float HipSmoothing = 12f;

        public Transform ignore;         // the player's own colliders are never ground
        // Guard gestures layered over the walk: pointTarget 1 = point ahead with the right hand (warning),
        // grabTarget 1 = both hands reach forward (capture). Eased in and out here.
        public float pointTarget, grabTarget;
        // crouchTarget 1 = bend the knees and lower the hips (a student checking a bike).
        public float crouchTarget;
        float point, grab, crouch;

        static readonly RaycastHit[] hits = new RaycastHit[8];
        Animator animator;
        float hipOffset;

        void Awake() => animator = GetComponent<Animator>();

        void OnDisable() { hipOffset = 0f; point = grab = crouch = 0f; }

        void OnAnimatorIK(int layer)
        {
            if (animator == null || !animator.isHuman) return;
            var rootY = transform.position.y;
            var left = Probe(AvatarIKGoal.LeftFoot, rootY, out var leftPos, out var leftRot, out var leftDrop);
            var right = Probe(AvatarIKGoal.RightFoot, rootY, out var rightPos, out var rightRot, out var rightDrop);

            // The hips follow the lower foot so the other leg can bend instead of over-stretching.
            var drop = Mathf.Min(left ? leftDrop : 0f, right ? rightDrop : 0f);
            hipOffset = Mathf.Lerp(hipOffset, Mathf.Max(-MaxHipDrop, Mathf.Min(0f, drop)), 1f - Mathf.Exp(-HipSmoothing * Time.deltaTime));
            crouch = Mathf.Lerp(crouch, crouchTarget, 1f - Mathf.Exp(-6f * Time.deltaTime));
            animator.bodyPosition += Vector3.up * (hipOffset - .28f * crouch) + transform.forward * (.06f * crouch);

            Apply(AvatarIKGoal.LeftFoot, left, leftPos, leftRot);
            Apply(AvatarIKGoal.RightFoot, right, rightPos, rightRot);
            Gesture();
        }

        void Gesture()
        {
            var ease = 1f - Mathf.Exp(-8f * Time.deltaTime);
            point = Mathf.Lerp(point, pointTarget, ease);
            grab = Mathf.Lerp(grab, grabTarget, ease);
            var t = transform;
            var chest = animator.bodyPosition + Vector3.up * (.3f - .12f * crouch);
            var right = point > grab
                ? chest + t.forward * .62f + t.right * .22f + Vector3.up * .12f
                : chest + t.forward * .5f + t.right * .17f - Vector3.up * .08f;
            var left = chest + t.forward * .5f - t.right * .17f - Vector3.up * .08f;
            Reach(AvatarIKGoal.RightHand, right, Mathf.Max(point, grab));
            Reach(AvatarIKGoal.LeftHand, left, grab);
        }

        // The copied guard body plays the player's walk/run clips, which fire these events. The player
        // gets them from CoreAnimator; on a guard they are accepted and ignored (no footstep sounds yet).
        public void OnFootstepWalk(AnimationEvent _) { }
        public void OnFootstepRun(AnimationEvent _) { }
        public void OnLand(AnimationEvent _) { }

        void Reach(AvatarIKGoal goal, Vector3 position, float weight)
        {
            animator.SetIKPositionWeight(goal, weight);
            if (weight > .001f) animator.SetIKPosition(goal, position);
        }

        bool Probe(AvatarIKGoal goal, float rootY, out Vector3 position, out Quaternion rotation, out float drop)
        {
            position = animator.GetIKPosition(goal);
            rotation = animator.GetIKRotation(goal);
            drop = 0f;
            // Height the animation lifts this ankle above the character's feet (keeps the stride).
            var lift = position.y - rootY;
            var origin = position + Vector3.up * RayAbove;
            var count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, RayAbove + RayBelow, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            var best = -1; var bestDistance = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                if (ignore != null && hits[i].collider.transform.IsChildOf(ignore)) continue;
                if (hits[i].distance < bestDistance) { bestDistance = hits[i].distance; best = i; }
            }
            if (best < 0) return false;
            var hit = hits[best];
            position = new Vector3(position.x, hit.point.y + lift, position.z);
            rotation = Quaternion.FromToRotation(Vector3.up, hit.normal) * rotation;
            drop = hit.point.y - rootY;
            return true;
        }

        void Apply(AvatarIKGoal goal, bool grounded, Vector3 position, Quaternion rotation)
        {
            var weight = grounded ? 1f : 0f;
            animator.SetIKPositionWeight(goal, weight);
            animator.SetIKRotationWeight(goal, weight);
            if (!grounded) return;
            animator.SetIKPosition(goal, position);
            animator.SetIKRotation(goal, rotation);
        }
    }
}
