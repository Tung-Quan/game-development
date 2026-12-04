using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Quân. GuardAI bridge: capture, suspicious-action and danger-zone queries, sight and sound (GDD 1.2 D).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        public void Capture(ulong actor) => TryGuardCapture(actor, null);

        internal bool TryGuardCapture(ulong actor, CampusGuard captor)
        {
            var player = Player(actor);
            if (player == null || Model == null || Model.IsQueueProtected(actor) || !Model.Capture(actor, Now, config.captureHoldSeconds)) return false;
            CancelActorActions(actor);
            foreach (var pair in steals.Where(p => p.Value.victim == actor).Select(p => p.Key).ToArray()) EndSteal(pair);
            player.Stamina.Value = 0; player.SprintLocked.Value = true; player.SetServerSprint(false);
            player.MoveToGuardRoom(guardRoomPoint != null ? guardRoomPoint.position : HustlePlayer.SpawnPoint(actor), Now + config.captureHoldSeconds);
            Feedback(actor, "Caught! Chú giữ đồ trong túi rồi. Chờ bốn giây sẽ được thả ra.");
            foreach (var guard in GetGuards())
                if (guard != null && guard != captor) guard.CaptureFinished(actor);
            Publish();
            return true;
        }

        public bool IsSuspiciousAction(ulong actor) => interactions.ContainsKey(actor) || steals.ContainsKey(actor);

        public bool IsQueueProtected(ulong actor) => Model != null && Model.IsQueueProtected(actor);
        public bool IsInDangerZone(Vector3 position, Transform forwardTransform)
        {
            foreach (var guard in FindObjectsByType<CampusGuard>())
            {
                var delta = position - guard.Eye;
                if (delta.sqrMagnitude <= config.dangerZoneRange * config.dangerZoneRange &&
                    CanSeeInFov(guard.transform, guard.Eye, position, config.guardViewRange, config.guardFov, forwardTransform)) return true;
            }
            return false;
        }

        public bool CanSeeInFov(Transform observer, Vector3 eye, Vector3 target, float range, float angle, Transform targetTransform = null)
        {
            var delta = target - eye;
            return delta.sqrMagnitude <= range * range && Vector3.Dot(observer.forward, delta.normalized) >= Mathf.Cos(angle * Mathf.Deg2Rad * .5f) &&
                   HasLine(eye, target, observer, targetTransform);
        }

        CampusGuard[] GetGuards()
        {
            GetPatrolNetwork();
            return GuardsForPatrol;
        }

        void PrepareGuardsForRound()
        {
            foreach (var guard in GetGuards())
                if (guard != null) guard.PrepareRound(this);
        }

        public void EmitSound(Vector3 position, float range, bool loud, WorldSound sound)
        {
            if (!IsServer) return;
            if (sound == WorldSound.BikeAlarm) DispatchNearestGuard(CampusGuard.NoTarget, position);
            foreach (var guard in GetGuards())
                if (guard != null) guard.Hear(position, range, loud);
            WorldSoundRpc(sound, position);
        }

        // The nearest guard that is free to respond (not chasing, warning or capturing) heads to the spot.
        internal CampusGuard DispatchNearestGuard(ulong actor, Vector3 position)
        {
            CampusGuard best = null;
            var bestDistance = config.alarmResponseRange * config.alarmResponseRange;
            foreach (var guard in GetGuards())
            {
                if (guard == null || !guard.IsSpawned || !guard.CanRespond) continue;
                var delta = guard.transform.position - position;
                var distance = delta.x * delta.x + delta.z * delta.z;
                if (distance > bestDistance) continue;
                best = guard; bestDistance = distance;
            }
            if (best != null) best.Dispatch(this, actor, position);
            return best;
        }
    }
}
