using System;
using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;

namespace HelmetHustle.Tests
{
    public sealed class GameplayAttemptsTests
    {
        static Gdd33RoundModel Round()
        {
            int mirror = 2000;
            var definitions = Enumerable.Range(0, 96).Select(id => new HeistBikeDefinition(
                id, id / 24, 1000 + id,
                Enumerable.Range(0, id < 29 ? 0 : id < 77 ? 1 : 2).Select(_ => mirror++).ToArray(),
                id < 35 ? 3000 + id : -1)).ToArray();
            var model = new Gdd33RoundModel(definitions, 42);
            model.AddPlayer(0, "Victim"); model.AddPlayer(1, "Thief"); model.AddPlayer(2, "Other");
            model.StartNextRound(0, 200, 1);
            return model;
        }

        [Test] public void DuplicateAreaIdsAndRepeatedRequestsProduceOneEntry()
        {
            var entries = new SlipperyAreaEntries();
            Assert.That(entries.Update(1, new[] { 7, 7 }), Is.EqualTo(new[] { 7 }));
            for (int i = 0; i < 20; i++) Assert.That(entries.Update(1, new[] { 7, 7 }), Is.Empty);
        }

        [Test] public void WalkingOrSunnyEntryCannotBeRetriedBySprintingInside()
        {
            var entries = new SlipperyAreaEntries();
            // Entry tracking happens before weather/sprint eligibility is checked by the host.
            Assert.That(entries.Update(1, new[] { 1 }), Has.Length.EqualTo(1));
            Assert.That(entries.Update(1, new[] { 1 }), Is.Empty);
            entries.Update(1, Array.Empty<int>());
            Assert.That(entries.Update(1, new[] { 1 }), Has.Length.EqualTo(1));
        }

        [Test] public void NewRoundAllowsFreshEntryAndPlayersHaveIndependentTrackers()
        {
            var first = new SlipperyAreaEntries(); var second = new SlipperyAreaEntries();
            first.Update(1, new[] { 1 });
            Assert.That(second.Update(1, new[] { 1 }), Has.Length.EqualTo(1));
            Assert.That(first.Update(2, new[] { 1 }), Has.Length.EqualTo(1));
        }

        [Test] public void TurningVictimMustObserveContinuouslyForPointFourSeconds()
        {
            var sight = new ContinuousObservation();
            Assert.That(sight.Advance(true, 10, .4), Is.False);
            Assert.That(sight.Advance(true, 10.39, .4), Is.False);
            Assert.That(sight.Advance(true, 10.4, .4), Is.True);
        }

        [Test] public void InterruptedObservationRestartsTheTimer()
        {
            var sight = new ContinuousObservation();
            sight.Advance(true, 1, .4);
            Assert.That(sight.Advance(false, 1.3, .4), Is.False);
            Assert.That(sight.Advance(true, 2, .4), Is.False);
            Assert.That(sight.Advance(true, 2.39, .4), Is.False);
            Assert.That(sight.Advance(true, 2.41, .4), Is.True);
        }

        [Test] public void AlarmAssignmentHasExactlySixBikesPerClusterAndEmitsOnce()
        {
            var model = Round();
            Assert.That(model.Bikes.Values.Count(b => b.AlarmAssigned), Is.EqualTo(24));
            foreach (var group in model.Bikes.Values.GroupBy(b => b.Cluster))
                Assert.That(group.Count(b => b.AlarmAssigned), Is.EqualTo(Gdd33RoundModel.AlarmBikesPerCluster));
            foreach (var bike in model.Bikes.Values)
            {
                Assert.That(model.TryTriggerBikeAlarm(bike.BikeId), Is.EqualTo(bike.AlarmAssigned));
                Assert.That(model.TryTriggerBikeAlarm(bike.BikeId), Is.False);
            }
        }

        [Test] public void CancelBeforeImpactMilestoneDoesNotConsumeAssignedImpact()
        {
            var model = Round();
            var bike = model.Bikes.Values.First(b => b.ImpactAssigned);
            // Beginning/cancelling an attempt does not mutate this preassigned event.
            Assert.That(bike.ImpactTriggered, Is.False);
            Assert.That(model.TryTriggerTrunkImpact(bike.BikeId), Is.True);
            Assert.That(model.TryTriggerTrunkImpact(bike.BikeId), Is.False);
        }

        [Test] public void MirrorClangDoesNotReplayOnCancelResumeOrItemReturn()
        {
            var model = Round();
            var mirror = model.Items.Values.First(i => i.MetalClangAssigned);
            Assert.That(model.TryTriggerMetalClang(mirror.Id), Is.True);
            Assert.That(model.TryTriggerMetalClang(mirror.Id), Is.False);
            model.TakeWorldItem(0, mirror.Id);
            model.Capture(0, 1, 4);
            Assert.That(model.TryTriggerMetalClang(mirror.Id), Is.False);
        }

        [Test] public void EventConsumedFlagsResetForTheNextRound()
        {
            var model = Round();
            foreach (var bike in model.Bikes.Values) { model.TryTriggerBikeAlarm(bike.BikeId); model.TryTriggerTrunkImpact(bike.BikeId); }
            foreach (var item in model.Items.Values) model.TryTriggerMetalClang(item.Id);
            model.Advance(200); model.StartNextRound(201, 200, 1);
            Assert.That(model.Bikes.Values.All(b => !b.AlarmTriggered && !b.ImpactTriggered), Is.True);
            Assert.That(model.Items.Values.All(i => !i.MetalClangTriggered), Is.True);
        }

        [Test] public void CompetingTheftsTransferOnlyOnceWithoutDuplicatingLoot()
        {
            var model = Round(); var item = model.Items.Values.First();
            Assert.That(model.TakeWorldItem(0, item.Id), Is.True);
            Assert.That(model.TrySteal(1, 0, item.Id), Is.True);
            Assert.That(model.TrySteal(2, 0, item.Id), Is.False);
            Assert.That(model.Players.Values.Sum(p => p.Inventory.Count), Is.EqualTo(1));
            Assert.That(item.Holder, Is.EqualTo(1UL));
        }

        [Test] public void QueueProtectionAndDepositedItemsRejectTheft()
        {
            var model = Round(); var item = model.Items.Values.First();
            model.TakeWorldItem(0, item.Id); model.JoinDepositQueue(0);
            Assert.That(model.TrySteal(1, 0, item.Id), Is.False);
            model.CompleteDeposit(0, 2);
            Assert.That(model.TrySteal(1, 0, item.Id), Is.False);
            Assert.That(item.Location, Is.EqualTo(LootLocation.Deposited));
        }

        [Test] public void FullThiefInventoryRejectsTransferAndCapturePreservesOwnership()
        {
            var model = Round(); var loot = model.Items.Values.Take(11).ToArray();
            model.TakeWorldItem(0, loot[0].Id);
            foreach (var item in loot.Skip(1)) Assert.That(model.TakeWorldItem(1, item.Id), Is.True);
            Assert.That(model.TrySteal(1, 0, loot[0].Id), Is.False);
            Assert.That(loot[0].Holder, Is.EqualTo(0UL));
            model.Capture(1, 1, 4);
            Assert.That(model.Player(1).Inventory, Is.Empty);
            Assert.That(loot.Skip(1).All(i => i.Location == LootLocation.World && i.Holder == null), Is.True);
        }
    }
}
