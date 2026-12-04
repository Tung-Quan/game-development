using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Nam. InteractionSystem + LootRegistry hooks: hold-E on trunks, raincoats and mirrors, alarms and impact events (GDD 1.2 B, 1.4 E).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        sealed class InteractionAttempt
        {
            public int stationId, itemId;
            public double start, end, unlockAt, heartbeat;
            public double impactAt;
            public InteractionKind kind;
            public bool needsUnlock, lockpickPaid, alarmOnStart, impactTriggered;
            public ulong actor;
        }

        readonly Dictionary<ulong, InteractionAttempt> interactions = new Dictionary<ulong, InteractionAttempt>();
        readonly HashSet<int> occupiedStations = new HashSet<int>();

        [Rpc(SendTo.Server)] public void BeginInteractionRpc(int stationId, int expectedRevision, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (Model == null || !Throttle(actor) || !Model.CanAct(actor, Now) || interactions.ContainsKey(actor) || steals.ContainsKey(actor) || purchases.ContainsKey(actor) ||
                !stations.TryGetValue(stationId, out var target) || target.Revision != expectedRevision || !InReach(actor, target)) return;
            if (Model.IsQueueProtected(actor)) { Feedback(actor, "Finish your Deposit before taking another action."); return; }
            if (target.interaction != InteractionKind.Trunk && target.interaction != InteractionKind.Raincoat && target.interaction != InteractionKind.Mirror) return;
            if (occupiedStations.Contains(stationId)) { Feedback(actor, "Someone is already working on this vehicle."); return; }

            var player = Model.Player(actor);
            var action = new InteractionAttempt { actor = actor, stationId = stationId, kind = target.interaction, start = Now, heartbeat = Now };
            var multiplier = Model.InteractionMultiplier(actor);
            if (target.interaction == InteractionKind.Trunk)
            {
                var bike = Model.BikeForStation(stationId);
                if (bike == null) return;
                var item = bike.TrunkItemId >= 0 ? Model.Item(bike.TrunkItemId) : null;
                if (bike.TrunkOpen && (item == null || item.Location != LootLocation.World)) { Feedback(actor, "This trunk is empty."); return; }
                if (item != null && item.Location == LootLocation.World && !Model.CanCarry(actor)) { Feedback(actor, "Your backpack is full."); return; }
                action.itemId = item != null && item.Location == LootLocation.World ? item.Id : -1;
                action.needsUnlock = !bike.TrunkOpen;
                var getTime = item == null || item.Location != LootLocation.World ? 0 : item.Kind == ItemKind.Helmet ? config.helmetSeconds - config.trunkUnlockSeconds : config.premiumRaincoatSeconds - config.trunkUnlockSeconds;
                getTime = Mathf.Max(0, getTime) * multiplier;
                if (action.needsUnlock)
                {
                    if (player.Lockpicks <= 0) { Feedback(actor, "Buy a Lockpick at the Shop first."); return; }
                    action.unlockAt = Now + config.trunkUnlockSeconds * multiplier;
                    action.end = action.unlockAt + getTime;
                    action.alarmOnStart = TriggerBikeAlarm(bike, target.transform.position);
                    if (!action.alarmOnStart && bike.ImpactAssigned && !bike.ImpactTriggered)
                    {
                        action.impactAt = action.unlockAt;
                    }
                }
                else
                {
                    if (item == null || item.Location != LootLocation.World) return;
                    var takeTime = item.Kind == ItemKind.Helmet ? config.helmetSeconds - config.trunkUnlockSeconds : config.premiumRaincoatSeconds - config.trunkUnlockSeconds;
                    action.end = Now + Mathf.Max(.1f, takeTime) * multiplier;
                    action.unlockAt = double.PositiveInfinity;
                }
            }
            else
            {
                var item = Model.Items.Values.FirstOrDefault(i => i.HomeStationId == stationId && i.Location == LootLocation.World);
                if (item == null) { Feedback(actor, "This item has already been taken."); return; }
                if (!Model.CanCarry(actor)) { Feedback(actor, "Your backpack is full."); return; }
                action.itemId = item.Id;
                if (target.interaction == InteractionKind.Raincoat)
                    action.end = Now + config.commonRaincoatSeconds * multiplier;
                else
                {
                    if (player.Wrenches <= 0) { Feedback(actor, "Buy a Wrench at the Shop first."); return; }
                    var bike = Model.BikeForStation(stationId);
                    action.alarmOnStart = bike != null && TriggerBikeAlarm(bike, target.transform.position);
                    if (!action.alarmOnStart && Model.TryTriggerMetalClang(item.Id)) EmitSound(target.transform.position, config.normalHearingRange, false, WorldSound.Impact);
                    action.end = Now + config.mirrorSeconds * multiplier;
                }
            }
            occupiedStations.Add(stationId); interactions[actor] = action;
            ActionStateRpc(true, Now, action.end - Now, RpcTarget.Single(actor, RpcTargetUse.Temp));
            // Replicates the trunk's busy flag; a trunk whose lock is already open lifts its seat for everyone right away.
            if (action.kind == InteractionKind.Trunk) PublishWorld();
        }

        [Rpc(SendTo.Server)] public void HoldInteractionRpc(RpcParams rpc = default)
        {
            if (interactions.TryGetValue(rpc.Receive.SenderClientId, out var action)) action.heartbeat = Now;
        }

        [Rpc(SendTo.Server)] public void CancelInteractionRpc(RpcParams rpc = default) => EndInteraction(rpc.Receive.SenderClientId, "Interaction cancelled.", false);

        bool TriggerBikeAlarm(HeistBikeState bike, Vector3 position)
        {
            if (bike == null || !Model.TryTriggerBikeAlarm(bike.BikeId)) return false;
            EmitSound(position, config.loudHearingRange, true, WorldSound.BikeAlarm); return true;
        }

        void TickInteractions()
        {
            foreach (var pair in interactions.ToArray())
            {
                var actor = pair.Key; var action = pair.Value;
                if (Now - action.heartbeat > .45 || !Model.CanAct(actor, Now) || Model.IsQueueProtected(actor) || !stations.TryGetValue(action.stationId, out var station) || !InReach(actor, station))
                { EndInteraction(actor, "Interaction cancelled.", false); continue; }
                if (action.needsUnlock && !action.lockpickPaid && Now >= action.unlockAt)
                {
                    var bike = Model.BikeForStation(action.stationId);
                    if (bike == null || !Model.ConsumeLockpick(actor)) { EndInteraction(actor, "You no longer have a Lockpick.", false); continue; }
                    action.lockpickPaid = true; bike.TrunkOpen = true;
                    Player(actor)?.PlayCrewReaction(CrewPose.TrunkOpen, Now, .55);
                    if (!action.alarmOnStart && action.impactAt > 0 && !action.impactTriggered && Model.TryTriggerTrunkImpact(bike.BikeId))
                    { action.impactTriggered = true; EmitSound(station.transform.position, config.normalHearingRange, false, WorldSound.Impact); }
                    var item = bike.TrunkItemId >= 0 ? Model.Item(bike.TrunkItemId) : null;
                    if (item == null || item.Location != LootLocation.World)
                    {
                        Feedback(actor, "The trunk is empty. The Lockpick was used."); EndInteraction(actor, "", true); Publish(); continue;
                    }
                    PublishWorld();
                }
                if (Now < action.end) continue;
                if (action.itemId >= 0 && (Model.Item(action.itemId)?.Location != LootLocation.World || !Model.CanCarry(actor)))
                { EndInteraction(actor, "Your backpack is full or this item was taken.", false); continue; }
                var toolCost = 0;
                if (action.kind == InteractionKind.Trunk) toolCost = action.lockpickPaid ? config.lockpickPrice : 0;
                if (action.kind == InteractionKind.Mirror)
                {
                    if (!Model.ConsumeWrench(actor)) { EndInteraction(actor, "You no longer have a Wrench.", false); continue; }
                    toolCost = config.wrenchPrice;
                }
                if (action.itemId >= 0 && !Model.TakeWorldItem(actor, action.itemId, toolCost))
                { EndInteraction(actor, "Your backpack is full or this item was taken.", false); continue; }
                Feedback(actor, "Collected " + Model.Item(action.itemId)?.Kind + ". The tier and value are now in your bag.");
                EndInteraction(actor, "", true); Publish();
            }
        }

        void EndInteraction(ulong actor, string notice, bool completed)
        {
            // An E release can reach the host after the attempt already finished.
            if (!interactions.Remove(actor, out var action)) return;
            occupiedStations.Remove(action.stationId);
            if (NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(actor))
                ActionStateRpc(false, 0, 0, RpcTarget.Single(actor, RpcTargetUse.Temp));
            if (!string.IsNullOrEmpty(notice)) Feedback(actor, notice);
            // Always republish a trunk: its busy flag cleared, so the seat closes (GDD 1.2 B) on every client.
            if (action.kind == InteractionKind.Trunk && Model != null) PublishWorld();
        }

        bool InReach(ulong actor, CampusInteractable target)
        {
            var player = Player(actor);
            var ignore = target.bikeId >= 0 && target.transform.parent != null ? target.transform.parent : target.transform;
            return player != null && Vector3.Distance(player.Eye, target.transform.position + Vector3.up * .7f) <= config.interactionRange + .8f &&
                HasLine(player.Eye, target.transform.position + Vector3.up * .7f, player.transform, ignore);
        }
    }
}
