using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Blocks.Gameplay.Core;
using HelmetHustle.Domain;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HelmetHustle.Tests
{
    // World sounds must reach every client through the RPC, not just the host's guards. A solo host
    // receives its own broadcasts, which is enough to cover the full EmitSound -> WorldSoundRpc path.
    public sealed class WorldSoundEventTests
    {
        readonly List<(WorldSound sound, Vector3 position)> heard = new List<(WorldSound, Vector3)>();
        readonly List<string> played = new List<string>();
        HustleMatch match;
        HustlePlayer player;

        [UnitySetUp] public IEnumerator StartHost()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            heard.Clear(); played.Clear();
            HustleMatch.WorldSoundHeard += OnHeard;
            AudioManager.Played += OnPlayed;
            HustleConnection.Instance.StartLocal(false);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustlePlayer.Local == null || HustleMatch.Instance == null || HustleMatch.Instance.Model == null ||
                !HustleMatch.Instance.Registered) && Time.realtimeSinceStartup < deadline)
                yield return null;
            match = HustleMatch.Instance; player = HustlePlayer.Local;
            Assert.That(player, Is.Not.Null);
            Assert.That(match.Registered, Is.True);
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

        void OnHeard(WorldSound sound, Vector3 position) => heard.Add((sound, position));
        void OnPlayed(string id) => played.Add(id);

        [UnityTest] public IEnumerator BikeAlarmReachesEveryClient()
        {
            var bike = match.Model.Bikes.Values.First(x => x.AlarmAssigned);
            var station = Object.FindObjectsByType<CampusInteractable>().First(x => x.id == bike.TrunkStationId);
            match.Model.BuyTools(player.OwnerClientId, 1, 0);
            player.GetComponent<CorePlayerManager>().CoreMovement.SetPosition(station.transform.position + Vector3.forward);
            // Seed the selected target and pending local hold, then use the real host RPC as Hold() does.
            typeof(HustlePlayer).GetField("target", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, station);
            typeof(HustlePlayer).GetField("interactionHeld", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(player, true);
            match.BeginInteractionRpc(station.id, station.Revision);
            Assert.That(match.LocalInteracting, Is.True, "Begin rejected: " + match.Notice);
            for (var i = 0; i < 10 && !heard.Any(h => h.sound == WorldSound.BikeAlarm); i++) yield return null;
            var alarms = heard.Where(h => h.sound == WorldSound.BikeAlarm).ToArray();
            Assert.That(alarms, Has.Length.EqualTo(1));
            Assert.That(Vector3.Distance(alarms[0].position, station.transform.position), Is.LessThan(.5f));
            Assert.That(played, Does.Contain(SoundIds.BikeAlarm));
        }

        [UnityTest] public IEnumerator EmitSoundForwardsTheSoundToClients()
        {
            var impact = new Vector3(4, .15f, -35);
            var slip = new Vector3(-2, .15f, -40);
            match.EmitSound(impact, 1f, false, WorldSound.Impact);
            match.EmitSound(slip, 1f, false, WorldSound.Slip);
            for (var i = 0; i < 10 && heard.Count < 2; i++) yield return null;
            Assert.That(heard, Has.Some.Matches<(WorldSound, Vector3)>(h => h.Item1 == WorldSound.Impact && h.Item2 == impact));
            Assert.That(heard, Has.Some.Matches<(WorldSound, Vector3)>(h => h.Item1 == WorldSound.Slip && h.Item2 == slip));
            Assert.That(played, Does.Contain(SoundIds.ImpactClang).And.Contain(SoundIds.Slip));
        }

        [UnityTearDown] public IEnumerator StopHost()
        {
            HustleMatch.WorldSoundHeard -= OnHeard;
            AudioManager.Played -= OnPlayed;
            if (NetworkManager.Singleton != null) NetworkManager.Singleton.Shutdown();
            yield return null;
            if (NetworkManager.Singleton != null) Object.Destroy(NetworkManager.Singleton.gameObject);
            var director = CoreDirector.GetInstance();
            if (director != null) Object.Destroy(director.gameObject);
            var soundPool = GameObject.Find("SoundSystemSources");
            if (soundPool != null) Object.Destroy(soundPool);
            yield return null;
        }
    }
}
