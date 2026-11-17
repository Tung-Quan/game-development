using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEditor;
using UnityEngine.UIElements;

namespace HelmetHustle.UITests
{
    // Hustle.uxml must keep every element HustleUI binds to, with the right type, so a renamed element fails here
    // instead of silently disabling a screen at runtime.
    public class HustleUxmlTests
    {
        const string UxmlPath = "Assets/HelmetHustle/UI/Hustle.uxml";
        VisualElement root;

        [SetUp] public void LoadLayout()
        {
            var asset = AssetDatabase.LoadAssetAtPath<VisualTreeAsset>(UxmlPath);
            Assert.That(asset, Is.Not.Null, UxmlPath + " is missing");
            root = asset.CloneTree();
        }

        [Test] public void EveryNameHasAnExpectedType()
        {
            var constants = typeof(HustleUI.Names).GetFields(BindingFlags.Public | BindingFlags.Static)
                .Where(f => f.IsLiteral && f.FieldType == typeof(string)).Select(f => (string)f.GetRawConstantValue()).ToArray();
            Assert.That(constants, Is.Not.Empty);
            Assert.That(HustleUI.Names.Types.Keys, Is.EquivalentTo(constants));
        }

        [Test] public void EveryNamedElementExistsOnceWithItsType()
        {
            foreach (var pair in HustleUI.Names.Types)
            {
                var matches = root.Query(pair.Key).ToList();
                Assert.That(matches, Has.Count.EqualTo(1), $"'{pair.Key}' should appear exactly once");
                Assert.That(pair.Value.IsInstanceOfType(matches[0]), Is.True, $"'{pair.Key}' is a {matches[0].GetType().Name}, expected {pair.Value.Name}");
            }
        }

        [Test] public void EveryScreenThatLeavesHasALeaveButton()
        {
            foreach (var panel in new[] { HustleUI.Names.Lobby, HustleUI.Names.Settings, HustleUI.Names.Results, HustleUI.Names.Victory })
                Assert.That(root.Q(panel).Query<Button>(className: "leave-button").ToList(), Is.Not.Empty, panel + " has no leave-button");
            Assert.That(root.Q<Button>(HustleUI.Names.SettingsLeave).ClassListContains("leave-button"), Is.True);
            Assert.That(root.Q<Button>(HustleUI.Names.ResetConnection).ClassListContains("leave-button"), Is.True);
        }

        [Test] public void BriefingAndChaseVignetteNeverTakeThePointer()
        {
            Assert.That(root.Q(HustleUI.Names.Briefing).pickingMode, Is.EqualTo(PickingMode.Ignore));
            Assert.That(root.Q(HustleUI.Names.ChaseVignette).pickingMode, Is.EqualTo(PickingMode.Ignore));
            Assert.That(root.Q(HustleUI.Names.Hud).pickingMode, Is.EqualTo(PickingMode.Ignore));
        }

        [Test] public void OnlyTheMainMenuStartsVisible()
        {
            Assert.That(root.Q(HustleUI.Names.Menu).ClassListContains("hidden"), Is.False);
            foreach (var panel in new[] { HustleUI.Names.Hud, HustleUI.Names.Lobby, HustleUI.Names.Character, HustleUI.Names.Mission, HustleUI.Names.Shop,
                HustleUI.Names.Settings, HustleUI.Names.Results, HustleUI.Names.Victory, HustleUI.Names.Briefing })
                Assert.That(root.Q(panel).ClassListContains("hidden"), Is.True, panel + " should start hidden");
        }
    }
}
