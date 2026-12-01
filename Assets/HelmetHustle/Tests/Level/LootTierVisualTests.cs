using System.Linq;
using HelmetHustle.Domain;
using NUnit.Framework;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HelmetHustle.LevelTests
{
    // GDD 1.6: the saved scene must give LootTierPalette a named part to tint on every mirror
    // ("Mirror rim" + "Mirror label") and on both trunk loot variants (helmet and premium coat).
    public class LootTierVisualTests
    {
        const string ScenePath = "Assets/HelmetHustle/Scenes/CampusLevel1.unity";
        CampusInteractable[] stations;
        bool opened;

        [OneTimeSetUp]
        public void OpenScene()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("Save or discard open scene changes before running the loot tier visual tests.");
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            opened = true;
            stations = Object.FindObjectsByType<CampusInteractable>(FindObjectsInactive.Include);
        }

        [OneTimeTearDown]
        public void CloseScene()
        {
            if (!opened) return;
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }

        [Test] public void EveryMirrorVisualHasATintableRimAndALabel()
        {
            var mirrors = stations.Where(s => s.interaction == InteractionKind.Mirror).ToArray();
            Assert.That(mirrors, Is.Not.Empty, "Scene has no Mirror stations");
            foreach (var station in mirrors)
            {
                Assert.That(station.visual, Is.Not.Null, $"Mirror station {station.id} has no visual");
                var rims = station.visual.GetComponentsInChildren<Renderer>(true).Where(r => r.gameObject.name == "Mirror rim").ToArray();
                Assert.That(rims.Length, Is.EqualTo(1), $"Mirror station {station.id} must have exactly one 'Mirror rim' renderer");
                var labels = station.visual.GetComponentsInChildren<TMP_Text>(true).Where(t => t.gameObject.name == "Mirror label").ToArray();
                Assert.That(labels.Length, Is.EqualTo(1), $"Mirror station {station.id} must have exactly one 'Mirror label' text");
            }
        }

        [Test] public void EveryTrunkVisualHasTintableHelmetAndRaincoatParts()
        {
            var trunks = stations.Where(s => s.interaction == InteractionKind.Trunk).ToArray();
            Assert.That(trunks, Is.Not.Empty, "Scene has no Trunk stations");
            foreach (var station in trunks)
            {
                Assert.That(station.visual, Is.Not.Null, $"Trunk station {station.id} has no visual");
                AssertPartUnder(station, "HelmetLoot", "Helmet shell");
                AssertPartUnder(station, "PremiumCoatLoot", "Folded raincoat bag");
            }
        }

        [Test] public void TrunkApplyShowsTheRevealedLootKind()
        {
            var trunks = stations.Where(s => s.interaction == InteractionKind.Trunk && s.visual != null).Take(3).ToArray();
            Assert.That(trunks, Is.Not.Empty, "Scene has no Trunk stations");
            foreach (var station in trunks)
            {
                var parts = station.visual.GetComponentsInChildren<Transform>(true)
                    .Where(t => t.name == "HelmetLoot" || t.name == "PremiumCoatLoot" || t.name == "UnknownLoot").ToArray();
                Assert.That(parts.Length, Is.EqualTo(3), $"Trunk station {station.id} is missing loot parts");
                var saved = parts.ToDictionary(t => t, t => t.gameObject.activeSelf);
                var visualWasActive = station.visual.activeSelf;
                try
                {
                    station.Apply(true, 0, true, (int)ItemKind.Helmet, (int)LootTier.Rare);
                    AssertPartActive(parts, "HelmetLoot", true, station);
                    AssertPartActive(parts, "PremiumCoatLoot", false, station);
                    AssertPartActive(parts, "UnknownLoot", false, station);
                    station.Apply(true, 0, true, (int)ItemKind.Raincoat, (int)LootTier.Rare);
                    AssertPartActive(parts, "PremiumCoatLoot", true, station);
                    AssertPartActive(parts, "HelmetLoot", false, station);
                    station.Apply(true, 0, true, -1);
                    AssertPartActive(parts, "UnknownLoot", true, station);
                }
                finally
                {
                    foreach (var kv in saved) kv.Key.gameObject.SetActive(kv.Value);
                    station.visual.SetActive(visualWasActive);
                }
            }
        }

        static void AssertPartActive(Transform[] parts, string partName, bool active, CampusInteractable station)
        {
            var part = parts.First(t => t.name == partName);
            Assert.That(part.gameObject.activeSelf, Is.EqualTo(active), $"Trunk station {station.id}: '{partName}' active should be {active}");
        }

        static void AssertPartUnder(CampusInteractable station, string parentName, string partName)
        {
            var parents = station.visual.GetComponentsInChildren<Transform>(true).Where(t => t.gameObject.name == parentName).ToArray();
            Assert.That(parents.Length, Is.EqualTo(1), $"Trunk station {station.id} visual must have one '{parentName}'");
            var parts = parents[0].GetComponentsInChildren<Renderer>(true).Where(r => r.gameObject.name == partName).ToArray();
            Assert.That(parts.Length, Is.EqualTo(1), $"Trunk station {station.id} must have one '{partName}' renderer under '{parentName}'");
        }
    }
}
