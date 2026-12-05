using NUnit.Framework;
using UnityEngine;

namespace HelmetHustle.LevelTests
{
    // Day cycle and rain strength used by CampusWeather (presentation only).
    public class SkyCycleTests
    {
        [Test] public void ProgressRunsFromRoundStartToTimerZero()
        {
            Assert.That(SkyCycle.Progress(300, 100, 200), Is.EqualTo(0f).Within(1e-5));
            Assert.That(SkyCycle.Progress(300, 200, 200), Is.EqualTo(.5f).Within(1e-5));
            Assert.That(SkyCycle.Progress(300, 300, 200), Is.EqualTo(1f).Within(1e-5));
            Assert.That(SkyCycle.Progress(300, 400, 200), Is.EqualTo(1f), "clamped after the deadline");
            Assert.That(SkyCycle.Progress(0, 50, 200), Is.EqualTo(0f), "no deadline yet");
        }

        [Test] public void SunStaysAboveTheHorizonForTheWholeRound()
        {
            for (var p = 0f; p <= 1f; p += .01f)
                Assert.That(SkyCycle.SunElevation(SkyCycle.Hour(p)), Is.GreaterThan(3f), "no dark phase at progress " + p);
            var noon = SkyCycle.SunElevation(12.2f);
            Assert.That(noon, Is.GreaterThan(SkyCycle.SunElevation(SkyCycle.StartHour)));
            Assert.That(noon, Is.GreaterThan(SkyCycle.SunElevation(SkyCycle.EndHour)));
        }

        [Test] public void SunMovesFromEastToWest()
        {
            Assert.That(SkyCycle.SunYawOffset(SkyCycle.StartHour), Is.LessThan(0f));
            Assert.That(SkyCycle.SunYawOffset(SkyCycle.EndHour), Is.GreaterThan(0f));
        }

        [Test] public void MorningLightIsClearAndAfternoonLightIsRedGold()
        {
            var morning = SkyCycle.Evaluate(SkyCycle.Hour(0f), false, 0f);
            var midday = SkyCycle.Evaluate(SkyCycle.Hour(.5f), false, 0f);
            var evening = SkyCycle.Evaluate(SkyCycle.Hour(1f), false, 0f);

            Assert.That(morning.sun.g, Is.GreaterThan(.8f), "morning sun is not orange");
            Assert.That(morning.horizon.b, Is.GreaterThan(morning.horizon.r), "morning horizon stays blue-white");
            Assert.That(evening.sun.g, Is.LessThan(.65f), "afternoon sun turns orange");
            Assert.That(evening.sun.b, Is.LessThan(.4f));
            Assert.That(evening.horizon.r, Is.GreaterThan(evening.horizon.b), "afternoon horizon turns red-gold");
            Assert.That(midday.sunIntensity, Is.GreaterThan(morning.sunIntensity));
            Assert.That(midday.sunIntensity, Is.GreaterThan(evening.sunIntensity));
        }

        [Test] public void RainDimsTheSunAndCoversTheSky()
        {
            var hour = SkyCycle.Hour(.5f);
            var sunny = SkyCycle.Evaluate(hour, false, 0f);
            var drizzle = SkyCycle.Evaluate(hour, true, .1f);
            var downpour = SkyCycle.Evaluate(hour, true, 1f);
            Assert.That(drizzle.sunIntensity, Is.LessThan(sunny.sunIntensity));
            Assert.That(downpour.sunIntensity, Is.LessThan(drizzle.sunIntensity));
            Assert.That(downpour.cloudCover, Is.GreaterThan(sunny.cloudCover));
            Assert.That(downpour.fogDensity, Is.GreaterThan(drizzle.fogDensity));
        }

        [Test] public void RainStrengthIsRepeatableAndStaysInRange()
        {
            for (var t = 0d; t < 200d; t += .5d)
            {
                var a = SkyCycle.RainIntensity(42, t);
                Assert.That(a, Is.EqualTo(SkyCycle.RainIntensity(42, t)), "same on every client");
                Assert.That(a, Is.InRange(.12f, 1f));
            }
        }

        [Test] public void RainChangesSmoothlyBetweenDrizzleAndDownpour()
        {
            float min = 1f, max = 0f;
            for (var seed = 1; seed <= 8; seed++)
            {
                var previous = SkyCycle.RainIntensity(seed, 0d);
                for (var t = .1d; t < 200d; t += .1d)
                {
                    var value = SkyCycle.RainIntensity(seed, t);
                    Assert.That(Mathf.Abs(value - previous), Is.LessThan(.05f), "no sudden jump at " + t);
                    previous = value; min = Mathf.Min(min, value); max = Mathf.Max(max, value);
                }
            }
            Assert.That(min, Is.LessThan(.3f), "drizzle happens");
            Assert.That(max, Is.GreaterThan(.8f), "downpours happen");
        }
    }
}
