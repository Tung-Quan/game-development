using System;
using System.Collections.Generic;
using HelmetHustle.Domain;
using UnityEngine;

namespace HelmetHustle
{
    public struct TrunkState { public int id; public bool open, available; public Vector3 position; }

    public readonly struct AudioCue
    {
        public readonly string id; public readonly Vector3? position;   // null = 2D
        public AudioCue(string id, Vector3? position = null) { this.id = id; this.position = position; }
    }

    public sealed class AudioCueState
    {
        public RoundPhase phase;
        public double now, deadline, playingSince;     // playingSince = Now when Phase last became Playing
        // HustleMatch.LocalState
        public int cash, lockpicks, wrenches, queuePosition;
        public int[] items = Array.Empty<int>(), deposited = Array.Empty<int>();   // item ids
        // HustlePlayer.Local network variables
        public bool sprintLocked;
        public double stunnedUntil, respawnAt;
        // HustleMatch.LocalInteracting / LocalStealing / LocalInteractionStart / LocalInteractionDuration
        public bool interacting, stealing;
        public double actionStart, actionDuration;
        public InteractionKind holdTarget = InteractionKind.Item;   // Trunk, Raincoat or Mirror; Item = unknown
        public bool holdTargetOpen;                                  // the held trunk was already open
        public TrunkState[] trunks = Array.Empty<TrunkState>();
    }

    // Maps two consecutive client-state snapshots to sound ids, so every cue can be unit-tested
    // without a scene. AudioCues feeds it real state each frame.
    public static class AudioCueRules
    {
        public const double SettleSeconds = .5, HoldRepeatSeconds = 1.2, EarlyReleaseSlack = .15;
        public const int CountdownFrom = 10, BeepFrom = 3;

        public static void Diff(AudioCueState prev, AudioCueState next, List<AudioCue> cues)
        {
            if (prev == null || next == null || cues == null) return;

            // A phase transition drowns every other cue; only the round markers play.
            if (prev.phase != next.phase)
            {
                if (next.phase == RoundPhase.Playing) cues.Add(new AudioCue(SoundIds.RoundStart));
                else if (prev.phase == RoundPhase.Playing && next.phase == RoundPhase.Results) cues.Add(new AudioCue(SoundIds.RoundEnd));
                return;
            }
            if (prev.phase != RoundPhase.Playing) return;

            var secondPrev = (int)Math.Ceiling(prev.deadline - prev.now);
            var secondNext = (int)Math.Ceiling(next.deadline - next.now);
            if (secondNext != secondPrev && secondNext >= 1 && secondNext <= CountdownFrom)
                cues.Add(new AudioCue(secondNext <= BeepFrom ? SoundIds.CountdownBeep : SoundIds.CountdownTick));

            var prevTrunks = prev.trunks ?? Array.Empty<TrunkState>();
            foreach (var trunk in next.trunks ?? Array.Empty<TrunkState>())
            {
                var index = Array.FindIndex(prevTrunks, t => t.id == trunk.id);
                if (index < 0) continue;
                var before = prevTrunks[index];
                if (!before.open && trunk.open) cues.Add(new AudioCue(SoundIds.TrunkOpen, trunk.position));
                else if (before.open && trunk.open && before.available && !trunk.available)
                    cues.Add(new AudioCue(SoundIds.TrunkClose, trunk.position));
            }

            // The round-start reset of cash, tools, items and deposits must not sound like purchases or thefts.
            if (next.now - next.playingSince < SettleSeconds) return;

            var captured = prev.respawnAt <= 0 && next.respawnAt > 0;
            if (captured) cues.Add(new AudioCue(SoundIds.CaptureWhistle));
            else if (prev.respawnAt > 0 && next.respawnAt <= 0) cues.Add(new AudioCue(SoundIds.GuardRoomDoor));

            if (next.lockpicks + next.wrenches > prev.lockpicks + prev.wrenches && next.cash < prev.cash)
                cues.Add(new AudioCue(SoundIds.ShopPurchase));
            if (prev.queuePosition == 0 && next.queuePosition > 0) cues.Add(new AudioCue(SoundIds.QueueJoined));

            var prevDeposited = prev.deposited ?? Array.Empty<int>();
            var nextDeposited = next.deposited ?? Array.Empty<int>();
            if (nextDeposited.Length > prevDeposited.Length) cues.Add(new AudioCue(SoundIds.DepositSuccess));
            else if (nextDeposited.Length == prevDeposited.Length && !new HashSet<int>(prevDeposited).SetEquals(nextDeposited))
                cues.Add(new AudioCue(SoundIds.DepositReplace));

            var held = new HashSet<int>(next.items ?? Array.Empty<int>());
            held.UnionWith(nextDeposited);
            var lost = false;
            foreach (var item in prev.items ?? Array.Empty<int>()) if (!held.Contains(item)) { lost = true; break; }
            if (lost && next.stunnedUntil == prev.stunnedUntil && next.respawnAt == prev.respawnAt)
                cues.Add(new AudioCue(SoundIds.TheftLoss));

            if (!prev.sprintLocked && next.sprintLocked && !captured) cues.Add(new AudioCue(SoundIds.HeavyBreathing));

            if (!prev.interacting && next.interacting)
            {
                var id = HoldCue(next.holdTarget, next.holdTargetOpen, next.stealing);
                if (id != null) cues.Add(new AudioCue(id));
            }
            else if (prev.interacting && next.interacting && !next.stealing && prev.actionStart == next.actionStart
                && Math.Floor((next.now - next.actionStart) / HoldRepeatSeconds) > Math.Floor((prev.now - prev.actionStart) / HoldRepeatSeconds))
            {
                var id = HoldCue(next.holdTarget, next.holdTargetOpen, false);
                if (id != null) cues.Add(new AudioCue(id));
            }

            if (prev.interacting && !next.interacting && !captured
                && next.now < prev.actionStart + prev.actionDuration - EarlyReleaseSlack)
                cues.Add(new AudioCue(SoundIds.InteractionCancelled));
        }

        public static string HoldCue(InteractionKind target, bool open, bool stealing)
        {
            if (stealing) return SoundIds.ClothRustle;
            switch (target)
            {
                case InteractionKind.Trunk: return open ? SoundIds.ClothRustle : SoundIds.LockpickClick;
                case InteractionKind.Mirror: return SoundIds.WrenchRatchet;
                case InteractionKind.Raincoat: return SoundIds.ClothRustle;
                default: return null;
            }
        }
    }
}
