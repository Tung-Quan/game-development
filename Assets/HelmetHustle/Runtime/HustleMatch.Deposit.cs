using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Quân. DepositManager: queue, queue area, DepositTime and deposit completion (GDD 1.3 G).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        readonly Dictionary<ulong, double> depositEnds = new Dictionary<ulong, double>();

        // Hands in every carried item that fits the Item List.
        [Rpc(SendTo.Server)] public void JoinDepositRpc(RpcParams rpc = default) => JoinDeposit(rpc.Receive.SenderClientId, null);

        // Hands in only the items the player picked in the Deposit list (the rest stay in the backpack).
        [Rpc(SendTo.Server)] public void JoinDepositWithRpc(int[] picks, RpcParams rpc = default) =>
            JoinDeposit(rpc.Receive.SenderClientId, picks ?? Array.Empty<int>());

        void JoinDeposit(ulong actor, int[] picks)
        {
            if (!Throttle(actor) || !Model.CanAct(actor, Now) || !InDepositArea(actor)) return;
            if (!Model.JoinDepositQueue(actor, picks)) { Feedback(actor, "No depositable items. Your bag stays at risk until you join the queue."); return; }
            foreach (var guard in FindObjectsByType<CampusGuard>()) guard.DepositProtectionStarted(actor);
            // No banner here: the Deposit panel and the countdown ring already show the queue.
            UpdateDepositQueue(); SendPrivate(actor);
        }

        void TickDepositQueue() => UpdateDepositQueue();

        void UpdateDepositQueue()
        {
            if (Model == null || depositPoint == null) return;
            foreach (var id in Model.DepositQueue.ToArray())
                if (!InDepositArea(id))
                {
                    Model.LeaveDepositQueue(id); if (depositEnds.Remove(id)) SendTimer(id, 1, false);
                    Feedback(id, "You left the Deposit area and lost your place in line.");
                }
            var head = Model.DepositQueueHead;
            if (!head.HasValue) return;
            if (!depositEnds.TryGetValue(head.Value, out var end))
            {
                end = Now + Model.DepositDuration(head.Value); depositEnds[head.Value] = end;
                SendTimer(head.Value, 1, true, end - Now);
                Feedback(head.Value, $"Deposit started. Keep your place for {end - Now:0.0}s.");
            }
            if (Now < end) return;
            var result = Model.CompleteDeposit(head.Value, Now);
            depositEnds.Remove(head.Value); SendTimer(head.Value, 1, false);
            Feedback(head.Value, result.accepted > 0 ? result.replaced > 0 ? "Deposit complete. A lower-value item was replaced." : "Deposit complete. Your loot is secured." : "Nothing could be deposited.");
            Publish();
        }

        bool InDepositArea(ulong id) => depositPoint != null && NearPoint(id, depositPoint.position, config.depositQueueRadius);
    }
}
