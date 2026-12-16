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
            50, 150, 350, 700, 1100, 1700, 2600, 3900, 5800, 8500, 12400, 18000, 26000, 37500, 54000, 77000, 109000, 154000, 217000
        };
        // Base prices of the 11 upgrade cards: 7 tools, 2 gear, 2 luck.
        [SerializeField] private int[] _upgradeBasePrices = { 80, 90, 200, 320, 500, 900, 60, 120, 150, 180, 160 };
        [SerializeField] private float _upgradePriceGrowth = 1.7f;
        [SerializeField] private int _upgradeMaxLevel = 5;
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
