using System;
using System.Linq;
using UnityEngine;

namespace HelmetHustle
{
    // Plays footstep sounds from the transform delta, so remote players' steps work the same as the local
    // player's. The local player hears them 2D; everyone else is heard in 3D at their position.
    public sealed class FootstepAudio : MonoBehaviour
    {
        [Min(.1f)] public float walkInterval = .5f;
        [Min(.1f)] public float sprintInterval = .32f;
        [Min(0)] public float minSpeed = .8f;        // m/s, below this no steps
        [Min(1)] public float teleportSpeed = 20f;   // m/s, above this the frame is a teleport, not a step

        public static float StepInterval(bool sprinting, float walk, float sprint) => sprinting ? sprint : walk;
        public static string StepSound(int weather, bool wetGround) => weather == 1 && wetGround ? SoundIds.FootstepWet : SoundIds.FootstepDry;

        HustlePlayer player;
        Vector3 lastPosition;
        float accumulator;
        CampusSlipperyArea[] slippery = Array.Empty<CampusSlipperyArea>();

        void Awake()
        {
            player = GetComponent<HustlePlayer>();
            lastPosition = transform.position;
        }

        void Update()
        {
            var position = transform.position;
            if (player == null || !player.IsSpawned || Time.deltaTime <= 0) { lastPosition = position; accumulator = 0; return; }
            var delta = position - lastPosition;
            delta.y = 0;
            var speed = delta.magnitude / Time.deltaTime;
            lastPosition = position;
            if (speed < minSpeed || speed > teleportSpeed) { accumulator = 0; return; }
            accumulator += Time.deltaTime;
            var interval = StepInterval(player.ServerSprinting.Value, walkInterval, sprintInterval);
            if (accumulator < interval) return;
            accumulator -= interval;
            var id = StepSound(HustleMatch.Instance != null ? HustleMatch.Instance.Weather.Value : 0, OnWetGround(position));
            if (player.IsOwner) AudioManager.Play(id);
            else AudioManager.Play(id, position);
        }

        bool OnWetGround(Vector3 position)
        {
            if (slippery.Length == 0 || slippery.Any(s => s == null))
                slippery = FindObjectsByType<CampusSlipperyArea>();
            return slippery.Any(s => s != null && s.Contains(position));
        }
    }
}
