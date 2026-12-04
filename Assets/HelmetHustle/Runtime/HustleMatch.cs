using System;
using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Trúc. Core: network state, spawn, the host Update loop and shared helpers.
    // Part of the HustleMatch partial class; see Docs/GDD/IMPLEMENTATION-PLAN.md (Step 0).
    public sealed partial class HustleMatch : NetworkBehaviour
    {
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
        public readonly NetworkVariable<int> ReadyCount = new NetworkVariable<int>();
        public readonly NetworkVariable<FixedString512Bytes> LobbyRoster = new NetworkVariable<FixedString512Bytes>();
        public readonly NetworkVariable<FixedString4096Bytes> ResultsJson = new NetworkVariable<FixedString4096Bytes>();
        readonly NetworkList<WorldSlot> world = new NetworkList<WorldSlot>();
        public PrivateState LocalState { get; private set; } = new PrivateState();
        public bool Registered { get; private set; }
        // Host only. Whether the lobby ready rule (GDD 1.7) applies; Solo Practice and tests that host alone turn it off.
        public bool RequireReady { get; set; } = true;
        public bool LocalStealing { get; private set; }
        public double LocalStealStart { get; private set; }
        public bool LocalInteracting { get; private set; }
        public double LocalInteractionStart { get; private set; }
        public double LocalInteractionDuration { get; private set; }
        // Owner-only timers the host runs for this player (Shop packing, Deposit), shown as HUD countdown rings.
        public double LocalShopStart { get; private set; }
        public double LocalShopDuration { get; private set; }
        public double LocalDepositStart { get; private set; }
        public double LocalDepositDuration { get; private set; }
        public string Notice { get; private set; } = "Choose a crew role, then follow Đại Ca's order.";
        public Gdd33RoundModel Model { get; private set; }
        public double Now => NetworkManager != null && NetworkManager.IsListening ? NetworkManager.ServerTime.Time : 0;
        public double Remaining => Math.Max(0, Deadline.Value - Now);

        readonly Dictionary<int, CampusInteractable> stations = new Dictionary<int, CampusInteractable>();
        readonly Dictionary<ulong, double> nextRequest = new Dictionary<ulong, double>();
        Transform shopPoint, depositPoint, guardRoomPoint;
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
                GetPatrolNetwork();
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
            ResetPatrolPresentation();
        }

        public override void OnDestroy() { if (Instance == this) Instance = null; base.OnDestroy(); }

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

        bool NearPoint(ulong actor, Vector3 point, float range)
        {
            var player = Player(actor); if (player == null) return false;
            var delta = player.transform.position - point; delta.y = 0;
            return delta.sqrMagnitude <= range * range;
        }
    }
}
