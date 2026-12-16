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
        // Full version, Act 2 "Porog": 20 kg of mined gold (GDD 3.1).
        [SerializeField] private long _goalAct2GoldDg = 200000;

        [Header("Movement (GDD 13.2)")]
        // +30 % character speed (feedback 16.12.2026): 3.2 -> 4.16 m/s on land, 2.4 -> 3.12 m/s in water; jumping added.
        [SerializeField] private float _walkSpeed = 4.16f;
        [SerializeField] private float _waterWalkSpeed = 3.12f;
        [SerializeField] private float _jumpHeightMeters = 0.75f;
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
        // Three regular deposits x 50 cells (10 x 5) + the rich pocket give about 1.3 kg of gold in the Verkhovye.
        [SerializeField] private int _depositColumns = 10;
        [SerializeField] private int _depositRows = 5;
        [SerializeField] private int _cellPortionsMin = 3;
        [SerializeField] private int _cellPortionsMax = 4;
        [SerializeField] private int _cellPortionGoldMinDg = 20;
        [SerializeField] private int _cellPortionGoldMaxDg = 26;

        [Header("Sluice (GDD 13.2)")]
        [SerializeField] private int _sluiceCapacityLoads = 5;
        [SerializeField] private float _sluiceWashSeconds = 12f;

        [Header("Ranges (GDD 4.6, 13.2)")]
        [SerializeField] private float _interactionRangeMeters = 3f;
        [SerializeField] private float _waterRangeMeters = 3f;
        [SerializeField] private float _nuggetPickupRadiusMeters = 1.8f;
        [SerializeField] private float _nuggetPickupSeconds = 0.25f;

        [Header("Progression (GDD 9.1, 10.2, 11.3, 13.3)")]
        // XP needed to reach levels 2..20 (full version: 19 level points; MVP used the first five thresholds up to L6).
        [SerializeField] private int[] _xpThresholds =
        {
            50, 150, 350, 700, 1100, 1700, 2600, 3900, 5800, 8500, 12400, 18000, 26000, 37500, 54000, 77000, 109000, 154000, 217000
        };
        // Base (first level) prices of the five upgrade cards: hands, pan, shovel, sluice, catcher.
        [SerializeField] private int[] _upgradeBasePrices = { 80, 120, 140, 180, 160 };
        [SerializeField] private float _upgradePriceGrowth = 1.7f;
        [SerializeField] private int _upgradeMaxLevel = 5;
        [SerializeField] private int _goalNuggets = 5;
        [SerializeField] private long _goalPanGoldDg = 500;
        [SerializeField] private int _goalSluiceLoads = 3;
        [SerializeField] private int _crownBranchPoints = 4;

        [Header("XP sources (GDD 9.1)")]
        [SerializeField] private int _xpPerNugget = 20;
        [SerializeField] private int _xpFirstToolUse = 30;
        [SerializeField] private int _xpRichNest = 50;
        [SerializeField] private int _xpFishBase = 40;
        [SerializeField] private int _xpCloseVerkhovye = 100;
        // Assumption: closing Act 2 "Porog" (20 kg) awards a second bonus skill point of the four full-version extras.
        [SerializeField] private int _xpClosePorog = 200;

        [Header("Golden fish (GDD 6.5, 13.3)")]
        [SerializeField] private float _fishCatchWindowSeconds = 10f;
        [SerializeField] private float _fishInitialDelaySeconds = 12f;
        [SerializeField] private float _fishReturnDelaySeconds = 60f;
        [SerializeField] private float _fishCatchRangeMeters = 2.5f;
        [SerializeField] private float _fishAppearMinDistance = 6f;
        [SerializeField] private float _fishAppearMaxDistance = 10f;
        [SerializeField] private float _feverSeconds = 20f;

        [Header("Crown skills (GDD 9.3)")]
        [SerializeField] private int _crownSpeedBonusBp = 3000;
        [SerializeField] private float _crownSpeedSeconds = 8f;
        [SerializeField] private float _crownSpeedCooldownSeconds = 60f;
        [SerializeField] private float _crownSenseSeconds = 4f;
        [SerializeField] private float _crownSenseCooldownSeconds = 25f;
        [SerializeField] private float _crownSenseRadiusMeters = 8f;
        [SerializeField] private int _crownBreathBonusBp = 3500;
        [SerializeField] private float _crownBreathSeconds = 8f;
        [SerializeField] private float _crownBreathCooldownSeconds = 45f;
        [SerializeField] private int _holdDurationBonusBpPerRank = 1500;

        [Header("Pan mini nuggets (GDD 6.4, 9.3)")]
        [SerializeField] private int _panMiniNuggetChanceBp = 600;
        [SerializeField] private int _panMiniNuggetGoldMinDg = 20;
        [SerializeField] private int _panMiniNuggetGoldMaxDg = 30;

        [Header("Heaps (GDD 6.3)")]
        [SerializeField] private int _maxHeaps = 3;
        [SerializeField] private float _heapMergeRadiusMeters = 2.5f;

        // Assumption (full version, Act 2 "Porog"): the 20 kg act goal needs far richer rock than the Verkhovye sand
        // (60-115 g per portion instead of 2.0-2.6 g). Three 10 x 5 deposits hold ~52 kg in total (clay ~18 kg,
        // dense gravel ~19 kg, pebbles ~15.5 kg) so the player has to work most of the zone to reach 20 kg;
        // these are tuning knobs in BalanceConfig, not final GDD numbers.
        [Header("Act 2 deposits (Porog, full version): clay, dense gravel, pebbles")]
        [SerializeField] private int _clayPortionsMin = 3;
        [SerializeField] private int _clayPortionsMax = 4;
        [SerializeField] private int _clayPortionGoldMinDg = 900;
        [SerializeField] private int _clayPortionGoldMaxDg = 1150;
        [SerializeField] private int _densePortionsMin = 4;
        [SerializeField] private int _densePortionsMax = 5;
        [SerializeField] private int _densePortionGoldMinDg = 720;
        [SerializeField] private int _densePortionGoldMaxDg = 940;
        [SerializeField] private int _pebblesPortionsMin = 4;
        [SerializeField] private int _pebblesPortionsMax = 5;
        [SerializeField] private int _pebblesPortionGoldMinDg = 600;
        [SerializeField] private int _pebblesPortionGoldMaxDg = 780;

        [Header("Act 2 tools: hydromonitor & ejector (GDD 5.4, 6.2, full version)")]
        [SerializeField] private float _hydromonitorRangeMeters = 5.5f;
        [SerializeField] private float _hydromonitorSoftenSeconds = 1.6f;
        [SerializeField] private float _hydromonitorBurstRadiusMeters = 2.2f;
        [SerializeField] private float _hydromonitorBurstCooldownSeconds = 6f;
        [SerializeField] private float _ejectorRangeMeters = 3f;
        [SerializeField] private float _ejectorSuckSeconds = 0.9f;
        [SerializeField] private float _ejectorBlowSeconds = 1.2f;

        [Header("Rich pocket (GDD 6.2, 13.1)")]
        [SerializeField] private int _richCellPortionsMin = 3;
        [SerializeField] private int _richCellPortionsMax = 4;
        [SerializeField] private int _richPortionGoldMinDg = 45;
        [SerializeField] private int _richPortionGoldMaxDg = 60;
        [SerializeField] private int _richNuggetsCount = 6;
        [SerializeField] private int _richNuggetGoldMinDg = 20;
        [SerializeField] private int _richNuggetGoldMaxDg = 50;

        public long GoalGoldDg => _goalGoldDg;
        public long GoalAct2GoldDg => _goalAct2GoldDg;
        public int ClayPortionsMin => _clayPortionsMin;
        public int ClayPortionsMax => _clayPortionsMax;
        public int ClayPortionGoldMinDg => _clayPortionGoldMinDg;
        public int ClayPortionGoldMaxDg => _clayPortionGoldMaxDg;
        public int DensePortionsMin => _densePortionsMin;
        public int DensePortionsMax => _densePortionsMax;
        public int DensePortionGoldMinDg => _densePortionGoldMinDg;
        public int DensePortionGoldMaxDg => _densePortionGoldMaxDg;
        public int PebblesPortionsMin => _pebblesPortionsMin;
        public int PebblesPortionsMax => _pebblesPortionsMax;
        public int PebblesPortionGoldMinDg => _pebblesPortionGoldMinDg;
        public int PebblesPortionGoldMaxDg => _pebblesPortionGoldMaxDg;
        public float WalkSpeed => _walkSpeed;
        public float WaterWalkSpeed => _waterWalkSpeed;
        public float JumpHeightMeters => _jumpHeightMeters;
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
        public int XpPerNugget => _xpPerNugget;
        public int XpFirstToolUse => _xpFirstToolUse;
        public int XpRichNest => _xpRichNest;
        public int XpFishBase => _xpFishBase;
        public int XpCloseVerkhovye => _xpCloseVerkhovye;
        public int XpClosePorog => _xpClosePorog;
        public float FishCatchWindowSeconds => _fishCatchWindowSeconds;
        public float FishInitialDelaySeconds => _fishInitialDelaySeconds;
        public float FishReturnDelaySeconds => _fishReturnDelaySeconds;
        public float FishCatchRangeMeters => _fishCatchRangeMeters;
        public float FishAppearMinDistance => _fishAppearMinDistance;
        public float FishAppearMaxDistance => _fishAppearMaxDistance;
        public float FeverSeconds => _feverSeconds;
        public int CrownSpeedBonusBp => _crownSpeedBonusBp;
        public float CrownSpeedSeconds => _crownSpeedSeconds;
        public float CrownSpeedCooldownSeconds => _crownSpeedCooldownSeconds;
        public float CrownSenseSeconds => _crownSenseSeconds;
        public float CrownSenseCooldownSeconds => _crownSenseCooldownSeconds;
        public float CrownSenseRadiusMeters => _crownSenseRadiusMeters;
        public int CrownBreathBonusBp => _crownBreathBonusBp;
        public float CrownBreathSeconds => _crownBreathSeconds;
        public float CrownBreathCooldownSeconds => _crownBreathCooldownSeconds;
        public int HoldDurationBonusBpPerRank => _holdDurationBonusBpPerRank;
        public int PanMiniNuggetChanceBp => _panMiniNuggetChanceBp;
        public int PanMiniNuggetGoldMinDg => _panMiniNuggetGoldMinDg;
        public int PanMiniNuggetGoldMaxDg => _panMiniNuggetGoldMaxDg;
        public int MaxHeaps => _maxHeaps;
        public float HeapMergeRadiusMeters => _heapMergeRadiusMeters;
        public int RichCellPortionsMin => _richCellPortionsMin;
        public int RichCellPortionsMax => _richCellPortionsMax;
        public int RichPortionGoldMinDg => _richPortionGoldMinDg;
        public int RichPortionGoldMaxDg => _richPortionGoldMaxDg;
        public int RichNuggetsCount => _richNuggetsCount;
        public int RichNuggetGoldMinDg => _richNuggetGoldMinDg;
        public int RichNuggetGoldMaxDg => _richNuggetGoldMaxDg;
        public float HydromonitorRangeMeters => _hydromonitorRangeMeters;
        public float HydromonitorSoftenSeconds => _hydromonitorSoftenSeconds;
        public float HydromonitorBurstRadiusMeters => _hydromonitorBurstRadiusMeters;
        public float HydromonitorBurstCooldownSeconds => _hydromonitorBurstCooldownSeconds;
        public float EjectorRangeMeters => _ejectorRangeMeters;
        public float EjectorSuckSeconds => _ejectorSuckSeconds;
        public float EjectorBlowSeconds => _ejectorBlowSeconds;
    }
}
