using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;
using UnityEngine;

namespace HelmetHustle.Tests
{
    // One case per AudioCueRules row: two snapshots in, a cue list out. The states here are plain data,
    // so every rule is checked without a scene or a network session.
    public class AudioCueRulesTests
    {
        readonly List<AudioCue> cues = new List<AudioCue>();

        static AudioCueState Playing(double now = 100) => new AudioCueState
        {
            phase = RoundPhase.Playing, now = now, deadline = now + 60, playingSince = now - 10,
            items = new[] { 1, 2 }, deposited = new[] { 9 },
        };

        List<AudioCue> Diff(AudioCueState prev, AudioCueState next)
        {
            cues.Clear();
            AudioCueRules.Diff(prev, next, cues);
            return new List<AudioCue>(cues);
        }

        static string[] Ids(IEnumerable<AudioCue> list) => list.Select(c => c.id).ToArray();

        [Test] public void RoundStartPlaysFromWaitingAndFromResults()
        {
            foreach (var from in new[] { RoundPhase.Waiting, RoundPhase.Results })
            {
                var prev = Playing(); prev.phase = from;
                var next = Playing(); next.phase = RoundPhase.Playing;
                Assert.That(Ids(Diff(prev, next)), Is.EqualTo(new[] { SoundIds.RoundStart }), from + " -> Playing");
            }
        }

        [Test] public void RoundEndPlaysWhenPlayingBecomesResults()
        {
            var next = Playing(); next.phase = RoundPhase.Results;
            Assert.That(Ids(Diff(Playing(), next)), Is.EqualTo(new[] { SoundIds.RoundEnd }));
        }

        [Test] public void PhaseChangeEmitsOnlyTheRoundCue()
        {
            var prev = Playing(); prev.phase = RoundPhase.Results; prev.cash = 100; prev.items = new[] { 5 };
            var next = Playing(101); next.phase = RoundPhase.Playing; // cash reset, item gone: still only round_start
            Assert.That(Ids(Diff(prev, next)), Is.EqualTo(new[] { SoundIds.RoundStart }));
            var stillWaiting = Playing(102); stillWaiting.phase = RoundPhase.Waiting;
            var waiting = Playing(103); waiting.phase = RoundPhase.Waiting;
            Assert.That(Diff(waiting, stillWaiting), Is.Empty);
        }

        [Test] public void CountdownWalksTicksThenBeeps()
        {
            var emitted = new List<string>();
            AudioCueState prev = null;
            for (var now = 100.0; now <= 112.0001; now += .1)
            {
                var next = Playing(now); next.deadline = 112;
                if (prev != null) emitted.AddRange(Ids(Diff(prev, next)));
                prev = next;
            }
            var expected = Enumerable.Repeat(SoundIds.CountdownTick, 7)
                .Concat(Enumerable.Repeat(SoundIds.CountdownBeep, 3)).ToArray();
            Assert.That(emitted, Is.EqualTo(expected));
        }

        [Test] public void TrunkOpenAndCloseCarryTheTrunkPosition()
        {
            var at = new Vector3(3, 0, -5);
            var before = new TrunkState { id = 4, open = false, available = true, position = at };
            var opened = new TrunkState { id = 4, open = true, available = true, position = at };
            var emptied = new TrunkState { id = 4, open = true, available = false, position = at };
            var prev = Playing(); prev.trunks = new[] { before };
            var next = Playing(101); next.trunks = new[] { opened };
            var open = Diff(prev, next);
            Assert.That(Ids(open), Is.EqualTo(new[] { SoundIds.TrunkOpen }));
            Assert.That(open[0].position, Is.EqualTo((Vector3?)at));
            var close = Diff(next, Copy(next, t => t.trunks = new[] { emptied }));
            Assert.That(Ids(close), Is.EqualTo(new[] { SoundIds.TrunkClose }));
            Assert.That(close[0].position, Is.EqualTo((Vector3?)at));
        }

        [Test] public void TrunkClosingIsSilent()
        {
            var prev = Playing(); prev.trunks = new[] { new TrunkState { id = 4, open = true, available = false } };
            var next = Playing(101); next.trunks = new[] { new TrunkState { id = 4, open = false, available = false } };
            Assert.That(Diff(prev, next), Is.Empty);
        }

        [Test] public void SettleWindowSuppressesShopTheftAndDepositCues()
        {
            var prev = Playing(); prev.cash = 100; prev.items = new[] { 1, 2, 3 }; prev.deposited = new[] { 9 };
            var next = Playing(101); // the round-start reset would look like a free shop visit, a theft and a deposit
            next.playingSince = 100.9; next.cash = 50; next.lockpicks = 2; next.items = new[] { 2 }; next.deposited = new[] { 9, 4 };
            Assert.That(Diff(prev, next), Is.Empty);
        }

        [Test] public void ShopBuyNeedsMoreToolsAndLessCash()
        {
            var prev = Playing(); prev.cash = 100;
            var next = Playing(101); next.cash = 80; next.lockpicks = 1; next.wrenches = 1;
            Assert.That(Ids(Diff(prev, next)), Is.EqualTo(new[] { SoundIds.ShopPurchase }));
            var justPoorer = Playing(102); justPoorer.cash = 50;
            Assert.That(Diff(prev, justPoorer), Is.Empty);
            var freeTools = Playing(103); freeTools.lockpicks = 3; freeTools.cash = 200;
            Assert.That(Diff(prev, freeTools), Is.Empty);
        }

        [Test] public void QueueJoinOnlyOnEnteringTheQueue()
        {
            var next = Playing(101); next.queuePosition = 3;
            Assert.That(Ids(Diff(Playing(), next)), Is.EqualTo(new[] { SoundIds.QueueJoined }));
            var moved = Playing(102); moved.queuePosition = 2;
            var first = Playing(101); first.queuePosition = 3;
            Assert.That(Diff(first, moved), Is.Empty);
        }

        [Test] public void DepositSuccessAndReplace()
        {
            var next = Playing(101); next.deposited = new[] { 9, 11 };
            Assert.That(Ids(Diff(Playing(), next)), Is.EqualTo(new[] { SoundIds.DepositSuccess }));
            var replaced = Playing(102); replaced.deposited = new[] { 12 };
            Assert.That(Ids(Diff(Playing(), replaced)), Is.EqualTo(new[] { SoundIds.DepositReplace }));
        }

        [Test] public void TheftLossNeedsACalmTimeline()
        {
            var next = Playing(101); next.items = new[] { 2 };
            Assert.That(Ids(Diff(Playing(), next)), Is.EqualTo(new[] { SoundIds.TheftLoss }));
            var deposited = Playing(102); deposited.items = new[] { 2 }; deposited.deposited = new[] { 9, 1 };
            Assert.That(Ids(Diff(Playing(), deposited)), Is.EqualTo(new[] { SoundIds.DepositSuccess }), "deposited loot is not stolen");
        }

        [Test] public void SlipDropIsSilentBecauseStunRose()
        {
            var next = Playing(101); next.items = new[] { 2 }; next.stunnedUntil = 105;
            Assert.That(Diff(Playing(), next), Is.Empty);
        }

        [Test] public void CapturePlaysOnlyTheWhistle()
        {
            var prev = Playing(); prev.interacting = true; prev.actionStart = 99; prev.actionDuration = 8;
            var next = Playing(100.5); next.respawnAt = 130; next.stunnedUntil = 130; next.items = new[] { 2 };
            var found = Diff(prev, next);
            Assert.That(Ids(found), Is.EqualTo(new[] { SoundIds.CaptureWhistle }));
        }

        [Test] public void ReleaseFromGuardRoomPlaysTheDoor()
        {
            var prev = Playing(); prev.respawnAt = 130; prev.stunnedUntil = 130;
            var next = Playing(131); next.respawnAt = 0;
            Assert.That(Ids(Diff(prev, next)), Is.EqualTo(new[] { SoundIds.GuardRoomDoor }));
        }

        [Test] public void SprintLockPlaysHeavyBreathing()
        {
            var next = Playing(101); next.sprintLocked = true;
            Assert.That(Ids(Diff(Playing(), next)), Is.EqualTo(new[] { SoundIds.HeavyBreathing }));
        }

        [Test] public void HoldCueMapsEachTarget()
        {
            Assert.That(AudioCueRules.HoldCue(InteractionKind.Trunk, false, false), Is.EqualTo(SoundIds.LockpickClick));
            Assert.That(AudioCueRules.HoldCue(InteractionKind.Trunk, true, false), Is.EqualTo(SoundIds.ClothRustle));
            Assert.That(AudioCueRules.HoldCue(InteractionKind.Mirror, false, false), Is.EqualTo(SoundIds.WrenchRatchet));
            Assert.That(AudioCueRules.HoldCue(InteractionKind.Raincoat, false, false), Is.EqualTo(SoundIds.ClothRustle));
            Assert.That(AudioCueRules.HoldCue(InteractionKind.Item, false, false), Is.Null);
            Assert.That(AudioCueRules.HoldCue(InteractionKind.Item, false, true), Is.EqualTo(SoundIds.ClothRustle));
        }

        [Test] public void HoldStartAndRepeatPlayTheTargetCue()
        {
            var prev = Playing(); // not interacting
            var next = Playing(101); next.interacting = true; next.actionStart = 101; next.actionDuration = 8; next.holdTarget = InteractionKind.Mirror;
            Assert.That(Ids(Diff(prev, next)), Is.EqualTo(new[] { SoundIds.WrenchRatchet }));
            var mid = Playing(102.1); mid.interacting = true; mid.actionStart = 101; mid.actionDuration = 8; mid.holdTarget = InteractionKind.Mirror;
            var later = Playing(102.3); later.interacting = true; later.actionStart = 101; later.actionDuration = 8; later.holdTarget = InteractionKind.Mirror;
            Assert.That(Ids(Diff(mid, later)), Is.EqualTo(new[] { SoundIds.WrenchRatchet }), "1.2 s hold boundary crossed");
            var steal = Playing(102.4); steal.interacting = true; steal.stealing = true; steal.actionStart = 101; steal.actionDuration = 2.5;
            Assert.That(Diff(later, steal), Is.Empty, "no repeats while stealing");
            var sameStart = Playing(102.6); sameStart.interacting = true; sameStart.actionStart = 101; sameStart.actionDuration = 8; sameStart.holdTarget = InteractionKind.Mirror;
            Assert.That(Diff(later, sameStart), Is.Empty, "not yet another 1.2 s boundary");
        }

        [Test] public void EarlyReleaseCancelsButCompletionIsSilent()
        {
            var prev = Playing(); prev.interacting = true; prev.actionStart = 98; prev.actionDuration = 8;
            var early = Playing(101); // 3 s of an 8 s hold
            Assert.That(Ids(Diff(prev, early)), Is.EqualTo(new[] { SoundIds.InteractionCancelled }));
            var late = Playing(100); late.interacting = true; late.actionStart = 92; late.actionDuration = 8; // hold ends at 100
            var done = Playing(100.01);
            Assert.That(Diff(late, done), Is.Empty);
        }

        [Test] public void NullSnapshotsProduceNoCues()
        {
            Assert.That(Diff(null, Playing()), Is.Empty);
            Assert.That(Diff(Playing(), null), Is.Empty);
            Assert.That(Diff(null, null), Is.Empty);
        }

        static AudioCueState Copy(AudioCueState source, System.Action<AudioCueState> edit)
        {
            var copy = new AudioCueState
            {
                phase = source.phase, now = source.now, deadline = source.deadline, playingSince = source.playingSince,
                cash = source.cash, lockpicks = source.lockpicks, wrenches = source.wrenches, queuePosition = source.queuePosition,
                items = source.items, deposited = source.deposited, sprintLocked = source.sprintLocked,
                stunnedUntil = source.stunnedUntil, respawnAt = source.respawnAt, interacting = source.interacting,
                stealing = source.stealing, actionStart = source.actionStart, actionDuration = source.actionDuration,
                holdTarget = source.holdTarget, holdTargetOpen = source.holdTargetOpen, trunks = source.trunks,
            };
            edit(copy);
            return copy;
        }
    }

    public class FootstepAudioTests
    {
        [Test] public void StepIntervalIsShorterWhileSprinting()
        {
            Assert.That(FootstepAudio.StepInterval(true, .5f, .32f), Is.LessThan(FootstepAudio.StepInterval(false, .5f, .32f)));
            Assert.That(FootstepAudio.StepInterval(false, .5f, .32f), Is.EqualTo(.5f));
        }

        [Test] public void StepSoundIsWetOnlyInRainOnWetGround()
        {
            Assert.That(FootstepAudio.StepSound(1, true), Is.EqualTo(SoundIds.FootstepWet));
            Assert.That(FootstepAudio.StepSound(1, false), Is.EqualTo(SoundIds.FootstepDry));
            Assert.That(FootstepAudio.StepSound(0, true), Is.EqualTo(SoundIds.FootstepDry));
            Assert.That(FootstepAudio.StepSound(0, false), Is.EqualTo(SoundIds.FootstepDry));
        }
    }

    public class MusicTrackTests
    {
        [Test] public void ChaseOnlyAppliesWhilePlaying()
        {
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Playing, 0, false, true), Is.EqualTo(SoundIds.MusicChase));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Playing, 1, false, true), Is.EqualTo(SoundIds.MusicChase), "chase beats weather");
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Results, 0, true, true), Is.EqualTo(SoundIds.MusicMatchVictory));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Results, 0, false, true), Is.EqualTo(SoundIds.MusicBriefing));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Waiting, 0, false, true), Is.EqualTo(SoundIds.MusicMenu));
        }

        [Test] public void ExistingMappingsAreUnchanged()
        {
            Assert.That(HustleUI.MusicTrack(false, RoundPhase.Playing, 0, false, false), Is.EqualTo(SoundIds.MusicMenu));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Waiting, 1, false, false), Is.EqualTo(SoundIds.MusicMenu));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Playing, 0, false, false), Is.EqualTo(SoundIds.MusicRoundSunny));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Playing, 1, false, false), Is.EqualTo(SoundIds.MusicRoundRainy));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Results, 0, false, false), Is.EqualTo(SoundIds.MusicBriefing));
            Assert.That(HustleUI.MusicTrack(true, RoundPhase.Results, 1, true, false), Is.EqualTo(SoundIds.MusicMatchVictory));
        }
    }
}
