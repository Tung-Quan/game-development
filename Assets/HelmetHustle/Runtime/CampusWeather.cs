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
        int applied = -1;
        float ambienceVolume = 1f;
        void Update()
        {
            if (ambience != null) ambience.volume = ambienceVolume * AudioManager.GetVolume(AudioManager.Channel.Sfx);
            var match = HustleMatch.Instance;
            if (match == null || !match.IsSpawned || applied == match.Weather.Value) return;
            applied = match.Weather.Value; var rainy = applied == 1;
            if (sunnyGrade != null) sunnyGrade.SetActive(!rainy);
            if (rainyGrade != null) rainyGrade.SetActive(rainy);
            if (sun != null) { sun.intensity = rainy ? .7f : 1.8f; sun.color = rainy ? new Color(.72f, .82f, 1) : new Color(1, .91f, .74f); }
            RenderSettings.fog = rainy; RenderSettings.fogColor = new Color(.3f, .38f, .42f); RenderSettings.fogDensity = .012f;
            RenderSettings.ambientLight = rainy ? new Color(.45f, .52f, .58f) : new Color(.65f, .7f, .73f);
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
    }
}
