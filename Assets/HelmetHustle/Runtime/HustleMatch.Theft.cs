using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Nam. PvP Theft: steal attempts, observation cancel and cooldowns (GDD 1.2 C).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        struct Pair : IEquatable<Pair>
        {
            public ulong a, b;
            public Pair(ulong first, ulong second) { a = first; b = second; }
            public bool Equals(Pair other) => a == other.a && b == other.b;
            public override bool Equals(object obj) => obj is Pair other && Equals(other);
            public override int GetHashCode() => a.GetHashCode() * 397 ^ b.GetHashCode();
        }

        sealed class StealAttempt
        {
            public ulong victim;
            public int itemId;
            public double start, heartbeat, victimSightSince = -1;
        }

        readonly Dictionary<ulong, StealAttempt> steals = new Dictionary<ulong, StealAttempt>();
        readonly Dictionary<ulong, double> thiefReadyAt = new Dictionary<ulong, double>();
        readonly Dictionary<ulong, double> victimImmuneUntil = new Dictionary<ulong, double>();
        readonly Dictionary<Pair, double> spottedUntil = new Dictionary<Pair, double>();

        [Rpc(SendTo.Server)] public void BeginStealRpc(ulong victim, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (!Throttle(actor) || steals.ContainsKey(actor) || !ValidSteal(actor, victim)) { Feedback(actor, "Stay behind the player and keep within arm's reach."); return; }
            var victimState = Model.Player(victim);
            if (victimState == null || victimState.Inventory.Count == 0) return;
            var itemId = victimState.Inventory[UnityEngine.Random.Range(0, victimState.Inventory.Count)];
            steals[actor] = new StealAttempt { victim = victim, itemId = itemId, start = Now, heartbeat = Now };
            ActionStateRpc(true, Now, config.stealSeconds, RpcTarget.Single(actor, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server)] public void HoldStealRpc(RpcParams rpc = default)
        { if (steals.TryGetValue(rpc.Receive.SenderClientId, out var attempt)) attempt.heartbeat = Now; }

        [Rpc(SendTo.Server)] public void CancelStealRpc(RpcParams rpc = default) => EndSteal(rpc.Receive.SenderClientId);

        public bool IsStealingFrom(ulong actor, ulong victim) => steals.TryGetValue(actor, out var attempt) && attempt.victim == victim;

        public bool IsPlayerObserved(ulong observer, ulong target)
        {
            var a = Player(observer); var b = Player(target);
            if (a == null || b == null) return false;
            var delta = b.Eye - a.Eye;
            return delta.sqrMagnitude <= config.stealRange * config.stealRange && Vector3.Dot(a.transform.forward, delta.normalized) > .3f &&
                   HasLine(b.Eye, a.Eye, b.transform, a.transform);
        }

        public bool ValidSteal(ulong actor, ulong victim)
        {
            if (actor == victim || Model == null || !Model.CanAct(actor, Now) || !Model.CanAct(victim, Now) || Model.IsQueueProtected(actor) || Model.IsQueueProtected(victim) || !Model.CanCarry(actor)) return false;
            if (thiefReadyAt.TryGetValue(actor, out var thiefReady) && Now < thiefReady) return false;
            if (victimImmuneUntil.TryGetValue(victim, out var immune) && Now < immune) return false;
            if (spottedUntil.TryGetValue(new Pair(actor, victim), out var spotted) && Now < spotted) return false;
            var a = Player(actor); var b = Player(victim);
            if (a == null || b == null || Now < a.ProtectedUntil.Value || Now < b.ProtectedUntil.Value) return false;
            var delta = a.transform.position - b.transform.position; delta.y = 0;
            return delta.sqrMagnitude <= config.stealRange * config.stealRange && delta.sqrMagnitude > .01f &&
                Vector3.Dot(b.transform.forward, delta.normalized) < -.35f && Vector3.Dot(a.transform.forward, -delta.normalized) > .3f &&
                HasLine(a.Eye, b.Eye, a.transform, b.transform);
        }

        void TickSteals()
        {
            foreach (var pair in steals.ToArray())
            {
                var actor = pair.Key; var attempt = pair.Value;
                if (Now - attempt.heartbeat > .45 || !ValidSteal(actor, attempt.victim) || Model.Item(attempt.itemId)?.Holder != attempt.victim)
                { EndSteal(actor); continue; }
                var observed = IsPlayerObserved(attempt.victim, actor);
                if (observed)
                {
                    if (attempt.victimSightSince < 0) attempt.victimSightSince = Now;
                    if (Now - attempt.victimSightSince >= config.victimSightCancelSeconds)
                    {
                        spottedUntil[new Pair(actor, attempt.victim)] = Now + config.spottedCooldownSeconds;
                        EndSteal(actor); Feedback(actor, "Spotted! Wait before trying that player again."); continue;
                    }
                }
                else attempt.victimSightSince = -1;
                if (Now - attempt.start < config.stealSeconds) continue;
                var item = Model.Item(attempt.itemId);
                if (item == null || !Model.TrySteal(actor, attempt.victim, item.Id)) { EndSteal(actor); continue; }
                EndSteal(actor); thiefReadyAt[actor] = Now + config.thiefCooldownSeconds; victimImmuneUntil[attempt.victim] = Now + config.victimImmunitySeconds;
                Feedback(actor, "Quick hands! You stole one " + item.Kind + "."); Feedback(attempt.victim, "Ủa? Có món đồ trong túi vừa biến mất!");
                Publish();
            }
        }

        void EndSteal(ulong actor)
        {
            steals.Remove(actor);
            if (NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(actor)) ActionStateRpc(false, 0, 0, RpcTarget.Single(actor, RpcTargetUse.Temp));
        }
    }
}
