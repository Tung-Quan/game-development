using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Quân. ShopManager: opening the Shop, tool orders and ShopTime (GDD 1.3 B).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        sealed class ShopPurchase
        {
            public int lockpicks, wrenches;
            public double completesAt;
        }

        readonly Dictionary<ulong, ShopPurchase> purchases = new Dictionary<ulong, ShopPurchase>();

        [Rpc(SendTo.Server)] public void OpenShopRpc(RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (!Throttle(actor) || !Model.CanAct(actor, Now) || Model.IsQueueProtected(actor) || shopPoint == null || !NearPoint(actor, shopPoint.position, config.interactionRange)) return;
            ShopStateRpc(RpcTarget.Single(actor, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server)] public void BuyToolsRpc(int lockpicks, int wrenches, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (!Throttle(actor) || !Model.CanAct(actor, Now) || Model.IsQueueProtected(actor) || shopPoint == null || !NearPoint(actor, shopPoint.position, config.interactionRange) ||
                purchases.ContainsKey(actor) || lockpicks < 0 || wrenches < 0 || !Model.CanBuy(actor, lockpicks, wrenches, Now, out _))
            { Feedback(actor, "Not enough Cash, backpack space or time to buy those tools."); return; }
            purchases[actor] = new ShopPurchase { lockpicks = lockpicks, wrenches = wrenches, completesAt = Now + config.shopBaseSeconds + config.shopItemSeconds * (lockpicks + wrenches) };
            SendTimer(actor, 0, true, purchases[actor].completesAt - Now);
            Feedback(actor, $"Shop order is being packed ({config.shopBaseSeconds + config.shopItemSeconds * (lockpicks + wrenches):0.0}s).");
        }

        void TickShopPurchases()
        {
            foreach (var pair in purchases.ToArray())
            {
                var actor = pair.Key; var purchase = pair.Value;
                if (!Model.CanAct(actor, Now) || shopPoint == null || !NearPoint(actor, shopPoint.position, config.interactionRange))
                { purchases.Remove(actor); SendTimer(actor, 0, false); Feedback(actor, "Shop order cancelled."); continue; }
                if (Now < purchase.completesAt) continue;
                purchases.Remove(actor); SendTimer(actor, 0, false);
                if (Model.BuyTools(actor, purchase.lockpicks, purchase.wrenches))
                { Feedback(actor, "Tools bought. They use backpack slots and do not carry over."); Publish(); }
                else Feedback(actor, "Purchase failed. Check Cash and backpack space.");
            }
        }
    }
}
