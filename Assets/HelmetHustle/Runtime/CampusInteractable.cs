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
        public void Apply(bool available, int revision, bool opened = false, int revealedKind = -1)
        {
            Available = available; Revision = revision; IsOpen = opened; RevealedKind = revealedKind;
            if (interaction == InteractionKind.Trunk)
            {
                if (openedVisual != null) openedVisual.SetActive(opened);
                if (visual != null) visual.SetActive(available && opened);
                if (visual != null && available && opened)
                {
                    var helmet = visual.transform.Find("HelmetLoot");
                    var raincoat = visual.transform.Find("PremiumCoatLoot");
                    var unknown = visual.transform.Find("UnknownLoot");
                    if (helmet != null || raincoat != null || unknown != null)
                    {
                        if (helmet != null) helmet.gameObject.SetActive(revealedKind == (int)ItemKind.Helmet);
                        if (raincoat != null) raincoat.gameObject.SetActive(revealedKind == (int)ItemKind.Raincoat);
                        if (unknown != null) unknown.gameObject.SetActive(revealedKind < 0);
                    }
                }
                return;
            }
            if (visual != null && interaction != InteractionKind.Shop && interaction != InteractionKind.Deposit) visual.SetActive(available);
        }
    }
}
