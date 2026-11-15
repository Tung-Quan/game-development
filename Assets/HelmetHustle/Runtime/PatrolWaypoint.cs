using UnityEngine;

namespace HelmetHustle
{
    // Zones A..D match CampusInteractable.clusterId 0..3; Aisle covers the lanes between clusters (GDD 1.7).
    public enum PatrolZone { A, B, C, D, Aisle }

    // Node of the guard patrol network. Data only: links are symmetric walkable edges, guard selection lives elsewhere.
    public sealed class PatrolWaypoint : MonoBehaviour
    {
        public PatrolZone zone;
        public PatrolWaypoint[] links = System.Array.Empty<PatrolWaypoint>();

        static readonly Color[] ZoneColors =
        {
            new Color(.95f, .35f, .3f), new Color(.3f, .6f, .95f), new Color(.35f, .85f, .4f),
            new Color(.95f, .8f, .25f), new Color(.85f, .85f, .85f)
        };

        public static Color ZoneColor(PatrolZone zone) => ZoneColors[Mathf.Clamp((int)zone, 0, ZoneColors.Length - 1)];

        void OnDrawGizmos()
        {
            Gizmos.color = ZoneColor(zone);
            Gizmos.DrawSphere(transform.position + Vector3.up * .3f, .35f);
            if (links == null) return;
            foreach (var link in links)
                if (link != null) Gizmos.DrawLine(transform.position + Vector3.up * .3f, link.transform.position + Vector3.up * .3f);
        }
    }
}
