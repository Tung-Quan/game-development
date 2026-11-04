using UnityEngine;

namespace HelmetHustle
{
    public sealed class CampusWeather : MonoBehaviour
    {
        public Light sun;
        public ParticleSystem rain;
        public AudioSource ambience;
        int applied = -1;
        AudioClip generatedRain;
        void Update()
        {
            var match = HustleMatch.Instance;
            if (match == null || !match.IsSpawned || applied == match.Weather.Value) return;
            applied = match.Weather.Value; var rainy = applied == 1;
            if (sun != null) { sun.intensity = rainy ? .7f : 1.8f; sun.color = rainy ? new Color(.72f, .82f, 1) : new Color(1, .91f, .74f); }
            RenderSettings.fog = rainy; RenderSettings.fogColor = new Color(.3f, .38f, .42f); RenderSettings.fogDensity = .012f;
            RenderSettings.ambientLight = rainy ? new Color(.45f, .52f, .58f) : new Color(.65f, .7f, .73f);
            if (rain != null) { if (rainy) rain.Play(); else rain.Stop(); }
            if (ambience == null) return;
            if (rainy)
            {
                if (generatedRain == null)
                {
                    var samples = new float[44100]; var rng = new System.Random(731); var smooth = 0f;
                    for (int i = 0; i < samples.Length; i++) { smooth = .6f * smooth + .4f * ((float)rng.NextDouble() * 2 - 1); samples[i] = smooth * .25f; }
                    generatedRain = AudioClip.Create("Prototype Rain Ambience", samples.Length, 1, 22050, false); generatedRain.SetData(samples, 0);
                }
                ambience.clip = generatedRain; ambience.loop = true; ambience.volume = .28f; ambience.Play();
            }
            else ambience.Stop();
        }
        void OnDestroy() { if (generatedRain != null) Destroy(generatedRain); }
    }
}
