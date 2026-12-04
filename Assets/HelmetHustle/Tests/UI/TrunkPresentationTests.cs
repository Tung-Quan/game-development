using System.Collections.Generic;
using HelmetHustle.Domain;
using NUnit.Framework;
using UnityEngine;

namespace HelmetHustle.Tests
{
    // Task 3 polish: the lifting seat follows the replicated trunk state only (opened = lock open,
    // busy = an interaction holds the trunk, revealedKind = the real item still inside). EditMode has no
    // Update, so these check the target pose and what is shown, not the tween.
    public class TrunkPresentationTests
    {
        readonly List<Object> created = new List<Object>();
        CampusInteractable station;
        TrunkPresentation view;
        GameObject well, oldProps;
        Transform anchor;

        [SetUp] public void Build()
        {
            var bike = new GameObject("Test bike"); created.Add(bike);
            var go = new GameObject("Open trunk"); go.transform.SetParent(bike.transform, false);
            station = go.AddComponent<CampusInteractable>(); station.interaction = InteractionKind.Trunk; station.bikeId = 0;
            oldProps = new GameObject("Loot Visual"); oldProps.transform.SetParent(go.transform, false); station.visual = oldProps;
            var hinge = new GameObject("Seat hinge").transform; hinge.SetParent(bike.transform, false);
            well = new GameObject("Trunk well"); well.transform.SetParent(bike.transform, false);
            anchor = new GameObject("Trunk loot").transform; anchor.SetParent(bike.transform, false);
            view = TrunkPresentation.Attach(station, hinge, well, anchor);
        }

        [TearDown] public void TearDown()
        {
            foreach (var o in created) if (o != null) Object.DestroyImmediate(o);
            created.Clear();
        }

        void Slot(bool opened, bool busy, int kind = -1, int tier = -1, bool available = true) =>
            station.Apply(available, 0, opened, kind, tier, busy);

        [Test] public void ClosedTrunkShowsNothingAndReplacesTheStaticProps()
        {
            Assert.That(oldProps.activeSelf, Is.False, "the static-batched floating props are hidden");
            Assert.That(view.SeatGoingUp, Is.False);
            Assert.That(view.ShownKind, Is.EqualTo(-1));
            Assert.That(well.activeSelf, Is.False);
        }

        [Test] public void UnlockingKeepsTheSeatShutUntilTheHostOpensTheLock()
        {
            Slot(false, true);
            Assert.That(view.SeatGoingUp, Is.False, "holding E on a locked trunk never lifts the seat");
            Assert.That(view.ShownKind, Is.EqualTo(-1));
            Slot(false, false);
            Assert.That(view.SeatGoingUp, Is.False, "releasing E before the unlock reveals nothing");
        }

        [Test] public void UnlockRevealsTheRealItemAndCollectionRemovesIt()
        {
            Slot(false, true);
            Slot(true, true, (int)ItemKind.Helmet, (int)LootTier.Rare);
            Assert.That(view.SeatGoingUp, Is.True);
            Assert.That(view.ShownKind, Is.EqualTo((int)ItemKind.Helmet));
            Assert.That(anchor.childCount, Is.EqualTo(1), "one display model, built on first reveal");
            Slot(true, false, -1, -1, false);
            Assert.That(view.ShownKind, Is.EqualTo(-1), "the taken item disappears at once");
            Assert.That(view.SeatGoingUp, Is.True, "the empty trunk stays open briefly before closing");
        }

        [Test] public void RaincoatTrunkShowsARaincoat()
        {
            Slot(false, true);
            Slot(true, true, (int)ItemKind.Raincoat, (int)LootTier.Epic);
            Assert.That(view.ShownKind, Is.EqualTo((int)ItemKind.Raincoat));
        }

        [Test] public void EmptyTrunkOpensBrieflyWithNoFakeLoot()
        {
            Slot(false, true);
            Slot(true, false);
            Assert.That(view.SeatGoingUp, Is.True);
            Assert.That(view.ShownKind, Is.EqualTo(-1));
            Assert.That(anchor.childCount, Is.EqualTo(0), "no loot model is ever built for an empty trunk");
        }

        [Test] public void ReleasingAfterUnlockClosesTheSeatAndResumingReopensIt()
        {
            Slot(false, true);
            Slot(true, true, (int)ItemKind.Raincoat, 1);
            Slot(true, false, (int)ItemKind.Raincoat, 1);
            Assert.That(view.SeatGoingUp, Is.False, "GDD 1.2 B: the trunk closes when E is released; the lock stays open");
            Slot(true, true, (int)ItemKind.Raincoat, 1);
            Assert.That(view.SeatGoingUp, Is.True);
            Assert.That(view.ShownKind, Is.EqualTo((int)ItemKind.Raincoat));
        }

        [Test] public void NewRoundSnapsShutAndHidesOldLoot()
        {
            Slot(false, true);
            Slot(true, true, (int)ItemKind.Helmet, 2);
            Slot(false, false);
            Assert.That(view.SeatGoingUp, Is.False);
            Assert.That(view.SeatAngle, Is.EqualTo(0f), "a reset snaps instead of animating");
            Assert.That(view.ShownKind, Is.EqualTo(-1));
            Assert.That(well.activeSelf, Is.False);
        }

        [Test] public void LateJoinSnapsToAnOpenSeat()
        {
            var bike = new GameObject("Late bike"); created.Add(bike);
            var go = new GameObject("Open trunk"); go.transform.SetParent(bike.transform, false);
            var late = go.AddComponent<CampusInteractable>(); late.interaction = InteractionKind.Trunk;
            late.Apply(true, 3, true, (int)ItemKind.Helmet, 0, true);
            var hinge = new GameObject("Seat hinge").transform; hinge.SetParent(bike.transform, false);
            var lateView = TrunkPresentation.Attach(late, hinge, null, bike.transform);
            Assert.That(lateView.SeatAngle, Is.EqualTo(TrunkPresentation.OpenAngle).Within(.01f));
            Assert.That(hinge.localEulerAngles.x, Is.EqualTo(TrunkPresentation.OpenAngle).Within(.01f));
            Assert.That(lateView.ShownKind, Is.EqualTo((int)ItemKind.Helmet));
        }

        [Test] public void HoldRuleOnlyCoversEmptyUnlockAndCollection()
        {
            Assert.That(TrunkPresentation.HoldsAfterChange(false, true, -1, true, false, -1), Is.True, "empty trunk just unlocked");
            Assert.That(TrunkPresentation.HoldsAfterChange(true, true, 0, true, false, -1), Is.True, "item just collected");
            Assert.That(TrunkPresentation.HoldsAfterChange(true, true, 0, true, false, 0), Is.False, "released with the item still inside");
            Assert.That(TrunkPresentation.HoldsAfterChange(false, true, -1, false, false, -1), Is.False, "cancelled before unlock");
            Assert.That(TrunkPresentation.SeatShouldBeUp(true, true), Is.True);
            Assert.That(TrunkPresentation.SeatShouldBeUp(false, true), Is.False);
        }
    }
}
