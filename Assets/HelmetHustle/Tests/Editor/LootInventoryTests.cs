using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;

namespace HelmetHustle.Tests
{
    public sealed class LootInventoryTests
    {
        static Gdd33RoundModel Round(PlayerCharacter character = PlayerCharacter.Runner)
        {
            int mirror = 2000;
            var definitions = Enumerable.Range(0, 96).Select(id => new HeistBikeDefinition(
                id, id / 24, 1000 + id,
                Enumerable.Range(0, id < 29 ? 0 : id < 77 ? 1 : 2).Select(_ => mirror++),
                id < 35 ? 3000 + id : -1));
            var model = new Gdd33RoundModel(definitions, 42);
            for (ulong id = 0; id < 3; id++) Assert.That(model.AddPlayer(id, "Player " + id), Is.True);
            Assert.That(model.SelectCharacter(0, character), Is.True);
            Assert.That(model.StartNextRound(0, 200, 1), Is.True);
            return model;
        }

        // Check both directions of the registry, including items that no player carries.
        static void AssertOwnership(Gdd33RoundModel model)
        {
            foreach (var item in model.Items.Values)
            {
                var carriers = model.Players.Values.Where(p => p.Inventory.Contains(item.Id)).ToArray();
                var depositors = model.Players.Values.Where(p => p.Deposited.Contains(item.Id)).ToArray();
                Assert.That(carriers.Length, Is.EqualTo(item.Location == LootLocation.Carried ? 1 : 0), "carriers of " + item.Id);
                Assert.That(depositors.Length, Is.EqualTo(item.Location == LootLocation.Deposited ? 1 : 0), "depositors of " + item.Id);
                Assert.That(item.Holder, Is.EqualTo(carriers.Length == 1 ? (ulong?)carriers[0].Id : null));
                Assert.That(item.DepositedOwner, Is.EqualTo(depositors.Length == 1 ? (ulong?)depositors[0].Id : null));
            }
            foreach (var player in model.Players.Values)
            {
                Assert.That(player.Inventory.Distinct().Count(), Is.EqualTo(player.Inventory.Count));
                Assert.That(player.Deposited.Distinct().Count(), Is.EqualTo(player.Deposited.Count));
                Assert.That(player.Inventory.Concat(player.Deposited).All(id => model.Items.ContainsKey(id)), Is.True);
            }
        }

        [Test] public void RegistryHasUniqueIdsAndRepeatedVehiclePickupHasOneWinner()
        {
            var model = Round();
            Assert.That(model.Items.Count, Is.EqualTo(198));
            Assert.That(model.Items.Values.Select(i => i.Id).Distinct().Count(), Is.EqualTo(198));
            var item = model.Items.Values.First(i => i.Kind == ItemKind.Mirror);
            Assert.That(model.TakeWorldItem(0, item.Id, 12), Is.True);
            Assert.That(model.TakeWorldItem(0, item.Id, 12), Is.False);
            Assert.That(model.TakeWorldItem(1, item.Id, 12), Is.False);
            Assert.That(item.ToolPayer, Is.EqualTo(0UL));
            Assert.That(model.Player(0).Inventory, Is.EqualTo(new[] { item.Id }));
            AssertOwnership(model);
        }

        [TestCase(PlayerCharacter.Runner, 10)]
        [TestCase(PlayerCharacter.Technician, 10)]
        [TestCase(PlayerCharacter.Carrier, 13)]
        public void CapacityIncludesToolsAndRejectsPickupAndPurchaseAtomically(PlayerCharacter character, int capacity)
        {
            var model = Round(character);
            Assert.That(model.Capacity(0), Is.EqualTo(capacity));
            Assert.That(model.BuyTools(0, 1, 1), Is.True);
            foreach (var item in model.Items.Values.Take(capacity - 2)) Assert.That(model.TakeWorldItem(0, item.Id), Is.True);
            var rejected = model.Items.Values.First(i => i.Location == LootLocation.World);
            var bag = model.Player(0).Inventory.ToArray(); var cash = model.Player(0).Cash;
            Assert.That(model.SlotsUsed(0), Is.EqualTo(capacity));
            Assert.That(model.TakeWorldItem(0, rejected.Id), Is.False);
            Assert.That(model.BuyTools(0, 0, 1), Is.False);
            Assert.That(model.Player(0).Inventory, Is.EqualTo(bag));
            Assert.That(model.Player(0).Cash, Is.EqualTo(cash));
            Assert.That(model.Player(0).Lockpicks, Is.EqualTo(1));
            Assert.That(model.Player(0).Wrenches, Is.EqualTo(1));
            Assert.That(rejected.Location, Is.EqualTo(LootLocation.World));
            AssertOwnership(model);
        }

        [Test] public void ToolsFreeSlotsButOnlyLootReducesSpeed()
        {
            var model = Round();
            Assert.That(model.BuyTools(0, 1, 1), Is.True);
            Assert.That(model.SlotsUsed(0), Is.EqualTo(2));
            Assert.That(model.LoadSpeedMultiplier(0), Is.EqualTo(1));
            Assert.That(model.ConsumeLockpick(0), Is.True);
            Assert.That(model.ConsumeLockpick(0), Is.False);
            Assert.That(model.SlotsUsed(0), Is.EqualTo(1));
            Assert.That(model.ConsumeWrench(0), Is.True);
            Assert.That(model.ConsumeWrench(0), Is.False);
            Assert.That(model.SlotsUsed(0), Is.Zero);
            foreach (var item in model.Items.Values.Take(10)) Assert.That(model.TakeWorldItem(0, item.Id), Is.True);
            Assert.That(model.LoadSpeedMultiplier(0), Is.EqualTo(.8f).Within(.00001));
        }

        [Test] public void ReplacementDestroysOldDepositAndFreesOnlyAcceptedSlots()
        {
            var model = Round();
            var helmets = model.Items.Values.Where(i => i.Kind == ItemKind.Helmet).OrderBy(i => i.Value).ToArray();
            foreach (var item in helmets.Take(2)) Assert.That(model.TakeWorldItem(0, item.Id), Is.True);
            Assert.That(model.JoinDepositQueue(0), Is.True);
            Assert.That(model.CompleteDeposit(0, 1).accepted, Is.EqualTo(2));
            Assert.That(model.SlotsUsed(0), Is.Zero);
            var replacement = helmets.Last();
            Assert.That(model.TakeWorldItem(0, replacement.Id), Is.True);
            Assert.That(model.CanReplaceDeposit(0), Is.True);
            Assert.That(model.JoinDepositQueue(0), Is.True);
            var result = model.CompleteDeposit(0, 2);
            Assert.That(result.accepted, Is.EqualTo(1)); Assert.That(result.replaced, Is.EqualTo(1));
            Assert.That(result.deposited, Is.EqualTo(2));
            Assert.That(helmets[0].Location, Is.EqualTo(LootLocation.Destroyed));
            Assert.That(model.TakeWorldItem(1, helmets[0].Id), Is.False);
            Assert.That(model.TrySteal(1, 0, helmets[0].Id), Is.False);
            Assert.That(model.SlotsUsed(0), Is.Zero);
            AssertOwnership(model);
        }

        [Test] public void DepositHandsInOnlyThePickedItems()
        {
            var model = Round();
            var need = model.RequiredHelmets;
            Assume.That(need, Is.GreaterThan(0));
            var helmets = model.Items.Values.Where(i => i.Kind == ItemKind.Helmet).OrderBy(i => i.Value).Take(need + 1).ToArray();
            foreach (var item in helmets) Assert.That(model.TakeWorldItem(0, item.Id), Is.True);
            // Keep the best one back: hand in the cheaper ones the player picked.
            var picked = helmets.Take(need).Select(i => i.Id).ToArray();
            Assert.That(model.JoinDepositQueue(0, picked), Is.True);
            Assert.That(model.CompleteDeposit(0, 1).accepted, Is.EqualTo(need));
            Assert.That(model.Player(0).Deposited, Is.EquivalentTo(picked));
            Assert.That(model.Player(0).Inventory, Is.EquivalentTo(new[] { helmets.Last().Id }));
            Assert.That(model.Player(0).DepositPicks, Is.Null);
            AssertOwnership(model);
        }

        [Test] public void DepositPicksMustBeCarriedAndFitTheList()
        {
            var model = Round();
            var carried = model.Items.Values.First(i => i.Kind == ItemKind.Helmet);
            var other = model.Items.Values.Where(i => i.Kind == ItemKind.Helmet).Skip(1).First();
            Assert.That(model.TakeWorldItem(0, carried.Id), Is.True);
            Assert.That(model.JoinDepositQueue(0, new[] { other.Id }), Is.False, "an item in someone else's hands or the world");
            Assert.That(model.JoinDepositQueue(0, new int[0]), Is.False, "nothing picked");
            Assert.That(model.JoinDepositQueue(0, new[] { carried.Id }), Is.True);
        }

        [Test] public void DroppedItemsAndToolsAreGoneForGood()
        {
            var model = Round();
            var item = model.Items.Values.First();
            Assert.That(model.BuyTools(0, 2, 1), Is.True);
            Assert.That(model.TakeWorldItem(0, item.Id), Is.True);
            Assert.That(model.DropItem(1, item.Id), Is.False, "only the carrier can drop it");
            Assert.That(model.DropItem(0, item.Id), Is.True);
            Assert.That(item.Location, Is.EqualTo(LootLocation.Destroyed));
            Assert.That(model.Player(0).Inventory, Is.Empty);
            Assert.That(model.TakeWorldItem(1, item.Id), Is.False, "not back in the world");
            Assert.That(model.DropItem(0, item.Id), Is.False);
            Assert.That(model.DropTool(0, false), Is.True);
            Assert.That(model.DropTool(0, true), Is.True);
            Assert.That(model.DropTool(0, true), Is.False);
            Assert.That(model.SlotsUsed(0), Is.EqualTo(1));
            AssertOwnership(model);
        }

        [Test] public void NothingCanBeDroppedWhileQueuedAtTheDeposit()
        {
            var model = Round();
            var helmet = model.Items.Values.First(i => i.Kind == ItemKind.Helmet);
            Assert.That(model.BuyTools(0, 1, 0), Is.True);
            Assert.That(model.TakeWorldItem(0, helmet.Id), Is.True);
            Assert.That(model.JoinDepositQueue(0), Is.True);
            Assert.That(model.DropItem(0, helmet.Id), Is.False);
            Assert.That(model.DropTool(0, false), Is.False);
        }

        [Test] public void CaptureReturnsCarriedLootToExactOriginAndPreservesSecuredLoot()
        {
            var model = Round(); var secured = model.Items.Values.First();
            model.TakeWorldItem(0, secured.Id); model.JoinDepositQueue(0); model.CompleteDeposit(0, 1);
            var carried = model.Items.Values.Where(i => i.Location == LootLocation.World).Take(3).ToArray();
            var homes = carried.Select(i => (i.Id, i.HomeStationId, i.BikeId)).ToArray();
            model.BuyTools(0, 1, 1);
            foreach (var item in carried) model.TakeWorldItem(0, item.Id, 14);
            int score = model.Score(0);
            Assert.That(model.Capture(0, 2, 4), Is.True);
            Assert.That(model.SlotsUsed(0), Is.Zero);
            Assert.That(model.CanAct(0, 5.999), Is.False); Assert.That(model.CanAct(0, 6), Is.True);
            foreach (var home in homes)
            {
                var item = model.Item(home.Id);
                Assert.That(item.Location, Is.EqualTo(LootLocation.World));
                Assert.That((item.HomeStationId, item.BikeId), Is.EqualTo((home.HomeStationId, home.BikeId)));
                Assert.That(item.ToolCost, Is.Zero); Assert.That(item.ToolPayer, Is.Null);
            }
            Assert.That(secured.Location, Is.EqualTo(LootLocation.Deposited));
            Assert.That(model.Score(0), Is.EqualTo(score));
            AssertOwnership(model);
        }

        [Test] public void TheftRequiresCurrentVictimOwnershipAndTransfersOnlySelectedItem()
        {
            var model = Round(); var loot = model.Items.Values.Take(3).ToArray();
            foreach (var item in loot) model.TakeWorldItem(0, item.Id);
            Assert.That(model.TrySteal(1, 2, loot[1].Id), Is.False);
            Assert.That(model.TrySteal(0, 0, loot[1].Id), Is.False);
            Assert.That(model.TrySteal(1, 0, -1), Is.False);
            Assert.That(model.TrySteal(1, 0, loot[1].Id), Is.True);
            Assert.That(model.Player(1).Inventory, Is.EqualTo(new[] { loot[1].Id }));
            Assert.That(model.Player(0).Inventory, Is.EqualTo(new[] { loot[0].Id, loot[2].Id }));
            Assert.That(model.TrySteal(2, 0, loot[1].Id), Is.False);
            AssertOwnership(model);
        }

        [Test] public void FailedFullBagTheftAndProtectedTransactionsLeaveBothBagsUnchanged()
        {
            var model = Round(); var loot = model.Items.Values.Take(11).ToArray();
            model.TakeWorldItem(0, loot[0].Id);
            foreach (var item in loot.Skip(1)) model.TakeWorldItem(1, item.Id);
            var victim = model.Player(0).Inventory.ToArray(); var thief = model.Player(1).Inventory.ToArray();
            Assert.That(model.TrySteal(1, 0, loot[0].Id), Is.False);
            Assert.That(model.Player(0).Inventory, Is.EqualTo(victim)); Assert.That(model.Player(1).Inventory, Is.EqualTo(thief));
            Assert.That(model.JoinDepositQueue(0), Is.True);
            Assert.That(model.TrySteal(2, 0, loot[0].Id), Is.False);
            Assert.That(model.Capture(0, 2, 4), Is.False);
            Assert.That(model.Player(0).Inventory, Is.EqualTo(victim));
            AssertOwnership(model);
        }

        [Test] public void DisconnectReturnsOnlyCurrentCarriedLootAndInvalidatesOldVictim()
        {
            var model = Round(); var loot = model.Items.Values.Take(2).ToArray();
            model.TakeWorldItem(0, loot[0].Id); model.TakeWorldItem(0, loot[1].Id);
            model.TrySteal(1, 0, loot[0].Id); model.RemovePlayer(0);
            Assert.That(loot[0].Holder, Is.EqualTo(1UL));
            Assert.That(loot[1].Location, Is.EqualTo(LootLocation.World));
            Assert.That(model.TrySteal(2, 0, loot[1].Id), Is.False);
            Assert.That(model.TakeWorldItem(0, loot[1].Id), Is.False);
            AssertOwnership(model);
        }

        [Test] public void RoundResetRegeneratesRegistryAndResetsInventoryToolsWeatherAndLocks()
        {
            var model = Round(PlayerCharacter.Carrier);
            var item = model.Items.Values.First(); model.TakeWorldItem(0, item.Id);
            model.JoinDepositQueue(0); model.CompleteDeposit(0, 1);
            model.BuyTools(0, 1, 1); model.SetStamina(0, 0, true);
            foreach (var bike in model.Bikes.Values) bike.TrunkOpen = true;
            Assert.That(model.Weather, Is.EqualTo(1));
            Assert.That(model.Advance(200), Is.True);
            Assert.That(model.StartNextRound(201, 200, 0), Is.True);
            Assert.That(model.Weather, Is.Zero);
            Assert.That(model.Items.Count, Is.EqualTo(198));
            Assert.That(model.Items.Values.All(i => i.Location == LootLocation.World && i.ToolPayer == null), Is.True);
            Assert.That(model.Bikes.Values.All(b => !b.TrunkOpen), Is.True);
            foreach (var player in model.Players.Values)
            {
                Assert.That(model.SlotsUsed(player.Id), Is.Zero); Assert.That(player.Deposited, Is.Empty);
                Assert.That(player.Stamina, Is.EqualTo(100)); Assert.That(player.SprintLocked, Is.False);
                Assert.That(player.StunnedUntil, Is.Zero); Assert.That(player.Queued, Is.False);
            }
            Assert.That(model.Player(0).Character, Is.EqualTo(PlayerCharacter.Carrier));
            AssertOwnership(model);
        }
    }
}
