using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Trúc. RoundManager: joining, character choice, round start, respawn and disconnects (GDD 1.7).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        [Rpc(SendTo.Server)] public void RegisterRpc(string playerName, int character = 0, RpcParams rpc = default)
        {
            var id = rpc.Receive.SenderClientId;
            if (Model == null || !NetworkManager.ConnectedClients.ContainsKey(id)) return;
            if (Model.Players.ContainsKey(id)) { SendPrivate(id); return; }
            if (!Model.AddPlayer(id, playerName)) return;
            Model.SelectCharacter(id, (PlayerCharacter)Mathf.Clamp(character, 0, 2));
            var player = Player(id);
            if (player != null) { player.SetCharacter((int)Model.Player(id).Character); player.ProtectedUntil.Value = Now + config.spawnProtectionSeconds; }
            PlayerCount.Value = Model.Players.Values.Count(p => p.Connected);
            Publish();
        }

        [Rpc(SendTo.Server)] public void SelectCharacterRpc(int character, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (Model == null || !Throttle(actor) || !Model.SelectCharacter(actor, (PlayerCharacter)Mathf.Clamp(character, 0, 2))) return;
            Player(actor)?.SetCharacter(character); SendPrivate(actor);
        }

        [Rpc(SendTo.Server)] public void SetReadyRpc(bool ready, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (Model == null || !Throttle(actor) || !Model.SetReady(actor, ready)) return;
            Publish();
        }

        [Rpc(SendTo.Server)] public void StartRoundRpc(RpcParams rpc = default)
        {
            var host = rpc.Receive.SenderClientId;
            if (host != NetworkManager.ServerClientId || Model == null || MatchFinished.Value) return;
            if (NetworkManager.ConnectedClientsIds.Any(id => !Model.Players.ContainsKey(id)))
            { Feedback(host, "Wait for every player to finish joining."); return; }
            // Solo Practice has nobody to wait for, so it skips the ready rule.
            var solo = HustleConnection.Instance != null && HustleConnection.Instance.SoloPractice;
            if (!Model.CanStartRound(solo ? 0 : config.minReadyPlayers))
            { Feedback(host, $"At least {config.minReadyPlayers} players must be ready."); return; }
            CancelAllTransientActions();
            if (!Model.StartNextRound(Now, config.roundSeconds, config.rainChance)) return;
            Phase.Value = Model.Phase; Deadline.Value = Model.Deadline; Weather.Value = Model.Weather;
            RoundNumber.Value = Model.RoundNumber; Difficulty.Value = (int)Model.Difficulty;
            RequiredHelmets.Value = Model.RequiredHelmets; RequiredRaincoats.Value = Model.RequiredRaincoats; RequiredMirrors.Value = Model.RequiredMirrors;
            MatchFinished.Value = Model.MatchFinished; ResultsJson.Value = default;
            foreach (var player in Model.Players.Values.Where(p => p.Connected))
            {
                var actor = Player(player.Id);
                if (actor != null) { actor.SetCharacter((int)player.Character); actor.SetCarriedCount(0); actor.Stamina.Value = config.maxStamina; actor.SprintLocked.Value = false; }
            }
            Publish();
            Feedback(host, "Đại Ca: Hai trăm giây thôi đó. Lấy hàng rồi mang về điểm giao!");
        }

        void TickRespawns()
        {
            foreach (var state in Model.Players.Values)
            {
                var player = Player(state.Id);
                if (player != null && player.IsServer && player.RespawnAt.Value > 0 && Now >= player.RespawnAt.Value)
                {
                    player.RespawnAt.Value = 0; player.ProtectedUntil.Value = Now + config.spawnProtectionSeconds;
                    player.ReturnToSpawn();
                }
            }
        }

        void PlayerLeft(ulong id)
        {
            // When the host quits, Netcode disconnects every client; that must not count as them leaving the match.
            if (Model == null || NetworkManager.ShutdownInProgress) return;
            CancelActorActions(id);
            foreach (var thief in steals.Where(p => p.Value.victim == id).Select(p => p.Key).ToArray()) EndSteal(thief);
            Model.RemovePlayer(id); thiefReadyAt.Remove(id); victimImmuneUntil.Remove(id);
            foreach (var key in spottedUntil.Keys.Where(k => k.a == id || k.b == id).ToArray()) spottedUntil.Remove(key);
            if (Model.WonByForfeit) CancelAllTransientActions();
            // Leaving on the results screen changes results that were already sent, so send them again.
            if (Model.Phase == RoundPhase.Results) lastResultsRound = 0;
            PlayerCount.Value = Model.Players.Values.Count(p => p.Connected); Publish();
        }
    }
}
