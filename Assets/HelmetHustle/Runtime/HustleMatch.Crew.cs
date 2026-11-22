using System;
using System.Collections.Generic;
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

    internal readonly struct PatrolScoreLabel
    {
        public readonly Vector3 Screen;
        public readonly string Text;
        public readonly bool Selected;

        public PatrolScoreLabel(Vector3 screen, string text, bool selected)
        {
            Screen = screen;
            Text = text;
            Selected = selected;
        }
    }

    public sealed partial class HustleMatch
    {
        PatrolNetwork patrolNetwork;
        int patrolRound = -1;
        internal CampusGuard[] GuardsForPatrol { get; private set; } = Array.Empty<CampusGuard>();
        bool showPatrolScores;
        readonly List<PatrolScoreLabel> patrolLabels = new List<PatrolScoreLabel>();
        readonly List<Rect> placedPatrolLabels = new List<Rect>();
        GUIStyle patrolLabelStyle;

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
            AudioManager.StopGuardBarks();
        }

        void LateUpdate()
        {
            if (Debug.isDebugBuild && IsSpawned && IsHost && Keyboard.current?.f8Key.wasPressedThisFrame == true)
                showPatrolScores = !showPatrolScores;
        }

        void OnGUI()
        {
            if (!showPatrolScores || patrolNetwork == null || Phase.Value != RoundPhase.Playing ||
                Event.current.type != EventType.Repaint) return;
            var view = Camera.main;
            if (view == null) return;

            patrolLabels.Clear();
            placedPatrolLabels.Clear();
            foreach (var guard in GuardsForPatrol)
                if (guard != null) guard.CollectPatrolLabels(patrolNetwork, view, patrolLabels);

            patrolLabels.Sort((a, b) =>
            {
                var selection = b.Selected.CompareTo(a.Selected);
                return selection != 0 ? selection : a.Screen.z.CompareTo(b.Screen.z);
            });
            patrolLabelStyle ??= new GUIStyle(GUI.skin.box)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 13,
                normal = { textColor = Color.white }
            };

            const float width = 114f, height = 20f, gap = 3f;
            var viewport = new Rect(4f, 4f, Screen.width - 8f, Screen.height - 8f);
            if (viewport.width < width || viewport.height < height) return;
            foreach (var label in patrolLabels)
            {
                var left = Mathf.Clamp(label.Screen.x - width * .5f, viewport.xMin, viewport.xMax - width);
                var top = Screen.height - label.Screen.y - height;
                for (var row = 0; row < 3; row++)
                {
                    var rect = new Rect(left, top - row * (height + gap), width, height);
                    if (rect.yMin < viewport.yMin || rect.yMax > viewport.yMax) continue;
                    var padded = new Rect(rect.x - gap, rect.y - gap, rect.width + gap * 2f, rect.height + gap * 2f);
                    if (OverlapsPatrolLabel(padded)) continue;

                    GUI.Box(rect, label.Text, patrolLabelStyle);
                    placedPatrolLabels.Add(rect);
                    break;
                }
            }
        }

        bool OverlapsPatrolLabel(Rect candidate)
        {
            foreach (var placed in placedPatrolLabels)
                if (candidate.Overlaps(placed)) return true;
            return false;
        }

        internal CrewPose GetCrewAction(ulong player)
        {
            if (interactions.ContainsKey(player)) return CrewPose.Interact;
            if (steals.ContainsKey(player)) return CrewPose.Pickpocket;
            return CrewPose.Idle;
        }
    }
}
