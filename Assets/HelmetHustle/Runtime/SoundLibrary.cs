using System;
using System.Collections.Generic;
using UnityEngine;

namespace HelmetHustle
{
    // Maps sound ids (see SoundIds) to clips. Create one via Assets > Create > Helmet Hustle > Sound Library
    // and place it at Resources/SoundLibrary so AudioManager finds it without scene wiring.
    [CreateAssetMenu(menuName = "Helmet Hustle/Sound Library")]
    public sealed class SoundLibrary : ScriptableObject
    {
        [Serializable]
        public sealed class Sound
        {
            public string id;
            [Tooltip("One is picked at random each time the sound plays.")] public AudioClip[] clips;
            [Range(0, 1)] public float volume = 1f;
            [Range(0, .5f)] public float pitchJitter;
            [Min(1)] public float maxDistance = 20f;
            [Tooltip("Music only: off plays the track once.")] public bool loop = true;
        }

        public Sound[] sounds = Array.Empty<Sound>();
        Dictionary<string, Sound> lookup;

        public bool TryGet(string id, out Sound sound)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, Sound>(StringComparer.Ordinal);
                foreach (var s in sounds) if (s != null && !string.IsNullOrEmpty(s.id)) lookup[s.id] = s;
            }
            return lookup.TryGetValue(id ?? "", out sound);
        }

        public static AudioClip Pick(Sound sound)
        {
            if (sound?.clips == null || sound.clips.Length == 0) return null;
            return sound.clips[UnityEngine.Random.Range(0, sound.clips.Length)];
        }

        void OnValidate() => lookup = null;
    }
}
