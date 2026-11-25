using System.Collections.Generic;
using System.Globalization;

namespace HelmetHustle
{
    // Owner: Trúc. GDD 1.4 G "Gradual Introduction": the first round shows a short prompt the first time each system
    // is needed; round 2 adds item tiers and replacement, round 3 PvP Theft and queue contention, later rounds nothing.
    // Pure rules on client-visible state, so EditMode tests can drive them; HustleUI feeds the situation and shows the text.
    public static class FirstTimePrompts
    {
        public enum Tip
        {
            Movement, Shop, Trunk, Raincoat, Mirror, Deposit, Queue, GuardInvestigate, GuardChase,
            Tiers, Replacement,
            Theft, QueueContention,
        }

        public enum Target { None, Trunk, Raincoat, Mirror, Shop, Deposit, Rival }

        public struct Situation
        {
            public int Round;
            // The round-start briefing is gone, so a prompt cannot cover it.
            public bool BriefingDone;
            public Target LookingAt;
            public int CarriedItems;
            public int QueuePosition;
            public HustleUI.GuardAlert Alert;
            // At least one Item List slot is already full, so the next deposit of that kind replaces an item.
            public bool AnySlotFull;
            // Another player is in the match; Theft and queue contention need one (not in Solo Practice).
            public bool HasRivals;
        }

        public const float ShowSeconds = 7f;
        const float DefaultStealSeconds = 2.5f;

        // The round a tip becomes available. A tip the player has not needed yet stays available in later rounds.
        public static int FirstRound(Tip tip)
        {
            switch (tip)
            {
                case Tip.Tiers: case Tip.Replacement: return 2;
                case Tip.Theft: case Tip.QueueContention: return 3;
                default: return 1;
            }
        }

        // Ordered by urgency: danger first, then whatever the player is doing now, then the round's intro tips.
        static readonly Tip[] Priority =
        {
            Tip.GuardChase, Tip.GuardInvestigate, Tip.QueueContention, Tip.Queue, Tip.Theft,
            Tip.Trunk, Tip.Raincoat, Tip.Mirror, Tip.Shop, Tip.Replacement, Tip.Deposit,
            Tip.Movement, Tip.Tiers,
        };

        // The tip to show now, or null. `shown` holds the tips already shown in this match.
        public static Tip? Next(Situation s, ICollection<Tip> shown)
        {
            if (s.Round < 1 || !s.BriefingDone) return null;
            foreach (var tip in Priority)
                if (s.Round >= FirstRound(tip) && !shown.Contains(tip) && Applies(tip, s, shown)) return tip;
            return null;
        }

        static bool Applies(Tip tip, Situation s, ICollection<Tip> shown)
        {
            switch (tip)
            {
                case Tip.Movement: return true;
                // The Shop is the first stop of every round, so its tip follows the movement tip.
                case Tip.Shop: return s.LookingAt == Target.Shop || shown.Contains(Tip.Movement);
                case Tip.Trunk: return s.LookingAt == Target.Trunk;
                case Tip.Raincoat: return s.LookingAt == Target.Raincoat;
                case Tip.Mirror: return s.LookingAt == Target.Mirror;
                case Tip.Deposit: return s.CarriedItems > 0 || s.LookingAt == Target.Deposit;
                case Tip.Queue: return s.QueuePosition > 0;
                case Tip.GuardInvestigate: return s.Alert == HustleUI.GuardAlert.Investigate;
                case Tip.GuardChase: return s.Alert == HustleUI.GuardAlert.Chase;
                case Tip.Tiers: return true;
                case Tip.Replacement: return s.AnySlotFull;
                case Tip.Theft: return s.HasRivals;
                case Tip.QueueContention: return s.HasRivals && s.QueuePosition > 1;
                default: return false;
            }
        }

        // Numbers come from the config (GDD numbers live in HustleConfig); without one the HustleConfig defaults apply.
        public static string Text(Tip tip, HustleConfig config = null)
        {
            var stealSeconds = (config != null ? config.stealSeconds : DefaultStealSeconds).ToString("0.#", CultureInfo.InvariantCulture);
            switch (tip)
            {
                case Tip.Movement: return "WASD to move, Shift to sprint. Sprinting uses Stamina. Tab shows Đại Ca's Item List.";
                case Tip.Shop: return "Trunks need a Lockpick and mirrors need a Wrench. Buy them at the Shop by the gate (E).";
                case Tip.Trunk: return "Hold E with a Lockpick to open a trunk. Once the lock is open it stays open, even if you let go. What's inside is a surprise.";
                case Tip.Raincoat: return "Common raincoats hang on the bikes. Hold E to take one. No tool needed.";
                case Tip.Mirror: return "Hold E with a Wrench to remove a mirror. The clang can bring a guard over.";
                case Tip.Deposit: return "Only loot handed in at the Deposit counts. If a guard catches you, you lose your whole bag.";
                case Tip.Queue: return "You're in the Deposit queue. Stay in the marked area until your items are handed in.";
                case Tip.GuardInvestigate: return "The eye means a guard is coming to check something he saw or heard. Get out of sight.";
                case Tip.GuardChase: return "Chase! Sprint away and break his line of sight. If he catches you, you lose your whole bag.";
                case Tip.Tiers: return "Loot comes in four tiers: Common, Uncommon, Rare and Epic. Higher tiers are worth more.";
                case Tip.Replacement: return "A slot on your list is full. Depositing a better item replaces your lowest-value one and recalculates your completion time.";
                case Tip.Theft: return $"Sneak up behind a rival and hold E for {stealSeconds} s to pickpocket them. Short cooldowns follow every theft.";
                case Tip.QueueContention: return "Someone is ahead of you in the queue. Wait your turn: the last deposit must finish before time runs out.";
                default: return "";
            }
        }
    }
}
