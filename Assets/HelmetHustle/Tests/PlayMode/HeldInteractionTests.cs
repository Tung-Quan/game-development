using System.Collections;
using System.Collections.Generic;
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
    public sealed class HeldInteractionTests
    {
        Keyboard keyboard;
        Keyboard previousKeyboard;
        bool holdE;
        bool holdSprint;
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
            while ((HustlePlayer.Local == null || HustleMatch.Instance.Model == null ||
                !HustleMatch.Instance.Registered) && Time.realtimeSinceStartup < deadline)
                yield return null;
            match = HustleMatch.Instance; player = HustlePlayer.Local;
            Assert.That(player, Is.Not.Null);
            Assert.That(match.Registered, Is.True);
            if (TestContext.CurrentContext.Test.Name.StartsWith("HostTheft"))
            {
                Assert.That(match.Model.AddPlayer(1, "Synthetic victim"), Is.True);
                Assert.That(match.Model.AddPlayer(2, "Independent target"), Is.True);
            }
            if (TestContext.CurrentContext.Test.Name.Contains("Technician"))
            {
                match.SelectCharacterRpc((int)PlayerCharacter.Technician);
                yield return new WaitForSeconds(.12f);
            }
            // These tests host alone, so the lobby ready rule (GDD 1.7) is switched off.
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

        void FeedKeyboard()
        {
            if (keyboard == null) return;
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, holdSprint ? new KeyboardState(Key.W, Key.LeftShift) : holdE ? new KeyboardState(Key.E) : new KeyboardState());
        }

        void Hold(CampusInteractable station)
        {
            player.GetComponent<CorePlayerManager>().CoreMovement.SetPosition(station.transform.position + Vector3.forward);
            holdE = true;
            FeedKeyboard();
            // Seed the selected target and pending local hold, then use the real host RPC and Update heartbeat.
            // This isolates ACK handling from camera aiming and NPC interference.
            typeof(HustlePlayer).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, station);
            typeof(HustlePlayer).GetField("interactionHeld", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, true);
            match.BeginInteractionRpc(station.id, station.Revision);
            Assert.That(match.LocalInteracting, Is.True, "Begin rejected: " + match.Notice + " position=" + player.transform.position + " station=" + station.transform.position);
        }

        ProgressBar Bar(string name) => HustleUI.Instance.GetComponent<UIDocument>().rootVisualElement.Q<ProgressBar>(name);

        void AssertBarsHidden()
        {
            foreach (var name in new[] { HustleUI.Names.CollectionProgress, HustleUI.Names.TheftProgress })
            {
                Assert.That(Bar(name).ClassListContains("hidden"), Is.True, name);
                Assert.That(Bar(name).value, Is.Zero, name);
            }
        }

        [UnityTest] public IEnumerator TheftBarTracksReplicatedTimingBetweenHudRefreshes()
        {
            // Send the production targeted ACK, without depending on a second avatar or local predicted input.
            var ui = HustleUI.Instance;
            typeof(HustleUI).GetField("nextRefresh", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(ui, float.PositiveInfinity);
            var start = match.Now - .2;
            InvokeMatch("ActionStateRpc", true, start, (double)match.config.stealSeconds,
                (RpcParams)match.RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));
            yield return null;
            var theft = Bar(HustleUI.Names.TheftProgress);
            Assert.That(theft.ClassListContains("hidden"), Is.False);
            Assert.That(Bar(HustleUI.Names.CollectionProgress).ClassListContains("hidden"), Is.True);
            var initial = theft.value;
            Assert.That(initial, Is.GreaterThan(0));
            yield return null;
            Assert.That(theft.value, Is.GreaterThan(initial));
            InvokeMatch("ActionStateRpc", false, 0d, 0d,
                (RpcParams)match.RpcTarget.Single(player.OwnerClientId, RpcTargetUse.Temp));
            yield return null;
            AssertBarsHidden();
        }

        [UnityTest] public IEnumerator OutsideRaincoatSurvivesAckAndCompletesThroughPlayerHeartbeat()
        {
            var station = Object.FindObjectsByType<CampusInteractable>().First(s => s.interaction == InteractionKind.Raincoat);
            Hold(station);
            yield return new WaitForSeconds(.7f);
            Assert.That(match.LocalInteracting, Is.True, "Host ACK must lock movement without cancelling the hold. Notice=" + match.Notice + " position=" + player.transform.position + " E=" + keyboard.eKey.isPressed);
            Assert.That(Bar(HustleUI.Names.CollectionProgress).value, Is.InRange(.01f, 99.99f));
            Assert.That(Bar(HustleUI.Names.TheftProgress).ClassListContains("hidden"), Is.True);
            yield return new WaitForSeconds(match.config.commonRaincoatSeconds + .5f);
            Assert.That(match.Model.Player(player.OwnerClientId).Inventory.Count, Is.EqualTo(1));
            Assert.That(match.LocalInteracting, Is.False);
            Assert.That(match.Notice, Does.StartWith("Collected Raincoat."));

            holdE = false;
            FeedKeyboard();
            yield return new WaitForSeconds(.2f);
            Assert.That(match.Notice, Does.StartWith("Collected Raincoat."),
                "Releasing E after pickup must keep the collection notice.");
            Assert.That(match.Model.Player(player.OwnerClientId).Inventory.Count, Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator GuardBarksShareOneSourceAndRespectPriority()
        {
            var audio = AudioManager.Instance;
            var dialogue = audio.GetComponentsInChildren<AudioSource>().Single(s => s.name == "Guard dialogue");
            var listener = Object.FindAnyObjectByType<AudioListener>();
            Assert.That(listener, Is.Not.Null);
            var position = listener.transform.position + Vector3.forward;

            AudioManager.PlayGuardBark(GuardMode.Investigate, position);
            Assert.That(dialogue.clip.name, Is.EqualTo("Investigate"));
            AudioManager.PlayGuardBark(GuardMode.Capture, position + Vector3.forward * 100);
            Assert.That(dialogue.clip.name, Is.EqualTo("Investigate"), "An inaudible guard must not interrupt a nearby one.");

            AudioManager.PlayGuardBark(GuardMode.Warning, position);
            Assert.That(dialogue.clip.name, Is.EqualTo("Chase"));
            AudioManager.PlayGuardBark(GuardMode.Capture, position);
            AudioManager.PlayGuardBark(GuardMode.Investigate, position);
            yield return null;
            Assert.That(dialogue.clip.name, Is.EqualTo("Capture"));
            var playingBarks = audio.GetComponentsInChildren<AudioSource>().Where(s =>
                s.isPlaying && s.clip != null && s.clip.name is "Investigate" or "Chase" or "Capture");
            Assert.That(playingBarks.ToArray(), Is.EqualTo(new[] { dialogue }));
        }

        [UnityTest] public IEnumerator UnlockThenReleaseKeepsLockAndResumeDoesNotConsumeAnotherTool()
        {
            var bike = match.Model.Bikes.Values.First(b => b.TrunkItemId >= 0 && match.Model.Item(b.TrunkItemId).Kind == ItemKind.Helmet);
            var station = Object.FindObjectsByType<CampusInteractable>().First(s => s.id == bike.TrunkStationId);
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            yield return new WaitForSeconds(match.config.trunkUnlockSeconds + .15f);
            holdE = false;
            FeedKeyboard();
            yield return new WaitForSeconds(.2f);
            Assert.That(bike.TrunkOpen, Is.True, "Unlock failed: " + match.Notice + " position=" + player.transform.position + " E=" + keyboard.eKey.isPressed);
            Assert.That(match.Model.Player(player.OwnerClientId).Lockpicks, Is.Zero);
            Assert.That(match.Model.Item(bike.TrunkItemId).Location, Is.EqualTo(LootLocation.World));
            Hold(station);
            yield return new WaitForSeconds(match.config.helmetSeconds - match.config.trunkUnlockSeconds + .5f);
            Assert.That(match.Model.Item(bike.TrunkItemId).Holder, Is.EqualTo(player.OwnerClientId));
            Assert.That(match.Model.Player(player.OwnerClientId).Lockpicks, Is.Zero);
        }

        [UnityTest] public IEnumerator EarlyReleaseCancelsWithoutConsumingLockpick()
        {
            var bike = match.Model.Bikes.Values.First();
            var station = Object.FindObjectsByType<CampusInteractable>().First(x => x.id == bike.TrunkStationId);
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            yield return new WaitForSeconds(.25f);
            holdE = false;
            yield return new WaitForSeconds(.25f);
            Assert.That(match.LocalInteracting, Is.False);
            Assert.That(match.Notice, Is.EqualTo("Interaction cancelled."));
            Assert.That(bike.TrunkOpen, Is.False);
            Assert.That(match.Model.Player(player.OwnerClientId).Lockpicks, Is.EqualTo(1));
            AssertBarsHidden();
        }

        [UnityTest] public IEnumerator TechnicianHelmetUsesPointEightMultiplier()
        {
            var bike = match.Model.Bikes.Values.First(b => b.TrunkItemId >= 0 && match.Model.Item(b.TrunkItemId).Kind == ItemKind.Helmet);
            var station = Object.FindObjectsByType<CampusInteractable>().First(x => x.id == bike.TrunkStationId);
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            Assert.That(match.LocalInteractionDuration, Is.EqualTo(8.8).Within(.02));
            yield return new WaitForSeconds(5.8f);
            Assert.That(bike.TrunkOpen, Is.False);
            yield return new WaitForSeconds(.4f);
            Assert.That(bike.TrunkOpen, Is.True);
            yield return new WaitForSeconds(3f);
            Assert.That(match.Model.Item(bike.TrunkItemId).Holder, Is.EqualTo(player.OwnerClientId));
        }

        [UnityTest] public IEnumerator SlipRejectsWalkingAndSunnyAndEvaluatesRainEntryOnlyOnce()
        {
            player.enabled = false;
            var region = new GameObject("Temporary slip test volume");
            region.transform.position = new Vector3(0, 0, -35);
            var box = region.AddComponent<BoxCollider>(); box.isTrigger = true; box.center = Vector3.up; box.size = new Vector3(2, 2, 2);
            region.AddComponent<CampusSlipperyArea>().areaId = 900001;
            var motor = player.GetComponent<CorePlayerManager>().CoreMovement;
            var randomState = Random.state;
            try
            {
                for (int scenario = 0; scenario < 3; scenario++)
                {
                    motor.SetPosition(new Vector3(4, .15f, -35));
                    match.TickSlipAreas(player);
                    yield return new WaitForSeconds(.05f);
                    match.Weather.Value = scenario == 0 ? 0 : 1;
                    player.ServerSprinting.Value = scenario != 1;
                    motor.SetPosition(new Vector3(0, .15f, -35));
                    int seed = 0;
                    while (true) { Random.InitState(seed); if (Random.value < match.config.slipChance) break; seed++; }
                    Random.InitState(seed);
                    match.TickSlipAreas(player);
                    if (scenario < 2) Assert.That(player.StunnedUntil.Value, Is.Zero, "Sunny/walking must not slip even with a successful random sample.");
                    else
                    {
                        var stunned = player.StunnedUntil.Value;
                        Assert.That(stunned - match.Now, Is.EqualTo(match.config.slipSeconds).Within(.1));
                        for (int repeat = 0; repeat < 10; repeat++) match.SlipRpc(900001);
                        Assert.That(player.StunnedUntil.Value, Is.EqualTo(stunned));
                        yield return new WaitForSeconds(match.config.slipSeconds + .1f);
                        player.ServerSprinting.Value = true;
                        motor.SetPosition(new Vector3(.5f, .15f, -35));
                        match.TickSlipAreas(player);
                        Assert.That(player.StunnedUntil.Value, Is.EqualTo(stunned), "Staying inside must not reroll.");
                    }
                }
            }
            finally { Random.state = randomState; Object.Destroy(region); }
        }

        [UnityTest, Timeout(240000)] public IEnumerator NaturalRoundShopDepositCaptureAndReset()
        {
            var motor = player.GetComponent<CorePlayerManager>().CoreMovement;
            var shop = Object.FindObjectsByType<CampusInteractable>().First(x => x.interaction == InteractionKind.Shop);
            motor.SetPosition(shop.transform.position + Vector3.back);
            var cash = match.Model.Player(player.OwnerClientId).Cash;
            match.BuyToolsRpc(1, 0);
            yield return new WaitForSeconds(match.config.shopBaseSeconds + match.config.shopItemSeconds + .3f);
            Assert.That(match.Model.Player(player.OwnerClientId).Lockpicks, Is.EqualTo(1));
            Assert.That(match.Model.Player(player.OwnerClientId).Cash, Is.LessThan(cash));
            var coat = match.Model.Items.Values.First(x => x.Kind == ItemKind.Raincoat);
            Assert.That(match.Model.TakeWorldItem(player.OwnerClientId, coat.Id), Is.True);
            var deposit = Object.FindObjectsByType<CampusInteractable>().First(x => x.interaction == InteractionKind.Deposit);
            motor.SetPosition(deposit.transform.position + Vector3.back);
            match.JoinDepositRpc();
            Assert.That(match.IsQueueProtected(player.OwnerClientId), Is.True);
            match.Capture(player.OwnerClientId);
            Assert.That(match.Model.Player(player.OwnerClientId).Inventory.Count, Is.EqualTo(1), "Queue protection must reject capture.");
            yield return new WaitForSeconds(match.Model.DepositDuration(player.OwnerClientId) + .3f);
            Assert.That(coat.Location, Is.EqualTo(LootLocation.Deposited));
            var score = match.Model.Score(player.OwnerClientId);
            Assert.That(score, Is.GreaterThan(0));
            var carried = match.Model.Items.Values.First(x => x.Location == LootLocation.World);
            match.Model.TakeWorldItem(player.OwnerClientId, carried.Id);
            match.Capture(player.OwnerClientId);
            Assert.That(match.Model.Player(player.OwnerClientId).Inventory, Is.Empty);
            Assert.That(match.Model.Player(player.OwnerClientId).Lockpicks, Is.Zero);
            Assert.That(match.Model.Score(player.OwnerClientId), Is.EqualTo(score));
            yield return new WaitForSeconds(match.config.captureHoldSeconds + .3f);
            Assert.That(Vector3.Distance(player.transform.position, HustlePlayer.SpawnPoint(player.OwnerClientId)), Is.LessThan(1));
            Assert.That(match.Deadline.Value - match.Model.RoundStartTime, Is.EqualTo(200).Within(.01));
            var timeout = Time.realtimeSinceStartup + (float)match.Remaining + 5;
            while (match.Phase.Value == RoundPhase.Playing && Time.realtimeSinceStartup < timeout) yield return null;
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Results));
            Assert.That(match.ResultsJson.Value.Length, Is.GreaterThan(0));
            Assert.That(match.Model.Results.Single().TotalValue, Is.EqualTo(score));
            match.StartRoundRpc();
            Assert.That(match.RoundNumber.Value, Is.EqualTo(2));
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing));
            Assert.That(match.Model.Player(player.OwnerClientId).Inventory, Is.Empty);
            Assert.That(match.Model.Player(player.OwnerClientId).Deposited, Is.Empty);
            Assert.That(match.Model.Bikes.Values.All(x => !x.TrunkOpen && !x.ImpactTriggered && !x.AlarmTriggered), Is.True);
        }

        [UnityTest] public IEnumerator AlarmOnFirstTamperInvestigatesAndDoesNotReplayOnResume()
        {
            var bike = match.Model.Bikes.Values.First(x => x.AlarmAssigned);
            var station = Object.FindObjectsByType<CampusInteractable>().First(x => x.id == bike.TrunkStationId);
            var guard = Object.FindObjectsByType<CampusGuard>().First();
            guard.transform.position = station.transform.position + Vector3.right * 3;
            guard.Mode.Value = GuardMode.Patrol;
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            Assert.That(bike.AlarmTriggered, Is.True);
            Assert.That(bike.ImpactTriggered, Is.False);
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Investigate));
            yield return new WaitForSeconds(.15f);
            holdE = false;
            yield return new WaitForSeconds(.2f);
            guard.Mode.Value = GuardMode.Patrol;
            Hold(station);
            yield return new WaitForSeconds(.15f);
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Patrol), "The same alarm must not replay after cancel/resume.");
            Assert.That(bike.ImpactTriggered, Is.False, "Impact cannot fire before the unlock milestone.");
        }

        [UnityTest] public IEnumerator MirrorClangEmitsOnceAcrossCancelResumeAndCompletion()
        {
            var mirror = match.Model.Items.Values.FirstOrDefault(x => x.Kind == ItemKind.Mirror && x.MetalClangAssigned && !match.Model.Bikes[x.BikeId].AlarmAssigned);
            if (mirror == null) Assert.Ignore("This generated round has no non-alarm mirror with an assigned clang.");
            var station = Object.FindObjectsByType<CampusInteractable>().First(x => x.id == mirror.HomeStationId);
            var guard = Object.FindObjectsByType<CampusGuard>().First();
            guard.transform.position = station.transform.position + Vector3.right * 3;
            guard.Mode.Value = GuardMode.Patrol;
            match.Model.BuyTools(player.OwnerClientId, 0, 1);
            Hold(station);
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Investigate));
            Assert.That(mirror.MetalClangTriggered, Is.True);
            yield return new WaitForSeconds(.15f);
            holdE = false;
            yield return new WaitForSeconds(.2f);
            guard.Mode.Value = GuardMode.Patrol;
            Hold(station);
            yield return new WaitForSeconds(.15f);
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Patrol));
            yield return new WaitForSeconds(match.config.mirrorSeconds + .3f);
            Assert.That(mirror.Holder, Is.EqualTo(player.OwnerClientId));
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Patrol), "Completion must not emit another clang.");
            Assert.That(match.Model.Player(player.OwnerClientId).Wrenches, Is.Zero);
            Assert.That(match.Model.BuyTools(player.OwnerClientId, 0, 1), Is.True);
            match.BeginInteractionRpc(station.id, station.Revision);
            Assert.That(match.Model.Player(player.OwnerClientId).Wrenches, Is.EqualTo(1), "Repeated completed pickup cannot consume another Wrench");
            Assert.That(match.Model.Player(player.OwnerClientId).Inventory.Count(id => id == mirror.Id), Is.EqualTo(1));
        }

        [UnityTest] public IEnumerator TrunkImpactWaitsForUnlockAndSurvivesEarlyCancellation()
        {
            var bike = match.Model.Bikes.Values.FirstOrDefault(x => x.ImpactAssigned && !x.AlarmAssigned && x.TrunkItemId >= 0);
            if (bike == null) Assert.Ignore("This generated round has no non-alarm occupied trunk with an assigned impact.");
            var station = Object.FindObjectsByType<CampusInteractable>().First(x => x.id == bike.TrunkStationId);
            var guard = Object.FindObjectsByType<CampusGuard>().First();
            guard.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false;
            guard.transform.position = station.transform.position + Vector3.right * 3;
            guard.Mode.Value = GuardMode.Patrol;
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            Hold(station);
            yield return new WaitForSeconds(.15f);
            holdE = false;
            yield return new WaitForSeconds(.2f);
            Assert.That(bike.ImpactTriggered, Is.False);
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Patrol));
            Hold(station);
            yield return new WaitForSeconds(match.config.trunkUnlockSeconds - .2f);
            Assert.That(bike.ImpactTriggered, Is.False);
            yield return new WaitForSeconds(.4f);
            Assert.That(bike.TrunkOpen, Is.True);
            Assert.That(bike.ImpactTriggered, Is.True);
            Assert.That(guard.Mode.Value, Is.EqualTo(GuardMode.Investigate));
        }

        [UnityTest] public IEnumerator EmptyAndRaincoatTrunksRespectUnlockAndTotalDurations()
        {
            player.enabled = false; match.enabled = false;
            Assert.That(match.Model.BuyTools(0, 2, 0), Is.True);
            var empty = match.Model.Bikes.Values.First(b => b.TrunkItemId < 0);
            var coat = match.Model.Bikes.Values.First(b => b.TrunkItemId >= 0 && match.Model.Item(b.TrunkItemId).Kind == ItemKind.Raincoat);
            foreach (var bike in new[] { empty, coat })
            {
                ((IDictionary)MatchField("nextRequest")).Clear();
                var station = Object.FindObjectsByType<CampusInteractable>().First(s => s.id == bike.TrunkStationId);
                Hold(station);
                Assert.That(match.LocalInteractionDuration, Is.EqualTo(bike == empty ? 7.5 : 8).Within(.001));
                var action = ((IDictionary)MatchField("interactions"))[0UL];
                int tools = match.Model.Player(0).Lockpicks;
                AdvanceInteractionClock(action, 7.499);
                Assert.That(bike.TrunkOpen, Is.False);
                Assert.That(match.Model.Player(0).Lockpicks, Is.EqualTo(tools));
                AdvanceInteractionClock(action, 7.501);
                Assert.That(bike.TrunkOpen, Is.True);
                Assert.That(match.Model.Player(0).Lockpicks, Is.EqualTo(tools - 1));
                if (bike == empty) Assert.That(match.LocalInteracting, Is.False);
                else
                {
                    Assert.That(match.Model.Item(bike.TrunkItemId).Location, Is.EqualTo(LootLocation.World));
                    AdvanceInteractionClock(action, 7.999);
                    Assert.That(match.Model.Item(bike.TrunkItemId).Location, Is.EqualTo(LootLocation.World));
                    AdvanceInteractionClock(action, 8.001);
                    Assert.That(match.Model.Item(bike.TrunkItemId).Holder, Is.EqualTo(0UL));
                }
            }
            yield break;
        }

        [UnityTest] public IEnumerator CollectionBarStaysHiddenAfterSuccessAndRelease()
        {
            var station = Object.FindObjectsByType<CampusInteractable>().First(s => s.interaction == InteractionKind.Raincoat);
            Hold(station);
            yield return null;
            var attempt = ((IDictionary)MatchField("interactions"))[player.OwnerClientId];
            AdvanceInteractionClock(attempt, match.config.commonRaincoatSeconds + .1);
            Assert.That(match.Notice, Does.StartWith("Collected"));
            holdE = false;
            yield return new WaitForSeconds(.12f);
            AssertBarsHidden();
            Assert.That(match.Model.Player(player.OwnerClientId).Inventory.Count, Is.EqualTo(1));
        }

        void AdvanceInteractionClock(object action, double elapsed)
        {
            var type = action.GetType();
            double offset = match.Now - elapsed - (double)type.GetField("start").GetValue(action);
            foreach (var field in new[] { "start", "unlockAt", "end", "impactAt" })
            {
                var info = type.GetField(field);
                info.SetValue(action, (double)info.GetValue(action) + offset);
            }
            type.GetField("heartbeat").SetValue(action, match.Now);
            InvokeMatch("TickInteractions");
        }

        // Synthetic server-side player lookups test the production host rules, not networking.
        // No second client connection or remote input is simulated by these fixtures.
        void WithTheftPlayers(System.Action<HustlePlayer> check)
        {
            var clients = (IDictionary<ulong, NetworkClient>)NetworkManager.Singleton.ConnectedClients;
            var victimObject = new GameObject("Synthetic host-rule victim");
            var networkObject = victimObject.AddComponent<NetworkObject>();
            var victim = victimObject.AddComponent<HustlePlayer>();
            var savedConfig = match.config;
            var temporaryConfig = Object.Instantiate(savedConfig);
            temporaryConfig.stealRange = 1.2f; temporaryConfig.stealSeconds = 2.5f;
            match.config = temporaryConfig;
            player.enabled = false; match.enabled = false;
            player.ProtectedUntil.Value = 0;
            player.GetComponent<CorePlayerManager>().CoreMovement.SetPosition(new Vector3(0, 20, 0));
            player.transform.rotation = Quaternion.identity;
            victim.transform.position = new Vector3(0, 20, 1);
            victim.transform.rotation = Quaternion.identity;
            clients.Add(1, new NetworkClient { ClientId = 1, PlayerObject = networkObject });
            Physics.SyncTransforms();
            try { check(victim); }
            finally
            {
                clients.Remove(1);
                InvokeMatch("CancelAllTransientActions");
                match.config = savedConfig;
                Object.Destroy(temporaryConfig); Object.Destroy(victimObject);
            }
        }

        object MatchField(string name) => typeof(HustleMatch).GetField(name, BindingFlags.Instance | BindingFlags.NonPublic).GetValue(match);
        void InvokeMatch(string name, params object[] args) => typeof(HustleMatch).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(match, args);
        void BeginHostTheft()
        {
            ((IDictionary)MatchField("nextRequest")).Clear();
            match.BeginStealRpc(1);
            Assert.That(match.IsStealingFrom(0, 1), Is.True, match.Notice);
        }

        [UnityTest] public IEnumerator HostTheftGeometryProtectionAndCapacityUseProductionChecks()
        {
            WithTheftPlayers(victim =>
            {
                Assert.That(match.ValidSteal(0, 1), Is.True, "Rear initiation at 1 m");
                victim.transform.position = new Vector3(0, 20, 1.2f);
                Assert.That(match.ValidSteal(0, 1), Is.True, "Exact range boundary");
                victim.transform.position = new Vector3(0, 20, 1.201f);
                Assert.That(match.ValidSteal(0, 1), Is.False);
                victim.transform.position = new Vector3(0, 20, 1);
                victim.transform.rotation = Quaternion.Euler(0, 180, 0);
                Assert.That(match.ValidSteal(0, 1), Is.False, "Front initiation");
                victim.transform.rotation = Quaternion.identity;
                var item = match.Model.Items.Values.First(); match.Model.TakeWorldItem(1, item.Id);
                Assert.That(match.Model.JoinDepositQueue(1), Is.True);
                Assert.That(match.ValidSteal(0, 1), Is.False);
                match.Model.LeaveDepositQueue(1);
                foreach (var loot in match.Model.Items.Values.Where(i => i.Location == LootLocation.World).Take(10)) match.Model.TakeWorldItem(0, loot.Id);
                Assert.That(match.ValidSteal(0, 1), Is.False, "Full thief bag");
            });
            yield break;
        }

        [UnityTest] public IEnumerator HostTheftCooldownBoundariesAreIndependent()
        {
            WithTheftPlayers(victim =>
            {
                double now = match.Now;
                Assert.That(match.config.thiefCooldownSeconds, Is.EqualTo(8));
                Assert.That(match.config.victimImmunitySeconds, Is.EqualTo(12));
                Assert.That(match.config.spottedCooldownSeconds, Is.EqualTo(3));
                foreach (var field in new[] { "thiefReadyAt", "victimImmuneUntil", "spottedUntil" })
                {
                    var timers = (IDictionary)MatchField(field);
                    object key = field == "thiefReadyAt" ? (object)0UL : 1UL;
                    if (field == "spottedUntil")
                        key = System.Activator.CreateInstance(typeof(HustleMatch).GetNestedType("Pair", BindingFlags.NonPublic), new object[] { 0UL, 1UL });
                    timers[key] = now + .001;
                    Assert.That(match.ValidSteal(0, 1), Is.False, field + " before expiry");
                    timers[key] = now;
                    Assert.That(match.ValidSteal(0, 1), Is.True, field + " exactly at expiry");
                    timers[key] = now - .001;
                    Assert.That(match.ValidSteal(0, 1), Is.True, field + " after expiry");
                    timers.Clear(); // No other cooldown can mask the next assertion.
                }
            });
            yield break;
        }

        [UnityTest] public IEnumerator HostTheftRandomSelectionReleaseAndFullHoldGate()
        {
            WithTheftPlayers(victim =>
            {
                var loot = match.Model.Items.Values.Take(3).ToArray();
                foreach (var item in loot) match.Model.TakeWorldItem(1, item.Id);
                var selected = new HashSet<int>(); var savedRandom = Random.state;
                try
                {
                    Random.InitState(42);
                    for (int attempt = 0; attempt < 16; attempt++)
                    {
                        BeginHostTheft();
                        var state = ((IDictionary)MatchField("steals"))[0UL];
                        var type = state.GetType();
                        int id = (int)type.GetField("itemId").GetValue(state);
                        Assert.That(loot.Select(i => i.Id), Does.Contain(id)); selected.Add(id);
                        type.GetField("start").SetValue(state, match.Now - 2.499);
                        InvokeMatch("TickSteals");
                        Assert.That(match.IsStealingFrom(0, 1), Is.True, "Must not finish before 2.5 s");
                        match.CancelStealRpc();
                        Assert.That(match.IsStealingFrom(0, 1), Is.False);
                    }
                }
                finally { Random.state = savedRandom; }
                Assert.That(selected.Count, Is.GreaterThan(1), "Selection must use carried loot, not always its first item");
                Assert.That(match.Model.Player(0).Inventory, Is.Empty);
                Assert.That(match.Model.Player(1).Inventory, Has.Count.EqualTo(3));
            });
            yield break;
        }

        [UnityTest] public IEnumerator HostTheftTurningVictimUsesContinuousObservationAndRangeRemainsRequired()
        {
            // Production observation uses non-negative server time; do not seed a pre-session timestamp.
            yield return new WaitForSeconds(.5f);
            WithTheftPlayers(victim =>
            {
                match.Model.TakeWorldItem(1, match.Model.Items.Values.First().Id);
                BeginHostTheft();
                victim.transform.rotation = Quaternion.Euler(0, 180, 0);
                var attempt = ((IDictionary)MatchField("steals"))[0UL];
                var observation = (ContinuousObservation)attempt.GetType().GetField("observation").GetValue(attempt);
                observation.Advance(true, match.Now - .399, .4);
                InvokeMatch("TickSteals");
                Assert.That(match.IsStealingFrom(0, 1), Is.True, "Turning alone or a short glance must not cancel");
                observation.Advance(false, match.Now, .4);
                observation.Advance(true, match.Now - .401, .4);
                InvokeMatch("TickSteals");
                Assert.That(match.IsStealingFrom(0, 1), Is.False);
                Assert.That(((IDictionary)MatchField("spottedUntil")).Count, Is.EqualTo(1));
                foreach (DictionaryEntry timer in (IDictionary)MatchField("spottedUntil"))
                    Assert.That(timer.Value, Is.EqualTo(match.Now + 3));
                ((IDictionary)MatchField("spottedUntil")).Clear();
                victim.transform.rotation = Quaternion.identity;
                BeginHostTheft(); victim.transform.position += Vector3.forward;
                InvokeMatch("TickSteals");
                Assert.That(match.IsStealingFrom(0, 1), Is.False, "Leaving range cancels a running attempt");
                Assert.That(match.Model.Player(0).Inventory, Is.Empty);
            });
            yield return null;
            AssertBarsHidden();
        }

        [UnityTest] public IEnumerator HostTheftCompletionTransfersOneItemAndStartsSuccessTimers()
        {
            WithTheftPlayers(victim =>
            {
                foreach (var loot in match.Model.Items.Values.Take(3)) match.Model.TakeWorldItem(1, loot.Id);
                BeginHostTheft();
                var attempt = ((IDictionary)MatchField("steals"))[0UL];
                int selected = (int)attempt.GetType().GetField("itemId").GetValue(attempt);
                attempt.GetType().GetField("start").SetValue(attempt, match.Now - 2.5);
                InvokeMatch("TickSteals");
                var successNotice = match.Notice;
                Assert.That(successNotice, Does.Contain("stole"));
                match.CancelStealRpc(); // Release arriving after the success ACK.
                Assert.That(match.Notice, Is.EqualTo(successNotice));
                Assert.That(match.Model.Player(0).Inventory, Is.EqualTo(new[] { selected }));
                Assert.That(match.Model.Player(1).Inventory, Has.Count.EqualTo(2));
                Assert.That(match.Model.Player(1).Inventory, Has.No.Member(selected));
                Assert.That(match.Model.Item(selected).Holder, Is.EqualTo(0UL));
                Assert.That(match.IsStealingFrom(0, 1), Is.False);
                Assert.That(((IDictionary)MatchField("thiefReadyAt"))[0UL], Is.EqualTo(match.Now + 8));
                Assert.That(((IDictionary)MatchField("victimImmuneUntil"))[1UL], Is.EqualTo(match.Now + 12));
                InvokeMatch("TickSteals");
                Assert.That(match.Model.Player(0).Inventory, Has.Count.EqualTo(1));
            });
            yield break;
        }

        [UnityTest] public IEnumerator HostTheftCapturedVictimInvalidatesStaleAttempt()
        {
            WithTheftPlayers(victim =>
            {
                match.Model.TakeWorldItem(1, match.Model.Items.Values.First().Id);
                BeginHostTheft();
                Assert.That(match.Model.Capture(1, match.Now, 4), Is.True);
                InvokeMatch("TickSteals");
                Assert.That(match.IsStealingFrom(0, 1), Is.False, "Capture invalidates victim state");
                Assert.That(match.Model.Player(1).Inventory, Is.Empty);
            });
            yield break;
        }

        [UnityTest] public IEnumerator HostTheftDisconnectInvalidatesStaleAttempt()
        {
            WithTheftPlayers(victim =>
            {
                match.Model.TakeWorldItem(1, match.Model.Items.Values.First().Id);
                BeginHostTheft();
                ((IDictionary<ulong, NetworkClient>)NetworkManager.Singleton.ConnectedClients).Remove(1);
                InvokeMatch("PlayerLeft", 1UL);
                Assert.That(match.IsStealingFrom(0, 1), Is.False);
                Assert.That(match.Model.Player(1).Connected, Is.False);
                Assert.That(match.Model.Player(1).Inventory, Is.Empty);
            });
            yield break;
        }

        [UnityTest] public IEnumerator HostTheftRoundRestartInvalidatesStaleAttempt()
        {
            WithTheftPlayers(victim =>
            {
                match.Model.TakeWorldItem(1, match.Model.Items.Values.First().Id);
                BeginHostTheft();
                ((IDictionary<ulong, NetworkClient>)NetworkManager.Singleton.ConnectedClients).Remove(1);
                Assert.That(match.Model.Advance(match.Model.Deadline), Is.True);
                match.StartRoundRpc();
                Assert.That(match.IsStealingFrom(0, 1), Is.False);
                Assert.That(match.Model.RoundNumber, Is.EqualTo(2));
                Assert.That(match.Model.Player(1).Inventory, Is.Empty);
            });
            yield return null;
            AssertBarsHidden();
        }

        [UnityTest] public IEnumerator SlipSamplingRejectsWalkingSpeedDespiteSprintFlagAndAllowsReentry()
        {
            player.enabled = false; match.enabled = false;
            var savedRandom = Random.state;
            var volumes = new GameObject[2];
            try
            {
                for (int i = 0; i < volumes.Length; i++)
                {
                    volumes[i] = new GameObject("Duplicate QA slippery volume");
                    volumes[i].transform.position = new Vector3(0, 20, -35);
                    var box = volumes[i].AddComponent<BoxCollider>(); box.isTrigger = true; box.center = Vector3.up; box.size = new Vector3(2, 2, 2);
                    volumes[i].AddComponent<CampusSlipperyArea>().areaId = 900002;
                }
                match.Weather.Value = 1; player.ServerSprinting.Value = true;
                var motor = player.GetComponent<CorePlayerManager>().CoreMovement;
                motor.SetPosition(new Vector3(1.01f, 20.15f, -35));
                match.TickSlipAreas(player);
                var tracking = ((IDictionary)MatchField("slipTracking"))[0UL];
                var sampleAt = tracking.GetType().GetField("sampleAt");
                int seed = 0;
                while (true) { Random.InitState(seed); if (Random.value < match.config.slipChance) break; seed++; }
                Random.InitState(seed); float firstRoll = Random.value; float nextRoll = Random.value;
                Random.InitState(seed);
                // 0.02 m / 0.02 s: measured walking, even though the replicated sprint flag is true.
                motor.SetPosition(new Vector3(.99f, 20.15f, -35)); sampleAt.SetValue(tracking, match.Now - .02);
                match.TickSlipAreas(player);
                Assert.That(player.StunnedUntil.Value, Is.Zero);
                Assert.That(Random.value, Is.EqualTo(firstRoll), "Ineligible entry must not roll");
                Random.InitState(seed);
                motor.SetPosition(new Vector3(.98f, 20.15f, -35)); sampleAt.SetValue(tracking, match.Now - .001);
                match.TickSlipAreas(player);
                Assert.That(player.StunnedUntil.Value, Is.Zero, "Accelerating inside cannot reroll");
                Assert.That(Random.value, Is.EqualTo(firstRoll));
                Random.InitState(seed);
                motor.SetPosition(new Vector3(1.01f, 20.15f, -35)); sampleAt.SetValue(tracking, match.Now - .001); match.TickSlipAreas(player);
                motor.SetPosition(new Vector3(.99f, 20.15f, -35)); sampleAt.SetValue(tracking, match.Now - .001); match.TickSlipAreas(player);
                Assert.That(player.StunnedUntil.Value - match.Now, Is.EqualTo(1.2).Within(.001));
                Assert.That(Random.value, Is.EqualTo(nextRoll), "Duplicate physical volumes must consume one roll");
                Assert.That(match.config.loudHearingRange, Is.EqualTo(14));
            }
            finally { Random.state = savedRandom; foreach (var volume in volumes) if (volume != null) Object.Destroy(volume); }
            yield break;
        }

        [UnityTest] public IEnumerator OnlyHelmetHustleStaminaLimitsSprint()
        {
            player.enabled = false;
            var core = player.GetComponent<CorePlayerManager>();
            var stats = player.GetComponent<CoreStatsHandler>();
            Assert.That(core.enabled && stats.enabled, Is.True);
            player.Stamina.Value = 100; player.SprintLocked.Value = false;
            stats.ModifyStat(StatKeys.Stamina, -stats.GetCurrentValue(StatKeys.Stamina));
            Assert.That(stats.GetCurrentValue(StatKeys.Stamina), Is.Zero);
            core.SetMovementInputEnabled(true);
            holdSprint = true;
            FeedKeyboard(); InputSystem.Update();
            core.CoreMovement.SetMoveInput(Vector2.up);
            Assert.That(keyboard.leftShiftKey.isPressed, Is.True);
            typeof(HustlePlayer).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);
            Assert.That(stats.GetCurrentValue(StatKeys.Stamina), Is.EqualTo(stats.GetMaxValue(StatKeys.Stamina)), "The template's own stamina is refilled");
            Assert.That(core.CoreMovement.IsSprinting, Is.True, "An empty template stamina bar must not block sprint");
            player.Stamina.Value = 0; player.SprintLocked.Value = true;
            typeof(HustlePlayer).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(player, null);
            Assert.That(core.CoreMovement.IsSprinting, Is.False, "Helmet Hustle's sprint lock still stops sprint");
            yield break;
        }

        [UnityTearDown] public IEnumerator StopHost()
        {
            holdE = false;
            holdSprint = false;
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
    }
}
