namespace HelmetHustle
{
    // Sound ids from the GDD 1.6 Music List and Sound Effects tables. Use these instead of string literals
    // so a typo is a compile error; AudioManager.Play still accepts any string for quick tests.
    public static class SoundIds
    {
        // Player
        public const string FootstepDry = "footstep_dry";
        public const string FootstepWet = "footstep_wet";
        public const string Slip = "slip";
        public const string HeavyBreathing = "breath_heavy";

        // Interaction and loot
        public const string LockpickClick = "lockpick_click";
        public const string TrunkOpen = "trunk_open";
        public const string TrunkClose = "trunk_close";
        public const string WrenchRatchet = "wrench_ratchet";
        public const string ClothRustle = "cloth_rustle";
        public const string InteractionCancelled = "interact_cancel";
        public const string ImpactClang = "impact_clang";
        public const string BikeAlarm = "bike_alarm";
        public const string TheftLoss = "theft_loss";

        // Shop and Deposit
        public const string UiClick = "ui_click";
        public const string ShopPurchase = "shop_buy";
        public const string QueueJoined = "queue_join";
        public const string DepositSuccess = "deposit_success";
        public const string DepositReplace = "deposit_replace";
        public const string DepositReject = "deposit_reject";

        // Round
        public const string CountdownTick = "countdown_tick";
        public const string CountdownBeep = "countdown_beep";
        public const string RoundStart = "round_start";
        public const string RoundEnd = "round_end";

        // Guards
        public const string CaptureWhistle = "capture_whistle";
        public const string GuardRoomDoor = "guard_door";
        public const string BarkInvestigate = "bark_investigate";
        public const string BarkChase = "bark_chase";
        public const string BarkCapture = "bark_capture";

        // Ambience
        public const string AmbienceSunny = "ambience_sunny";
        public const string AmbienceRainy = "ambience_rainy";

        // Music
        public const string MusicMenu = "music_menu";
        public const string MusicBriefing = "music_briefing";
        public const string MusicRoundSunny = "music_round_sunny";
        public const string MusicRoundRainy = "music_round_rainy";
        public const string MusicChase = "music_chase";
        public const string StingRoundWin = "sting_round_win";
        public const string StingRoundLose = "sting_round_lose";
        public const string MusicMatchVictory = "music_match_victory";
    }
}
