using System.Collections;
using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HelmetHustle.Tests
{
    // Backpack (B) drops and the Deposit hand-in list, through the real RPCs on a local host.
    public sealed class BackpackPlayModeTests
    {
        HustleMatch match;
        ulong id;

        [UnitySetUp] public IEnumerator StartHost()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            HustleConnection.Instance.StartLocal(false);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustlePlayer.Local == null || HustleMatch.Instance.Model == null || !HustleMatch.Instance.Registered) && Time.realtimeSinceStartup < deadline)
                yield return null;
            match = HustleMatch.Instance;
            Assert.That(HustlePlayer.Local, Is.Not.Null);
            match.RequireReady = false;
            match.StartRoundRpc();
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing));
            id = HustlePlayer.Local.OwnerClientId;
        }

        [UnityTearDown] public IEnumerator StopHost()
        {
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            yield return null;
            if (NetworkManager.Singleton != null) Object.Destroy(NetworkManager.Singleton.gameObject);
            var director = Blocks.Gameplay.Core.CoreDirector.GetInstance();
            if (director != null) Object.Destroy(director.gameObject);
            var soundPool = GameObject.Find("SoundSystemSources");
            if (soundPool != null) Object.Destroy(soundPool);
            yield return null;
        }

        [UnityTest] public IEnumerator DroppedItemsAndToolsLeaveTheBackpackForGood()
        {
            var model = match.Model;
            var item = model.Items.Values.First(i => i.Location == LootLocation.World);
            Assert.That(model.BuyTools(id, 1, 1), Is.True);
            Assert.That(model.TakeWorldItem(id, item.Id), Is.True);
            match.DropItemRpc(item.Id);
            yield return new WaitForSeconds(.15f);
            match.DropToolRpc(1, 1);
            yield return new WaitForSeconds(.3f);
            Assert.That(item.Location, Is.EqualTo(LootLocation.Destroyed));
            Assert.That(model.Player(id).Wrenches, Is.Zero);
            Assert.That(model.Player(id).Lockpicks, Is.EqualTo(1));
            Assert.That(match.LocalState.items, Is.Empty, "the client sees the item gone");
            Assert.That(match.LocalState.wrenches, Is.Zero);
            Assert.That(HustlePlayer.Local.CarryCount.Value, Is.Zero);
        }

        [UnityTest] public IEnumerator DepositChoiceIsOfferedOnlyWhenThereAreTooManyAndHandsInThePicks()
        {
            var model = match.Model;
            var kind = new[] { ItemKind.Helmet, ItemKind.Raincoat, ItemKind.Mirror }.First(k => model.Required(k) > 0);
            var need = model.Required(kind);
            var loot = model.Items.Values.Where(i => i.Kind == kind && i.Location == LootLocation.World).OrderBy(i => i.Value).Take(need + 1).ToArray();
            foreach (var item in loot.Take(need)) Assert.That(model.TakeWorldItem(id, item.Id), Is.True);
            yield return Publish();
            Assert.That(HustleUI.Instance.NeedsDepositChoice(match), Is.False, "exactly what the list needs: no choice");
            Assert.That(model.TakeWorldItem(id, loot[need].Id), Is.True);
            yield return Publish();
            Assert.That(HustleUI.Instance.NeedsDepositChoice(match), Is.True, "one more than the list needs");

            // Hand in the cheapest ones and keep the best one back.
            HustlePlayer.Local.GetComponent<Blocks.Gameplay.Core.CorePlayerManager>().CoreMovement.SetPosition(
                Object.FindObjectsByType<CampusInteractable>().First(s => s.interaction == InteractionKind.Deposit).transform.position + Vector3.forward);
            yield return new WaitForSeconds(.3f);
            var picks = loot.Take(need).Select(i => i.Id).ToArray();
            match.JoinDepositWithRpc(picks);
            var deadline = Time.realtimeSinceStartup + 10 + need;
            while (model.Player(id).Deposited.Count < need && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(model.Player(id).Deposited, Is.EquivalentTo(picks), match.Notice);
            Assert.That(model.Player(id).Inventory, Is.EquivalentTo(new[] { loot[need].Id }));
        }

        IEnumerator Publish()
        {
            typeof(HustleMatch).GetMethod("Publish", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(match, null);
            yield return new WaitForSeconds(.2f);
        }
    }
}
