using Unity.Netcode;
using UnityEngine;
using UnityEngine.AI;

namespace HelmetHustle
{
    public enum GuardMode : byte { Patrol, Investigate, Chase, Search, Return }

    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class CampusGuard : NetworkBehaviour
    {
        public Transform[] patrolPoints;
        public readonly NetworkVariable<GuardMode> Mode = new NetworkVariable<GuardMode>();
        NavMeshAgent agent;
        ulong target;
        bool hasTarget;
        int waypoint;
        Vector3 lastSeen;
        double investigateStarted, investigateUntil, escapeStarted = -1, searchUntil;
        float nextScan, nextPath;

        public Vector3 Eye => transform.position + Vector3.up * 1.62f;

        public override void OnNetworkSpawn()
        {
            agent = GetComponent<NavMeshAgent>();
            agent.enabled = IsServer;
            if (!IsServer) return;
            agent.speed = HustleMatch.Instance != null ? HustleMatch.Instance.config.guardPatrolSpeed : 1.5f;
            if (patrolPoints != null && patrolPoints.Length > 0 && agent.isOnNavMesh)
                agent.SetDestination(patrolPoints[waypoint].position);
        }

        public bool CanSee(HustlePlayer player)
        {
            var match = HustleMatch.Instance;
            return match != null && player != null &&
                match.CanSeeInFov(transform, Eye, player.Eye, match.config.guardViewRange, match.config.guardFov, player.transform);
        }

        public void Hear(Vector3 position, float range, bool loud)
        {
            if (!IsServer || HustleMatch.Instance == null) return;
            var limit = loud ? HustleMatch.Instance.config.loudHearingRange : HustleMatch.Instance.config.normalHearingRange;
            var radius = Mathf.Min(range, limit);
            if ((position - Eye).sqrMagnitude > radius * radius || Mode.Value == GuardMode.Chase) return;
            hasTarget = false;
            lastSeen = position;
            Mode.Value = GuardMode.Investigate;
            investigateStarted = HustleMatch.Instance.Now;
            investigateUntil = investigateStarted + 2.5;
        }

        public void Witness(ulong actor)
        {
            if (!IsServer || HustleMatch.Instance == null) return;
            var player = HustleMatch.Instance.Player(actor);
            if (player == null || !CanSee(player)) return;
            BeginInvestigation(actor, player.transform.position);
        }

        public void DepositProtectionStarted(ulong actor)
        {
            if (!IsServer || !hasTarget || target != actor) return;
            hasTarget = false;
            escapeStarted = -1;
            Mode.Value = GuardMode.Return;
        }

        public void CaptureFinished(ulong actor)
        {
            if (!IsServer) return;
            if (hasTarget && target == actor) hasTarget = false;
            escapeStarted = -1;
            Mode.Value = GuardMode.Return;
        }

        void Update()
        {
            if (!IsSpawned || !IsServer || agent == null || !agent.enabled || !agent.isOnNavMesh) return;
            var match = HustleMatch.Instance;
            if (match == null || match.Model == null || match.Phase.Value != Domain.RoundPhase.Playing)
            { agent.isStopped = true; return; }
            agent.isStopped = false;
            if (Time.time >= nextScan)
            {
                nextScan = Time.time + .12f;
                Scan(match);
            }

            switch (Mode.Value)
            {
                case GuardMode.Chase: TickChase(match); break;
                case GuardMode.Investigate: TickInvestigate(match); break;
                case GuardMode.Search:
                    Move(lastSeen, match.config.guardPatrolSpeed);
                    if (match.Now >= searchUntil) Mode.Value = GuardMode.Return;
                    break;
                case GuardMode.Return:
                    TickReturn(match);
                    break;
                default:
                    TickPatrol(match);
                    break;
            }
        }

        void Scan(HustleMatch match)
        {
            if (Mode.Value == GuardMode.Chase) return;
            foreach (var state in match.Model.Players.Values)
            {
                if (!state.Connected || match.IsQueueProtected(state.Id) || !match.Model.CanAct(state.Id, match.Now)) continue;
                var player = match.Player(state.Id);
                if (player == null || match.Now < player.ProtectedUntil.Value || !match.IsSuspiciousAction(state.Id) || !CanSee(player)) continue;

                var wasInvestigatingSamePlayer = Mode.Value == GuardMode.Investigate && hasTarget && target == state.Id;
                if (!wasInvestigatingSamePlayer) BeginInvestigation(state.Id, player.transform.position);
                else lastSeen = player.transform.position;

                var inDanger = (player.transform.position - transform.position).sqrMagnitude <= match.config.dangerZoneRange * match.config.dangerZoneRange;
                if (wasInvestigatingSamePlayer && inDanger && match.Now - investigateStarted >= .25)
                {
                    Mode.Value = GuardMode.Chase;
                    escapeStarted = -1;
                }
                return;
            }
        }

        void BeginInvestigation(ulong actor, Vector3 position)
        {
            target = actor;
            hasTarget = true;
            lastSeen = position;
            investigateStarted = HustleMatch.Instance != null ? HustleMatch.Instance.Now : 0;
            investigateUntil = investigateStarted + 2.5;
            Mode.Value = GuardMode.Investigate;
        }

        void TickInvestigate(HustleMatch match)
        {
            Move(lastSeen, match.config.guardPatrolSpeed);
            if (hasTarget)
            {
                var player = match.Player(target);
                if (player != null && match.IsSuspiciousAction(target) && CanSee(player) &&
                    (player.transform.position - transform.position).sqrMagnitude <= match.config.dangerZoneRange * match.config.dangerZoneRange &&
                    match.Now - investigateStarted >= .25)
                {
                    lastSeen = player.transform.position;
                    Mode.Value = GuardMode.Chase;
                    escapeStarted = -1;
                    return;
                }
            }
            if (match.Now >= investigateUntil && !agent.pathPending && agent.remainingDistance <= .9f)
            {
                hasTarget = false;
                Mode.Value = GuardMode.Search;
                searchUntil = match.Now + match.config.searchSeconds;
            }
        }

        void TickChase(HustleMatch match)
        {
            var player = hasTarget ? match.Player(target) : null;
            if (player == null || match.IsQueueProtected(target))
            {
                hasTarget = false; Mode.Value = GuardMode.Return; return;
            }

            var visible = CanSee(player);
            if (visible) lastSeen = player.transform.position;
            var actionContinues = match.IsSuspiciousAction(target);
            var insideDanger = (player.transform.position - transform.position).sqrMagnitude <= match.config.dangerZoneRange * match.config.dangerZoneRange;
            if (actionContinues && insideDanger)
            {
                escapeStarted = -1;
                Move(visible ? player.transform.position : lastSeen, match.config.guardChaseSpeed);
                if (visible && Vector3.Distance(transform.position, player.transform.position) <= match.config.captureDistance &&
                    HustleMatch.HasLine(Eye, player.Eye, transform, player.transform))
                {
                    match.Capture(target);
                    hasTarget = false;
                    Mode.Value = GuardMode.Return;
                }
                return;
            }

            if (escapeStarted < 0) escapeStarted = match.Now;
            if (match.Now - escapeStarted >= match.config.escapeSeconds)
            {
                hasTarget = false;
                Mode.Value = GuardMode.Search;
                searchUntil = match.Now + match.config.searchSeconds;
                Move(lastSeen, match.config.guardPatrolSpeed);
            }
        }

        void TickReturn(HustleMatch match)
        {
            if (patrolPoints == null || patrolPoints.Length == 0) { Mode.Value = GuardMode.Patrol; return; }
            Move(patrolPoints[waypoint].position, match.config.guardPatrolSpeed);
            if (!agent.pathPending && agent.remainingDistance <= .65f)
                Mode.Value = GuardMode.Patrol;
        }

        void TickPatrol(HustleMatch match)
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return;
            Move(patrolPoints[waypoint].position, match.config.guardPatrolSpeed);
            if (!agent.pathPending && agent.remainingDistance <= .65f)
            {
                waypoint = (waypoint + 1) % patrolPoints.Length;
                Mode.Value = GuardMode.Patrol;
            }
        }

        void Move(Vector3 destination, float speed)
        {
            agent.speed = speed;
            if (Time.time < nextPath) return;
            nextPath = Time.time + .2f;
            agent.SetDestination(destination);
        }
    }
}
