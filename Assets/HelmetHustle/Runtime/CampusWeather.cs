using HelmetHustle.Domain;
using UnityEngine;

namespace HelmetHustle
{
    public sealed class CampusWeather : MonoBehaviour
    {
        public Light sun;
        public ParticleSystem rain;
        public AudioSource ambience;
        public GameObject sunnyGrade;
        public GameObject rainyGrade;

        // Time of day shown in the menu and lobby, before a round runs (0 = round start).
        const float IdleProgress = .15f;
        const string SkyShader = "HelmetHustle/CampusSky";

        static readonly int ZenithColor = Shader.PropertyToID("_ZenithColor");
        static readonly int HorizonColor = Shader.PropertyToID("_HorizonColor");
        static readonly int GroundColor = Shader.PropertyToID("_GroundColor");
        static readonly int SunColor = Shader.PropertyToID("_SunColor");
        static readonly int SunGlowColor = Shader.PropertyToID("_SunGlowColor");
        static readonly int SunDirection = Shader.PropertyToID("_SunDirection");
        static readonly int SunVisibility = Shader.PropertyToID("_SunVisibility");
        static readonly int CloudColor = Shader.PropertyToID("_CloudColor");
        static readonly int CloudShadeColor = Shader.PropertyToID("_CloudShadeColor");
        static readonly int CloudCover = Shader.PropertyToID("_CloudCover");

        int applied = -1;
        float ambienceVolume = 1f;
        float heldProgress = IdleProgress;
        float sunBaseYaw;
        float rainBaseRate;
        int rainBaseMaxParticles;
        Material sceneSky, sky;

        public float Progress { get; private set; } = IdleProgress;
        public float RainIntensity { get; private set; }

        void Awake()
        {
            if (sun != null) sunBaseYaw = sun.transform.eulerAngles.y;
            if (rain != null) { rainBaseRate = rain.emission.rateOverTimeMultiplier; rainBaseMaxParticles = rain.main.maxParticles; }

            // Work on a copy so Play mode never writes into the saved sky material.
            sceneSky = RenderSettings.skybox;
            var source = sceneSky != null && sceneSky.shader != null && sceneSky.shader.name == SkyShader ? sceneSky : null;
            var shader = source != null ? source.shader : Shader.Find(SkyShader);
            if (shader == null) return;
            sky = source != null ? new Material(source) : new Material(shader);
            sky.name = "CampusSky (runtime)";
            RenderSettings.skybox = sky;
            if (sun != null) RenderSettings.sun = sun;
        }

        void OnDestroy()
        {
            if (sky == null) return;
            if (RenderSettings.skybox == sky) RenderSettings.skybox = sceneSky;
            Destroy(sky);
        }

        void Update()
        {
            var match = HustleMatch.Instance;
            var live = match != null && match.IsSpawned;
            if (live && applied != match.Weather.Value) ApplyWeather(match.Weather.Value == 1);

            var rainy = live && match.Weather.Value == 1;
            Progress = CurrentProgress(match, live);
            RainIntensity = rainy ? SkyCycle.RainIntensity(match.RoundNumber.Value * 7919 + 17, match.Now) : 0f;

            var hour = SkyCycle.Hour(Progress);
            var look = SkyCycle.Evaluate(hour, rainy, RainIntensity);
            ApplySun(hour, look);
            ApplySky(look);
            ApplyAmbience(look);
            ApplyRain(rainy);
        }

        float CurrentProgress(HustleMatch match, bool live)
        {
            if (!live) return IdleProgress;
            var phase = match.Phase.Value;
            if (phase == RoundPhase.Playing)
            {
                var seconds = match.config != null ? match.config.roundSeconds : 200f;
                heldProgress = SkyCycle.Progress(match.Deadline.Value, match.Now, seconds);
                return heldProgress;
            }
            // Results keep the light the round ended with; lobby and aborted rounds go back to morning.
            return phase == RoundPhase.Results ? heldProgress : IdleProgress;
        }

        void ApplyWeather(bool rainy)
        {
            applied = rainy ? 1 : 0;
            if (sunnyGrade != null) sunnyGrade.SetActive(!rainy);
            if (rainyGrade != null) rainyGrade.SetActive(rainy);
            if (rain != null) { if (rainy) rain.Play(); else rain.Stop(); }
            if (ambience == null) return;
            var library = AudioManager.Instance != null && AudioManager.Instance.library != null
                ? AudioManager.Instance.library : Resources.Load<SoundLibrary>("SoundLibrary");
            if (library == null || !library.TryGet(rainy ? SoundIds.AmbienceRainy : SoundIds.AmbienceSunny, out var entry)) return;
            var clip = SoundLibrary.Pick(entry);
            if (clip == null) return;
            ambienceVolume = entry.volume;
            ambience.clip = clip; ambience.loop = true; ambience.Play();
        }

        void ApplySun(float hour, SkyCycle.Look look)
        {
            if (sun == null) return;
            sun.transform.rotation = Quaternion.Euler(SkyCycle.SunElevation(hour), sunBaseYaw + SkyCycle.SunYawOffset(hour), 0f);
            sun.color = look.sun;
            sun.intensity = look.sunIntensity;
        }

        void ApplySky(SkyCycle.Look look)
        {
            RenderSettings.ambientSkyColor = look.ambientSky;
            RenderSettings.ambientEquatorColor = look.ambientEquator;
            RenderSettings.ambientGroundColor = look.ambientGround;
            RenderSettings.fog = true;
            RenderSettings.fogColor = look.fog;
            RenderSettings.fogDensity = look.fogDensity;
            if (sky == null) return;
            sky.SetColor(ZenithColor, look.zenith);
            sky.SetColor(HorizonColor, look.horizon);
            sky.SetColor(GroundColor, look.ground);
            sky.SetColor(SunColor, look.sun);
            sky.SetColor(SunGlowColor, look.glow);
            sky.SetFloat(SunVisibility, look.sunVisibility);
            sky.SetColor(CloudColor, look.cloud);
            sky.SetColor(CloudShadeColor, look.cloudShade);
            sky.SetFloat(CloudCover, look.cloudCover);
            if (sun != null) sky.SetVector(SunDirection, -sun.transform.forward);
        }

        void ApplyAmbience(SkyCycle.Look look)
        {
            if (ambience == null) return;
            var rainScale = applied == 1 ? Mathf.Lerp(.5f, 1f, RainIntensity) : 1f;
            ambience.volume = ambienceVolume * rainScale * AudioManager.GetVolume(AudioManager.Channel.Sfx);
        }

        void ApplyRain(bool rainy)
        {
            if (rain == null || !rainy) return;
            // Drizzle at a quarter of the scene's rain, downpour at nearly double.
            var emission = rain.emission;
            emission.rateOverTimeMultiplier = rainBaseRate * Mathf.Lerp(.25f, 1.9f, RainIntensity);
            var main = rain.main;
            var needed = Mathf.CeilToInt(rainBaseMaxParticles * 1.9f);
            if (main.maxParticles < needed) main.maxParticles = needed;
        }
    }
}
