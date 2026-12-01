using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Tip = HelmetHustle.FirstTimePrompts.Tip;
using Target = HelmetHustle.FirstTimePrompts.Target;

namespace HelmetHustle.UITests
{
    // GDD 1.4 G first-time prompts and the GDD 1.5 intro story scene.
    public class StoryAndPromptTests
    {
        static FirstTimePrompts.Situation Round(int round, Target target = Target.None, int carried = 0, int queue = 0,
            HustleUI.GuardAlert alert = HustleUI.GuardAlert.None, bool slotFull = false, bool briefingDone = true, bool rivals = true) =>
            new FirstTimePrompts.Situation
            {
                Round = round, BriefingDone = briefingDone, LookingAt = target, CarriedItems = carried,
                QueuePosition = queue, Alert = alert, AnySlotFull = slotFull, HasRivals = rivals,
            };

        [Test] public void NothingShowsBeforeTheRoundOrDuringTheBriefing()
        {
            var shown = new HashSet<Tip>();
            Assert.That(FirstTimePrompts.Next(Round(0), shown), Is.Null);
            Assert.That(FirstTimePrompts.Next(Round(1, briefingDone: false), shown), Is.Null);
        }

        [Test] public void RoundOneOpensWithMovementThenTheShop()
        {
            var shown = new HashSet<Tip>();
            Assert.That(FirstTimePrompts.Next(Round(1), shown), Is.EqualTo(Tip.Movement));
            shown.Add(Tip.Movement);
            Assert.That(FirstTimePrompts.Next(Round(1), shown), Is.EqualTo(Tip.Shop));
            shown.Add(Tip.Shop);
            Assert.That(FirstTimePrompts.Next(Round(1), shown), Is.Null, "nothing else is needed yet");
        }

        [Test] public void EachSystemPromptsWhenFirstNeeded()
        {
            var shown = new HashSet<Tip> { Tip.Movement, Tip.Shop };
            Assert.That(FirstTimePrompts.Next(Round(1, Target.Trunk), shown), Is.EqualTo(Tip.Trunk));
            Assert.That(FirstTimePrompts.Next(Round(1, Target.Raincoat), shown), Is.EqualTo(Tip.Raincoat));
            Assert.That(FirstTimePrompts.Next(Round(1, Target.Mirror), shown), Is.EqualTo(Tip.Mirror));
            Assert.That(FirstTimePrompts.Next(Round(1, carried: 1), shown), Is.EqualTo(Tip.Deposit));
            Assert.That(FirstTimePrompts.Next(Round(1, queue: 1), shown), Is.EqualTo(Tip.Queue));
            Assert.That(FirstTimePrompts.Next(Round(1, alert: HustleUI.GuardAlert.Investigate), shown), Is.EqualTo(Tip.GuardInvestigate));
            Assert.That(FirstTimePrompts.Next(Round(1, alert: HustleUI.GuardAlert.Chase), shown), Is.EqualTo(Tip.GuardChase));
        }

        [Test] public void AChaseOutranksWhateverThePlayerIsLookingAt()
        {
            var shown = new HashSet<Tip>();
            Assert.That(FirstTimePrompts.Next(Round(1, Target.Trunk, alert: HustleUI.GuardAlert.Chase), shown), Is.EqualTo(Tip.GuardChase));
        }

        [Test] public void EveryTipShowsOncePerMatch()
        {
            var shown = new HashSet<Tip> { Tip.Movement, Tip.Shop, Tip.Trunk };
            Assert.That(FirstTimePrompts.Next(Round(1, Target.Trunk), shown), Is.Null);
        }

        [Test] public void LaterRoundsAddOnlyTheirOwnTopics()
        {
            var roundOne = new HashSet<Tip>(new[] { Tip.Movement, Tip.Shop, Tip.Trunk, Tip.Raincoat, Tip.Mirror, Tip.Deposit, Tip.Queue,
                Tip.GuardInvestigate, Tip.GuardChase });
            // Round 1 never mentions tiers, replacement, theft or queue contention.
            Assert.That(FirstTimePrompts.Next(Round(1, Target.Rival, queue: 2, slotFull: true), roundOne), Is.Null);

            Assert.That(FirstTimePrompts.Next(Round(2), roundOne), Is.EqualTo(Tip.Tiers));
            roundOne.Add(Tip.Tiers);
            Assert.That(FirstTimePrompts.Next(Round(2, slotFull: true), roundOne), Is.EqualTo(Tip.Replacement));
            roundOne.Add(Tip.Replacement);
            Assert.That(FirstTimePrompts.Next(Round(2, queue: 2), roundOne), Is.Null, "queue contention waits for round 3");

            Assert.That(FirstTimePrompts.Next(Round(3), roundOne), Is.EqualTo(Tip.Theft));
            roundOne.Add(Tip.Theft);
            Assert.That(FirstTimePrompts.Next(Round(3, queue: 2), roundOne), Is.EqualTo(Tip.QueueContention));
            roundOne.Add(Tip.QueueContention);
            Assert.That(FirstTimePrompts.Next(Round(4, Target.Rival, queue: 3, slotFull: true, alert: HustleUI.GuardAlert.Chase), roundOne), Is.Null,
                "round 4 adds nothing new");
        }

        [Test] public void SoloPracticeNeverMentionsRivals()
        {
            var shown = new HashSet<Tip> { Tip.Movement, Tip.Shop, Tip.Tiers, Tip.Replacement };
            Assert.That(FirstTimePrompts.Next(Round(3, queue: 2, rivals: false), shown), Is.EqualTo(Tip.Queue));
            shown.Add(Tip.Queue);
            Assert.That(FirstTimePrompts.Next(Round(3, queue: 2, rivals: false), shown), Is.Null, "no theft or queue contention alone");
        }

        [Test] public void AMissedRoundOneTipStillShowsLater()
        {
            var shown = new HashSet<Tip> { Tip.Movement, Tip.Shop, Tip.Tiers };
            Assert.That(FirstTimePrompts.Next(Round(2, Target.Mirror), shown), Is.EqualTo(Tip.Mirror));
        }

        [Test] public void EveryTipHasText()
        {
            foreach (Tip tip in System.Enum.GetValues(typeof(Tip)))
                Assert.That(FirstTimePrompts.Text(tip), Is.Not.Empty, tip.ToString());
        }

        [Test] public void TheftTipUsesTheConfiguredHoldTime()
        {
            var config = ScriptableObject.CreateInstance<HustleConfig>();
            try
            {
                config.stealSeconds = 1.2f;
                Assert.That(FirstTimePrompts.Text(Tip.Theft, config), Does.Contain("1.2 s"));
                config.stealSeconds = 2.5f;
                Assert.That(FirstTimePrompts.Text(Tip.Theft, config), Does.Contain("2.5 s"));
            }
            finally { Object.DestroyImmediate(config); }
        }

        [Test] public void TitleCardUsesTheConfiguredRoundLength()
        {
            var card = StoryScenes.Intro.Last();
            Assert.That(StoryScenes.WithRoundSeconds(card.Caption, 180), Does.Contain("180-second"));
            Assert.That(StoryScenes.WithRoundSeconds(card.Line, 200), Does.StartWith("200 giây"));
            Assert.That(StoryScenes.Intro.All(f => !StoryScenes.WithRoundSeconds(f.Caption + f.Line + f.Gloss, 200).Contains("{0}")), Is.True);
        }

        [Test] public void FullSlotIsDetectedPerKind()
        {
            var deposited = new[] { new LootEntry { kind = (int)Domain.ItemKind.Raincoat, value = 200 }, new LootEntry { kind = (int)Domain.ItemKind.Raincoat, value = 210 } };
            Assert.That(HustleUI.AnySlotFull(new[] { 2, 2, 2 }, deposited), Is.True);
            Assert.That(HustleUI.AnySlotFull(new[] { 2, 3, 2 }, deposited), Is.False);
            Assert.That(HustleUI.AnySlotFull(new[] { 0, 0, 0 }, new LootEntry[0]), Is.False);
        }

        [Test] public void IntroFollowsTheGddSequenceAndEndsOnTheTitleCard()
        {
            var frames = StoryScenes.Intro;
            Assert.That(frames.Length, Is.EqualTo(4));
            Assert.That(frames.Take(3).All(f => !f.IsTitleCard), Is.True);
            Assert.That(frames.Last().IsTitleCard, Is.True);
            Assert.That(frames[1].Line, Does.Contain("thưởng"), "the crew frame announces the prize");
            foreach (var frame in frames)
            {
                Assert.That(frame.Caption, Is.Not.Empty);
                Assert.That(frame.Line, Is.Not.Empty);
                Assert.That(frame.Gloss, Is.Not.Empty);
            }
        }

        [Test] public void EveryStoryImageIsInResources()
        {
            foreach (var frame in StoryScenes.Intro.Where(f => !f.IsTitleCard))
                Assert.That(Resources.Load<Texture2D>(StoryScenes.ImageFolder + frame.Image), Is.Not.Null, frame.Image);
            Assert.That(Resources.Load<Texture2D>(StoryScenes.ImageFolder + "daica_portrait"), Is.Not.Null);
        }

        [Test] public void StoryButtonsAndProgress()
        {
            Assert.That(StoryScenes.ProgressText(0, 4), Is.EqualTo("1 / 4"));
            Assert.That(StoryScenes.NextButtonText(0, 4), Does.StartWith("Next"));
            Assert.That(StoryScenes.NextButtonText(3, 4), Is.EqualTo("To the lobby"));
            Assert.That(StoryScenes.NextButtonText(3, 4, solo: true), Is.EqualTo("Start the round"));
            Assert.That(StoryScenes.NextButtonText(0, 4, solo: true), Does.StartWith("Next"));
        }

        [Test] public void SoloTitleCardDoesNotMentionTheLobby()
        {
            var card = StoryScenes.Intro.Last();
            Assert.That(card.CaptionFor(false), Does.Contain("lobby"));
            Assert.That(card.CaptionFor(true), Does.Not.Contain("lobby"));
            Assert.That(StoryScenes.WithRoundSeconds(card.CaptionFor(true), 200), Does.Contain("200-second"));
            Assert.That(StoryScenes.Intro.Take(3).All(f => f.CaptionFor(true) == f.Caption), Is.True, "story frames read the same in solo");
        }
    }
}
