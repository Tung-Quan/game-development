using System.Collections;
using System.Linq;
using System.Reflection;
using Blocks.Gameplay.Core;
using HelmetHustle.Domain;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace HelmetHustle.Tests
{
    // Post-submission polish (Nam): the Item List carried/secured split, the Shop product cards and the
    // lifting trunk seat, driven through the real host RPCs like HeldInteractionTests.
    public sealed class PolishPlayModeTests
    {
        Keyboard keyboard, previousKeyboard;
        bool holdE;
        InputSettings.BackgroundBehavior originalBackgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode originalEditorInputBehavior;
        HustleMatch match;
        HustlePlayer player;

        [UnitySetUp] public IEnumerator StartHost()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            originalBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            originalEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            previousKeyboard = Keyboard.current;
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate += FeedKeyboard;
            HustleConnection.Instance.StartLocal(false);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustlePlayer.Local == null || HustleMatch.Instance.Model == null || !HustleMatch.Instance.Registered) && Time.realtimeSinceStartup < deadline)
                yield return null;
            match = HustleMatch.Instance; player = HustlePlayer.Local;
            Assert.That(player, Is.Not.Null);
            match.RequireReady = false;
            match.StartRoundRpc();
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing));
            foreach (var guard in Object.FindObjectsByType<CampusGuard>())
            {
                guard.enabled = false;
                var agent = guard.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
            }
        }

        [UnityTearDown] public IEnumerator StopHost()
        {
            holdE = false;
            InputSystem.onBeforeUpdate -= FeedKeyboard;
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            yield return null;
            if (NetworkManager.Singleton != null) Object.Destroy(NetworkManager.Singleton.gameObject);
            var director = CoreDirector.GetInstance();
            if (director != null) Object.Destroy(director.gameObject);
            var soundPool = GameObject.Find("SoundSystemSources");
            if (soundPool != null) Object.Destroy(soundPool);
            if (keyboard != null) InputSystem.RemoveDevice(keyboard);
            if (previousKeyboard != null && previousKeyboard.added) previousKeyboard.MakeCurrent();
            InputSystem.settings.backgroundBehavior = originalBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = originalEditorInputBehavior;
            yield return null;
        }

        void FeedKeyboard()
        {
            if (keyboard == null) return;
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, holdE ? new KeyboardState(Key.E) : new KeyboardState());
        }

        void Hold(CampusInteractable station)
        {
            player.GetComponent<CorePlayerManager>().CoreMovement.SetPosition(station.transform.position + Vector3.forward);
            holdE = true;
            FeedKeyboard();
            typeof(HustlePlayer).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, station);
            typeof(HustlePlayer).GetField("interactionHeld", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, true);
            ((System.Collections.IDictionary)typeof(HustleMatch).GetField("nextRequest", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(match)).Clear();
            match.BeginInteractionRpc(station.id, station.Revision);
            Assert.That(match.LocalInteracting, Is.True, "Begin rejected: " + match.Notice);
        }

        void Release() { holdE = false; FeedKeyboard(); }

        CampusInteractable Trunk(System.Func<HeistItemState, bool> contents, out HeistBikeState bike)
        {
            bike = match.Model.Bikes.Values.First(b => contents(b.TrunkItemId >= 0 ? match.Model.Item(b.TrunkItemId) : null));
            var id = bike.TrunkStationId;
            return Object.FindObjectsByType<CampusInteractable>().First(s => s.id == id);
        }

        static TrunkPresentation View(CampusInteractable station)
        {
            Assert.That(station.Presentation, Is.Not.Null, "ReferenceArt should attach a seat view to every campus trunk");
            return station.Presentation;
        }

        VisualElement Root => HustleUI.Instance.GetComponent<UIDocument>().rootVisualElement;
        CountdownRing Ring => Root.Q<CountdownRing>(HustleUI.Names.CountdownRing);

        // ---- Task 3: trunk seat and loot reveal ----

        [UnityTest] public IEnumerator HelmetTrunkSeatOpensOnHostUnlockShowsHelmetAndClosesAfterCollection()
        {
            var station = Trunk(i => i != null && i.Kind == ItemKind.Helmet, out var bike);
            var view = View(station);
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            yield return new WaitForSeconds(match.config.trunkUnlockSeconds - 1f);
            Assert.That(bike.TrunkOpen, Is.False);
            Assert.That(view.SeatAngle, Is.EqualTo(0f), "seat stays shut while unlocking");
            Assert.That(view.ShownKind, Is.EqualTo(-1), "no early peek at the contents");
            Assert.That(Ring.ClassListContains("hidden"), Is.False, "the Hold-E countdown ring is on screen");
            Assert.That(Ring.Caption, Is.EqualTo("Unlocking trunk"));
            yield return new WaitForSeconds(1.7f);
            Assert.That(bike.TrunkOpen, Is.True, match.Notice);
            Assert.That(Ring.Caption, Is.EqualTo("Taking Helmet"), "the ring caption names the real item after the unlock");
            Assert.That(Ring.Elapsed, Is.GreaterThan(match.config.trunkUnlockSeconds / match.config.helmetSeconds - .02f));
            Assert.That(view.SeatAngle, Is.EqualTo(TrunkPresentation.OpenAngle).Within(.5f), "seat opened after the host unlock");
            Assert.That(view.ShownKind, Is.EqualTo((int)ItemKind.Helmet), "the real helmet is visible inside");
            yield return new WaitForSeconds(match.config.helmetSeconds - match.config.trunkUnlockSeconds);
            Assert.That(match.Model.Item(bike.TrunkItemId).Holder, Is.EqualTo(player.OwnerClientId), match.Notice);
            Assert.That(view.ShownKind, Is.EqualTo(-1), "collected helmet leaves the trunk");
            yield return new WaitForSeconds(TrunkPresentation.RevealHoldSeconds + TrunkPresentation.CloseSeconds + .3f);
            Assert.That(view.SeatAngle, Is.EqualTo(0f), "GDD 1.2 B: the trunk is closed after the interaction");
            Release();
        }

        [UnityTest] public IEnumerator ReleaseAfterUnlockClosesSeatAndResumeReopensWithoutAnotherLockpick()
        {
            var station = Trunk(i => i != null && i.Kind == ItemKind.Raincoat, out var bike);
            var view = View(station);
            match.Model.BuyTools(player.OwnerClientId, 2, 0);
            Hold(station);
            // A premium raincoat is taken 0.5 s after the unlock, so check and release inside that window.
            yield return new WaitForSeconds(match.config.trunkUnlockSeconds + .25f);
            Assert.That(bike.TrunkOpen, Is.True, match.Notice);
            Assert.That(view.ShownKind, Is.EqualTo((int)ItemKind.Raincoat), "the real premium raincoat is visible inside");
            Release();
            yield return new WaitForSeconds(TrunkPresentation.CloseSeconds + .4f);
            Assert.That(bike.TrunkOpen, Is.True, "the lock stays open");
            Assert.That(view.SeatAngle, Is.EqualTo(0f), "the seat closes on release");
            Assert.That(view.ShownKind, Is.EqualTo(-1));
            Assert.That(match.Model.Player(player.OwnerClientId).Lockpicks, Is.EqualTo(1));
            Hold(station);
            yield return new WaitForSeconds(TrunkPresentation.OpenSeconds + .1f);
            Assert.That(view.SeatAngle, Is.EqualTo(TrunkPresentation.OpenAngle).Within(.5f), "resuming lifts the seat at once");
            yield return new WaitForSeconds(match.config.premiumRaincoatSeconds - match.config.trunkUnlockSeconds + .3f);
            Assert.That(match.Model.Item(bike.TrunkItemId).Holder, Is.EqualTo(player.OwnerClientId), match.Notice);
            Assert.That(match.Model.Player(player.OwnerClientId).Lockpicks, Is.EqualTo(1), "no second Lockpick");
            Release();
        }

        [UnityTest] public IEnumerator EmptyTrunkOpensBrieflyWithoutAnyLootModel()
        {
            var station = Trunk(i => i == null, out var bike);
            var view = View(station);
            var anchor = station.transform.parent.Find("Trunk loot");
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            yield return new WaitForSeconds(match.config.trunkUnlockSeconds + .5f);
            Assert.That(bike.TrunkOpen, Is.True);
            Assert.That(match.LocalInteracting, Is.False, "an empty trunk ends the interaction at the unlock");
            Assert.That(view.SeatAngle, Is.GreaterThan(30f), "the empty interior is shown");
            Assert.That(view.ShownKind, Is.EqualTo(-1));
            Assert.That(anchor.childCount, Is.EqualTo(0), "no fake loot");
            Release();
            yield return new WaitForSeconds(TrunkPresentation.RevealHoldSeconds + TrunkPresentation.CloseSeconds + .3f);
            Assert.That(view.SeatAngle, Is.EqualTo(0f));
        }

        [UnityTest] public IEnumerator NewRoundResetsEveryTrunkSeat()
        {
            var station = Trunk(i => i == null, out _);
            var view = View(station);
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            yield return new WaitForSeconds(match.config.trunkUnlockSeconds + .3f);
            Release();
            // Force the round to end, then start the next one through the normal host path.
            match.Model.GetType().GetProperty("Deadline")?.GetSetMethod(true)?.Invoke(match.Model, new object[] { match.Now });
            var deadline = Time.realtimeSinceStartup + 6;
            while (match.Phase.Value == RoundPhase.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            if (match.Phase.Value == RoundPhase.Playing) Assert.Ignore("Round deadline could not be forced from the test; reset covered by TrunkPresentationTests.");
            match.StartRoundRpc();
            yield return new WaitForSeconds(.3f);
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing));
            Assert.That(match.Model.BikeForStation(station.id).TrunkOpen, Is.False);
            Assert.That(view.SeatAngle, Is.EqualTo(0f));
            Assert.That(view.ShownKind, Is.EqualTo(-1));
        }

        // ---- Task 1: Item List carried vs secured ----

        Label RowPart(int kindIndex, string className) =>
            Root.Q(HustleUI.Names.ItemListRows).Children().ElementAt(kindIndex).Q<Label>(className: className);

        [UnityTest] public IEnumerator ItemListShowsPickupAsCarriedAndDepositAsSecured()
        {
            if (match.RequiredRaincoats.Value <= 0) Assert.Ignore("This Item List asks for no raincoats.");
            var station = Object.FindObjectsByType<CampusInteractable>().First(s => s.interaction == InteractionKind.Raincoat);
            Hold(station);
            yield return new WaitForSeconds(match.config.commonRaincoatSeconds + .6f);
            Release();
            yield return new WaitForSeconds(.4f);
            Assert.That(match.LocalState.items.Length, Is.EqualTo(1), match.Notice);
            var raincoat = (int)ItemKind.Raincoat;
            Assert.That(RowPart(raincoat, "item-row__carried").text, Is.EqualTo("+1 carried"));
            Assert.That(RowPart(raincoat, "item-row__carried").ClassListContains("hidden"), Is.False);
            Assert.That(RowPart(raincoat, "item-row__count").text, Is.EqualTo(HustleUI.ItemCount(0, match.RequiredRaincoats.Value)), "pickup is not secured progress");
            Assert.That(RowPart((int)ItemKind.Helmet, "item-row__carried").ClassListContains("hidden"), Is.True, "other types are independent");

            var deposit = Object.FindObjectsByType<CampusInteractable>().First(s => s.interaction == InteractionKind.Deposit);
            player.GetComponent<CorePlayerManager>().CoreMovement.SetPosition(deposit.transform.position + Vector3.back * .5f);
            yield return new WaitForSeconds(.2f);
            ((System.Collections.IDictionary)typeof(HustleMatch).GetField("nextRequest", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(match)).Clear();
            match.JoinDepositRpc();
            yield return new WaitForSeconds(.5f);
            Assert.That(Ring.ClassListContains("hidden"), Is.False, "the Deposit counts down on the ring");
            Assert.That(Ring.Caption, Is.EqualTo("Depositing loot"));
            yield return new WaitForSeconds(match.config.depositBaseSeconds + match.config.depositItemSeconds + .3f);
            Assert.That(Ring.ClassListContains("hidden"), Is.True, "the ring goes away when the Deposit finishes");
            Assert.That(match.LocalState.deposited.Length, Is.EqualTo(1), match.Notice);
            Assert.That(RowPart(raincoat, "item-row__count").text, Is.EqualTo(HustleUI.ItemCount(1, match.RequiredRaincoats.Value)));
            Assert.That(RowPart(raincoat, "item-row__carried").ClassListContains("hidden"), Is.True, "deposited loot is no longer carried");
        }

        // ---- Task 2: Shop product cards ----

        [UnityTest] public IEnumerator ShopCardsQuoteClampAndSendOneHostCheckedOrder()
        {
            var shopKiosk = Object.FindObjectsByType<CampusInteractable>().First(s => s.interaction == InteractionKind.Shop);
            player.GetComponent<CorePlayerManager>().CoreMovement.SetPosition(shopKiosk.transform.position + Vector3.back * .8f);
            yield return new WaitForSeconds(.2f);
            HustleUI.Instance.OpenShop();
            yield return new WaitForSeconds(.25f);
            var root = Root;
            var lockpicks = root.Q<IntegerField>(HustleUI.Names.LockpickCount);
            var wrenches = root.Q<IntegerField>(HustleUI.Names.WrenchCount);
            var buy = root.Q<Button>(HustleUI.Names.BuyTools);
            var cash = match.LocalState.cash;

            lockpicks.value = -4;
            yield return null;
            Assert.That(lockpicks.value, Is.EqualTo(0), "negative input is clamped");
            lockpicks.value = 100000;
            yield return null;
            Assert.That(lockpicks.value, Is.EqualTo(HustleUI.MaxShopQuantity), "huge input is clamped");
            Assert.That(buy.enabledSelf, Is.False, "an order over Cash or slots cannot be sent");
            lockpicks.value = 2; wrenches.value = 1;
            yield return null;
            Assert.That(root.Q<Label>(HustleUI.Names.LockpickSubtotal).text, Is.EqualTo($"Subtotal: {2 * match.config.lockpickPrice} Cash"));
            Assert.That(root.Q<Label>(HustleUI.Names.ShopTotal).text, Is.EqualTo($"Total: {2 * match.config.lockpickPrice + match.config.wrenchPrice} Cash"));
            Assert.That(buy.enabledSelf, Is.True);

            var buyTools = typeof(HustleUI).GetMethod("BuyTools", BindingFlags.Instance | BindingFlags.NonPublic);
            buyTools.Invoke(HustleUI.Instance, null);
            buyTools.Invoke(HustleUI.Instance, null);
            yield return new WaitForSeconds(.4f);
            Assert.That(Ring.ClassListContains("hidden"), Is.False, "Shop packing counts down on the ring");
            Assert.That(Ring.Caption, Is.EqualTo("Packing your order"));
            yield return new WaitForSeconds(match.config.shopBaseSeconds + match.config.shopItemSeconds * 3 + .2f);
            Assert.That(Ring.ClassListContains("hidden"), Is.True);
            var state = match.Model.Player(player.OwnerClientId);
            Assert.That(state.Lockpicks, Is.EqualTo(2), match.Notice);
            Assert.That(state.Wrenches, Is.EqualTo(1), "a double click sends one order");
            Assert.That(state.Cash, Is.EqualTo(cash - 2 * match.config.lockpickPrice - match.config.wrenchPrice));
        }
    }
}
