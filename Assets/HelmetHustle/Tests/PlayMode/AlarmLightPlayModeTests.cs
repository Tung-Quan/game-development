using System.Collections;
using System.Linq;
using Blocks.Gameplay.Core;
using HelmetHustle.Domain;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HelmetHustle.Tests
{
    // A bike alarm must flash a red light at the sound's position so players see where the noise is
    // (GDD 1.6). Solo host: EmitSound -> WorldSoundRpc -> WorldSoundHeard -> AlarmLights pool.
    public sealed class AlarmLightPlayModeTests
    {
        HustleMatch match;

        [UnitySetUp] public IEnumerator StartHost()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            HustleConnection.Instance.StartLocal(false);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustlePlayer.Local == null || HustleMatch.Instance == null || HustleMatch.Instance.Model == null ||
                !HustleMatch.Instance.Registered) && Time.realtimeSinceStartup < deadline)
                yield return null;
            match = HustleMatch.Instance;
            Assert.That(HustlePlayer.Local, Is.Not.Null);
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

        [UnityTest] public IEnumerator BikeAlarmFlashesARedLightAtTheSoundPosition()
        {
            var pos = new Vector3(4, .15f, -35);
            match.EmitSound(pos, 1f, true, WorldSound.BikeAlarm);
            Light light = null;
            for (var i = 0; i < 30 && light == null; i++)
            {
                light = Object.FindObjectsByType<Light>(FindObjectsSortMode.None)
                    .FirstOrDefault(l => l.enabled && l.type == LightType.Point &&
                        Vector3.Distance(l.transform.position, pos + Vector3.up * 1.2f) < .5f);
                yield return null;
            }
            Assert.That(light, Is.Not.Null, "an enabled alarm light appears near the sound");
            Assert.That(light.color.r, Is.GreaterThan(.9f));
            Assert.That(light.color.g, Is.LessThan(.4f));
            Assert.That(light.color.b, Is.LessThan(.4f));

            var waited = Time.realtimeSinceStartup;
            while (light.enabled && Time.realtimeSinceStartup - waited < 4f) yield return null;
            Assert.That(light.enabled, Is.False, "the flash switches off after ~3 s");
        }

        [UnityTearDown] public IEnumerator StopHost()
        {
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
