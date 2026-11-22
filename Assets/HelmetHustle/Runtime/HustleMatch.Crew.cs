using System;
using HelmetHustle.Domain;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HelmetHustle
{
    internal struct CrewAnimationState : INetworkSerializable, IEquatable<CrewAnimationState>
    {
        public CrewPose Pose;
        public double Started;

        public bool Equals(CrewAnimationState other) => Pose == other.Pose && Started.Equals(other.Started);

        public void NetworkSerialize<T>(BufferSerializer<T> serializer) where T : IReaderWriter
        {
            serializer.SerializeValue(ref Pose);
            serializer.SerializeValue(ref Started);
        }
    }

    public sealed partial class HustleMatch
    {
        PatrolNetwork patrolNetwork;
        int patrolRound = -1;
        internal CampusGuard[] GuardsForPatrol { get; private set; } = Array.Empty<CampusGuard>();
        bool showPatrolScores;

        internal PatrolNetwork GetPatrolNetwork()
        {
            if (patrolNetwork == null)
            {
                var waypoints = Array.FindAll(FindObjectsByType<PatrolWaypoint>(),
                    p => p.gameObject.scene == gameObject.scene);
                patrolNetwork = new PatrolNetwork(waypoints);
                GuardsForPatrol = Array.FindAll(FindObjectsByType<CampusGuard>(), g => g.gameObject.scene == gameObject.scene);
            }
            if (patrolRound != RoundNumber.Value)
            {
                patrolRound = RoundNumber.Value;
                patrolNetwork.Reset(Now);
            }
            return patrolNetwork;
        }

        void ResetPatrolPresentation()
        {
            patrolNetwork = null;
            patrolRound = -1;
            GuardsForPatrol = Array.Empty<CampusGuard>();
            showPatrolScores = false;
        }

        void LateUpdate()
        {
            if (Debug.isDebugBuild && IsSpawned && IsHost && Keyboard.current?.f8Key.wasPressedThisFrame == true)
                showPatrolScores = !showPatrolScores;
        }

        void OnGUI()
        {
            if (!showPatrolScores || patrolNetwork == null || Phase.Value != RoundPhase.Playing) return;
            var view = Camera.main;
            if (view == null) return;
            foreach (var guard in GuardsForPatrol)
                if (guard != null) guard.DrawPatrolScores(patrolNetwork, view);
        }

        internal CrewPose GetCrewAction(ulong player)
        {
            if (interactions.ContainsKey(player)) return CrewPose.Interact;
            if (steals.ContainsKey(player)) return CrewPose.Pickpocket;
            return CrewPose.Idle;
        }
    }
}
