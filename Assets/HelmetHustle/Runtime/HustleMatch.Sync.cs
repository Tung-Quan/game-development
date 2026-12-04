using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Trúc. NetworkManager / state replication: world slots, private state, notices and client RPCs (GDD 1.7).
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch
    {
        readonly Dictionary<int, WorldSlot> lastWorld = new Dictionary<int, WorldSlot>();
        readonly Dictionary<int, int> worldIndices = new Dictionary<int, int>();
        int publishedResultsVersion;

        void WorldChanged(NetworkListEvent<WorldSlot> _) => ApplyWorld();

        void ApplyWorld()
        {
            foreach (var slot in world)
                if (stations.TryGetValue(slot.id, out var station)) station.Apply(slot.available, slot.revision, slot.opened, slot.revealedKind, slot.tier, slot.busy);
        }

        void Publish()
        {
            Phase.Value = Model.Phase; Deadline.Value = Model.Deadline; Weather.Value = Model.Weather; RoundNumber.Value = Model.RoundNumber;
            Difficulty.Value = (int)Model.Difficulty; RequiredHelmets.Value = Model.RequiredHelmets; RequiredRaincoats.Value = Model.RequiredRaincoats;
            RequiredMirrors.Value = Model.RequiredMirrors; MatchFinished.Value = Model.MatchFinished;
            ReadyCount.Value = Model.ReadyCount;
            // Only the lobby shows the roster, so don't rebuild it during rounds.
            if (Model.Phase == RoundPhase.Waiting)
                LobbyRoster.Value = new FixedString512Bytes(string.Join("\n", Model.Players.Values.Where(p => p.Connected)
                    .Select(p => p.Name + (p.Ready ? "  -  READY" : "  -  not ready"))));
            PublishWorld();
            foreach (var state in Model.Players.Values.Where(p => p.Connected))
            {
                var player = Player(state.Id);
                if (player != null)
                {
                    player.SetCharacter((int)state.Character); player.SetCarriedCount(state.Inventory.Count);
                    var first = state.Inventory.Select(Model.Item).FirstOrDefault(i => i != null);
                    player.BagTag.Value = first == null ? -1 : (int)first.Kind;
                }
                SendPrivate(state.Id);
            }
            if (Model.Phase == RoundPhase.Results && publishedResultsVersion != Model.ResultsVersion)
            {
                publishedResultsVersion = Model.ResultsVersion;
                var rows = Model.Results.Select(r => new ResultRow { playerId = r.PlayerId, name = r.Name, rank = r.Rank, fullList = r.FullList,
                    value = r.TotalValue, completionTime = r.CompletionTime, lastDepositTime = r.LastDepositTime,
                    depositedCount = r.DepositedCount, cashReward = r.CashReward, cashEnd = r.CashEnd, roundWins = r.RoundWins }).ToArray();
                ResultsJson.Value = new FixedString4096Bytes(JsonUtility.ToJson(new ResultTable { matchId = Model.MatchId, round = Model.RoundNumber,
                    matchFinished = Model.MatchFinished, matchWinnerId = Model.MatchWinner ?? 0, wonByForfeit = Model.WonByForfeit, rows = rows }));
            }
        }

        void PublishWorld()
        {
            if (Model == null) return;
            foreach (var station in stations.Values.OrderBy(s => s.id))
            {
                bool available = true, opened = false, busy = false; int revealedKind = -1; int tier = -1;
                if (station.interaction == InteractionKind.Trunk)
                {
                    var bike = Model.BikeForStation(station.id);
                    var item = bike != null && bike.TrunkItemId >= 0 ? Model.Item(bike.TrunkItemId) : null;
                    opened = bike != null && bike.TrunkOpen;
                    busy = occupiedStations.Contains(station.id);
                    available = bike != null && (!opened || (item != null && item.Location == LootLocation.World));
                    if (opened && item != null && item.Location == LootLocation.World) { revealedKind = (int)item.Kind; tier = (int)item.Tier; }
                }
                else if (station.interaction == InteractionKind.Raincoat || station.interaction == InteractionKind.Mirror || station.interaction == InteractionKind.Item)
                {
                    var item = Model.Items.Values.FirstOrDefault(i => i.HomeStationId == station.id);
                    available = item == null || item.Location == LootLocation.World;
                    if (station.interaction == InteractionKind.Mirror) tier = item != null ? (int)item.Tier : -1;
                }
                var old = lastWorld.TryGetValue(station.id, out var prior) ? prior : new WorldSlot { id = station.id, revision = station.Revision };
                var next = new WorldSlot { id = station.id, revision = old.revision, revealedKind = revealedKind, tier = tier, available = available, opened = opened, busy = busy };
                if (!old.Equals(next)) next.revision++;
                lastWorld[station.id] = next;
                if (worldIndices.TryGetValue(station.id, out var index))
                { if (!world[index].Equals(next)) world[index] = next; }
                else { worldIndices[station.id] = world.Count; world.Add(next); }
            }
        }

        void SendPrivate(ulong id)
        {
            if (Model == null || !NetworkManager.ConnectedClients.ContainsKey(id)) return;
            var player = Model.Player(id); if (player == null) return;
            var networkPlayer = Player(id);
            var state = new PrivateState
            {
                matchId = Model.MatchId,
                items = player.Inventory.Select(Model.Item).Where(i => i != null).Select(ToEntry).ToArray(),
                deposited = player.Deposited.Select(Model.Item).Where(i => i != null).Select(ToEntry).ToArray(),
                cash = player.Cash, lockpicks = player.Lockpicks, wrenches = player.Wrenches, capacity = Model.Capacity(id),
                character = (int)player.Character, score = Model.Score(id), roundWins = player.RoundWins,
                queuePosition = Model.QueuePosition(id), protectedAtDeposit = Model.IsQueueProtected(id),
                stamina = networkPlayer != null ? networkPlayer.Stamina.Value : 100, sprintLocked = networkPlayer != null && networkPlayer.SprintLocked.Value,
                completionTime = player.CompletionTime, ready = player.Ready
            };
            PrivateRpc(JsonUtility.ToJson(state), RpcTarget.Single(id, RpcTargetUse.Temp));
        }

        static LootEntry ToEntry(HeistItemState item) => new LootEntry { id = item.Id, kind = (int)item.Kind, tier = (int)item.Tier, value = item.Value, toolCost = item.ToolCost };

        void Feedback(ulong id, string text)
        { if (!string.IsNullOrEmpty(text) && NetworkManager.ConnectedClients.ContainsKey(id)) NoticeRpc(text, RpcTarget.Single(id, RpcTargetUse.Temp)); }

        [Rpc(SendTo.SpecifiedInParams)] void PrivateRpc(string json, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            LocalState = JsonUtility.FromJson<PrivateState>(json); Registered = true;
        }

        [Rpc(SendTo.SpecifiedInParams)] void NoticeRpc(string text, RpcParams rpc = default)
        { if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) Notice = text; }

        [Rpc(SendTo.SpecifiedInParams)] void ActionStateRpc(bool active, double start, double duration, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            LocalInteracting = active; LocalInteractionStart = start; LocalInteractionDuration = duration;
            LocalStealing = active && duration == config.stealSeconds; LocalStealStart = start;
        }

        // kind 0 = Shop packing, 1 = Deposit. Presentation only: the host still owns both timers.
        [Rpc(SendTo.SpecifiedInParams)] void TimerStateRpc(int kind, bool active, double start, double duration, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            if (kind == 0) { LocalShopStart = active ? start : 0; LocalShopDuration = active ? duration : 0; }
            else { LocalDepositStart = active ? start : 0; LocalDepositDuration = active ? duration : 0; }
        }

        void SendTimer(ulong id, int kind, bool active, double duration = 0)
        {
            if (NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(id))
                TimerStateRpc(kind, active, Now, duration, RpcTarget.Single(id, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.SpecifiedInParams)] void ShopStateRpc(RpcParams rpc = default)
        { if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) HustleUI.Instance?.OpenShop(); }
    }
}
