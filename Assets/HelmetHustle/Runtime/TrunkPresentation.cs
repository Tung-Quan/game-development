using HelmetHustle.Domain;
using UnityEngine;

namespace HelmetHustle
{
    // Owner: Nam. Visual-only motorbike trunk (post-submission polish, GDD 1.2 B):
    // the seat lifts on its front hinge while someone works on an unlocked trunk, and the real trunk item
    // (helmet or premium raincoat, tier-tinted) shows inside. Everything is driven by the replicated WorldSlot
    // (opened = lock open, busy = an interaction holds this trunk, revealedKind/tier = the item still inside),
    // and animated locally on each client. Nothing here is networked, interactable or able to create loot,
    // and interaction timing never waits for the animation.
    public sealed class TrunkPresentation : MonoBehaviour
    {
        public const float OpenAngle = 68f, OpenSeconds = .35f, CloseSeconds = .3f, RevealHoldSeconds = .9f, LootShowAngle = 20f;

        Transform seat, lootRoot;
        GameObject well;
        readonly GameObject[] loot = new GameObject[3];
        bool initialized, opened, busy;
        int kind = -1, tier = -1;
        readonly int[] tintedTier = { int.MinValue, int.MinValue, int.MinValue };
        float progress, goal, holdUntil = -1f;

        public float SeatAngle => OpenAngle * Smooth(progress);
        public bool SeatGoingUp => goal > 0f;
        public int ShownKind => LootVisible ? kind : -1;
        bool LootVisible => kind >= 0 && kind < loot.Length && (goal > 0f || SeatAngle > LootShowAngle);

        // GDD 1.2 B: the trunk is open while the player is working on it; it closes when they release E
        // (lock stays open) and when the interaction finishes.
        public static bool SeatShouldBeUp(bool opened, bool busy) => opened && busy;

        // Two moments keep the seat up briefly after the interaction ends, so the result is seen:
        // an empty trunk that was just unlocked, and a trunk whose item was just taken.
        public static bool HoldsAfterChange(bool wasOpened, bool wasBusy, int wasKind, bool opened, bool busy, int kind) =>
            opened && !busy && kind < 0 && (!wasOpened || (wasBusy && wasKind >= 0));

        public static TrunkPresentation Attach(CampusInteractable station, Transform seatHinge, GameObject trunkWell, Transform lootAnchor)
        {
            var view = station.GetComponent<TrunkPresentation>();
            if (view == null) view = station.gameObject.AddComponent<TrunkPresentation>();
            view.seat = seatHinge; view.well = trunkWell; view.lootRoot = lootAnchor;
            // The scene's floating loot props and raised-lid block are static-batched, so they cannot move into the trunk;
            // this view replaces them while it is attached.
            if (station.visual != null) station.visual.SetActive(false);
            if (station.openedVisual != null) station.openedVisual.SetActive(false);
            station.Presentation = view;
            view.initialized = false;
            view.Apply(station.Available, station.IsOpen, station.IsBusy, station.RevealedKind, station.Tier);
            return view;
        }

        public void Apply(bool available, bool nextOpened, bool nextBusy, int nextKind, int nextTier)
        {
            if (!available) nextKind = -1;
            if (initialized && nextOpened == opened && nextBusy == busy && nextKind == kind && nextTier == tier) return;
            // A new round (or a late join) never animates: it snaps to the authoritative state.
            var snap = !initialized || (opened && !nextOpened);
            var hold = !snap && HoldsAfterChange(opened, busy, kind, nextOpened, nextBusy, nextKind);
            opened = nextOpened; busy = nextBusy; kind = nextKind; tier = nextTier; initialized = true;

            if (hold) holdUntil = Time.time + RevealHoldSeconds;
            else if (snap || SeatShouldBeUp(opened, busy) || !opened) holdUntil = -1f;
            goal = SeatShouldBeUp(opened, busy) || holdUntil > 0f ? 1f : 0f;
            if (snap) progress = goal;
            Refresh();
            enabled = progress != goal || holdUntil > 0f;
        }

        void Update()
        {
            if (holdUntil > 0f && Time.time >= holdUntil)
            {
                holdUntil = -1f;
                goal = SeatShouldBeUp(opened, busy) ? 1f : 0f;
            }
            var step = Time.deltaTime / (goal > progress ? OpenSeconds : CloseSeconds);
            progress = Mathf.MoveTowards(progress, goal, step);
            Refresh();
            // Idle trunks cost nothing per frame.
            if (progress == goal && holdUntil <= 0f) enabled = false;
        }

        void Refresh()
        {
            var angle = SeatAngle;
            if (seat != null) seat.localRotation = Quaternion.Euler(angle, 0f, 0f);
            if (well != null) well.SetActive(angle > 1f);
            var show = LootVisible;
            for (var i = 0; i < loot.Length; i++)
            {
                var wanted = show && i == kind;
                if (wanted && loot[i] == null && lootRoot != null) loot[i] = ReferenceArt.TrunkLoot(lootRoot, (ItemKind)i);
                if (loot[i] != null && loot[i].activeSelf != wanted) loot[i].SetActive(wanted);
            }
            if (show && loot[kind] != null && tintedTier[kind] != tier)
            {
                LootTierPalette.Apply(loot[kind], tier);
                tintedTier[kind] = tier;
            }
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
