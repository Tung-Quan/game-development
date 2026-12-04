using System.Collections.Generic;
using HelmetHustle.Domain;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace HelmetHustle
{
    public enum GuardMode : byte { Patrol, Investigate, Chase, Search, Return, Warning, Capture }

    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class CampusGuard : NetworkBehaviour
    {
        internal const ulong NoTarget = ulong.MaxValue;
        // Kept for the authored level's layout data and as a fallback when the scene has no graph.
        public Transform[] patrolPoints;
        public readonly NetworkVariable<GuardMode> Mode = new NetworkVariable<GuardMode>();
        public readonly NetworkVariable<double> ModeStarted = new NetworkVariable<double>();
        public readonly NetworkVariable<ulong> AlertTarget = new NetworkVariable<ulong>(NoTarget);

        readonly GuardPatrolSelector selector = new GuardPatrolSelector();
        NavMeshAgent agent;
        CrewRig rig;
        Vector3 home, lastSeen;
        Quaternion homeRotation;
        int round, previous = -1, fallbackWaypoint;
        double stateUntil, escapeStarted = -1, nextScan, nextPath;
        bool planMove, urgent;

        public Vector3 Eye => transform.position + Vector3.up * 1.62f;
        internal int PatrolDestination { get; private set; } = -1;
        internal bool HasRadioReport { get; private set; }
        internal double RadioAt { get; private set; }
        internal PatrolZone RadioZone { get; private set; }

        public override void OnNetworkSpawn()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.enabled = IsServer;
            home = transform.position;
            homeRotation = transform.rotation;
            if (IsClient) rig = CrewRig.Replace(transform, CrewRole.Guard, false);
        }

        public override void OnNetworkDespawn()
        {
            rig?.Dispose();
            rig = null;
            round = 0;
        }

        public bool CanSee(HustlePlayer player)
        {
            var match = HustleMatch.Instance;
            return match != null && player != null &&
                match.CanSeeInFov(transform, Eye, player.Eye, match.config.guardViewRange, match.config.guardFov, player.transform);
        }

        public void Hear(Vector3 position, float range, bool loud)
        {
            var match = HustleMatch.Instance;
            if (!IsServer || match == null || match.Phase.Value != RoundPhase.Playing || !CanInvestigate) return;
            var limit = loud ? match.config.loudHearingRange : match.config.normalHearingRange;
            var radius = Mathf.Min(range, limit);
            if (GroundDistanceSquared(position, transform.position) <= radius * radius)
                BeginInvestigation(match, NoTarget, position);
        }

        // Bike alarm or student report: go straight there, even if already checking something quieter.
        internal bool CanRespond => CanInvestigate || Mode.Value == GuardMode.Investigate;

        internal void Dispatch(HustleMatch match, ulong actor, Vector3 position)
        {
            if (!IsServer || match == null || match.Phase.Value != RoundPhase.Playing || !CanRespond) return;
            BeginInvestigation(match, actor, position);
            urgent = true;
            stateUntil = match.Now + Mathf.Max(match.config.guardInvestigationTimeout, 30f);
        }

        public void Witness(ulong actor)
        {
            var match = HustleMatch.Instance;
            if (!IsServer || match == null || !CanInvestigate) return;
            var player = match.Player(actor);
            if (IsSuspect(match, player)) BeginInvestigation(match, actor, player.transform.position);
        }

        public void DepositProtectionStarted(ulong actor)
        {
            if (IsServer && AlertTarget.Value == actor && HustleMatch.Instance != null) BeginReturn(HustleMatch.Instance);
        }

        public void CaptureFinished(ulong actor)
        {
            if (IsServer && AlertTarget.Value == actor && HustleMatch.Instance != null) BeginReturn(HustleMatch.Instance);
        }

        internal void PlayerDisconnected(ulong actor, HustleMatch match)
        {
            if (AlertTarget.Value != actor) return;
            if (Mode.Value is GuardMode.Chase or GuardMode.Warning) BeginSearch(match);
            else if (Mode.Value == GuardMode.Investigate) AlertTarget.Value = NoTarget;
        }

        bool CanInvestigate => Mode.Value is GuardMode.Patrol or GuardMode.Return or GuardMode.Search;

        internal void PrepareRound(HustleMatch match)
        {
            if (!IsSpawned || !IsServer || round == match.RoundNumber.Value) return;
            round = match.RoundNumber.Value;
            if (agent != null && agent.enabled && agent.isOnNavMesh)
            {
                agent.Warp(home);
                transform.rotation = homeRotation;
                agent.ResetPath();
                agent.isStopped = false;
            }
            previous = -1;
            fallbackWaypoint = 0;
            HasRadioReport = false;
            nextScan = 0;
            BeginReturn(match);
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            var match = HustleMatch.Instance;
            if (match == null || match.Model == null || match.Phase.Value != RoundPhase.Playing)
            {
                agent.isStopped = true;
                return;
            }

            PrepareRound(match);
            if ((CanInvestigate || Mode.Value == GuardMode.Investigate) && match.Now >= nextScan)
            {
                nextScan = match.Now + match.config.guardScanSeconds;
                Scan(match);
            }

            switch (Mode.Value)
            {
                case GuardMode.Warning:
                    agent.isStopped = true;
                    if (match.Now >= stateUntil)
                    {
                        if (TrackTarget(match) != null)
                        {
                            escapeStarted = -1;
                            Report(match, lastSeen);
                            SetMode(GuardMode.Chase, match.Now);
                        }
                        else BeginSearch(match);
                    }
                    break;
                case GuardMode.Chase:
                    TickChase(match);
                    break;
                case GuardMode.Investigate:
                    Move(match, lastSeen, urgent ? match.config.guardAlarmSpeed : match.config.guardPatrolSpeed, false);
                    if ((Arrived(match) && match.Now >= ModeStarted.Value + match.config.guardScanSeconds) ||
                        match.Now >= stateUntil) BeginSearch(match);
                    break;
                case GuardMode.Search:
                    Move(match, lastSeen, match.config.guardPatrolSpeed, false);
                    if (match.Now >= stateUntil) BeginReturn(match);
                    break;
                case GuardMode.Capture:
                    agent.isStopped = true;
                    if (match.Now >= stateUntil) BeginReturn(match);
                    break;
                default:
                    TickPatrol(match);
                    break;
            }
        }

        void LateUpdate()
        {
            if (!IsSpawned || rig == null || HustleMatch.Instance == null) return;
            var match = HustleMatch.Instance;
            var mode = match.Phase.Value == RoundPhase.Playing ? Mode.Value : GuardMode.Patrol;
            var pose = mode switch
            {
                GuardMode.Warning => CrewPose.GuardWarning,
                GuardMode.Capture => CrewPose.GuardCapture,
                _ => CrewPose.Idle
            };
            rig.Tick(pose, match.Now, ModeStarted.Value, mode == GuardMode.Chase);
        }

        bool IsSuspect(HustleMatch match, HustlePlayer player) =>
            player != null && match.Now >= player.ProtectedUntil.Value && match.Model.CanAct(player.OwnerClientId, match.Now) &&
            !match.IsQueueProtected(player.OwnerClientId) && match.IsSuspiciousAction(player.OwnerClientId) && CanSee(player);

        void Scan(HustleMatch match)
        {
            HustlePlayer closest = null;
            var closestDistance = float.PositiveInfinity;
            var investigating = Mode.Value == GuardMode.Investigate;
            if (investigating && AlertTarget.Value != NoTarget)
            {
                // Keep the first observed actor. Confirmation never changes the destination or actor.
                closest = match.Player(AlertTarget.Value);
                if (!IsSuspect(match, closest)) return;
                closestDistance = GroundDistanceSquared(closest.transform.position, transform.position);
            }
            else
            {
                foreach (var state in match.Model.Players.Values)
                {
                    var player = match.Player(state.Id);
                    if (!IsSuspect(match, player)) continue;
                    if (investigating && GroundDistanceSquared(player.transform.position, lastSeen) >
                        match.config.guardSoundConfirmRadius * match.config.guardSoundConfirmRadius) continue;
                    var distance = GroundDistanceSquared(player.transform.position, transform.position);
                    if (distance >= closestDistance) continue;
                    closest = player;
                    closestDistance = distance;
                }
            }

            if (closest == null) return;
            if (!investigating)
            {
                BeginInvestigation(match, closest.OwnerClientId, closest.transform.position);
                return;
            }
            if (closestDistance > match.config.dangerZoneRange * match.config.dangerZoneRange) return;
            AlertTarget.Value = closest.OwnerClientId;
            lastSeen = closest.transform.position;
            stateUntil = match.Now + match.config.guardWarningSeconds;
            SetMode(GuardMode.Warning, match.Now);
            PlayBarkRpc(GuardMode.Warning, transform.position);
        }

        void BeginInvestigation(HustleMatch match, ulong actor, Vector3 position)
        {
            AlertTarget.Value = actor;
            lastSeen = position;
            stateUntil = match.Now + match.config.guardInvestigationTimeout;
            Report(match, position);
            SetMode(GuardMode.Investigate, match.Now);
            PlayBarkRpc(GuardMode.Investigate, transform.position);
        }

        HustlePlayer TrackTarget(HustleMatch match)
        {
            if (AlertTarget.Value == NoTarget || match.IsQueueProtected(AlertTarget.Value)) return null;
            var player = match.Player(AlertTarget.Value);
            return player != null && player.RespawnAt.Value == 0 ? player : null;
        }

        void TickChase(HustleMatch match)
        {
            var player = TrackTarget(match);
            if (player == null) { BeginSearch(match); return; }

            var position = player.transform.position;
            var distance = GroundDistanceSquared(position, transform.position);
            var visible = distance <= match.config.guardViewRange * match.config.guardViewRange &&
                HustleMatch.HasLine(Eye, player.Eye, transform, player.transform);
            if (visible) lastSeen = position;
            if (visible && distance <= match.config.captureDistance * match.config.captureDistance &&
                match.TryGuardCapture(player.OwnerClientId, this))
            {
                AlertTarget.Value = NoTarget;
                stateUntil = match.Now + match.config.guardCapturePoseSeconds;
                SetMode(GuardMode.Capture, match.Now);
                PlayBarkRpc(GuardMode.Capture, transform.position);
                return;
            }

            if (distance <= match.config.dangerZoneRange * match.config.dangerZoneRange) escapeStarted = -1;
            else if (escapeStarted < 0) escapeStarted = match.Now;
            else if (match.Now - escapeStarted >= match.config.escapeSeconds)
            {
                BeginSearch(match);
                return;
            }
            Move(match, lastSeen, match.config.guardChaseSpeed, true);
        }

        void Report(HustleMatch match, Vector3 position)
        {
            var network = match.GetPatrolNetwork();
            var closest = network.Nearest(position);
            if (closest < 0) return;
            RadioZone = network.Zone(closest);
            RadioAt = match.Now;
            HasRadioReport = true;
        }

        void BeginSearch(HustleMatch match)
        {
            AlertTarget.Value = NoTarget;
            stateUntil = match.Now + match.config.searchSeconds;
            SetMode(GuardMode.Search, match.Now);
        }

        void BeginReturn(HustleMatch match)
        {
            AlertTarget.Value = NoTarget;
            PatrolDestination = match.GetPatrolNetwork().Nearest(transform.position);
            previous = -1;
            selector.Clear();
            SetMode(GuardMode.Return, match.Now);
        }

        void SetMode(GuardMode mode, double now)
        {
            ModeStarted.Value = now;
            Mode.Value = mode;
            urgent = false;
            planMove = true;
            nextPath = 0;
        }

        void TickPatrol(HustleMatch match)
        {
            var network = match.GetPatrolNetwork();
            if (PatrolDestination < 0)
            {
                if (patrolPoints == null || patrolPoints.Length == 0) return;
                Move(match, patrolPoints[fallbackWaypoint].position, match.config.guardPatrolSpeed, false);
                if (Arrived(match))
                {
                    fallbackWaypoint = (fallbackWaypoint + 1) % patrolPoints.Length;
                    planMove = true;
                    if (Mode.Value != GuardMode.Patrol) SetMode(GuardMode.Patrol, match.Now);
                }
                return;
            }

            Move(match, network.Position(PatrolDestination), match.config.guardPatrolSpeed, false);
            if (!Arrived(match)) return;
            if (Mode.Value != GuardMode.Patrol) SetMode(GuardMode.Patrol, match.Now);
            var arrived = PatrolDestination;
            network.Visit(arrived, match.Now);
            var next = selector.Choose(network, arrived, previous, this, match.GuardsForPatrol, match.config, match.Now);
            if (next < 0)
            {
                // An isolated node indicates level authoring data lacks a valid NavMesh edge.
                PatrolDestination = -1;
                planMove = true;
                return;
            }
            previous = arrived;
            PatrolDestination = next;
            Move(match, network.Position(next), match.config.guardPatrolSpeed, false, true);
        }

        bool Arrived(HustleMatch match) => !planMove && !agent.pathPending &&
            agent.pathStatus == NavMeshPathStatus.PathComplete && agent.remainingDistance <= match.config.patrolArrivalDistance;

        void Move(HustleMatch match, Vector3 destination, float speed, bool repath, bool force = false)
        {
            agent.isStopped = false;
            agent.speed = speed;
            if (!force && (!planMove && !repath || match.Now < nextPath)) return;
            nextPath = match.Now + match.config.guardRepathSeconds;
            planMove = !agent.SetDestination(destination);
        }

        [Rpc(SendTo.ClientsAndHost)]
        void PlayBarkRpc(GuardMode trigger, Vector3 position, RpcParams rpc = default)
        {
            if (rpc.Receive.SenderClientId != NetworkManager.ServerClientId) return;
            AudioManager.PlayGuardBark(trigger, position);
        }

        internal void CollectPatrolLabels(PatrolNetwork network, Camera view, List<PatrolScoreLabel> labels)
        {
            if (!IsSpawned || Mode.Value != GuardMode.Patrol || selector.LastOrigin < 0) return;
            var candidates = network.Edges(selector.LastOrigin);
            var guardLabel = name.Replace("Campus Guard ", "");
            if (guardLabel == "Campus Guard") guardLabel = "Center";

            for (var i = 0; i < candidates.Length; i++)
            {
                var node = candidates[i].Destination;
                var screen = view.WorldToScreenPoint(network.Position(node) + Vector3.up * 2f);
                if (screen.z <= 0 || screen.x < 0 || screen.x > Screen.width || screen.y < 0 || screen.y > Screen.height)
                    continue;

                var selected = node == selector.LastChoice;
                var text = $"{(selected ? "> " : "")}{guardLabel}  {selector.LastScores[i]:+0.00;-0.00;0.00}";
                labels.Add(new PatrolScoreLabel(screen, text, selected));
            }
        }

        static float GroundDistanceSquared(Vector3 a, Vector3 b)
        {
            var delta = a - b;
            return delta.x * delta.x + delta.z * delta.z;
        }
    }
}
