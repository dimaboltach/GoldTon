using UnityEngine;

namespace GoldTon.Economy
{
    /// <summary>
    /// Authoring numbers for «Сердце горы»: movement, progression curve, upgrade prices and crown skill tuning.
    /// Rock hardness / yields live in RockCatalog (World/MountainGrid.cs), tool stats in ToolCatalog (Player/PlayerTools.cs).
    /// </summary>
    [CreateAssetMenu(fileName = "BalanceConfig", menuName = "GoldTon/Balance Config")]
    public sealed class BalanceConfig : ScriptableObject
    {
        [Header("Movement")]
        [SerializeField] private float _walkSpeed = 4.16f;
        [SerializeField] private float _jumpHeightMeters = 0.75f;
        [SerializeField] private float _eyeHeight = 1.65f;
        [SerializeField] private float _fieldOfView = 75f;

        [Header("Interaction (hands / digging reach)")]
        [SerializeField] private float _interactionRangeMeters = 3.4f;
        [SerializeField] private float _nuggetPickupRadiusMeters = 2.2f;
        [SerializeField] private float _nuggetPickupSeconds = 0.25f;

        [Header("Progression (levels 1-20)")]
        [SerializeField] private int[] _xpThresholds =
        {
            100, 250, 500, 850, 1300, 1900, 2700, 3700, 5000, 6700, 8900, 11700, 15200, 19500, 25000, 32000, 41000, 53000, 70000
        };
        // Base prices of the 24 upgrade cards in money coins (v2.31 layout: pick power/radius/speed, jackhammer
        // power/radius/speed, dynamite power/radius/cooldown (the most expensive path), drill power/radius/speed,
        // cutter power/radius/speed, hands, lamp, boots, crusher, backpack, jump, run, luck, sense).
        [SerializeField] private int[] _upgradeBasePrices = { 24, 16, 18, 360, 220, 240, 1700, 1500, 1400, 500, 380, 450, 800, 700, 900, 14, 33, 24, 60, 18, 27, 30, 33, 45 };
        [SerializeField] private float _upgradePriceGrowth = 1.35f;
        [SerializeField] private int _upgradeMaxLevel = 12;
        [SerializeField] private int _crownBranchPoints = 4;

        [Header("XP sources")]
        [SerializeField] private int _xpPerNugget = 20;
        [SerializeField] private int _xpFirstToolUse = 30;
        [SerializeField] private int _xpArtifact = 50;
        [SerializeField] private int _xpCrystal = 15;
        [SerializeField] private int _xpMilestone = 100;

        [Header("Crown skills")]
        [SerializeField] private int _crownSpeedBonusBp = 3000;
        [SerializeField] private float _crownSpeedSeconds = 8f;
        [SerializeField] private float _crownSpeedCooldownSeconds = 60f;
        [SerializeField] private float _crownSenseSeconds = 4f;
        [SerializeField] private float _crownSenseCooldownSeconds = 25f;
        [SerializeField] private float _crownSenseRadiusMeters = 8f;
        [SerializeField] private int _crownSenseRadiusPerUpgradeBp = 1000;
        [SerializeField] private int _crownBreathBonusBp = 3500;
        [SerializeField] private float _crownBreathSeconds = 8f;
        [SerializeField] private float _crownBreathCooldownSeconds = 45f;
        [SerializeField] private int _holdDurationBonusBpPerRank = 1500;

        [Header("HUD depth bar")]
        [SerializeField] private float _depthBarTargetMeters = 16f;

        public float WalkSpeed => _walkSpeed;
        public float JumpHeightMeters => _jumpHeightMeters;
        public float EyeHeight => _eyeHeight;
        public float FieldOfView => _fieldOfView;
        public float InteractionRangeMeters => _interactionRangeMeters;
        public float NuggetPickupRadiusMeters => _nuggetPickupRadiusMeters;
        public float NuggetPickupSeconds => _nuggetPickupSeconds;
        public int[] XpThresholds => _xpThresholds;
        public int[] UpgradeBasePrices => _upgradeBasePrices;
        public float UpgradePriceGrowth => _upgradePriceGrowth;
        public int UpgradeMaxLevel => _upgradeMaxLevel;
        public int CrownBranchPoints => _crownBranchPoints;
        public int XpPerNugget => _xpPerNugget;
        public int XpFirstToolUse => _xpFirstToolUse;
        public int XpArtifact => _xpArtifact;
        public int XpCrystal => _xpCrystal;
        public int XpMilestone => _xpMilestone;
        public int CrownSpeedBonusBp => _crownSpeedBonusBp;
        public float CrownSpeedSeconds => _crownSpeedSeconds;
        public float CrownSpeedCooldownSeconds => _crownSpeedCooldownSeconds;
        public float CrownSenseSeconds => _crownSenseSeconds;
        public float CrownSenseCooldownSeconds => _crownSenseCooldownSeconds;
        public float CrownSenseRadiusMeters => _crownSenseRadiusMeters;
        public int CrownSenseRadiusPerUpgradeBp => _crownSenseRadiusPerUpgradeBp;
        public int CrownBreathBonusBp => _crownBreathBonusBp;
        public float CrownBreathSeconds => _crownBreathSeconds;
        public float CrownBreathCooldownSeconds => _crownBreathCooldownSeconds;
        public int HoldDurationBonusBpPerRank => _holdDurationBonusBpPerRank;
        public float DepthBarTargetMeters => _depthBarTargetMeters;
    }
}
