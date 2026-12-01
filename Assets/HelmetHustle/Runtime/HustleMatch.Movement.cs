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

        sealed class SlipTracking
        {
            public readonly SlipperyAreaEntries entries = new SlipperyAreaEntries();
            public Vector3 position;
            public bool initialized;
            public double sampleAt;
        }

        readonly Dictionary<ulong, SlipTracking> slipTracking = new Dictionary<ulong, SlipTracking>();
        int slipRound = -1;

        // Called on the host from each network player's Update, independent of client requests.
        public void TickSlipAreas(HustlePlayer player)
        {
            if (!IsServer || Model == null || player == null) return;
            if (slipRound != Model.RoundNumber)
            {
                slipTracking.Clear();
                slipRound = Model.RoundNumber;
            }
            var actor = player.OwnerClientId;
            if (!slipTracking.TryGetValue(actor, out var tracking))
                slipTracking[actor] = tracking = new SlipTracking();
            var position = player.transform.position;
            var travel = position - tracking.position;
            travel.y = 0;
            var elapsed = Now - tracking.sampleAt;
            var walkingSpeed = config.walkingSpeed * Model.LoadSpeedMultiplier(actor);
            var minimumSprintTravel = (walkingSpeed + .05f) * elapsed;
            var sprintingMotion = tracking.initialized && elapsed > 0 &&
                travel.sqrMagnitude > minimumSprintTravel * minimumSprintTravel;
            tracking.position = position;
            tracking.initialized = true;
            tracking.sampleAt = Now;
            var entered = tracking.entries.Update(Model.RoundNumber,
                FindObjectsByType<CampusSlipperyArea>().Where(area => area.Contains(position)).Select(area => area.areaId));
            // Entry is consumed even in sunshine or while walking. Sprinting later inside cannot reroll.
            if (!sprintingMotion || Weather.Value != 1 || !player.ServerSprinting.Value ||
                !Model.CanAct(actor, Now) || Model.IsQueueProtected(actor) || IsSuspiciousAction(actor)) return;
            foreach (var areaId in entered)
            {
                if (UnityEngine.Random.value >= config.slipChance) continue;
                if (!Model.Slip(actor, Now, config.slipSeconds, out var dropped)) break;
                CancelActorActions(actor);
                player.SetServerSprint(false);
                player.SetCapturedUntil(Now + config.slipSeconds);
                EmitSound(position, config.loudHearingRange, true, WorldSound.Slip);
                Feedback(actor, dropped >= 0 ? "You slipped and dropped a bag item!" : "You slipped. Keep your footing!");
                Publish();
                break;
            }
        }

        // Retained for existing clients. Requests never evaluate or reroll a slip.
        [Rpc(SendTo.Server)] public void SlipRpc(int areaId, RpcParams rpc = default) { }
    }
}
