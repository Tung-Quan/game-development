using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace HelmetHustle
{
    // One shared graph per host session. NavMesh queries are confined to construction.
    internal sealed class PatrolNetwork
    {
        internal readonly struct Edge
        {
            public readonly int Destination;
            public readonly float Length;
            public Edge(int destination, float length) { Destination = destination; Length = length; }
        }

        readonly PatrolWaypoint[] nodes;
        readonly Edge[][] edges;
        readonly float[] longest;
        internal const int VehicleZoneCount = 4;
        readonly double[] lastVisit;
        readonly double[] lastZoneVisit = new double[VehicleZoneCount];
        readonly float[,] zoneDistances;

        public PatrolNetwork(PatrolWaypoint[] nodes)
        {
            this.nodes = nodes;
            edges = new Edge[nodes.Length][];
            longest = new float[nodes.Length];
            lastVisit = new double[nodes.Length];
            var index = new Dictionary<PatrolWaypoint, int>(nodes.Length);
            for (var i = 0; i < nodes.Length; i++) index.Add(nodes[i], i);
            var path = new NavMeshPath();
            for (var i = 0; i < nodes.Length; i++)
            {
                var outgoing = new List<Edge>();
                foreach (var link in nodes[i].links ?? Array.Empty<PatrolWaypoint>())
                {
                    if (link == null || link == nodes[i] || !index.TryGetValue(link, out var destination)) continue;
                    if (!NavMesh.CalculatePath(Position(i), Position(destination), NavMesh.AllAreas, path) ||
                        path.status != NavMeshPathStatus.PathComplete) continue;
                    var corners = path.corners;
                    var length = 0f;
                    for (var corner = 1; corner < corners.Length; corner++)
                        length += Vector3.Distance(corners[corner - 1], corners[corner]);
                    outgoing.Add(new Edge(destination, length));
                    longest[i] = Mathf.Max(longest[i], length);
                }
                edges[i] = outgoing.ToArray();
            }
            zoneDistances = ComputeZoneDistances();
        }

        float[,] ComputeZoneDistances()
        {
            // Floyd–Warshall on the authored links. Candidate scoring never performs a path query.
            var count = nodes.Length;
            var distance = new float[count, count];
            for (var i = 0; i < count; i++)
            {
                for (var j = 0; j < count; j++) distance[i, j] = i == j ? 0f : float.PositiveInfinity;
                foreach (var edge in edges[i]) distance[i, edge.Destination] = edge.Length;
            }
            for (var k = 0; k < count; k++)
                for (var i = 0; i < count; i++)
                    for (var j = 0; j < count; j++)
                        distance[i, j] = Mathf.Min(distance[i, j], distance[i, k] + distance[k, j]);

            var result = new float[count, VehicleZoneCount];
            for (var i = 0; i < count; i++)
            {
                for (var zone = 0; zone < VehicleZoneCount; zone++) result[i, zone] = float.PositiveInfinity;
                for (var j = 0; j < count; j++)
                {
                    var zone = (int)Zone(j);
                    if (zone < VehicleZoneCount) result[i, zone] = Mathf.Min(result[i, zone], distance[i, j]);
                }
            }
            return result;
        }

        public Vector3 Position(int node) => nodes[node].transform.position;
        public PatrolZone Zone(int node) => nodes[node].zone;
        public Edge[] Edges(int node) => edges[node];
        public float Longest(int node) => longest[node];
        public double LastVisit(int node) => lastVisit[node];
        public float DistanceToZone(int node, int zone) => zoneDistances[node, zone];
        public double LastZoneVisit(int zone) => lastZoneVisit[zone];

        public void Visit(int node, double now)
        {
            lastVisit[node] = now;
            var zone = (int)Zone(node);
            if (zone < VehicleZoneCount) lastZoneVisit[zone] = now;
        }

        public void Reset(double now)
        {
            Array.Fill(lastVisit, now);
            Array.Fill(lastZoneVisit, now);
        }

        public int Nearest(Vector3 point)
        {
            var best = -1;
            var bestDistance = float.PositiveInfinity;
            for (var i = 0; i < nodes.Length; i++)
            {
                var distance = (point - Position(i)).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = i;
                bestDistance = distance;
            }
            return best;
        }
    }
}
