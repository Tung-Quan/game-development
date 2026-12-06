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
    // Environment polish (Nam): bike variety, ground wear, greenery and the guard uniform are visual only.
    // These checks pin the "no gameplay change" promise: deterministic colours for every client and no
    // colliders added anywhere by the cosmetic builders.
    public sealed class EnvironmentVarietyPlayModeTests
    {
        CampusInteractable[] trunks;

        [UnitySetUp] public IEnumerator LoadCampus()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            yield return null;
            trunks = Object.FindObjectsByType<CampusInteractable>(FindObjectsInactive.Include)
                .Where(s => s.bikeId >= 0 && s.interaction == InteractionKind.Trunk).OrderBy(s => s.bikeId).ToArray();
            Assert.That(trunks, Is.Not.Empty, "Scene has no bike trunks");
        }

        [UnityTearDown] public IEnumerator Cleanup()
        {
            if (NetworkManager.Singleton != null) { NetworkManager.Singleton.Shutdown(); Object.Destroy(NetworkManager.Singleton.gameObject); }
            var director = CoreDirector.GetInstance();
            if (director != null) Object.Destroy(director.gameObject);
            var soundPool = GameObject.Find("SoundSystemSources");
            if (soundPool != null) Object.Destroy(soundPool);
            yield return null;
        }

        [Test] public void BikeLooksAreDeterministicVariedAndNeighboursDiffer()
        {
            string previous = null;
            var looks = new List<ReferenceArt.BikeLook>();
            foreach (var trunk in trunks)
            {
                var look = ReferenceArt.LookFor(trunk.bikeId, previous);
                var again = ReferenceArt.LookFor(trunk.bikeId, previous);
                Assert.That(again.Paint, Is.EqualTo(look.Paint), "Same bike, same seed: colours must match on every client");
                Assert.That(again.Style, Is.EqualTo(look.Style));
                Assert.That(again.MeshKey, Is.EqualTo(look.MeshKey));
                if (previous != null) Assert.That(look.Paint, Is.Not.EqualTo(previous), $"Bike {trunk.bikeId} repeats its neighbour's paint");
                previous = look.Paint;
                looks.Add(look);
            }
            Assert.That(looks.Select(l => l.Style).Distinct().Count(), Is.GreaterThanOrEqualTo(4), "Lot should mix at least four body styles");
            Assert.That(looks.Select(l => l.Paint).Distinct().Count(), Is.GreaterThanOrEqualTo(8), "Lot should use at least eight paints");
        }

        [Test] public void EveryBikeIsDressedWithoutAddingColliders()
        {
            foreach (var trunk in trunks)
            {
                var bike = trunk.transform.parent;
                var body = bike.Find("Reference vehicle");
                Assert.That(body, Is.Not.Null, $"{bike.name} has no reference body");
                Assert.That(body.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(0));
                Assert.That(body.GetComponentsInChildren<Collider>(true), Is.Empty, $"{bike.name} body added a collider");
                Assert.That(bike.Find("Seat hinge").GetComponentsInChildren<Collider>(true), Is.Empty, $"{bike.name} saddle added a collider");
                Assert.That(trunk.Presentation, Is.Not.Null, $"{bike.name} lost its trunk presentation");
            }
        }

        [Test] public void CampusDressingIsDecorationOnly()
        {
            var root = GameObject.Find("Campus dressing");
            Assert.That(root, Is.Not.Null, "Dressing was not built");
            Assert.That(root.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(0));
            Assert.That(root.GetComponentsInChildren<Collider>(true), Is.Empty, "Decoration must never block movement");
            Assert.That(root.GetComponentsInChildren<CampusInteractable>(true), Is.Empty, "Decoration must not be interactable");
        }

        [Test] public void OldScooterBatchesAreHiddenAndBinLidsStay()
        {
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include);
            var batches = renderers.Where(r => r.name.StartsWith("Batched - Scooter ")).ToArray();
            Assert.That(batches, Is.Not.Empty, "Expected the authored scooter batches in the scene");
            Assert.That(batches.Where(r => r.enabled), Is.Empty, "Authored scooter batches z-fight with the reference bodies");
            var lids = renderers.Where(r => r.name == "Bin lid").ToArray();
            Assert.That(lids, Is.Not.Empty);
            Assert.That(lids.All(r => r.enabled), "Waste-bin lids must stay visible after the rubber batch is hidden");
        }

        [UnityTest] public IEnumerator GuardUniformAddsNoCollidersAndKeepsAgents()
        {
            HustleConnection.Instance.StartLocal(false); // guards build their rig once spawned on a client
            var deadline = Time.realtimeSinceStartup + 20;
            CampusGuard[] guards;
            do { yield return null; guards = Object.FindObjectsByType<CampusGuard>(); }
            while (guards.Any(g => g.transform.Find("Crew Guard") == null) && Time.realtimeSinceStartup < deadline);
            Assert.That(guards, Is.Not.Empty);
            foreach (var guard in guards)
            {
                var rig = guard.transform.Find("Crew Guard");
                Assert.That(rig, Is.Not.Null, $"{guard.name} has no guard rig");
                Assert.That(rig.GetComponentsInChildren<Collider>(true), Is.Empty, $"{guard.name} rig added a collider");
                // Box guard: >20 parts. Humanoid guard: a skinned body plus cap/vest/badge/radio/baton parts.
                var humanoid = rig.GetComponentsInChildren<SkinnedMeshRenderer>().Length > 0;
                Assert.That(rig.GetComponentsInChildren<MeshRenderer>().Length, Is.GreaterThan(humanoid ? 10 : 20), $"{guard.name} uniform parts missing");
                Assert.That(guard.GetComponent<UnityEngine.AI.NavMeshAgent>(), Is.Not.Null, $"{guard.name} lost its NavMeshAgent");
            }
        }
    }
}
