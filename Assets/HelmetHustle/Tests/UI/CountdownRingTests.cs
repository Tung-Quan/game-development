using HelmetHustle.Domain;
using NUnit.Framework;
using UnityEngine;

namespace HelmetHustle.Tests.UI
{
    // Post-submission polish: the HUD countdown ring that replaces the linear timer bars (not the round clock).
    public sealed class CountdownRingTests
    {
        static HustleUI.Countdown Pick(double now, double caught = 0, double slip = 0, double stunTotal = 0, bool interacting = false,
            bool stealing = false, double start = 0, double duration = 0, float milestone = -1f,
            double shopStart = 0, double shopDuration = 0, double depositStart = 0, double depositDuration = 0) =>
            HustleUI.PickCountdown(now, caught, slip, stunTotal, interacting, stealing, start, duration, "Unlocking trunk", milestone,
                shopStart, shopDuration, depositStart, depositDuration);

        [Test] public void NothingRunningHidesTheRing()
        {
            Assert.That(Pick(10).Show, Is.False);
            Assert.That(Pick(10, shopStart: 2, shopDuration: 5).Show, Is.False, "a finished Shop order no longer counts down");
        }

        [Test] public void HoldActionShowsElapsedFractionSecondsLeftAndUnlockMilestone()
        {
            var ring = Pick(14, interacting: true, start: 10, duration: 8, milestone: 7.5f / 11f);
            Assert.That(ring.Show, Is.True);
            Assert.That(ring.Elapsed, Is.EqualTo(.5f).Within(1e-4));
            Assert.That(ring.SecondsLeft, Is.EqualTo(4f).Within(1e-4));
            Assert.That(ring.Caption, Is.EqualTo("Unlocking trunk"));
            Assert.That(ring.Milestone, Is.EqualTo(7.5f / 11f).Within(1e-4));
            Assert.That(ring.Color, Is.EqualTo(HustleUI.RingAction));
        }

        [Test] public void PickpocketingHasItsOwnCaptionColourAndNoMilestone()
        {
            var ring = Pick(11, interacting: true, stealing: true, start: 10, duration: 2.5, milestone: .5f);
            Assert.That(ring.Caption, Is.EqualTo("Pickpocketing"));
            Assert.That(ring.Color, Is.EqualTo(HustleUI.RingSteal));
            Assert.That(ring.Milestone, Is.LessThan(0f));
        }

        [Test] public void BeingCaughtOrSlippingOutranksEverythingElse()
        {
            var caught = Pick(12, caught: 20, stunTotal: 10, interacting: true, start: 11, duration: 8, shopStart: 11, shopDuration: 5);
            Assert.That(caught.Caption, Is.EqualTo("Caught · Guard Room"));
            Assert.That(caught.Color, Is.EqualTo(HustleUI.RingCaught));
            Assert.That(caught.Elapsed, Is.EqualTo(.2f).Within(1e-4));
            Assert.That(caught.SecondsLeft, Is.EqualTo(8f).Within(1e-4));

            var slip = Pick(10.6, slip: 11.2, stunTotal: 1.2, depositStart: 10, depositDuration: 3);
            Assert.That(slip.Caption, Is.EqualTo("Slipped"));
            Assert.That(slip.Elapsed, Is.EqualTo(.5f).Within(1e-4));
        }

        [Test] public void ShopPackingAndDepositUseTheHostTimers()
        {
            var shop = Pick(5, shopStart: 4, shopDuration: 4);
            Assert.That(shop.Caption, Is.EqualTo("Packing your order"));
            Assert.That(shop.Color, Is.EqualTo(HustleUI.RingShop));
            Assert.That(shop.Elapsed, Is.EqualTo(.25f).Within(1e-4));
            var deposit = Pick(5, depositStart: 4, depositDuration: 2);
            Assert.That(deposit.Caption, Is.EqualTo("Depositing loot"));
            Assert.That(deposit.Color, Is.EqualTo(HustleUI.RingDeposit));
        }

        [Test] public void TrunkCaptionSwitchesAtTheLockAndNamesTheRealItem()
        {
            Assert.That(HustleUI.ActionCaption(InteractionKind.Trunk, true, -1), Is.EqualTo("Unlocking trunk"));
            Assert.That(HustleUI.ActionCaption(InteractionKind.Trunk, false, (int)ItemKind.Helmet), Is.EqualTo("Taking Helmet"));
            Assert.That(HustleUI.ActionCaption(InteractionKind.Trunk, false, (int)ItemKind.Raincoat), Is.EqualTo("Taking Raincoat"));
            Assert.That(HustleUI.ActionCaption(InteractionKind.Trunk, false, -1), Is.EqualTo("Searching trunk"));
            Assert.That(HustleUI.ActionCaption(InteractionKind.Mirror, false, -1), Is.EqualTo("Removing mirror"));
        }

        [Test] public void RingShowsTenthsUnderTenSecondsAndNeverNegative()
        {
            Assert.That(CountdownRing.SecondsText(3.46f), Is.EqualTo("3.5s"));
            Assert.That(CountdownRing.SecondsText(12.4f), Is.EqualTo("12s"));
            Assert.That(CountdownRing.SecondsText(-1f), Is.EqualTo("0.0s"));
            var ring = new CountdownRing();
            ring.Set(1.7f, 2f, "Depositing loot", HustleUI.RingDeposit);
            Assert.That(ring.Elapsed, Is.EqualTo(1f));
            Assert.That(ring.TimeText, Is.EqualTo("2.0s"));
            Assert.That(ring.Caption, Is.EqualTo("Depositing loot"));
        }
    }
}
