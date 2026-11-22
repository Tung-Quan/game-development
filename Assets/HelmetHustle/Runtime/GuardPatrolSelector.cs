using System;
using Unity.Profiling;
using UnityEngine;

namespace HelmetHustle
{
    internal sealed class GuardPatrolSelector
    {
        static readonly ProfilerMarker ChooseMarker = new ProfilerMarker("HelmetHustle.GuardPatrol.Choose");
        readonly int[] best = new int[3];
        readonly float[] scores = new float[3];
        readonly float[] radio = new float[5];
        readonly int[] coverage = new int[5];
        readonly float[] otherTravel = new float[PatrolNetwork.VehicleZoneCount];
        readonly float[] overdue = new float[PatrolNetwork.VehicleZoneCount];
        public float[] LastScores { get; private set; } = Array.Empty<float>();
        public int LastOrigin { get; private set; } = -1;
        public int LastChoice { get; private set; } = -1;

        public void Clear() => LastOrigin = LastChoice = -1;

        public int Choose(PatrolNetwork network, int origin, int previous, CampusGuard self,
            CampusGuard[] guards, HustleConfig config, double now)
        {
            using var sample = ChooseMarker.Auto();
            var candidates = network.Edges(origin);
            if (candidates.Length == 0) { Clear(); return -1; }
            if (LastScores.Length < candidates.Length) LastScores = new float[candidates.Length];
            LastOrigin = origin;
            Array.Clear(radio, 0, radio.Length);
            Array.Clear(coverage, 0, coverage.Length);
            Array.Fill(otherTravel, float.PositiveInfinity);
            foreach (var guard in guards)
            {
                if (guard == null || guard == self || !guard.IsSpawned) continue;
                var present = network.Nearest(guard.transform.position);
                var currentZone = network.Zone(present);
                coverage[(int)currentZone]++;
                if (guard.PatrolDestination >= 0 && guard.Mode.Value is GuardMode.Patrol or GuardMode.Return)
                {
                    var destination = guard.PatrolDestination;
                    var destinationZone = network.Zone(destination);
                    if (destinationZone != currentZone) coverage[(int)destinationZone]++;
                    var remaining = Vector3.Distance(guard.transform.position, network.Position(destination));
                    for (var zone = 0; zone < otherTravel.Length; zone++)
                        otherTravel[zone] = Mathf.Min(otherTravel[zone], remaining + network.DistanceToZone(destination, zone));
                }
                if (guard.HasRadioReport)
                {
                    var fade = Mathf.Clamp01(1f - (float)(now - guard.RadioAt) / config.patrolRadioSeconds);
                    var zone = (int)guard.RadioZone;
                    radio[zone] = Mathf.Max(radio[zone], fade);
                }
            }

            for (var zone = 0; zone < overdue.Length; zone++)
            {
                var travel = network.DistanceToZone(origin, zone);
                var projectedAge = (float)(now - network.LastZoneVisit(zone)) + travel / config.guardPatrolSpeed;
                overdue[zone] = travel > 0 && !float.IsInfinity(travel) && travel <= otherTravel[zone]
                    ? Mathf.Clamp01((projectedAge - config.patrolVisitSeconds * .25f) / config.patrolVisitSeconds)
                    : 0f;
            }

            var count = 0;
            for (var i = 0; i < candidates.Length; i++)
            {
                var edge = candidates[i];
                var zone = (int)network.Zone(edge.Destination);
                var visit = Mathf.Clamp01((float)(now - network.LastVisit(edge.Destination)) / config.patrolVisitSeconds);
                var distance = edge.Length / Mathf.Max(.01f, network.Longest(origin));
                var score = config.patrolVisitWeight * visit - config.patrolDistanceWeight * distance +
                    config.patrolRadioWeight * radio[zone] - config.patrolCoverageWeight * coverage[zone] -
                    (edge.Destination == previous ? config.patrolPreviousWeight : 0f);
                // Add a look-ahead to recency so an old cluster can attract a guard through an aisle.
                // The nearest available guard gets the bonus. Other guards keep following their own scores.
                var recency = 0f;
                for (var targetZone = 0; targetZone < overdue.Length; targetZone++)
                {
                    if (overdue[targetZone] <= 0) continue;
                    var before = network.DistanceToZone(origin, targetZone);
                    var after = network.DistanceToZone(edge.Destination, targetZone);
                    if (after >= before) continue;
                    var directness = Mathf.Clamp01((before - after) / Mathf.Max(.01f, edge.Length));
                    recency = Mathf.Max(recency, overdue[targetZone] * directness);
                }
                score += config.patrolCoverageLookaheadWeight * recency;
                LastScores[i] = score;
                var insert = count;
                while (insert > 0 && score > scores[insert - 1]) insert--;
                if (insert >= best.Length) continue;
                count = Mathf.Min(count + 1, best.Length);
                for (var j = count - 1; j > insert; j--) { best[j] = best[j - 1]; scores[j] = scores[j - 1]; }
                best[insert] = edge.Destination;
                scores[insert] = score;
            }

            // Exponential weights remain positive even when all three candidates have penalties.
            var total = 0f;
            for (var i = 0; i < count; i++) total += Mathf.Exp(scores[i] - scores[0]);
            var roll = UnityEngine.Random.value * total;
            for (var i = 0; i < count - 1; i++)
            {
                roll -= Mathf.Exp(scores[i] - scores[0]);
                if (roll < 0) return LastChoice = best[i];
            }
            return LastChoice = best[count - 1];
        }
    }
}
