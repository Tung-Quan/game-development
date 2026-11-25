using UnityEngine;

namespace HelmetHustle
{
    // Owner: Huy. Bike-alarm VFX: a red light flashes where the alarm was heard, driven by the
    // WorldSoundHeard event so every client sees it without new RPCs (GDD 1.6). A small pool keeps
    // overlapping alarms cheap; when all lights are busy the oldest is reused.
    public sealed class AlarmLights : MonoBehaviour
    {
        public static AlarmLights Instance { get; private set; }

        const int PoolSize = 3;
        const float Range = 6f;
        const float Height = 1.2f;
        const float Duration = 3f;
        static readonly Color AlarmColor = new Color(1f, .231f, .188f); // #FF3B30

        readonly Light[] pool = new Light[PoolSize];
        readonly float[] startedAt = new float[PoolSize];

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance == null && FindAnyObjectByType<AlarmLights>() == null)
                new GameObject("Alarm Lights").AddComponent<AlarmLights>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            for (var i = 0; i < PoolSize; i++)
            {
                var lightObject = new GameObject("Alarm Light " + i);
                lightObject.transform.SetParent(transform, false);
                pool[i] = lightObject.AddComponent<Light>();
                pool[i].type = LightType.Point;
                pool[i].color = AlarmColor;
                pool[i].range = Range;
                pool[i].enabled = false;
                startedAt[i] = float.NegativeInfinity;
            }
        }

        void OnEnable() { HustleMatch.WorldSoundHeard += OnWorldSound; }
        void OnDisable() { HustleMatch.WorldSoundHeard -= OnWorldSound; }

        void OnWorldSound(WorldSound sound, Vector3 position)
        {
            if (sound != WorldSound.BikeAlarm) return;
            var slot = FreeSlot();
            pool[slot].transform.position = position + Vector3.up * Height;
            startedAt[slot] = Time.time;
            pool[slot].enabled = true;
        }

        int FreeSlot()
        {
            var oldest = 0;
            for (var i = 0; i < PoolSize; i++)
            {
                if (!pool[i].enabled) return i;
                if (startedAt[i] < startedAt[oldest]) oldest = i;
            }
            return oldest;
        }

        void Update()
        {
            for (var i = 0; i < PoolSize; i++)
            {
                if (!pool[i].enabled) continue;
                var elapsed = Time.time - startedAt[i];
                if (elapsed >= Duration) { pool[i].enabled = false; continue; }
                pool[i].intensity = FlashIntensity(elapsed, Duration);
            }
        }

        // Square wave: `peak` during the first half of each 1/hz cycle, 0 in the second half and
        // outside [0, duration).
        public static float FlashIntensity(float elapsed, float duration = Duration, float hz = 4f, float peak = 6f)
        {
            if (elapsed < 0f || elapsed >= duration) return 0f;
            return elapsed * hz % 1f < .5f ? peak : 0f;
        }
    }
}
