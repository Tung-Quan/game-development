using System;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    public enum WorldSound : byte { BikeAlarm, Impact, Slip }

    public static class WorldSoundIds
    {
        public static string Of(WorldSound sound) => sound switch
        {
            WorldSound.BikeAlarm => SoundIds.BikeAlarm,
            WorldSound.Impact => SoundIds.ImpactClang,
            _ => SoundIds.Slip,
        };
    }

    // Owner: Huy. World sound events: guards already hear them through EmitSound; this RPC lets every
    // client play the matching clip at its world position (GDD 1.6 Sound Effects).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        // Raised on every client (host included) when a world sound arrives; tests and VFX listen to it.
        public static event Action<WorldSound, Vector3> WorldSoundHeard;

        [Rpc(SendTo.ClientsAndHost)] void WorldSoundRpc(WorldSound sound, Vector3 position, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            // Playback must not consume the gameplay RNG stream (slip rolls measure it).
            var randomState = UnityEngine.Random.state;
            AudioManager.Play(WorldSoundIds.Of(sound), position);
            UnityEngine.Random.state = randomState;
            WorldSoundHeard?.Invoke(sound, position);
        }
    }
}
