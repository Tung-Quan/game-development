using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace HelmetHustle
{
    // Local, client-side audio. Call AudioManager.Play(SoundIds.TrunkOpen) from anywhere; an id without a clip
    // logs one warning and is skipped, so gameplay code can add calls before the sounds exist.
    public sealed class AudioManager : MonoBehaviour
    {
        public enum Channel { Master, Music, Sfx }

        public static AudioManager Instance { get; private set; }
        public SoundLibrary library;
        [Min(1)] public int spatialVoices = 12;
        [Min(0)] public float musicFadeSeconds = 1f;

        AudioSource ui, guardVoice;
        int guardVoicePriority;
        AudioSource[] voices;
        readonly AudioSource[] music = new AudioSource[2];
        int nextVoice, activeMusic;
        string currentMusic;
        Coroutine fade;
        readonly float[] volume = { 1, 1, 1 };
        readonly HashSet<string> warned = new HashSet<string>();
        static bool warnedMissingInstance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance == null && FindAnyObjectByType<AudioManager>() == null) new GameObject("Audio Manager").AddComponent<AudioManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            // Bootstrap runs once per session, so the manager must outlive the scene reload on Leave.
            DontDestroyOnLoad(gameObject);
            if (library == null) library = Resources.Load<SoundLibrary>("SoundLibrary");
            ui = NewSource("UI", 0);
            guardVoice = NewSource("Guard dialogue", 1);
            voices = new AudioSource[spatialVoices];
            for (int i = 0; i < voices.Length; i++) voices[i] = NewSource("Voice " + i, 1);
            for (int i = 0; i < music.Length; i++) { music[i] = NewSource("Music " + i, 0); music[i].loop = true; }
            for (int i = 0; i < volume.Length; i++) volume[i] = PlayerPrefs.GetFloat(VolumeKey((Channel)i), 1f);
            AudioListener.volume = volume[(int)Channel.Master];
        }

        void OnDestroy() { if (Instance == this) Instance = null; }

        AudioSource NewSource(string name, float spatialBlend)
        {
            var source = new GameObject(name).AddComponent<AudioSource>();
            source.transform.SetParent(transform, false);
            source.playOnAwake = false; source.spatialBlend = spatialBlend; source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        public static event Action<string> Played;

        // 2D sound: UI, notifications, stingers, sounds of the local player.
        public static void Play(string id) { if (TryInstance(out var audio)) audio.PlayAt(id, null); }

        // 3D sound heard from a world position: trunks, alarms, other players.
        public static void Play(string id, Vector3 position) { if (TryInstance(out var audio)) audio.PlayAt(id, position); }

        public static void PlayGuardBark(GuardMode trigger, Vector3 position)
        {
            if (!TryInstance(out var audio)) return;
            switch (trigger)
            {
                case GuardMode.Investigate: audio.PlayGuardVoice(SoundIds.BarkInvestigate, position, 1); break;
                case GuardMode.Warning: audio.PlayGuardVoice(SoundIds.BarkChase, position, 2); break;
                case GuardMode.Capture: audio.PlayGuardVoice(SoundIds.BarkCapture, position, 3); break;
            }
        }

        internal static void StopGuardBarks()
        {
            if (Instance != null) Instance.guardVoice.Stop();
        }

        // Cross-fades to a looping track; the same id again is ignored, null fades the music out.
        public static void PlayMusic(string id) { if (TryInstance(out var audio)) audio.SwitchMusic(id); }

        public static void StopMusic() => PlayMusic(null);

        public static float GetVolume(Channel channel) => Instance != null ? Instance.volume[(int)channel] : 1f;

        public static void SetVolume(Channel channel, float value)
        {
            if (!TryInstance(out var audio)) return;
            value = Mathf.Clamp01(value);
            audio.volume[(int)channel] = value;
            // Staged only: sliders call this on every drag step; PlayerPrefs is written to disk on quit or by the caller.
            PlayerPrefs.SetFloat(VolumeKey(channel), value);
            if (channel == Channel.Master) AudioListener.volume = value;
            if (channel == Channel.Music && audio.fade == null) audio.music[audio.activeMusic].volume = audio.MusicVolume(audio.currentMusic);
        }

        static string VolumeKey(Channel channel) => "HelmetHustle.Volume." + channel;

        static bool TryInstance(out AudioManager audio)
        {
            audio = Instance;
            if (audio != null) return true;
            if (!warnedMissingInstance) { warnedMissingInstance = true; Debug.LogWarning("AudioManager: no instance in the scene, sounds are skipped."); }
            return false;
        }

        bool TryResolve(string id, out SoundLibrary.Sound sound, out AudioClip clip)
        {
            clip = null; sound = null;
            if (library != null && library.TryGet(id, out sound)) clip = SoundLibrary.Pick(sound);
            if (clip != null) return true;
            if (warned.Add(id ?? "")) Debug.LogWarning($"AudioManager: no clip for sound id \"{id}\" yet, skipped.");
            return false;
        }

        void PlayAt(string id, Vector3? position)
        {
            if (!TryResolve(id, out var sound, out var clip)) return;
            var gain = sound.volume * volume[(int)Channel.Sfx];
            if (position == null) { ui.PlayOneShot(clip, gain); Played?.Invoke(id); return; }
            var source = voices[nextVoice]; nextVoice = (nextVoice + 1) % voices.Length;
            PlaySpatial(id, source, sound, clip, position.Value, gain);
        }

        void PlayGuardVoice(string id, Vector3 position, int priority)
        {
            if (!TryResolve(id, out var sound, out var clip)) return;
            var listener = FindAnyObjectByType<AudioListener>();
            if (listener != null &&
                (listener.transform.position - position).sqrMagnitude >= sound.maxDistance * sound.maxDistance) return;

            if (guardVoice.isPlaying && priority <= guardVoicePriority &&
                (listener == null || (listener.transform.position - guardVoice.transform.position).sqrMagnitude <
                    guardVoice.maxDistance * guardVoice.maxDistance)) return;

            // One dialogue source per client. A warning or capture can interrupt a less urgent line.
            guardVoice.Stop();
            guardVoicePriority = priority;
            PlaySpatial(id, guardVoice, sound, clip, position, sound.volume * volume[(int)Channel.Sfx]);
        }

        static void PlaySpatial(string id, AudioSource source, SoundLibrary.Sound sound, AudioClip clip, Vector3 position, float gain)
        {
            source.transform.position = position;
            source.maxDistance = sound.maxDistance;
            source.pitch = 1f + UnityEngine.Random.Range(-sound.pitchJitter, sound.pitchJitter);
            source.clip = clip;
            source.volume = gain;
            source.Play();
            Played?.Invoke(id);
        }

        float MusicVolume(string id) => id != null && library != null && library.TryGet(id, out var sound) ? sound.volume * volume[(int)Channel.Music] : 0f;

        void SwitchMusic(string id)
        {
            if (id == currentMusic) return;
            AudioClip clip = null;
            SoundLibrary.Sound sound = null;
            if (id != null && !TryResolve(id, out sound, out clip)) return;
            currentMusic = id;
            if (fade != null) StopCoroutine(fade);
            fade = StartCoroutine(CrossFade(clip, MusicVolume(id), sound?.loop ?? true));
        }

        IEnumerator CrossFade(AudioClip clip, float target, bool loop)
        {
            var from = music[activeMusic];
            activeMusic = 1 - activeMusic;
            var to = music[activeMusic];
            var start = from.volume;
            to.clip = clip; to.volume = 0f; to.loop = loop;
            if (clip != null) to.Play();
            for (float t = 0; t < musicFadeSeconds; t += Time.unscaledDeltaTime)
            {
                var k = t / musicFadeSeconds;
                from.volume = Mathf.Lerp(start, 0f, k); to.volume = Mathf.Lerp(0f, target, k);
                yield return null;
            }
            from.Stop(); from.volume = 0f; to.volume = target;
            if (clip == null) to.Stop();
            fade = null;
        }
    }
}
