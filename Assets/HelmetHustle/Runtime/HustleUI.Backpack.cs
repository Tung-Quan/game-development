using System.Collections.Generic;
using System.Linq;
using HelmetHustle.Domain;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.UIElements;

namespace HelmetHustle
{
    // Backpack (B) and the Deposit hand-in list. Both are built in code on top of the HUD.
    //  * Backpack: one row per kind of thing carried (picture, name, quantity, price). Drag a row out of the
    //    list (onto the bin, or anywhere outside the panel) to throw one away; it is gone, not dropped on the ground.
    //  * Deposit: when the backpack holds more items of a type than the Item List still needs, the player picks
    //    which ones go in. Picked items light up, the others are dimmed.
    // Client-only presentation: the host checks every drop and every hand-in again.
    public sealed partial class HustleUI
    {
        static readonly string[] TierNames = { "Common", "Uncommon", "Rare", "Epic" };
        const int LockpickPrice = 14, WrenchPrice = 12;

        bool backpackOpen, depositChoiceOpen;
        VisualElement bagOverlay, bagWindow, bagList, bagBin, bagGhost;
        Label bagCapacity, bagCash, bagHint;
        VisualElement choiceOverlay, choiceList;
        Label choiceHint;
        Button choiceConfirm;
        string bagKey;
        readonly HashSet<int> picks = new HashSet<int>();
        readonly Dictionary<int, List<int>> pickOrder = new Dictionary<int, List<int>>();
        readonly Dictionary<int, int> pickLimit = new Dictionary<int, int>();

        // A dragged backpack row: what it drops, and where the pointer is.
        struct Drag { public bool active; public int pointer; public int itemId, tool; public VisualElement row; public Vector2 start; }
        Drag drag;

        public bool BackpackOpen => backpackOpen;
        public bool DepositChoiceOpen => depositChoiceOpen;

        public void ToggleBackpack()
        {
            var match = HustleMatch.Instance;
            if (match == null || !match.IsSpawned || match.Phase.Value != RoundPhase.Playing) return;
            if (settingsOpen || StoryOpen || depositChoiceOpen) return;
            var open = !backpackOpen;
            CloseBag();
            if (!open) return;
            missionOpen = false; shopOpen = false;
            BuildBagPanels();
            backpackOpen = true; bagKey = null;
            RefreshBag(match);
        }

        void CloseBag()
        {
            backpackOpen = false; depositChoiceOpen = false;
            EndDrag(false);
            Show(bagOverlay, false); Show(choiceOverlay, false);
        }

        // ---- Backpack --------------------------------------------------------------------------------------

        void BuildBagPanels()
        {
            if (bagOverlay != null && bagOverlay.panel != null) return;
            var parent = shop != null && shop.parent != null ? shop.parent : root;
            if (parent == null) return;

            bagOverlay = Box(null, "bag-overlay", "hidden");
            bagOverlay.pickingMode = PickingMode.Position;
            bagWindow = Box(bagOverlay, "bag-window");
            var header = Box(bagWindow, "bag-header");
            Box(header, "icon", "icon--backpack");
            header.Add(NewLabel("BACKPACK", "bag-title"));
            Box(header, "spacer");
            bagCapacity = NewLabel("", "bag-capacity"); header.Add(bagCapacity);
            var cashRow = Box(bagWindow, "bag-cash-row");
            Box(cashRow, "icon", "icon--cash");
            bagCash = NewLabel("", "bag-cash"); cashRow.Add(bagCash);
            var columns = Box(bagWindow, "bag-columns");
            columns.Add(NewLabel("ITEM", "bag-col", "bag-col--name"));
            columns.Add(NewLabel("QTY", "bag-col", "bag-col--qty"));
            columns.Add(NewLabel("PRICE", "bag-col", "bag-col--price"));
            bagList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            bagList.AddToClassList("bag-list");
            bagWindow.Add(bagList);
            bagHint = NewLabel("", "bag-hint"); bagWindow.Add(bagHint);

            bagBin = Box(bagOverlay, "bag-bin");
            Box(bagBin, "bag-bin__icon");
            bagBin.Add(NewLabel("Drag here to throw away", "bag-bin__text"));
            bagBin.Add(NewLabel("Gone for good — it is not dropped on the ground.", "bag-bin__sub"));

            var close = new Button(() => CloseBag()) { text = "Close  [B]" };
            close.AddToClassList("bag-close");
            bagWindow.Add(close);
            bagGhost = Box(bagOverlay, "bag-ghost", "hidden");
            parent.Add(bagOverlay);

            // The overlay owns the drag once a row has been grabbed.
            bagOverlay.RegisterCallback<PointerMoveEvent>(e => MoveDrag(e.pointerId, e.position));
            bagOverlay.RegisterCallback<PointerUpEvent>(e => { if (drag.active && e.pointerId == drag.pointer) EndDrag(true, e.position); });
            bagOverlay.RegisterCallback<PointerCaptureOutEvent>(_ => EndDrag(false));

            BuildChoicePanel(parent);
        }

        void RefreshBag(HustleMatch match)
        {
            if (!backpackOpen && !depositChoiceOpen) return;
            var state = match.LocalState ?? new PrivateState();
            if (depositChoiceOpen) { RefreshChoiceButton(); }
            if (!backpackOpen || bagOverlay == null) return;
            Show(bagOverlay, true);
            var items = state.items ?? new LootEntry[0];
            var used = items.Length + state.lockpicks + state.wrenches;
            var capacity = Mathf.Max(state.capacity, used);
            SetText(bagCapacity, $"{used} / {capacity}");
            SetText(bagCash, $"{state.cash} Cash");
            var queued = state.queuePosition > 0 || state.protectedAtDeposit;
            SetText(bagHint, queued ? "You are in the Deposit queue: nothing can be thrown away until you leave it."
                : used == 0 ? "Your backpack is empty." : "Drag an item out of the list to throw one away.");
            bagWindow.EnableInClassList("bag-window--locked", queued);

            var key = string.Join(",", items.Select(i => i.id)) + "|" + state.lockpicks + "|" + state.wrenches + "|" + queued;
            if (key == bagKey || drag.active) return;
            bagKey = key;
            bagList.Clear();
            // Loot first, best first; identical items (same type, tier and price) share a row.
            foreach (var stack in items.OrderByDescending(i => i.value).GroupBy(i => (i.kind, i.tier, i.value)))
            {
                var first = stack.First();
                var kind = (ItemKind)first.kind;
                var row = BagRow("icon--" + kind.ToString().ToLowerInvariant(), ItemName(kind), TierName(first.tier),
                    TierSlots[Mathf.Clamp(first.tier, 0, TierSlots.Length - 1)], stack.Count(), $"{first.value}");
                Grab(row, first.id, -1, !queued);
                bagList.Add(row);
            }
            if (state.lockpicks > 0)
            {
                var row = BagRow("icon--lockpick", "Lockpick", "Tool · opens one trunk", "slot--tool", state.lockpicks, $"{LockpickPrice}");
                Grab(row, -1, 0, !queued); bagList.Add(row);
            }
            if (state.wrenches > 0)
            {
                var row = BagRow("icon--wrench", "Wrench", "Tool · removes one mirror", "slot--tool", state.wrenches, $"{WrenchPrice}");
                Grab(row, -1, 1, !queued); bagList.Add(row);
            }
            for (var i = used; i < capacity; i++) Box(bagList.contentContainer, "bag-row", "bag-row--empty");
        }

        static VisualElement BagRow(string icon, string name, string detail, string tierClass, int quantity, string price)
        {
            var row = Box(null, "bag-row");
            var picture = Box(row, "bag-row__picture", tierClass);
            Box(picture, "bag-row__icon", icon);
            var text = Box(row, "bag-row__text");
            text.Add(NewLabel(name, "bag-row__name"));
            text.Add(NewLabel(detail, "bag-row__detail"));
            row.Add(NewLabel("x" + quantity, "bag-row__qty"));
            var priceBox = Box(row, "bag-row__price");
            Box(priceBox, "icon", "icon--cash");
            priceBox.Add(NewLabel(price, "bag-row__price-text"));
            return row;
        }

        void Grab(VisualElement row, int itemId, int tool, bool enabled)
        {
            if (!enabled) { row.AddToClassList("bag-row--locked"); return; }
            row.pickingMode = PickingMode.Position;
            row.AddToClassList("bag-row--draggable");
            row.RegisterCallback<PointerDownEvent>(e =>
            {
                if (e.button != 0 || drag.active) return;
                drag = new Drag { active = true, pointer = e.pointerId, itemId = itemId, tool = tool, row = row, start = e.position };
                bagOverlay.CapturePointer(e.pointerId);
                row.AddToClassList("bag-row--dragging");
                bagGhost.Clear();
                var picture = row.Q(className: "bag-row__picture");
                var ghostPicture = Box(bagGhost, "bag-row__picture");
                foreach (var c in picture.GetClasses()) ghostPicture.AddToClassList(c);
                var icon = picture.Q(className: "bag-row__icon");
                var ghostIcon = Box(ghostPicture, "bag-row__icon");
                foreach (var c in icon.GetClasses()) ghostIcon.AddToClassList(c);
                PlaceGhost(e.position);
                e.StopPropagation();
            });
        }

        void MoveDrag(int pointer, Vector2 position)
        {
            if (!drag.active || pointer != drag.pointer) return;
            // A small dead zone, so a click on a row does not count as a drag.
            if (bagGhost.ClassListContains(Classes.Hidden) && (position - drag.start).sqrMagnitude > 36f) Show(bagGhost, true);
            PlaceGhost(position);
            bagBin.EnableInClassList("bag-bin--hot", WouldDrop(position));
        }

        void PlaceGhost(Vector2 position)
        {
            var local = bagOverlay.WorldToLocal(position);
            bagGhost.style.left = local.x - 28; bagGhost.style.top = local.y - 28;
        }

        // Dropped on the bin, or anywhere outside the backpack window.
        bool WouldDrop(Vector2 position) =>
            !bagGhost.ClassListContains(Classes.Hidden) && (bagBin.worldBound.Contains(position) || !bagWindow.worldBound.Contains(position));

        void EndDrag(bool release, Vector2 position = default)
        {
            if (!drag.active) return;
            var current = drag;
            drag = default;
            if (bagOverlay != null && bagOverlay.HasPointerCapture(current.pointer)) bagOverlay.ReleasePointer(current.pointer);
            current.row?.RemoveFromClassList("bag-row--dragging");
            var dropped = release && WouldDrop(position);
            Show(bagGhost, false);
            bagBin?.RemoveFromClassList("bag-bin--hot");
            if (!dropped) return;
            var match = HustleMatch.Instance;
            if (match == null || !match.IsSpawned) return;
            if (current.itemId >= 0) match.DropItemRpc(current.itemId);
            else if (current.tool >= 0) match.DropToolRpc(current.tool, 1);
            AudioManager.Play(SoundIds.UiClick);
            // Rebuild from the next private state the host sends.
            bagKey = null;
        }

        // ---- Deposit hand-in list ----------------------------------------------------------------------------

        void BuildChoicePanel(VisualElement parent)
        {
            choiceOverlay = Box(null, "bag-overlay", "bag-overlay--choice", "hidden");
            choiceOverlay.pickingMode = PickingMode.Position;
            var window = Box(choiceOverlay, "bag-window", "choice-window");
            var header = Box(window, "bag-header");
            Box(header, "icon", "icon--deposit");
            header.Add(NewLabel("HAND IN AT THE DEPOSIT", "bag-title"));
            choiceHint = NewLabel("", "choice-hint"); window.Add(choiceHint);
            choiceList = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden };
            choiceList.AddToClassList("choice-list");
            window.Add(choiceList);
            var buttons = Box(window, "choice-buttons");
            var cancel = new Button(() => CloseBag()) { text = "Cancel" };
            cancel.AddToClassList("choice-cancel");
            buttons.Add(cancel);
            Box(buttons, "spacer");
            choiceConfirm = new Button(ConfirmDeposit) { text = "Deposit" };
            choiceConfirm.AddToClassList("primary"); choiceConfirm.AddToClassList("choice-confirm");
            buttons.Add(choiceConfirm);
            parent.Add(choiceOverlay);
        }

        // How many items of a type the Item List can still take, and which carried ones could go in.
        static int Required(HustleMatch match, ItemKind kind) =>
            kind == ItemKind.Helmet ? match.RequiredHelmets.Value : kind == ItemKind.Raincoat ? match.RequiredRaincoats.Value : match.RequiredMirrors.Value;

        static List<LootEntry> Candidates(PrivateState state, HustleMatch match, ItemKind kind, out int limit)
        {
            limit = 0;
            var list = new List<LootEntry>();
            var required = Required(match, kind);
            if (required <= 0 || state?.items == null) return list;
            var deposited = (state.deposited ?? new LootEntry[0]).Where(d => d.kind == (int)kind).ToArray();
            var carried = state.items.Where(i => i.kind == (int)kind).OrderByDescending(i => i.value).ToList();
            var need = required - deposited.Length;
            if (need > 0) { list.AddRange(carried); limit = need; return list; }
            // The list is full: only better items can go in, each replacing the lowest one there.
            var lowest = deposited.Length > 0 ? deposited.Min(d => d.value) : 0;
            list.AddRange(carried.Where(i => i.value > lowest));
            limit = Mathf.Min(list.Count, required);
            return list;
        }

        // True when the player has more items of some type than the Item List can take, so they have to choose.
        public bool NeedsDepositChoice(HustleMatch match)
        {
            if (match == null) return false;
            var state = match.LocalState;
            if (state == null || state.queuePosition > 0 || state.protectedAtDeposit) return false;
            return Kinds.Any(kind => { var list = Candidates(state, match, kind, out var limit); return list.Count > limit; });
        }

        public void OpenDepositChoice()
        {
            var match = HustleMatch.Instance;
            if (match == null || match.Phase.Value != RoundPhase.Playing) return;
            CloseBag();
            missionOpen = false; shopOpen = false;
            BuildBagPanels();
            if (choiceOverlay == null) { match.JoinDepositRpc(); return; }
            picks.Clear(); pickOrder.Clear(); pickLimit.Clear();
            choiceList.Clear();
            var state = match.LocalState;
            foreach (var kind in Kinds)
            {
                var candidates = Candidates(state, match, kind, out var limit);
                if (candidates.Count == 0) continue;
                var k = (int)kind;
                pickLimit[k] = limit; pickOrder[k] = new List<int>();
                var section = Box(choiceList.contentContainer, "choice-section");
                var title = Box(section, "choice-section__title");
                Box(title, "icon", "icon--" + kind.ToString().ToLowerInvariant());
                var full = Required(match, kind) - (state.deposited ?? new LootEntry[0]).Count(d => d.kind == k) <= 0;
                var caption = full ? $"{ItemName(kind)} — list full, pick up to {limit} to replace the lowest"
                    : candidates.Count > limit ? $"{ItemName(kind)} — pick {limit} of {candidates.Count}"
                    : $"{ItemName(kind)} — {candidates.Count} going in";
                title.Add(NewLabel(caption, "choice-section__text"));
                var cards = Box(section, "choice-cards");
                // The best ones start picked.
                foreach (var item in candidates)
                {
                    if (pickOrder[k].Count < limit) { picks.Add(item.id); pickOrder[k].Add(item.id); }
                    cards.Add(ChoiceCard(item));
                }
            }
            depositChoiceOpen = true;
            Show(choiceOverlay, true);
            RefreshChoiceCards();
        }

        VisualElement ChoiceCard(LootEntry item)
        {
            var kind = (ItemKind)item.kind;
            var card = Box(null, "choice-card");
            card.pickingMode = PickingMode.Position;
            card.userData = item.id;
            var picture = Box(card, "bag-row__picture", "choice-card__picture", TierSlots[Mathf.Clamp(item.tier, 0, TierSlots.Length - 1)]);
            Box(picture, "bag-row__icon", "icon--" + kind.ToString().ToLowerInvariant());
            card.Add(NewLabel(TierName(item.tier), "choice-card__tier"));
            var price = Box(card, "bag-row__price");
            Box(price, "icon", "icon--cash");
            price.Add(NewLabel($"{item.value}", "bag-row__price-text"));
            Box(card, "choice-card__tick");
            card.RegisterCallback<ClickEvent>(_ => TogglePick(item));
            return card;
        }

        void TogglePick(LootEntry item)
        {
            var k = item.kind;
            if (!pickOrder.TryGetValue(k, out var order)) return;
            if (picks.Remove(item.id)) order.Remove(item.id);
            else
            {
                // Full for this type: the earliest pick makes way for the new one.
                if (order.Count >= pickLimit[k] && order.Count > 0) { picks.Remove(order[0]); order.RemoveAt(0); }
                if (pickLimit[k] > 0) { picks.Add(item.id); order.Add(item.id); }
            }
            AudioManager.Play(SoundIds.UiClick);
            RefreshChoiceCards();
        }

        void RefreshChoiceCards()
        {
            if (choiceList == null) return;
            choiceList.Query(className: "choice-card").ForEach(card =>
            {
                var picked = card.userData is int id && picks.Contains(id);
                card.EnableInClassList("choice-card--picked", picked);
                card.EnableInClassList("choice-card--dim", !picked);
            });
            RefreshChoiceButton();
        }

        void RefreshChoiceButton()
        {
            if (choiceConfirm == null) return;
            var total = picks.Count;
            choiceConfirm.SetEnabled(total > 0);
            choiceConfirm.text = total > 0 ? $"Deposit {total} item{(total == 1 ? "" : "s")}" : "Pick an item";
            var value = HustleMatch.Instance?.LocalState?.items?.Where(i => picks.Contains(i.id)).Sum(i => i.value) ?? 0;
            SetText(choiceHint, total > 0 ? $"Picked items light up. Value handed in: {value} Cash. Items you leave out stay in your backpack."
                : "Click the items you want to hand in.");
        }

        void ConfirmDeposit()
        {
            var match = HustleMatch.Instance;
            var chosen = picks.ToArray();
            CloseBag();
            if (match == null || chosen.Length == 0) return;
            match.JoinDepositWithRpc(chosen);
        }

        static string TierName(int tier) => TierNames[Mathf.Clamp(tier, 0, TierNames.Length - 1)];

        static VisualElement Box(VisualElement parent, params string[] classes)
        {
            var box = NewBox(classes);
            parent?.Add(box);
            return box;
        }
    }
}
