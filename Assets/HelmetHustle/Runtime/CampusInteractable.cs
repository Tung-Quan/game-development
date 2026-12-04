using HelmetHustle.Domain;
using UnityEngine;

namespace HelmetHustle
{
    public enum InteractionKind { Item, Ticket, Attendant, Sign, Locker, Trunk, Raincoat, Mirror, Shop, Deposit }
    public sealed class CampusInteractable : MonoBehaviour
    {
        public int id;
        public int bikeId = -1;
        public int clusterId = -1;
        public InteractionKind interaction;
        public ItemKind itemKind;
        public bool needsLocker;
        public string label;
        public GameObject visual;
        public GameObject openedVisual;
        public int Revision { get; private set; }
        public bool Available { get; private set; } = true;
        public bool IsOpen { get; private set; }
        public int RevealedKind { get; private set; } = -1;
        public int Tier { get; private set; } = -1;
        // Trunk only: someone is working on this trunk right now (replicated, drives the opening seat).
        public bool IsBusy { get; private set; }
        // Trunk only: the lifting-seat view ReferenceArt attaches to the campus bikes; null keeps the older static props.
        public TrunkPresentation Presentation { get; set; }
        public void Apply(bool available, int revision, bool opened = false, int revealedKind = -1, int tier = -1, bool busy = false)
        {
            Available = available; Revision = revision; IsOpen = opened; RevealedKind = revealedKind; Tier = tier; IsBusy = busy;
            if (interaction == InteractionKind.Trunk)
            {
                if (Presentation != null) { Presentation.Apply(available, opened, busy, revealedKind, tier); return; }
                if (openedVisual != null) openedVisual.SetActive(opened);
                if (visual != null) visual.SetActive(available && opened);
                if (visual != null && available && opened)
                {
                    var helmet = FindPart(visual.transform, "HelmetLoot");
                    var raincoat = FindPart(visual.transform, "PremiumCoatLoot");
                    var unknown = FindPart(visual.transform, "UnknownLoot");
                    if (helmet != null || raincoat != null || unknown != null)
                    {
                        if (helmet != null) helmet.gameObject.SetActive(revealedKind == (int)ItemKind.Helmet);
                        if (raincoat != null) raincoat.gameObject.SetActive(revealedKind == (int)ItemKind.Raincoat);
                        if (unknown != null) unknown.gameObject.SetActive(revealedKind < 0);
                    }
                    LootTierPalette.Apply(visual, tier);
                }
                return;
            }
            if (visual != null && interaction != InteractionKind.Shop && interaction != InteractionKind.Deposit) visual.SetActive(available);
            if (visual != null) LootTierPalette.Apply(visual, tier);
        }

        // Loot parts sit under "BK interaction art", so a direct-child Find misses them.
        static Transform FindPart(Transform root, string partName)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == partName) return t;
            return null;
        }
    }
}
