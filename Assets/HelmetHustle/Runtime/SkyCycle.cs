using System;
using UnityEngine;

namespace HelmetHustle
{
    // Presentation only: the campus sky goes from early morning to late afternoon inside one round,
    // and rain changes strength over time. Everything here is a pure function of values every client
    // already shares (round deadline, server time, round number), so all players see the same sky
    // without any extra network traffic. Nothing here changes a gameplay rule.
    public static class SkyCycle
    {
        public const float StartHour = 6.5f;   // round start: early morning
        public const float EndHour = 17.5f;    // round end: late golden afternoon, sun still above the horizon
        const float SunriseHour = 6f;
        const float DaylightHours = 11.8f;     // sun sets at about 17:48, after the round ends
        const float PeakElevation = 70f;
        const float YawSweep = 100f;           // degrees either side of the scene's own sun direction
        public const float RainSegmentSeconds = 9f;

        public struct Look
        {
            public Color sun, zenith, horizon, glow, ground;
            public Color ambientSky, ambientEquator, ambientGround;
            public Color cloud, cloudShade, fog;
            public float sunIntensity, sunVisibility, cloudCover, fogDensity;
        }

        static readonly float[] Hours = { 6.5f, 8f, 10.5f, 13.5f, 15.5f, 16.6f, 17.5f };
        static readonly float[] SunIntensity = { .95f, 1.45f, 1.85f, 1.8f, 1.5f, 1.15f, .85f };
        // Clear, slightly cool morning light; neutral white at midday; yellow then red-orange late afternoon.
        static readonly Color[] SunColors =
        {
            new Color(1f, .87f, .74f), new Color(1f, .95f, .88f), new Color(1f, .98f, .95f), new Color(1f, .97f, .92f),
            new Color(1f, .88f, .70f), new Color(1f, .72f, .45f), new Color(1f, .55f, .30f)
        };
        static readonly Color[] Zenith =
        {
            new Color(.33f, .56f, .88f), new Color(.25f, .50f, .88f), new Color(.18f, .44f, .86f), new Color(.19f, .45f, .85f),
            new Color(.24f, .46f, .80f), new Color(.30f, .42f, .70f), new Color(.30f, .34f, .58f)
        };
        static readonly Color[] Horizon =
        {
            new Color(.80f, .87f, .94f), new Color(.74f, .85f, .96f), new Color(.68f, .82f, .96f), new Color(.70f, .83f, .96f),
            new Color(.86f, .84f, .80f), new Color(.98f, .74f, .52f), new Color(1f, .56f, .34f)
        };
        static readonly Color[] Glow =
        {
            new Color(1f, .88f, .76f), new Color(1f, .93f, .84f), new Color(1f, .97f, .92f), new Color(1f, .95f, .88f),
            new Color(1f, .82f, .58f), new Color(1f, .62f, .34f), new Color(1f, .45f, .22f)
        };
        static readonly Color[] AmbientSky =
        {
            new Color(.62f, .70f, .80f), new Color(.64f, .73f, .82f), new Color(.66f, .74f, .82f), new Color(.66f, .73f, .80f),
            new Color(.70f, .68f, .66f), new Color(.72f, .58f, .50f), new Color(.62f, .46f, .42f)
        };

        static readonly Color OvercastZenith = new Color(.40f, .45f, .50f);
        static readonly Color OvercastHorizon = new Color(.58f, .62f, .66f);
        static readonly Color RainCloudLit = new Color(.64f, .67f, .72f);
        static readonly Color RainCloudShade = new Color(.30f, .33f, .37f);
        static readonly Color RainAmbient = new Color(.45f, .52f, .58f);
        static readonly Color Ground = new Color(.36f, .35f, .34f);

        // 0 at round start, 1 when the round timer reaches zero.
        public static float Progress(double deadline, double now, float roundSeconds)
        {
            if (roundSeconds <= 0f || deadline <= 0d) return 0f;
            return Mathf.Clamp01(1f - (float)((deadline - now) / roundSeconds));
        }

        public static float Hour(float progress) => Mathf.Lerp(StartHour, EndHour, Mathf.Clamp01(progress));

        // Degrees above the horizon. Always positive between StartHour and EndHour: no night inside a round.
        public static float SunElevation(float hour) =>
            PeakElevation * Mathf.Sin(Mathf.PI * Mathf.Clamp(hour - SunriseHour, 0f, DaylightHours) / DaylightHours);

        // East in the morning, west in the afternoon, relative to the sun direction saved in the scene.
        public static float SunYawOffset(float hour) => Mathf.Lerp(-YawSweep, YawSweep, Mathf.InverseLerp(StartHour, EndHour, hour));

        // rainIntensity: 0..1 while it rains, ignored when sunny.
        public static Look Evaluate(float hour, bool rainy, float rainIntensity)
        {
            var look = new Look
            {
                sun = Sample(SunColors, hour),
                sunIntensity = Sample(SunIntensity, hour),
                zenith = Sample(Zenith, hour),
                horizon = Sample(Horizon, hour),
                glow = Sample(Glow, hour),
                ambientSky = Sample(AmbientSky, hour),
                ground = Ground,
                sunVisibility = 1f,
                cloudCover = .38f,
                fogDensity = .0035f
            };
            look.cloud = Color.Lerp(Color.white, look.glow, .45f);
            look.cloudShade = Color.Lerp(look.zenith, new Color(.62f, .66f, .72f), .55f);

            if (rainy)
            {
                var rain = Mathf.Clamp01(rainIntensity);
                var w = .6f + .4f * rain;
                // Keep a little of the time-of-day tint so a rainy afternoon still reads warmer than a rainy morning.
                look.zenith = Color.Lerp(look.zenith, OvercastZenith * Mathf.Lerp(1f, .8f, rain), w);
                look.horizon = Color.Lerp(look.horizon, Color.Lerp(OvercastHorizon, look.horizon * .75f, .25f) * Mathf.Lerp(1f, .82f, rain), w);
                look.glow = Color.Lerp(look.glow, look.horizon, .7f);
                look.sun = Color.Lerp(look.sun, Greyed(look.sun), .6f);
                look.sunIntensity *= Mathf.Lerp(1f, .3f, w);
                look.sunVisibility = (1f - w) * .5f;
                look.cloudCover = Mathf.Lerp(.38f, .97f, w);
                look.cloud = RainCloudLit * Mathf.Lerp(1f, .78f, rain);
                look.cloudShade = RainCloudShade * Mathf.Lerp(1f, .75f, rain);
                look.ambientSky = Color.Lerp(look.ambientSky, RainAmbient, w);
                look.fogDensity = Mathf.Lerp(.008f, .03f, rain);
            }

            look.fog = look.horizon * (rainy ? .85f : 1f);
            look.ambientEquator = Color.Lerp(look.ambientSky, look.horizon, .5f) * .85f;
            look.ambientGround = look.ambientSky * .42f;
            return look;
        }

        // Rain strength in 0.12..1, changing smoothly every RainSegmentSeconds between drizzle,
        // steady rain and downpour. Same seed and time give the same value on every client.
        public static float RainIntensity(int seed, double seconds)
        {
            var s = Math.Max(0d, seconds) / RainSegmentSeconds;
            var segment = (long)Math.Floor(s);
            var f = (float)(s - segment);
            var u = f * f * (3f - 2f * f);
            return Mathf.Lerp(RainTarget(seed, segment), RainTarget(seed, segment + 1), u);
        }

        static float RainTarget(int seed, long segment)
        {
            var h = Hash01(seed, segment);
            if (h < .35f) return Mathf.Lerp(.12f, .3f, h / .35f);              // drizzle
            if (h > .72f) return Mathf.Lerp(.8f, 1f, (h - .72f) / .28f);       // downpour
            return Mathf.Lerp(.35f, .7f, (h - .35f) / .37f);                     // steady rain
        }

        static float Hash01(int seed, long segment)
        {
            unchecked
            {
                var h = (uint)seed * 0x9E3779B1u ^ (uint)segment * 0x85EBCA77u ^ (uint)(segment >> 32) * 0xC2B2AE3Du;
                h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
                return (h & 0xFFFFFF) / 16777216f;
            }
        }

        static Color Greyed(Color c)
        {
            var l = c.r * .3f + c.g * .59f + c.b * .11f;
            return new Color(l, l, l, c.a);
        }

        static int Segment(float hour, out float t)
        {
            if (hour <= Hours[0]) { t = 0f; return 0; }
            for (var i = 0; i < Hours.Length - 1; i++)
                if (hour <= Hours[i + 1]) { t = Mathf.InverseLerp(Hours[i], Hours[i + 1], hour); return i; }
            t = 1f; return Hours.Length - 2;
        }

        static float Sample(float[] keys, float hour) { var i = Segment(hour, out var t); return Mathf.Lerp(keys[i], keys[i + 1], t); }
        static Color Sample(Color[] keys, float hour) { var i = Segment(hour, out var t); return Color.Lerp(keys[i], keys[i + 1], t); }
    }
}
