using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using UnityEngine;

namespace HelmetHustle
{
    // Turns client-visible state into sound cues each frame via AudioCueRules.Diff. Everything is computed
    // locally, so remote events (other players' trunks, alarms already wired elsewhere) need no new RPCs.
    public sealed class AudioCues : MonoBehaviour
    {
        public static AudioCues Instance { get; private set; }

        const float HoldTargetRange = 4f;

        AudioCueState prev;
        HustleMatch match;
        double playingSince;
        InteractionKind holdTarget = InteractionKind.Item;
        bool holdTargetOpen;
        CampusInteractable[] trunks = Array.Empty<CampusInteractable>();
        // The snapshot alternates between two buffers: prev and next must not share storage.
        readonly TrunkState[][] trunkSnapshots = { Array.Empty<TrunkState>(), Array.Empty<TrunkState>() };
        int trunkParity;
        readonly List<AudioCue> cues = new List<AudioCue>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance == null && FindAnyObjectByType<AudioCues>() == null) new GameObject("Audio Cues").AddComponent<AudioCues>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        void Update()
        {
            var current = HustleMatch.Instance;
            var player = HustlePlayer.Local;
            if (current == null || !current.IsSpawned || player == null) { prev = null; match = null; return; }
            if (current != match)
            {
                match = current;
                prev = null;
                trunks = Array.Empty<CampusInteractable>();
            }

            if (current.LocalInteracting && (prev == null || !prev.interacting) && !current.LocalStealing)
                CaptureHoldTarget(player);
            if (!current.LocalInteracting) holdTarget = InteractionKind.Item;

            if (trunks.Length == 0 || trunks.Any(t => t == null)) RefreshTrunks();
            var next = Capture(current, player);
            if (next.phase == RoundPhase.Playing && (prev == null || prev.phase != RoundPhase.Playing))
                next.playingSince = playingSince = current.Now;

            cues.Clear();
            AudioCueRules.Diff(prev, next, cues);
            foreach (var cue in cues)
            {
                if (cue.position.HasValue) AudioManager.Play(cue.id, cue.position.Value);
                else AudioManager.Play(cue.id);
            }
            prev = next;
        }

        AudioCueState Capture(HustleMatch current, HustlePlayer player)
        {
            var state = current.LocalState;
            var items = state?.items ?? Array.Empty<LootEntry>();
            var deposited = state?.deposited ?? Array.Empty<LootEntry>();
            var snapshot = trunkSnapshots[trunkParity ^= 1];
            if (snapshot.Length != trunks.Length) trunkSnapshots[trunkParity] = snapshot = new TrunkState[trunks.Length];
            for (var i = 0; i < trunks.Length; i++)
            {
                snapshot[i].id = trunks[i].id;
                snapshot[i].open = trunks[i].IsOpen;
                snapshot[i].available = trunks[i].Available;
                snapshot[i].position = trunks[i].transform.position;
            }
            return new AudioCueState
            {
                phase = current.Phase.Value,
                now = current.Now,
                deadline = current.Deadline.Value,
                playingSince = playingSince,
                cash = state?.cash ?? 0,
                lockpicks = state?.lockpicks ?? 0,
                wrenches = state?.wrenches ?? 0,
                queuePosition = state?.queuePosition ?? 0,
                items = items.Select(i => i.id).ToArray(),
                deposited = deposited.Select(i => i.id).ToArray(),
                sprintLocked = player.SprintLocked.Value,
                stunnedUntil = player.StunnedUntil.Value,
                respawnAt = player.RespawnAt.Value,
                interacting = current.LocalInteracting,
                stealing = current.LocalStealing,
                actionStart = current.LocalInteractionStart,
                actionDuration = current.LocalInteractionDuration,
                holdTarget = holdTarget,
                holdTargetOpen = holdTargetOpen,
                trunks = snapshot,
            };
        }

        void CaptureHoldTarget(HustlePlayer player)
        {
            holdTarget = InteractionKind.Item;
            holdTargetOpen = false;
            CampusInteractable best = null;
            var bestDistance = HoldTargetRange * HoldTargetRange;
            foreach (var station in FindObjectsByType<CampusInteractable>())
            {
                if (station == null || (station.interaction != InteractionKind.Trunk && station.interaction != InteractionKind.Raincoat
                    && station.interaction != InteractionKind.Mirror)) continue;
                var delta = station.transform.position - player.transform.position; delta.y = 0;
                if (delta.sqrMagnitude >= bestDistance) continue;
                bestDistance = delta.sqrMagnitude; best = station;
            }
            if (best == null) return;
            holdTarget = best.interaction;
            holdTargetOpen = best.IsOpen;
        }

        void RefreshTrunks()
        {
            trunks = FindObjectsByType<CampusInteractable>().Where(s => s != null && s.interaction == InteractionKind.Trunk).ToArray();
        }
    }
}
