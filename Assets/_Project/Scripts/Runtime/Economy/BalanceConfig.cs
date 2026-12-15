using UnityEngine;

namespace GoldTon.Economy
{
    /// <summary>
    /// Start values for the stage 1 grey prototype. Numbers follow GDD v1.1 sections 13.1-13.2.
    /// </summary>
    [CreateAssetMenu(fileName = "BalanceConfig", menuName = "GoldTon/Balance Config")]
    public sealed class BalanceConfig : ScriptableObject
    {
        [Header("Goal")]
        [SerializeField] private long _goalGoldDg = 10000;

        [Header("Movement (GDD 13.2)")]
        [SerializeField] private float _walkSpeed = 3.2f;
        [SerializeField] private float _waterWalkSpeed = 2.4f;
        [SerializeField] private float _eyeHeight = 1.65f;
        [SerializeField] private float _fieldOfView = 75f;

        [Header("Pan (GDD 13.2)")]
        [SerializeField] private float _panPortionKg = 3f;
        [SerializeField] private float _panWashSeconds = 7f;

        [Header("Shovel (GDD 13.2)")]
        [SerializeField] private float _shovelLoadKg = 10f;
        [SerializeField] private float _shovelDigSeconds = 1.2f;
        [SerializeField] private int _shovelLoadPortions = 2;
        [SerializeField] private float _shovelRangeMeters = 2.2f;

        [Header("Deposit cells (GDD 13.1)")]
        [SerializeField] private int _depositColumns = 6;
        [SerializeField] private int _depositRows = 4;
        [SerializeField] private int _cellPortionsMin = 3;
        [SerializeField] private int _cellPortionsMax = 4;
        [SerializeField] private int _cellPortionGoldMinDg = 18;
        [SerializeField] private int _cellPortionGoldMaxDg = 25;

        [Header("Sluice (GDD 13.2)")]
        [SerializeField] private int _sluiceCapacityLoads = 5;
        [SerializeField] private float _sluiceWashSeconds = 12f;

        [Header("Ranges (GDD 4.6, 13.2)")]
        [SerializeField] private float _interactionRangeMeters = 3f;
        [SerializeField] private float _waterRangeMeters = 3f;
        [SerializeField] private float _nuggetPickupRadiusMeters = 1.8f;
        [SerializeField] private float _nuggetPickupSeconds = 0.25f;

        [Header("Progression (GDD 9.1, 10.2, 11.3, 13.3)")]
        // XP needed to reach levels 2..6 (MVP max level is 6; XP above the last threshold is not accumulated).
        [SerializeField] private int[] _xpThresholds = { 50, 150, 350, 700, 1100 };
        // Base (first level) prices of the five upgrade cards: hands, pan, shovel, sluice, catcher.
        [SerializeField] private int[] _upgradeBasePrices = { 80, 120, 140, 180, 160 };
        [SerializeField] private float _upgradePriceGrowth = 1.7f;
        [SerializeField] private int _upgradeMaxLevel = 5;
        [SerializeField] private int _goalNuggets = 5;
        [SerializeField] private long _goalPanGoldDg = 500;
        [SerializeField] private int _goalSluiceLoads = 3;
        [SerializeField] private int _crownBranchPoints = 4;

        public long GoalGoldDg => _goalGoldDg;
        public float WalkSpeed => _walkSpeed;
        public float WaterWalkSpeed => _waterWalkSpeed;
        public float EyeHeight => _eyeHeight;
        public float FieldOfView => _fieldOfView;
        public float PanPortionKg => _panPortionKg;
        public float PanWashSeconds => _panWashSeconds;
        public float ShovelLoadKg => _shovelLoadKg;
        public float ShovelDigSeconds => _shovelDigSeconds;
        public int ShovelLoadPortions => _shovelLoadPortions;
        public float ShovelRangeMeters => _shovelRangeMeters;
        public int DepositColumns => _depositColumns;
        public int DepositRows => _depositRows;
        public int CellPortionsMin => _cellPortionsMin;
        public int CellPortionsMax => _cellPortionsMax;
        public int CellPortionGoldMinDg => _cellPortionGoldMinDg;
        public int CellPortionGoldMaxDg => _cellPortionGoldMaxDg;
        public int SluiceCapacityLoads => _sluiceCapacityLoads;
        public float SluiceWashSeconds => _sluiceWashSeconds;
        public float InteractionRangeMeters => _interactionRangeMeters;
        public float WaterRangeMeters => _waterRangeMeters;
        public float NuggetPickupRadiusMeters => _nuggetPickupRadiusMeters;
        public float NuggetPickupSeconds => _nuggetPickupSeconds;
        public int[] XpThresholds => _xpThresholds;
        public int[] UpgradeBasePrices => _upgradeBasePrices;
        public float UpgradePriceGrowth => _upgradePriceGrowth;
        public int UpgradeMaxLevel => _upgradeMaxLevel;
        public int GoalNuggets => _goalNuggets;
        public long GoalPanGoldDg => _goalPanGoldDg;
        public int GoalSluiceLoads => _goalSluiceLoads;
        public int CrownBranchPoints => _crownBranchPoints;
    }
}
