using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HelmetHustle.Tests
{
    // Alarm flash curve and the two weather volume profiles (GDD 1.6 weather look).
    public class WeatherVfxTests
    {
        [Test] public void FlashIntensityAlternatesPeakAndZeroAtTheFlashRate()
        {
            // 4 Hz cycles of 0.25 s: peak in the first half of each cycle, 0 in the second.
            Assert.That(AlarmLights.FlashIntensity(0f), Is.EqualTo(6f));
            Assert.That(AlarmLights.FlashIntensity(.1f), Is.EqualTo(6f));
            Assert.That(AlarmLights.FlashIntensity(.13f), Is.EqualTo(0f));
            Assert.That(AlarmLights.FlashIntensity(.26f), Is.EqualTo(6f));
            Assert.That(AlarmLights.FlashIntensity(.4f), Is.EqualTo(0f));
        }

        [Test] public void FlashIntensityIsZeroOutsideTheFlashWindow()
        {
            Assert.That(AlarmLights.FlashIntensity(-.1f), Is.EqualTo(0f));
            Assert.That(AlarmLights.FlashIntensity(3f), Is.EqualTo(0f));
            Assert.That(AlarmLights.FlashIntensity(3.5f), Is.EqualTo(0f));
        }

        [Test] public void WeatherProfilesExistAndAreDistinctAssets()
        {
            var sunny = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/HelmetHustle/Settings/Weather/WeatherSunny.asset");
            var rainy = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/HelmetHustle/Settings/Weather/WeatherRainy.asset");
            Assert.That(sunny, Is.Not.Null, "WeatherSunny.asset");
            Assert.That(rainy, Is.Not.Null, "WeatherRainy.asset");
            Assert.That(rainy, Is.Not.SameAs(sunny));
            // A profile without saved components grades nothing.
            foreach (var profile in new[] { sunny, rainy })
            {
                var components = profile.GetType().GetField("components")?.GetValue(profile) as System.Collections.ICollection;
                Assert.That(components, Is.Not.Null.And.Count.GreaterThan(0), profile.name + " holds volume components");
            }
        }
    }
}
