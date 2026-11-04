using UnityEngine;

namespace HelmetHustle
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class CampusSlipperyArea : MonoBehaviour
    {
        public int areaId;
        BoxCollider box;

        void Awake()
        {
            box = GetComponent<BoxCollider>();
            box.isTrigger = true;
        }

        public bool Contains(Vector3 position)
        {
            if (box == null) box = GetComponent<BoxCollider>();
            return box != null && box.bounds.Contains(position);
        }
    }
}
