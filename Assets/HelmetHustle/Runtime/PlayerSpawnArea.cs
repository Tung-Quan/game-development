using UnityEngine;

namespace HelmetHustle
{
    // Scene-placed spawn slots outside the gate (GDD 1.4 A). Client id picks a slot; HustlePlayer falls back to a fixed row.
    public sealed class PlayerSpawnArea : MonoBehaviour
    {
        [SerializeField] Transform[] slots;
        static PlayerSpawnArea instance;

        void OnEnable() => instance = this;
        void OnDisable() { if (instance == this) instance = null; }

        public static bool TryGetSlot(ulong clientId, out Vector3 position)
        {
            position = default;
            if (instance == null || instance.slots == null || instance.slots.Length == 0) return false;
            var slot = instance.slots[(int)(clientId % (ulong)instance.slots.Length)];
            if (slot == null) return false;
            position = slot.position;
            return true;
        }

        void OnDrawGizmos()
        {
            if (slots == null) return;
            Gizmos.color = new Color(.4f, .95f, .55f);
            foreach (var slot in slots)
            {
                if (slot == null) continue;
                Gizmos.DrawWireSphere(slot.position + Vector3.up * .9f, .4f);
                Gizmos.DrawLine(slot.position + Vector3.up * .9f, slot.position + Vector3.up * .9f + slot.forward);
            }
        }
    }
}
