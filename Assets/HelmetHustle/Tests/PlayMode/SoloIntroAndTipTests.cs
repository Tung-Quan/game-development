using System.Collections;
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
    // Plays Solo Practice the way a player does: Đại Ca's intro holds the round, Space walks through it,
    // then the round starts and the first first-time prompt (GDD 1.4 G) appears after the briefing.
    public sealed class SoloIntroAndTipTests
    {
        Keyboard keyboard;
        Keyboard previousKeyboard;
        bool holdSpace;
        InputSettings.BackgroundBehavior originalBackgroundBehavior;
        InputSettings.EditorInputBehaviorInPlayMode originalEditorInputBehavior;

        [UnitySetUp] public IEnumerator LoadCampus()
        {
            yield return SceneManager.LoadSceneAsync("CampusLevel1", LoadSceneMode.Single);
            originalBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            originalEditorInputBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            previousKeyboard = Keyboard.current;
            keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.onBeforeUpdate += FeedKeyboard;
        }

        void FeedKeyboard()
        {
            if (keyboard == null) return;
            keyboard.MakeCurrent();
            InputSystem.QueueStateEvent(keyboard, holdSpace ? new KeyboardState(Key.Space) : new KeyboardState());
        }

        IEnumerator PressSpace()
        {
            holdSpace = true;
            yield return null; yield return null;
            holdSpace = false;
            yield return null; yield return null;
        }

        static VisualElement Root => HustleUI.Instance.GetComponent<UIDocument>().rootVisualElement;
        static bool Visible(string name) => !Root.Q(name).ClassListContains("hidden");
        static string Text(string name) => Root.Q<Label>(name).text;

        [UnityTest] public IEnumerator IntroHoldsTheRoundThenTheFirstTipShows()
        {
            HustleConnection.Instance.StartLocal(true);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustlePlayer.Local == null || HustleMatch.Instance == null || !HustleMatch.Instance.Registered ||
                !HustleUI.Instance.StoryOpen) && Time.realtimeSinceStartup < deadline)
                yield return null;
            var match = HustleMatch.Instance;
            var ui = HustleUI.Instance;
            Assert.That(ui.StoryOpen, Is.True, "the intro opens when a solo player reaches the lobby");
            yield return null;
            Assert.That(Visible(HustleUI.Names.Story), Is.True);
            Assert.That(Visible(HustleUI.Names.Lobby), Is.False, "the lobby hides under the intro");
            Assert.That(Text(HustleUI.Names.StoryProgress), Is.EqualTo("1 / 4"));
            Assert.That(Root.Q(HustleUI.Names.StoryImage).resolvedStyle.backgroundImage.texture, Is.Not.Null, "frame 1 shows its still");

            // The round clock must not run under the intro.
            yield return new WaitForSeconds(1.5f);
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Waiting));
            Assert.That(ui.StoryOpen, Is.True);

            for (var frame = 2; frame <= 4; frame++)
            {
                yield return PressSpace();
                Assert.That(Text(HustleUI.Names.StoryProgress), Is.EqualTo(frame + " / 4"), "Space advances exactly one frame");
            }
            Assert.That(Visible(HustleUI.Names.StoryTitleCard), Is.True, "the last frame is the title card");
            Assert.That(Visible(HustleUI.Names.StoryImage), Is.False);
            var roundSeconds = match.config.roundSeconds.ToString("0", System.Globalization.CultureInfo.InvariantCulture);
            Assert.That(Text(HustleUI.Names.StoryLine), Does.Contain(roundSeconds + " giây"));
            Assert.That(Text(HustleUI.Names.StoryLine), Does.Not.Contain("{0}"));
            Assert.That(Text(HustleUI.Names.StoryCaption), Does.Not.Contain("lobby"), "Solo Practice has no lobby");
            Assert.That(Root.Q<Button>(HustleUI.Names.StoryNext).text, Is.EqualTo("Start the round"));

            yield return PressSpace();
            Assert.That(ui.StoryOpen, Is.False, "Space on the title card closes the intro");
            deadline = Time.realtimeSinceStartup + 5;
            while (match.Phase.Value != RoundPhase.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(match.Phase.Value, Is.EqualTo(RoundPhase.Playing), "Solo Practice starts the round once the intro is done");
            Assert.That(Visible(HustleUI.Names.Story), Is.False);

            foreach (var guard in Object.FindObjectsByType<CampusGuard>()) guard.enabled = false;
            Assert.That(Visible(HustleUI.Names.Tip), Is.False, "no tip during the briefing");
            deadline = Time.realtimeSinceStartup + 8;
            while (!Visible(HustleUI.Names.Tip) && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(Visible(HustleUI.Names.Tip), Is.True, "the first tip appears after the briefing");
            Assert.That(Text(HustleUI.Names.TipText), Is.EqualTo(FirstTimePrompts.Text(FirstTimePrompts.Tip.Movement, match.config)));
        }

        [UnityTest] public IEnumerator EscSkipsTheIntro()
        {
            HustleConnection.Instance.StartLocal(true);
            var deadline = Time.realtimeSinceStartup + 20;
            while ((HustleUI.Instance == null || !HustleUI.Instance.StoryOpen) && Time.realtimeSinceStartup < deadline)
                yield return null;
            Assert.That(HustleUI.Instance.StoryOpen, Is.True);
            HustleUI.Instance.TogglePause();
            Assert.That(HustleUI.Instance.StoryOpen, Is.False, "Esc on the intro skips it instead of opening settings");
            deadline = Time.realtimeSinceStartup + 5;
            while (HustleMatch.Instance.Phase.Value != RoundPhase.Playing && Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(HustleMatch.Instance.Phase.Value, Is.EqualTo(RoundPhase.Playing));
        }

        [UnityTearDown] public IEnumerator StopHost()
        {
            holdSpace = false;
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
