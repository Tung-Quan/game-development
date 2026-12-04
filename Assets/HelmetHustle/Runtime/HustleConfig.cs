using UnityEngine;

namespace HelmetHustle
{
    [CreateAssetMenu(menuName = "Helmet Hustle/Round Config")]
    public sealed class HustleConfig : ScriptableObject
    {
        [Header("Map and round")]
        [Min(1)] public float mapWidth = 55f;
        [Min(1)] public float mapLength = 80f;
        [Min(20)] public float roundSeconds = 200f;
        [Range(0, 1)] public float rainChance = .5f;
        [Min(0)] public int startingCash = 160;
        [Min(0)] public int roundCashGrant = 30;
        [Min(1)] public int disconnectTimeoutSeconds = 10;
        [Min(1)] public int minReadyPlayers = 2;

        [Header("Loot and inventory")]
        [Min(1)] public int standardCapacity = 10;
        [Min(1)] public int carrierCapacity = 13;
        [Min(0)] public float carriedSpeedLoss = .02f;
        [Min(1)] public int bikeCount = 96;
        [Min(1)] public int guardCount = 3;
        [Range(0, 1)] public float impactChance = .15f;
        [Range(0, 1)] public float mirrorClangChance = .20f;
        [Range(0, 1)] public float slipChance = .10f;

        [Header("Interaction timings")]
        [Min(.1f)] public float trunkUnlockSeconds = 7.5f;
        [Min(.1f)] public float premiumRaincoatSeconds = 8f;
        [Min(.1f)] public float helmetSeconds = 11f;
        [Min(.1f)] public float commonRaincoatSeconds = 8f;
        [Min(.1f)] public float mirrorSeconds = 11f;
        [Min(0)] public float emptyTrunkSeconds = 7.5f;
        [Min(.5f)] public float interactionRange = 3.2f;
        [Min(.1f)] public float technicianMultiplier = .8f;
        [Min(.1f)] public float shopBaseSeconds = 4f;
        [Min(0)] public float shopItemSeconds = .55f;

        [Header("Shop and deposit")]
        [Min(0)] public int lockpickPrice = 14;
        [Min(0)] public int wrenchPrice = 12;
        [Min(.1f)] public float depositBaseSeconds = 2.5f;
        [Min(0)] public float depositItemSeconds = .4f;
        [Min(.1f)] public float depositQueueRadius = 3.5f;
        [Min(0)] public int progressReward = 20;
        [Min(0)] public int loseBonus = 5;
        [Min(0)] public int winnerBonus = 8;

        [Header("Movement and stamina")]
        [Min(.1f)] public float walkingSpeed = 1.8f;
        [Min(.1f)] public float sprintSpeed = 4.5f;
        [Min(.1f)] public float runnerSprintSpeed = 5f;
        [Min(1)] public float maxStamina = 100f;
        [Min(0)] public float sprintDrain = 10f;
        [Min(0)] public float sunnySprintDrain = 11f;
        [Min(0)] public float staminaRegeneration = 15f;
        [Min(0)] public float staminaRegenDelay = 1f;
        [Min(0)] public float sprintUnlockThreshold = 30f;
        [Min(.1f)] public float slipSeconds = 1.2f;

        [Header("Player theft")]
        [Min(.1f)] public float stealRange = 1.2f;
        [Min(.1f)] public float stealSeconds = 2.5f;
        [Min(.1f)] public float victimSightCancelSeconds = .4f;
        [Min(0)] public float thiefCooldownSeconds = 8f;
        [Min(0)] public float victimImmunitySeconds = 12f;
        [Min(0)] public float spottedCooldownSeconds = 3f;

        [Header("Security guards")]
        [Range(10, 170)] public float guardFov = 100f;
        [Min(.1f)] public float guardViewRange = 11f;
        [Min(0)] public float normalHearingRange = 8f;
        [Min(0)] public float loudHearingRange = 14f;
        [Min(.1f)] public float dangerZoneRange = 5f;
        [Min(.1f)] public float guardPatrolSpeed = 1.5f;
        [Min(.1f)] public float guardChaseSpeed = 3.6f;
        [Min(.1f)] public float captureDistance = 1.2f;
        [Min(.1f)] public float escapeSeconds = 3f;
        [Min(.1f)] public float searchSeconds = 5f;
        [Min(.1f)] public float captureHoldSeconds = 4f;
        [Min(0)] public float spawnProtectionSeconds = 1f;

        [Min(.05f)] public float guardWarningSeconds = .5f;
        [Min(.05f)] public float guardCapturePoseSeconds = .55f;
        [Min(.05f)] public float guardScanSeconds = .12f;
        [Min(.05f)] public float guardRepathSeconds = .2f;
        [Min(1)] public float guardInvestigationTimeout = 20f;
        [Min(.1f)] public float guardSoundConfirmRadius = 3f;
        // A bike alarm or a student's shout sends the nearest free guard straight to the spot at a brisk walk.
        [Min(0)] public float alarmResponseRange = 45f;
        [Min(.1f)] public float guardAlarmSpeed = 2.9f;

        [Header("Students (ambient witnesses)")]
        [Min(0)] public int studentCount = 7;
        [Min(.1f)] public float studentWalkSpeed = 1.35f;
        [Min(.1f)] public float studentViewRange = 9f;
        [Range(10, 170)] public float studentFov = 130f;
        [Min(1)] public float studentShoutCooldown = 12f;

        [Header("Guard patrol scoring")]
        [Min(.05f)] public float patrolArrivalDistance = .65f;
        [Min(.1f)] public float patrolVisitSeconds = 40f;
        [Min(0)] public float patrolVisitWeight = 1f;
        [Min(0)] public float patrolDistanceWeight = .5f;
        [Min(.1f)] public float patrolRadioSeconds = 10f;
        [Min(0)] public float patrolRadioWeight = 1.5f;
        [Min(0)] public float patrolCoverageWeight = .8f;
        [Min(0)] public float patrolPreviousWeight = 2f;
        [Min(0)] public float patrolCoverageLookaheadWeight = 22f;

        [Header("World placement")]
        public float shopDepositZ = -33f;
        public float firstVehicleClusterZ = -17f;
        public float secondVehicleClusterZ = 11f;
        public float guardRoomZ = 32f;
    }
}
