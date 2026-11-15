using NUnit.Framework;
using UnityEngine;

namespace HelmetHustle.UITests
{
    // Mouse sensitivity is kept between sessions and always stays in a usable range.
    public class HustleSettingsTests
    {
        bool hadValue;
        float savedValue;

        [SetUp] public void RememberPreference()
        {
            hadValue = PlayerPrefs.HasKey(HustleSettings.LookSensitivityKey);
            savedValue = PlayerPrefs.GetFloat(HustleSettings.LookSensitivityKey);
            PlayerPrefs.DeleteKey(HustleSettings.LookSensitivityKey);
            HustleSettings.Reload();
        }

        [TearDown] public void RestorePreference()
        {
            if (hadValue) PlayerPrefs.SetFloat(HustleSettings.LookSensitivityKey, savedValue);
            else PlayerPrefs.DeleteKey(HustleSettings.LookSensitivityKey);
            PlayerPrefs.Save();
            HustleSettings.Reload();
        }

        [Test] public void DefaultsToTheOriginalSensitivity()
        {
            Assert.That(HustleSettings.LookSensitivity, Is.EqualTo(.08f).Within(1e-6f));
        }

        [Test] public void SavedValueIsReadBack()
        {
            HustleSettings.LookSensitivity = .15f;
            Assert.That(PlayerPrefs.GetFloat(HustleSettings.LookSensitivityKey), Is.EqualTo(.15f).Within(1e-6f));
            HustleSettings.Reload();
            Assert.That(HustleSettings.LookSensitivity, Is.EqualTo(.15f).Within(1e-6f), "value survives a fresh read");
        }

        [Test] public void ValuesAreClampedWhenSaved()
        {
            HustleSettings.LookSensitivity = 5f;
            Assert.That(HustleSettings.LookSensitivity, Is.EqualTo(.2f).Within(1e-6f));
            HustleSettings.LookSensitivity = 0f;
            Assert.That(PlayerPrefs.GetFloat(HustleSettings.LookSensitivityKey), Is.EqualTo(.02f).Within(1e-6f));
        }

        [Test] public void OutOfRangeStoredValueIsClampedWhenRead()
        {
            PlayerPrefs.SetFloat(HustleSettings.LookSensitivityKey, -3f);
            HustleSettings.Reload();
            Assert.That(HustleSettings.LookSensitivity, Is.EqualTo(.02f).Within(1e-6f));
        }
    }
}
