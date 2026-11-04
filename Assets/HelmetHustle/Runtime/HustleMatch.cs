using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    public sealed class HustleMatch : NetworkBehaviour
    {
        struct Pair : IEquatable<Pair>
        {
            public ulong a, b;
            public Pair(ulong first, ulong second) { a = first; b = second; }
            public bool Equals(Pair other) => a == other.a && b == other.b;
            public override bool Equals(object obj) => obj is Pair other && Equals(other);
            public override int GetHashCode() => a.GetHashCode() * 397 ^ b.GetHashCode();
        }

        sealed class InteractionAttempt
        {
            public int stationId, itemId;
            public double start, end, unlockAt, heartbeat;
            public double impactAt;
            public InteractionKind kind;
            public bool needsUnlock, lockpickPaid, alarmOnStart, impactTriggered;
            public ulong actor;
        }

        sealed class StealAttempt
        {
            public ulong victim;
            public int itemId;
            public double start, heartbeat, victimSightSince = -1;
        }

        sealed class ShopPurchase
        {
            public int lockpicks, wrenches;
            public double completesAt;
        }

        public static HustleMatch Instance { get; private set; }
        public HustleConfig config;
        public readonly NetworkVariable<RoundPhase> Phase = new NetworkVariable<RoundPhase>();
        public readonly NetworkVariable<double> Deadline = new NetworkVariable<double>();
        public readonly NetworkVariable<int> Weather = new NetworkVariable<int>();
        public readonly NetworkVariable<int> RoundNumber = new NetworkVariable<int>();
        public readonly NetworkVariable<int> Difficulty = new NetworkVariable<int>();
        public readonly NetworkVariable<int> RequiredHelmets = new NetworkVariable<int>();
        public readonly NetworkVariable<int> RequiredRaincoats = new NetworkVariable<int>();
        public readonly NetworkVariable<int> RequiredMirrors = new NetworkVariable<int>();
        public readonly NetworkVariable<bool> MatchFinished = new NetworkVariable<bool>();
        public readonly NetworkVariable<int> PlayerCount = new NetworkVariable<int>();
        public readonly NetworkVariable<FixedString4096Bytes> ResultsJson = new NetworkVariable<FixedString4096Bytes>();
        readonly NetworkList<WorldSlot> world = new NetworkList<WorldSlot>();
        public PrivateState LocalState { get; private set; } = new PrivateState();
        public bool Registered { get; private set; }
        public bool LocalStealing { get; private set; }
        public double LocalStealStart { get; private set; }
        public bool LocalInteracting { get; private set; }
        public double LocalInteractionStart { get; private set; }
        public double LocalInteractionDuration { get; private set; }
        public string Notice { get; private set; } = "Choose a crew role, then follow Đại Ca's order.";
        public Gdd33RoundModel Model { get; private set; }
        public double Now => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Time : 0;
        public double Remaining => Math.Max(0, Deadline.Value - Now);

        readonly Dictionary<int, CampusInteractable> stations = new Dictionary<int, CampusInteractable>();
        readonly Dictionary<int, WorldSlot> lastWorld = new Dictionary<int, WorldSlot>();
        readonly Dictionary<ulong, InteractionAttempt> interactions = new Dictionary<ulong, InteractionAttempt>();
        readonly Dictionary<ulong, StealAttempt> steals = new Dictionary<ulong, StealAttempt>();
        readonly Dictionary<ulong, ShopPurchase> purchases = new Dictionary<ulong, ShopPurchase>();
        readonly Dictionary<ulong, double> depositEnds = new Dictionary<ulong, double>();
        readonly Dictionary<ulong, double> thiefReadyAt = new Dictionary<ulong, double>();
        readonly Dictionary<ulong, double> victimImmuneUntil = new Dictionary<ulong, double>();
        readonly Dictionary<Pair, double> spottedUntil = new Dictionary<Pair, double>();
        readonly Dictionary<ulong, double> nextRequest = new Dictionary<ulong, double>();
        readonly Dictionary<int, int> worldIndices = new Dictionary<int, int>();
        readonly HashSet<int> occupiedStations = new HashSet<int>();
        Transform shopPoint, depositPoint, guardRoomPoint;
        int lastResultsRound;
        double nextPrivateRefresh;

        void Awake() { Instance = this; }

        public override void OnNetworkSpawn()
        {
            stations.Clear(); worldIndices.Clear(); lastWorld.Clear();
            foreach (var station in FindObjectsByType<CampusInteractable>())
                if (station != null && !stations.ContainsKey(station.id)) stations.Add(station.id, station);
            shopPoint = stations.Values.FirstOrDefault(s => s.interaction == InteractionKind.Shop)?.transform;
            depositPoint = stations.Values.FirstOrDefault(s => s.interaction == InteractionKind.Deposit)?.transform;
            guardRoomPoint = GameObject.Find("Gdd33 Guard Room Point")?.transform;
            world.OnListChanged += WorldChanged;
            if (IsServer)
            {
                var definitions = stations.Values.Where(s => s.interaction == InteractionKind.Trunk)
                    .OrderBy(s => s.bikeId)
                    .Select(s => new HeistBikeDefinition(s.bikeId, s.clusterId, s.id,
                        stations.Values.Where(m => m.interaction == InteractionKind.Mirror && m.bikeId == s.bikeId).Select(m => m.id),
                        stations.Values.FirstOrDefault(c => c.interaction == InteractionKind.Raincoat && c.bikeId == s.bikeId)?.id ?? -1))
                    .ToArray();
                Model = new Gdd33RoundModel(definitions, Guid.NewGuid().GetHashCode());
                NetworkManager.OnClientDisconnectCallback += PlayerLeft;
                Publish();
            }
            ApplyWorld();
        }

        public override void OnNetworkDespawn()
        {
            world.OnListChanged -= WorldChanged;
            if (IsServer && NetworkManager != null) NetworkManager.OnClientDisconnectCallback -= PlayerLeft;
            Registered = false;
        }

        public override void OnDestroy() { if (Instance == this) Instance = null; base.OnDestroy(); }
        void WorldChanged(NetworkListEvent<WorldSlot> _) => ApplyWorld();

        void ApplyWorld()
        {
            foreach (var slot in world)
                if (stations.TryGetValue(slot.id, out var station)) station.Apply(slot.available, slot.revision, slot.opened, slot.revealedKind);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || Model == null) return;
            var changed = Model.Advance(Now);
            if (changed)
            {
                CancelAllTransientActions(); Publish();
            }
            if (Phase.Value != Model.Phase) Phase.Value = Model.Phase;
            TickInteractions();
            TickSteals();
            TickShopPurchases();
            TickDepositQueue();
            TickRespawns();
            if (Now >= nextPrivateRefresh)
            {
                nextPrivateRefresh = Now + .2;
                foreach (var player in Model.Players.Values.Where(p => p.Connected)) SendPrivate(player.Id);
            }
        }

        public HustlePlayer Player(ulong id)
        {
            return NetworkManager != null && NetworkManager.ConnectedClients.TryGetValue(id, out var client) && client.PlayerObject != null
                ? client.PlayerObject.GetComponent<HustlePlayer>() : null;
        }

        bool Throttle(ulong id, double seconds = .08)
        {
            if (nextRequest.TryGetValue(id, out var next) && Now < next) return false;
            nextRequest[id] = Now + seconds; return true;
        }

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

        [Rpc(SendTo.Server)] public void StartRoundRpc(RpcParams rpc = default)
        {
            var host = rpc.Receive.SenderClientId;
            if (host != NetworkManager.ServerClientId || Model == null || MatchFinished.Value) return;
            if (NetworkManager.ConnectedClientsIds.Any(id => !Model.Players.ContainsKey(id)))
            { Feedback(host, "Wait for every player to finish joining."); return; }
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

        [Rpc(SendTo.Server)] public void BeginInteractionRpc(int stationId, int expectedRevision, RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (Model == null || !Throttle(actor) || !Model.CanAct(actor, Now) || interactions.ContainsKey(actor) || steals.ContainsKey(actor) ||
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
                        bike.ImpactTriggered = true;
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
                    if (bike != null && !action.alarmOnStart && item.MetalClangAssigned) EmitSound(target.transform.position, config.normalHearingRange, false);
                    action.end = Now + config.mirrorSeconds * multiplier;
                }
            }
            occupiedStations.Add(stationId); interactions[actor] = action;
            ActionStateRpc(true, Now, action.end - Now, RpcTarget.Single(actor, RpcTargetUse.Temp));
        }

        [Rpc(SendTo.Server)] public void HoldInteractionRpc(RpcParams rpc = default)
        {
            if (interactions.TryGetValue(rpc.Receive.SenderClientId, out var action)) action.heartbeat = Now;
        }

        [Rpc(SendTo.Server)] public void CancelInteractionRpc(RpcParams rpc = default) => EndInteraction(rpc.Receive.SenderClientId, "Interaction cancelled.", false);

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
            Feedback(actor, $"Shop order is being packed ({config.shopBaseSeconds + config.shopItemSeconds * (lockpicks + wrenches):0.0}s).");
        }

        [Rpc(SendTo.Server)] public void JoinDepositRpc(RpcParams rpc = default)
        {
            var actor = rpc.Receive.SenderClientId;
            if (!Throttle(actor) || !Model.CanAct(actor, Now) || !InDepositArea(actor)) return;
            if (!Model.JoinDepositQueue(actor)) { Feedback(actor, "No depositable items. Your bag stays at risk until you join the queue."); return; }
            foreach (var guard in FindObjectsByType<CampusGuard>()) guard.DepositProtectionStarted(actor);
            Feedback(actor, Model.CanReplaceDeposit(actor)
                ? "A better-value item may replace the lowest item of that type in your list. Queue protection is active."
                : "Xếp hàng, xếp hàng! Đồ đang ở vùng an toàn nha!");
            UpdateDepositQueue(); SendPrivate(actor);
        }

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

        public void Capture(ulong actor)
        {
            var player = Player(actor);
            if (player == null || Model == null || Model.IsQueueProtected(actor) || !Model.Capture(actor, Now, config.captureHoldSeconds)) return;
            CancelActorActions(actor);
            foreach (var pair in steals.Where(p => p.Value.victim == actor).Select(p => p.Key).ToArray()) EndSteal(pair);
            player.Stamina.Value = 0; player.SprintLocked.Value = true; player.SetServerSprint(false);
            player.MoveToGuardRoom(guardRoomPoint != null ? guardRoomPoint.position : HustlePlayer.SpawnPoint(actor), Now + config.captureHoldSeconds);
            Feedback(actor, "Caught! Chú giữ đồ trong túi rồi. Chờ bốn giây sẽ được thả ra.");
            foreach (var guard in FindObjectsByType<CampusGuard>()) guard.CaptureFinished(actor);
            Publish();
        }

        public bool IsSuspiciousAction(ulong actor) => interactions.ContainsKey(actor) || steals.ContainsKey(actor);
        public bool IsStealingFrom(ulong actor, ulong victim) => steals.TryGetValue(actor, out var attempt) && attempt.victim == victim;
        public bool IsQueueProtected(ulong actor) => Model != null && Model.IsQueueProtected(actor);
        public bool IsInDangerZone(Vector3 position, Transform forwardTransform)
        {
            foreach (var guard in FindObjectsByType<CampusGuard>())
            {
                var delta = position - guard.Eye;
                if (delta.sqrMagnitude <= config.dangerZoneRange * config.dangerZoneRange &&
                    CanSeeInFov(guard.transform, guard.Eye, position, config.guardViewRange, config.guardFov, forwardTransform)) return true;
            }
            return false;
        }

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

        public bool CanSeeInFov(Transform observer, Vector3 eye, Vector3 target, float range, float angle, Transform targetTransform = null)
        {
            var delta = target - eye;
            return delta.sqrMagnitude <= range * range && Vector3.Dot(observer.forward, delta.normalized) >= Mathf.Cos(angle * Mathf.Deg2Rad * .5f) &&
                   HasLine(eye, target, observer, targetTransform);
        }

        public void EmitSound(Vector3 position, float range, bool loud)
        {
            foreach (var guard in FindObjectsByType<CampusGuard>()) guard.Hear(position, range, loud);
        }

        public static bool HasLine(Vector3 from, Vector3 to, Transform ignoreA, Transform ignoreB = null)
        {
            var delta = to - from;
            if (delta.sqrMagnitude < .001f) return true;
            foreach (var hit in Physics.RaycastAll(from, delta.normalized, delta.magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance))
            {
                if (ignoreA != null && (hit.transform == ignoreA || hit.transform.IsChildOf(ignoreA))) continue;
                if (ignoreB != null && (hit.transform == ignoreB || hit.transform.IsChildOf(ignoreB))) continue;
                return false;
            }
            return true;
        }

        bool TriggerBikeAlarm(HeistBikeState bike, Vector3 position)
        {
            if (bike == null || !bike.AlarmAssigned || bike.AlarmTriggered) return false;
            bike.AlarmTriggered = true; EmitSound(position, config.loudHearingRange, true); return true;
        }

        void TickInteractions()
        {
            foreach (var pair in interactions.ToArray())
            {
                var actor = pair.Key; var action = pair.Value;
                if (Now - action.heartbeat > .45 || !Model.CanAct(actor, Now) || !stations.TryGetValue(action.stationId, out var station) || !InReach(actor, station))
                { EndInteraction(actor, "Interaction cancelled.", false); continue; }
                if (action.needsUnlock && !action.lockpickPaid && Now >= action.unlockAt)
                {
                    var bike = Model.BikeForStation(action.stationId);
                    if (bike == null || !Model.ConsumeLockpick(actor)) { EndInteraction(actor, "You no longer have a Lockpick.", false); continue; }
                    action.lockpickPaid = true; bike.TrunkOpen = true;
                    if (!action.alarmOnStart && action.impactAt > 0 && !action.impactTriggered)
                    { action.impactTriggered = true; EmitSound(station.transform.position, config.normalHearingRange, false); }
                    var item = bike.TrunkItemId >= 0 ? Model.Item(bike.TrunkItemId) : null;
                    if (item == null || item.Location != LootLocation.World)
                    {
                        Feedback(actor, "The trunk is empty. The Lockpick was used."); EndInteraction(actor, "", true); Publish(); continue;
                    }
                    PublishWorld();
                }
                if (Now < action.end) continue;
                var toolCost = 0;
                if (action.kind == InteractionKind.Trunk) toolCost = action.lockpickPaid ? config.lockpickPrice : 0;
                if (action.kind == InteractionKind.Mirror)
                {
                    if (!Model.ConsumeWrench(actor)) { EndInteraction(actor, "You no longer have a Wrench.", false); continue; }
                    toolCost = config.wrenchPrice;
                }
                if (action.itemId >= 0 && !Model.TakeWorldItem(actor, action.itemId, toolCost))
                { EndInteraction(actor, "Your backpack is full or this item was taken.", false); continue; }
                if (action.kind == InteractionKind.Mirror && !action.alarmOnStart && Model.Item(action.itemId)?.MetalClangAssigned == true)
                    EmitSound(station.transform.position, config.normalHearingRange, false);
                Feedback(actor, "Collected " + Model.Item(action.itemId)?.Kind + ". The tier and value are now in your bag.");
                EndInteraction(actor, "", true); Publish();
            }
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

        void TickShopPurchases()
        {
            foreach (var pair in purchases.ToArray())
            {
                var actor = pair.Key; var purchase = pair.Value;
                if (!Model.CanAct(actor, Now) || shopPoint == null || !NearPoint(actor, shopPoint.position, config.interactionRange))
                { purchases.Remove(actor); Feedback(actor, "Shop order cancelled."); continue; }
                if (Now < purchase.completesAt) continue;
                purchases.Remove(actor);
                if (Model.BuyTools(actor, purchase.lockpicks, purchase.wrenches))
                { Feedback(actor, "Tools bought. They use backpack slots and do not carry over."); Publish(); }
                else Feedback(actor, "Purchase failed. Check Cash and backpack space.");
            }
        }

        void TickDepositQueue() => UpdateDepositQueue();

        void UpdateDepositQueue()
        {
            if (Model == null || depositPoint == null) return;
            foreach (var id in Model.DepositQueue.ToArray())
                if (!InDepositArea(id))
                {
                    Model.LeaveDepositQueue(id); depositEnds.Remove(id);
                    Feedback(id, "You left the Deposit area and lost your place in line.");
                }
            var head = Model.DepositQueueHead;
            if (!head.HasValue) return;
            if (!depositEnds.TryGetValue(head.Value, out var end))
            {
                end = Now + Model.DepositDuration(head.Value); depositEnds[head.Value] = end;
                Feedback(head.Value, $"Deposit started. Keep your place for {end - Now:0.0}s.");
            }
            if (Now < end) return;
            var result = Model.CompleteDeposit(head.Value, Now);
            depositEnds.Remove(head.Value);
            Feedback(head.Value, result.accepted > 0 ? result.replaced > 0 ? "Deposit complete. A lower-value item was replaced." : "Deposit complete. Your loot is secured." : "Nothing could be deposited.");
            Publish();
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

        bool IsSlipperyArea(int id, Vector3 position)
        {
            var area = FindObjectsByType<CampusSlipperyArea>().FirstOrDefault(a => a.areaId == id);
            return area != null && area.Contains(position);
        }

        void EndInteraction(ulong actor, string notice, bool completed)
        {
            if (interactions.TryGetValue(actor, out var action)) occupiedStations.Remove(action.stationId);
            interactions.Remove(actor);
            if (NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(actor))
                ActionStateRpc(false, 0, 0, RpcTarget.Single(actor, RpcTargetUse.Temp));
            if (!string.IsNullOrEmpty(notice)) Feedback(actor, notice);
            if (action != null && action.kind == InteractionKind.Trunk)
            {
                var bike = Model != null ? Model.BikeForStation(action.stationId) : null;
                if (bike != null && bike.TrunkOpen) PublishWorld();
            }
        }

        void EndSteal(ulong actor)
        {
            steals.Remove(actor);
            if (NetworkManager != null && NetworkManager.ConnectedClients.ContainsKey(actor)) ActionStateRpc(false, 0, 0, RpcTarget.Single(actor, RpcTargetUse.Temp));
        }

        void CancelActorActions(ulong actor)
        {
            EndInteraction(actor, "", false); EndSteal(actor); purchases.Remove(actor); depositEnds.Remove(actor);
        }

        void CancelAllTransientActions()
        {
            foreach (var id in interactions.Keys.ToArray()) EndInteraction(id, "", false);
            foreach (var id in steals.Keys.ToArray()) EndSteal(id);
            purchases.Clear(); depositEnds.Clear(); occupiedStations.Clear();
        }

        bool InReach(ulong actor, CampusInteractable target)
        {
            var player = Player(actor);
            var ignore = target.bikeId >= 0 && target.transform.parent != null ? target.transform.parent : target.transform;
            return player != null && Vector3.Distance(player.Eye, target.transform.position + Vector3.up * .7f) <= config.interactionRange + .8f &&
                HasLine(player.Eye, target.transform.position + Vector3.up * .7f, player.transform, ignore);
        }

        bool NearPoint(ulong actor, Vector3 point, float range)
        {
            var player = Player(actor); if (player == null) return false;
            var delta = player.transform.position - point; delta.y = 0;
            return delta.sqrMagnitude <= range * range;
        }

        bool InDepositArea(ulong id) => depositPoint != null && NearPoint(id, depositPoint.position, config.depositQueueRadius);

        void Publish()
        {
            Phase.Value = Model.Phase; Deadline.Value = Model.Deadline; Weather.Value = Model.Weather; RoundNumber.Value = Model.RoundNumber;
            Difficulty.Value = (int)Model.Difficulty; RequiredHelmets.Value = Model.RequiredHelmets; RequiredRaincoats.Value = Model.RequiredRaincoats;
            RequiredMirrors.Value = Model.RequiredMirrors; MatchFinished.Value = Model.MatchFinished;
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
            if (Model.Phase == RoundPhase.Results && lastResultsRound != Model.RoundNumber)
            {
                lastResultsRound = Model.RoundNumber;
                var rows = Model.Results.Select(r => new ResultRow { playerId = r.PlayerId, name = r.Name, rank = r.Rank, fullList = r.FullList,
                    value = r.TotalValue, completionTime = r.CompletionTime, lastDepositTime = r.LastDepositTime,
                    depositedCount = r.DepositedCount, cashReward = r.CashReward, cashEnd = r.CashEnd, roundWins = r.RoundWins }).ToArray();
                ResultsJson.Value = new FixedString4096Bytes(JsonUtility.ToJson(new ResultTable { matchId = Model.MatchId, round = Model.RoundNumber,
                    matchFinished = Model.MatchFinished, matchWinnerId = Model.MatchWinner ?? 0, rows = rows }));
            }
        }

        void PublishWorld()
        {
            if (Model == null) return;
            foreach (var station in stations.Values.OrderBy(s => s.id))
            {
                bool available = true, opened = false; int revealedKind = -1;
                if (station.interaction == InteractionKind.Trunk)
                {
                    var bike = Model.BikeForStation(station.id);
                    var item = bike != null && bike.TrunkItemId >= 0 ? Model.Item(bike.TrunkItemId) : null;
                    opened = bike != null && bike.TrunkOpen;
                    available = bike != null && (!opened || (item != null && item.Location == LootLocation.World));
                    if (opened && item != null && item.Location == LootLocation.World) revealedKind = (int)item.Kind;
                }
                else if (station.interaction == InteractionKind.Raincoat || station.interaction == InteractionKind.Mirror || station.interaction == InteractionKind.Item)
                {
                    var item = Model.Items.Values.FirstOrDefault(i => i.HomeStationId == station.id);
                    available = item == null || item.Location == LootLocation.World;
                }
                var old = lastWorld.TryGetValue(station.id, out var prior) ? prior : new WorldSlot { id = station.id, revision = station.Revision };
                var next = new WorldSlot { id = station.id, revision = old.revision, revealedKind = revealedKind, available = available, opened = opened };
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
                completionTime = player.CompletionTime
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

        [Rpc(SendTo.SpecifiedInParams)] void ShopStateRpc(RpcParams rpc = default)
        { if (rpc.Receive.SenderClientId == NetworkManager.ServerClientId) HustleUI.Instance?.OpenShop(); }

        void PlayerLeft(ulong id)
        {
            if (Model == null) return;
            CancelActorActions(id);
            foreach (var thief in steals.Where(p => p.Value.victim == id).Select(p => p.Key).ToArray()) EndSteal(thief);
            Model.RemovePlayer(id); thiefReadyAt.Remove(id); victimImmuneUntil.Remove(id);
            foreach (var key in spottedUntil.Keys.Where(k => k.a == id || k.b == id).ToArray()) spottedUntil.Remove(key);
            PlayerCount.Value = Model.Players.Values.Count(p => p.Connected); Publish();
        }
    }
}
