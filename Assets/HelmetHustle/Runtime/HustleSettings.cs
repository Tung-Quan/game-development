using UnityEngine;

namespace HelmetHustle
{
    // Local player preferences other than volume (AudioManager keeps those), stored in PlayerPrefs.
    public static class HustleSettings
    {
        public const string LookSensitivityKey = "HelmetHustle.LookSensitivity";
        public const float DefaultLookSensitivity = .08f;
        public const float MinLookSensitivity = .02f;
        public const float MaxLookSensitivity = .2f;

        static float? lookSensitivity;

        // Read every frame by the player camera, so it is cached; the setter stages the value and the
        // Settings panel saves PlayerPrefs when it closes. Clamped on read too, so a hand-edited or old
        // preference cannot make the camera unusable.
        public static float LookSensitivity
        {
            get => lookSensitivity ??= Clamp(PlayerPrefs.GetFloat(LookSensitivityKey, DefaultLookSensitivity));
            set
            {
                lookSensitivity = Clamp(value);
                PlayerPrefs.SetFloat(LookSensitivityKey, lookSensitivity.Value);
            }
        }

        // Drops the cached values so the next read comes from PlayerPrefs again.
        public static void Reload() => lookSensitivity = null;

        static float Clamp(float value) => Mathf.Clamp(value, MinLookSensitivity, MaxLookSensitivity);
    }
}
