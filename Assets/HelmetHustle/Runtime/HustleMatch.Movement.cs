using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Nam. PlayerController host checks: sprint state and rain slips (GDD 1.3 E, 1.4 D).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        [Rpc(SendTo.Server)] public void SprintStateRpc(bool sprinting, RpcParams rpc = default)
        {
            var player = Player(rpc.Receive.SenderClientId);
            if (player != null) player.SetServerSprint(sprinting && Model != null && Model.CanAct(rpc.Receive.SenderClientId, Now));
        }

        [Rpc(SendTo.Server)] public void SlipRpc(int areaId, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (Weather.Value != 1 || !Model.CanAct(actor, Now) || !IsSlipperyArea(areaId, Player(actor)?.transform.position ?? Vector3.one) ||
                UnityEngine.Random.value >= config.slipChance) return;
            var player = Player(actor);
            if (player == null || !player.ServerSprinting.Value) return;
            if (Model.Slip(actor, Now, config.slipSeconds, out var dropped))
            {
                player.SetCapturedUntil(Now + config.slipSeconds);
                EmitSound(player.transform.position, config.loudHearingRange, true);
                Feedback(actor, dropped >= 0 ? "You slipped and dropped a bag item!" : "You slipped. Keep your footing!");
                Publish();
            }
        }

        bool IsSlipperyArea(int id, Vector3 position)
        {
            var area = FindObjectsByType<CampusSlipperyArea>().FirstOrDefault(a => a.areaId == id);
            return area != null && area.Contains(position);
        }
    }
}
