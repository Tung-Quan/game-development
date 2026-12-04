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
    // Two cats nap on bike seats and run off when a player comes close; two dogs wander the lot.
    // They are decoration only: no colliders, so they never block movement or interactions.
    public sealed class CampusAnimalsTests
    {
        HustleMatch match;
        HustlePlayer player;

        [UnitySetUp] public IEnumerator StartRound()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            HustleConnection.Instance.StartLocal(false);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustlePlayer.Local == null || HustleMatch.Instance == null || HustleMatch.Instance.Model == null || !HustleMatch.Instance.Registered) &&
                   Time.realtimeSinceStartup < deadline)
                yield return null;
            match = HustleMatch.Instance; player = HustlePlayer.Local;
            Assert.That(player, Is.Not.Null);
            match.RequireReady = false;
            match.StartRoundRpc();
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing));
            yield return null;
            yield return null;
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

        [UnityTest] public IEnumerator TwoCatsAndTwoDogsAppearWithoutColliders()
        {
            var animals = CampusAnimals.Instance;
            Assert.That(animals, Is.Not.Null);
            Assert.That(animals.Cats.Count(), Is.EqualTo(2));
            Assert.That(animals.Dogs.Count(), Is.EqualTo(2));
            foreach (var body in animals.Cats.Concat(animals.Dogs))
            {
                Assert.That(body.GetComponentsInChildren<Collider>(true), Is.Empty, body.name + " must never block movement");
                Assert.That(body.GetComponentsInChildren<MeshRenderer>(true).Length, Is.GreaterThan(10), body.name + " model missing");
            }
            Assert.That(animals.CatIsAsleep(0) && animals.CatIsAsleep(1), "cats start the round asleep on a seat");
            var dog = animals.Dogs.First();
            var start = dog.position;
            yield return new WaitForSeconds(2f);
            Assert.That(Vector3.Distance(dog.position, start), Is.GreaterThan(.3f), "dogs wander");
        }

        [UnityTest] public IEnumerator ACatRunsOffWhenAPlayerComesClose()
        {
            var animals = CampusAnimals.Instance;
            var cat = animals.Cats.First();
            var seat = cat.position;
            player.GetComponent<CorePlayerManager>().CoreMovement.SetPosition(seat + Vector3.right * 1.5f - Vector3.up * seat.y);
            var deadline = Time.realtimeSinceStartup + 3;
            while (animals.CatIsAsleep(0) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(animals.CatIsAsleep(0), Is.False, "the cat wakes and runs when a player is close");
            yield return new WaitForSeconds(1.5f);
            Assert.That(Vector3.Distance(cat.position, seat), Is.GreaterThan(2f), "the cat has run away from the seat");
        }
    }
}
