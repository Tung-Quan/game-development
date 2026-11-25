using System.Collections;
using System.Collections.Generic;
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
    // Boots a solo round like HeldInteractionTests and checks the cues fire through the real pipeline:
    // AudioCues polls the match state, AudioManager resolves the clip and raises Played.
    public sealed class AudioCuePlayModeTests
    {
        List<string> played;
        List<string> missing;

        [UnityTest] public IEnumerator SoloRoundPlaysRoundStartAndEveryCueHasAClip()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            played = new List<string>();
            missing = new List<string>();
            System.Action<string> onPlayed = id => played.Add(id);
            Application.LogCallback onLog = (message, stack, type) =>
            {
                if (type == LogType.Warning && message.Contains("no clip for sound id") && !message.Contains("\"bark_")) missing.Add(message);
            };
            AudioManager.Played += onPlayed;
            Application.logMessageReceived += onLog;
            try
            {
                HustleConnection.Instance.StartLocal(false);
                var deadline = Time.realtimeSinceStartup + 20;
                while ((HustlePlayer.Local == null || HustleMatch.Instance == null || HustleMatch.Instance.Model == null
                    || !HustleMatch.Instance.Registered) && Time.realtimeSinceStartup < deadline)
                    yield return null;
                var match = HustleMatch.Instance;
                Assert.That(match.Registered, Is.True);
                // These tests host alone, so the lobby ready rule (GDD 1.7) is switched off.
                match.RequireReady = false;
                match.StartRoundRpc();
                Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing));
                yield return new WaitForSeconds(1.5f);
                Assert.That(played, Does.Contain(SoundIds.RoundStart));
                Assert.That(missing, Is.Empty, "unresolved cue ids");
            }
            finally
            {
                AudioManager.Played -= onPlayed;
                Application.logMessageReceived -= onLog;
            }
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
