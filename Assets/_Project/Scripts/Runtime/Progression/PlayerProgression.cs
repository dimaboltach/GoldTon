using System;
using System.Globalization;
using GoldTon.Economy;

namespace GoldTon.Progression
{
    public enum UpgradeTab
    {
        Tools = 0,
        Mechanization = 1,
        Washing = 2
    }

    /// <summary>v2.31: each weapon stat is upgraded separately (power, radius, speed/cooldown).</summary>
    public enum UpgradeStat
    {
        None = 0,
        Power = 1,
        Radius = 2,
        Speed = 3
    }

    public sealed class UpgradeDef
    {
        public UpgradeDef(int index, string id, string name, UpgradeTab tab, string iconClass, string role = "", ToolId? tool = null, UpgradeStat stat = UpgradeStat.None)
        {
            Index = index;
            Id = id;
            Name = name;
            Tab = tab;
            IconClass = iconClass;
            Role = role;
            Tool = tool;
            Stat = stat;
        }

        public int Index { get; }
        public string Id { get; }
        public string Name { get; }
        public UpgradeTab Tab { get; }
        public string IconClass { get; }

        /// <summary>Weapon this card belongs to (Pick, Jackhammer, Dynamite, Drill, Cutter, Hands), or null for gear.</summary>
        public ToolId? Tool { get; }

        /// <summary>Which characteristic of the weapon this card upgrades.</summary>
        public UpgradeStat Stat { get; }

        /// <summary>Short role line for the card (what the tool is good for).</summary>
        public string Role { get; }

        public string TabName
        {
            get
            {
                switch (Tab)
                {
                    case UpgradeTab.Tools: return "Инструменты";
                    case UpgradeTab.Mechanization: return "Снаряжение";
                    default: return "Удача";
                }
            }
        }
    }

    public sealed class SkillNodeDef
    {
        public SkillNodeDef(int index, int branch, bool isCrown, string name, string shortEffect, string description, string nextRank)
        {
            Index = index;
            Branch = branch;
            IsCrown = isCrown;
            Name = name;
            ShortEffect = shortEffect;
            Description = description;
            NextRank = nextRank;
        }

        public int Index { get; }
        public int Branch { get; }
        public bool IsCrown { get; }
        public int MaxRank => IsCrown ? 1 : 5;
        public string Name { get; }
        public string ShortEffect { get; }
        public string Description { get; }
        public string NextRank { get; }
    }

    /// <summary>
    /// «Сердце горы» progression: levels 1-20, skill points, 24 upgrade cards x 12 levels (288 purchases),
    /// 3 skill branches x (4 passives x 5 ranks + crown) and the additive basis-point bonuses they give.
    /// v2.31: weapon upgrades are split into separate cards per characteristic — power, radius and speed/cooldown.
    /// </summary>
    public sealed class PlayerProgression
    {
        public const int UpgradeCount = 24;
        public const int SkillBranchCount = 3;
        public const int NodesPerBranch = 4;
        public const int SkillsPerBranch = 5;
        public const int SkillCount = SkillBranchCount * SkillsPerBranch;
        // v2.31 card layout (24 cards):
        //   0 pick power, 1 pick radius, 2 pick speed,
        //   3 jackhammer power, 4 jackhammer radius, 5 jackhammer speed,
        //   6 dynamite power, 7 dynamite radius, 8 dynamite cooldown,
        //   9 drill power, 10 drill radius, 11 drill speed,
        //   12 cutter power, 13 cutter radius, 14 cutter speed,
        //   15 hands, 16 lamp, 17 boots, 18 crusher, 19 backpack, 20 jump, 21 run, 22 luck, 23 sense.
        public const int PickPowerUpgradeIndex = 0;
        public const int PickRadiusUpgradeIndex = 1;
        public const int PickSpeedUpgradeIndex = 2;
        public const int JackhammerPowerUpgradeIndex = 3;
        public const int JackhammerRadiusUpgradeIndex = 4;
        public const int JackhammerSpeedUpgradeIndex = 5;
        public const int DynamitePowerUpgradeIndex = 6;
        public const int DynamiteRadiusUpgradeIndex = 7;
        public const int DynamiteSpeedUpgradeIndex = 8;
        public const int DrillPowerUpgradeIndex = 9;
        public const int DrillRadiusUpgradeIndex = 10;
        public const int DrillSpeedUpgradeIndex = 11;
        public const int CutterPowerUpgradeIndex = 12;
        public const int CutterRadiusUpgradeIndex = 13;
        public const int CutterSpeedUpgradeIndex = 14;
        public const int HandsUpgradeIndex = 15;
        public const int LampUpgradeIndex = 16;
        public const int BootsUpgradeIndex = 17;
        public const int CrusherUpgradeIndex = 18;
        public const int BackpackUpgradeIndex = 19;
        public const int JumpUpgradeIndex = 20;
        public const int RunUpgradeIndex = 21;
        public const int LuckUpgradeIndex = 22;
        public const int SenseUpgradeIndex = 23;
        public const int DefaultUpgradeMaxLevel = 12;
        public const int BackpackMaxLevel = 12;
        public const int TotalUpgradePurchases = UpgradeCount * DefaultUpgradeMaxLevel;
        // v2.31: 6 skill points per level (19 levels = 114 points total). The whole skill tree costs exactly 114
        // points (12 passives x 9 + 3 crowns x 2), so every earned point can be spent and no free points are left over.
        public const int PointsPerLevel = 6;
        /// <summary>Point cost of an active crown skill (v2.31: 2 points so the whole tree consumes all 114 points).</summary>
        public const int CrownPointCost = 2;
        public const int MaxSkillPoints = 114;

        // Level 2..20 thresholds: ~70 000 XP at level 20 = ~7 kg of mined gold; full playthrough is 3-4 hours.
        private static readonly int[] DefaultThresholds =
        {
            100, 250, 500, 850, 1300, 1900, 2700, 3700, 5000, 6700, 8900, 11700, 15200, 19500, 25000, 32000, 41000, 53000, 70000
        };
        // Base prices of the 24 cards in MONEY coins. v2.31: every weapon has separate power / radius / speed cards;
        // dynamite is deliberately the most expensive path (1700 / 1500 / 1400 base), followed by cutter, drill, jackhammer
        // and the cheap pickaxe. The gear cards keep their v2.29 prices, the backpack grows x1.3 instead of x1.35.
        private static readonly int[] DefaultBasePrices =
        {
            24, 16, 18,             // pick: power, radius, speed
            360, 220, 240,          // jackhammer: power, radius, speed
            1700, 1500, 1400,       // dynamite: power, radius, cooldown (most expensive)
            500, 380, 450,          // drill: power, radius, speed
            800, 700, 900,          // cutter: power, radius, speed
            14, 33, 24, 60, 18, 27, 30, 33, 45 // hands, lamp, boots, crusher, backpack, jump, run, luck, sense
        };
        // The starting backpack is deliberately small. v2.29: 80 pieces + 30 per backpack card level (12 levels = 440).
        public const int BaseBackpackCapacity = 80;
        public const int BackpackCapacityPerLevel = 30;
        public const float DefaultPriceGrowth = 1.35f;
        // Backpack levels are slightly cheaper per step: x1.3 instead of x1.35.
        public const float BackpackPriceGrowth = 1.3f;
        public const float CrusherSpeedPerLevel = 0.25f;

        // Tool cards use the exact same icons as the HUD tool slots (card-icon--tool-* == icon-*.png),
        // so a tool looks the same in the hotbar and in the upgrade window.
        private static readonly UpgradeDef[] UpgradeCatalog =
        {
            new UpgradeDef(0, "pick_power", "Кирка · Сила", UpgradeTab.Tools, "card-icon--tool-pick", "Урон кирки: +10 % силы удара за уровень", ToolId.Pick, UpgradeStat.Power),
            new UpgradeDef(1, "pick_radius", "Кирка · Радиус", UpgradeTab.Tools, "card-icon--tool-pick", "Ширина захвата: +6 % радиуса за уровень", ToolId.Pick, UpgradeStat.Radius),
            new UpgradeDef(2, "pick_speed", "Кирка · Скорость", UpgradeTab.Tools, "card-icon--tool-pick", "Быстрее удары (+6 %) и перезарядка ПКМ (−0,25 с) за уровень", ToolId.Pick, UpgradeStat.Speed),
            new UpgradeDef(3, "jack_power", "Отбойник · Сила", UpgradeTab.Tools, "card-icon--tool-jack", "Твёрдая порода: +7 % силы за уровень", ToolId.Jackhammer, UpgradeStat.Power),
            new UpgradeDef(4, "jack_radius", "Отбойник · Радиус", UpgradeTab.Tools, "card-icon--tool-jack", "Ширина долбления: +5 % радиуса за уровень", ToolId.Jackhammer, UpgradeStat.Radius),
            new UpgradeDef(5, "jack_speed", "Отбойник · Скорость", UpgradeTab.Tools, "card-icon--tool-jack", "Частота ударов: +7 % скорости за уровень", ToolId.Jackhammer, UpgradeStat.Speed),
            new UpgradeDef(6, "dynamite_power", "Динамит · Сила", UpgradeTab.Tools, "card-icon--tool-dynamite", "Мощность взрыва: +6 % за уровень · самый дорогой путь", ToolId.Dynamite, UpgradeStat.Power),
            new UpgradeDef(7, "dynamite_radius", "Динамит · Радиус", UpgradeTab.Tools, "card-icon--tool-dynamite", "Радиус взрыва: +8 % за уровень", ToolId.Dynamite, UpgradeStat.Radius),
            new UpgradeDef(8, "dynamite_speed", "Динамит · Перезарядка", UpgradeTab.Tools, "card-icon--tool-dynamite", "Быстрее готовность: −6 % перезарядки за уровень", ToolId.Dynamite, UpgradeStat.Speed),
            new UpgradeDef(9, "drill_power", "Бур · Сила", UpgradeTab.Tools, "card-icon--tool-drill", "Жилы и кристаллы: +5 % силы за уровень", ToolId.Drill, UpgradeStat.Power),
            new UpgradeDef(10, "drill_radius", "Бур · Радиус", UpgradeTab.Tools, "card-icon--tool-drill", "Точность бурения: +5 % радиуса за уровень", ToolId.Drill, UpgradeStat.Radius),
            new UpgradeDef(11, "drill_speed", "Бур · Скорость", UpgradeTab.Tools, "card-icon--tool-drill", "Скорость бурения: +7 % за уровень", ToolId.Drill, UpgradeStat.Speed),
            new UpgradeDef(12, "cutter_power", "Резак · Сила", UpgradeTab.Tools, "card-icon--tool-cutter", "Гранит, базальт и Сердце: +6 % силы за уровень", ToolId.Cutter, UpgradeStat.Power),
            new UpgradeDef(13, "cutter_radius", "Резак · Радиус", UpgradeTab.Tools, "card-icon--tool-cutter", "Ширина резания: +6 % радиуса за уровень", ToolId.Cutter, UpgradeStat.Radius),
            new UpgradeDef(14, "cutter_speed", "Резак · Скорость", UpgradeTab.Tools, "card-icon--tool-cutter", "Скорость резания: +8 % за уровень", ToolId.Cutter, UpgradeStat.Speed),
            new UpgradeDef(15, "hands", "Ловкие руки", UpgradeTab.Tools, "card-icon--tool-hands", "Автоподбор самородков и находок; золото из них", ToolId.Hands),
            new UpgradeDef(16, "lamp", "Фонарь", UpgradeTab.Mechanization, "card-icon--miner", "Шире чутьё к жилам, больше золота из жил"),
            new UpgradeDef(17, "boots", "Крепкая обувь", UpgradeTab.Mechanization, "card-icon--beach", "Быстрее ходьба, легче тяжёлые инструменты"),
            new UpgradeDef(18, "crusher", "Дробилка", UpgradeTab.Mechanization, "card-icon--crusher", "Быстрее перерабатывает руду: чем больше загрузка, тем дольше ждать"),
            new UpgradeDef(19, "backpack", "Рюкзак", UpgradeTab.Mechanization, "card-icon--backpack", "Больше руды в рюкзаке — реже ходить к дробилке"),
            new UpgradeDef(20, "jump", "Прыжок", UpgradeTab.Mechanization, "card-icon--jump", "Выше прыжок: легче запрыгивать на уступы и выбираться из ям"),
            new UpgradeDef(21, "run", "Бег", UpgradeTab.Mechanization, "card-icon--run", "Быстрее бег: больше расстояния за то же время"),
            new UpgradeDef(22, "luck", "Старательская жилка", UpgradeTab.Washing, "card-icon--gold", "Больше золота из любой породы"),
            new UpgradeDef(23, "sense", "Золотое чутьё", UpgradeTab.Washing, "card-icon--stack", "Больше золота из самородков и кристаллов")
        };

        // Point cost to raise a passive skill from rank r to r+1: the higher the rank, the more points it takes.
        private static readonly int[] PassiveRankCosts = { 1, 1, 2, 2, 3 };

        private static readonly SkillNodeDef[] SkillCatalog =
        {
            // Branch 0: Руки (Q)
            new SkillNodeDef(0, 0, false, "Хват", "+12 % радиус и +8 % скорость подбора за ранг", "Радиус подбора самородков, кристаллов и находок +12 %, скорость подбора +8 % за ранг. На 5 рангах: +60 % к радиусу и +40 % к скорости.", "+12 % к радиусу и +8 % к скорости подбора"),
            new SkillNodeDef(1, 0, false, "Крепкий замах", "+8 % скорость и +6 % сила копания за ранг", "Скорость всех копающих инструментов +8 % и сила удара +6 % за ранг. На 5 рангах: +40 % к скорости и +30 % к силе.", "+8 % к скорости и +6 % к силе копания"),
            new SkillNodeDef(2, 0, false, "Бережная добыча", "+2 % к золоту из породы за ранг", "Золото из любой разбитой породы +2 % за ранг. На 5 рангах: +10 %.", "+2 % к золоту из породы"),
            new SkillNodeDef(3, 0, false, "Широкая жила", "+5 % к радиусу копания за ранг", "Радиус копания всех инструментов +5 % за ранг. На 5 рангах: +25 %.", "+5 % к радиусу копания"),
            new SkillNodeDef(4, 0, true, "Забойный азарт", "Q: 8 с всё на 30 % быстрее · КД 60 с", "Активный венец ветки «Руки»: нажмите Q — на 8 секунд все инструменты работают на 30 % быстрее. Перезарядка 60 с. Открывается, когда в ветке «Руки» набрано 4 ранга, и стоит 2 очка.", ""),
            // Branch 1: Чутьё (F)
            new SkillNodeDef(5, 1, false, "Блеск", "+20 % к радиусу чутья за ранг", "Радиус чутья к рудным жилам, кристаллам и находкам +20 % за ранг. На 5 рангах: +100 %.", "+20 % к радиусу чутья"),
            new SkillNodeDef(6, 1, false, "Богатая порода", "+20 % к шансу самородка из породы за ранг", "Шанс, что из разбитой породы выпадет самородок, +20 % за ранг. На 5 рангах: +100 %.", "+20 % к шансу самородка"),
            new SkillNodeDef(7, 1, false, "Старательская смекалка", "+10 % к опыту за ранг", "Получаемый опыт +10 % за ранг. На 5 рангах: +50 %.", "+10 % к опыту"),
            new SkillNodeDef(8, 1, false, "Фарт", "+8 % к золоту самородков и кристаллов за ранг", "Золото самородков и кристаллов +8 % за ранг. На 5 рангах: +40 %.", "+8 % к золоту самородков и кристаллов"),
            new SkillNodeDef(9, 1, true, "Золотой глаз", "F: 4 с чутьё на жилы и кристаллы · КД 25 с", "Активный венец ветки «Чутьё»: нажмите F — на 4 секунды чутьё покажет расстояние до ближайших золотых жил, кристаллов и находок. Перезарядка 25 с. Открывается, когда в ветке «Чутьё» набрано 4 ранга, и стоит 2 очка.", ""),
            // Branch 2: Сноровка (R)
            new SkillNodeDef(10, 2, false, "Лёгкий шаг", "+3 % к скорости ходьбы за ранг", "Скорость ходьбы +3 % за ранг. На 5 рангах: +15 %.", "+3 % к скорости ходьбы"),
            new SkillNodeDef(11, 2, false, "Быстрая рука", "+10 % к скорости подбора за ранг", "Скорость подбора самородков, кристаллов и находок +10 % за ранг. На 5 рангах: +50 %.", "+10 % к скорости подбора"),
            new SkillNodeDef(12, 2, false, "Выдержка", "+8 % к длительности венцов за ранг", "Длительность активных венцов Q/F/R +8 % за ранг. На 5 рангах: +40 %.", "+8 % к длительности венцов"),
            new SkillNodeDef(13, 2, false, "Кураж", "+2 % ко всему добытому золоту за ранг", "Всё добытое золото (из породы, самородков и кристаллов) +2 % за ранг. На 5 рангах: +10 %.", "+2 % ко всему добытому золоту"),
            new SkillNodeDef(14, 2, true, "Второе дыхание", "R: 8 с +35 % к бегу и инструментам · КД 45 с", "Активный венец ветки «Сноровка»: нажмите R — на 8 секунд скорость ходьбы и работа инструментов +35 %. Перезарядка 45 с. Открывается, когда в ветке «Сноровка» набрано 4 ранга, и стоит 2 очка.", "")
        };

        public static readonly string[] BranchNames = { "Руки", "Чутьё", "Сноровка" };
        public static readonly string[] BranchKeys = { "Q", "F", "R" };
        public static readonly string[] BranchIcons = { "gold-nuggets", "miner", "trench-spade" };

        private readonly BalanceConfig _balance;
        private readonly GoldLedger _ledger;
        private readonly int[] _thresholds;
        private readonly int[] _basePrices;
        private readonly int[] _upgradeLevels = new int[UpgradeCount];
        private readonly int[] _skillRanks = new int[SkillCount];
        private int _xp;
        private int _level = 1;
        private int _earnedPoints;
        private int _spentPoints;
        private int _goldXpApplied;
        private int _artifactMask;

        public PlayerProgression(BalanceConfig balance, GoldLedger ledger)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
            _ledger = ledger ?? throw new ArgumentNullException(nameof(ledger));
            _thresholds = balance.XpThresholds != null && balance.XpThresholds.Length > 0 ? balance.XpThresholds : DefaultThresholds;
            _basePrices = balance.UpgradeBasePrices != null && balance.UpgradeBasePrices.Length >= UpgradeCount ? balance.UpgradeBasePrices : DefaultBasePrices;
            RecalculateBonuses();
        }

        public event Action Changed;
        public event Action<int> LevelGained;
        public event Action<int> UpgradePurchased;
        public event Action<int> SkillChanged;

        public int Xp => _xp;
        public int Level => _level;
        public int MaxLevel => _thresholds.Length + 1;
        public bool IsMaxLevel => _level >= MaxLevel;
        public int EarnedPoints => _earnedPoints;
        public int SpentPoints => _spentPoints;
        public int FreePoints => _earnedPoints - _spentPoints;
        public int UpgradeMaxLevel => Math.Max(1, _balance.UpgradeMaxLevel);

        /// <summary>Card level cap: the «Рюкзак» card has 10 levels, every other card uses the balance cap (5).</summary>
        public int GetUpgradeMaxLevel(int index)
        {
            return index == BackpackUpgradeIndex ? Math.Max(BackpackMaxLevel, UpgradeMaxLevel) : UpgradeMaxLevel;
        }

        /// <summary>How many ore pieces the backpack holds right now (base 80 + 30 per «Рюкзак» card level, up to 380).</summary>
        public int BackpackCapacity => BaseBackpackCapacity + (_upgradeLevels[BackpackUpgradeIndex] * BackpackCapacityPerLevel);
        public int CrusherLevel => _upgradeLevels[CrusherUpgradeIndex];
        /// <summary>Crusher processing speed multiplier: +25 % per «Дробилка» card level.</summary>
        public float CrusherSpeedMultiplier => 1f + (CrusherLevel * CrusherSpeedPerLevel);
        public int ArtifactMask => _artifactMask;
        public int XpToNextLevel => IsMaxLevel ? 0 : _thresholds[_level - 1] - _xp;
        public int XpNextThreshold => IsMaxLevel ? _xp : _thresholds[_level - 1];

        // ------------------------------------------------------------------ Bonus outputs (basis points)

        public int PickupRadiusBp { get; private set; }
        public int PickupSpeedBp { get; private set; }
        public int RockGoldBp { get; private set; }
        public int VeinGoldBp { get; private set; }
        public int NuggetCrystalGoldBp { get; private set; }
        public int WalkSpeedBp { get; private set; }
        public int JumpHeightBp { get; private set; }
        public int RunSpeedBp { get; private set; }
        public int HeavyPenaltyReductionBp { get; private set; }
        public int DigRadiusBp { get; private set; }
        public int ToolSpeedSkillBp { get; private set; }
        public int ToolPowerSkillBp { get; private set; }
        public int XpBonusBp { get; private set; }
        public int SenseRadiusBp { get; private set; }
        public int NuggetChanceBonusBp { get; private set; }
        public int DynamitePowerBp { get; private set; }
        public int DynamiteRadiusBp { get; private set; }
        public int DynamiteCooldownReductionBp { get; private set; }
        public int PickPowerBp { get; private set; }
        public int PickRadiusBp { get; private set; }
        public int PickSpeedBp { get; private set; }
        public int JackhammerSpeedBp { get; private set; }
        public int JackhammerPowerBp { get; private set; }
        public int JackhammerRadiusBp { get; private set; }
        public int DrillSpeedBp { get; private set; }
        public int DrillPowerBp { get; private set; }
        public int DrillRadiusBp { get; private set; }
        public int CutterSpeedBp { get; private set; }
        public int CutterRadiusBp { get; private set; }
        public int CutterPowerBp { get; private set; }

        public float PickupRadiusMeters => _balance.NuggetPickupRadiusMeters * (1f + (PickupRadiusBp / 10000f));
        public float PickupSeconds => EconomyRules.CalculateDurationSeconds(_balance.NuggetPickupSeconds, PickupSpeedBp);

        /// <summary>Level of the «Ловкие руки» card (0 = magnet off).</summary>
        public int HandsAutoPickupLevel => _upgradeLevels[HandsUpgradeIndex];

        /// <summary>Base magnet radius of «Ловкие руки» at card level 1 (metres).</summary>
        public const float HandsAutoPickupBaseMeters = 2.2f;

        /// <summary>Extra magnet radius per «Ловкие руки» level above the first (metres).</summary>
        public const float HandsAutoPickupStepMeters = 0.4f;

        /// <summary>
        /// Magnet radius of «Ловкие руки»: 0 when the card is not bought; 2,2 m at level 1 plus 0,4 m per extra level
        /// (up to 3,8 m at level 5). Nuggets and findings inside it are collected automatically without aiming/LMB.
        /// </summary>
        public float HandsAutoPickupRadiusMeters => _upgradeLevels[HandsUpgradeIndex] <= 0
            ? 0f
            : HandsAutoPickupBaseMeters + ((_upgradeLevels[HandsUpgradeIndex] - 1) * HandsAutoPickupStepMeters);
        public float WalkSpeedMultiplier => 1f + (WalkSpeedBp / 10000f);
        public float JumpHeightMultiplier => 1f + (JumpHeightBp / 10000f);
        public float RunSpeedMultiplier => 1f + (RunSpeedBp / 10000f);
        public int HoldDurationBonusBp => _skillRanks[12] * 800;

        public int GetToolPowerBp(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return PickPowerBp + ToolPowerSkillBp;
                case ToolId.Jackhammer: return JackhammerPowerBp + ToolPowerSkillBp;
                case ToolId.Dynamite: return DynamitePowerBp + ToolPowerSkillBp;
                case ToolId.Drill: return DrillPowerBp + ToolPowerSkillBp;
                case ToolId.Cutter: return CutterPowerBp + ToolPowerSkillBp;
                default: return ToolPowerSkillBp;
            }
        }

        public int GetToolRadiusBp(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return PickRadiusBp + DigRadiusBp;
                case ToolId.Jackhammer: return JackhammerRadiusBp + DigRadiusBp;
                case ToolId.Drill: return DrillRadiusBp + DigRadiusBp;
                case ToolId.Cutter: return CutterRadiusBp + DigRadiusBp;
                default: return DigRadiusBp;
            }
        }

        public int GetToolSpeedBp(ToolId tool)
        {
            int speed = ToolSpeedSkillBp;
            switch (tool)
            {
                case ToolId.Pick: return speed + PickSpeedBp;
                case ToolId.Jackhammer: return speed + JackhammerSpeedBp;
                case ToolId.Drill: return speed + DrillSpeedBp;
                case ToolId.Cutter: return speed + CutterSpeedBp;
                default: return speed;
            }
        }

        /// <summary>Total upgrade levels of all cards that belong to the given weapon (used to unlock tools).</summary>
        public int GetToolLevelTotal(ToolId tool)
        {
            int sum = 0;
            for (int i = 0; i < UpgradeCount; i++)
            {
                UpgradeDef def = UpgradeCatalog[i];
                if (def.Tool.HasValue && def.Tool.Value == tool)
                {
                    sum += _upgradeLevels[i];
                }
            }

            return sum;
        }

        /// <summary>Current tool stats for the shop / almanac: power, radius (m), cycle time (s) and extra note.</summary>
        public string DescribeToolStats(ToolId tool, float toolSpeedBonusBp = 0f)
        {
            if (tool == ToolId.Hands)
            {
                int pickupTenths = (int)((PickupRadiusMeters * 10f) + 0.5f);
                float seconds = PickupSeconds;
                return $"Радиус подбора {pickupTenths / 10},{pickupTenths % 10} м · подбор {seconds.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} с · автоподбор: {(HandsAutoPickupLevel > 0 ? "вкл" : "выкл")}";
            }

            float power = ToolCatalog.BasePower(tool) * (1f + (GetToolPowerBp(tool) / 10000f));
            float radius = tool == ToolId.Dynamite
                ? ToolCatalog.BaseRadius(tool) * (1f + (DynamiteRadiusBp / 10000f))
                : ToolCatalog.BaseRadius(tool) * (1f + (GetToolRadiusBp(tool) / 10000f));
            string text = $"Сила {power.ToString("0.0#", CultureInfo.InvariantCulture).Replace('.', ',')} · Радиус {radius.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} м";
            if (tool == ToolId.Dynamite)
            {
                float cooldown = ToolCatalog.DynamiteBaseCooldownSeconds / (1f + ((DynamiteCooldownReductionBp + toolSpeedBonusBp) / 10000f));
                text += $" · Взрыв {cooldown.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',')} с";
                return text;
            }

            float cycle = GetToolSpeedBp(tool) >= 0
                ? EconomyRules.CalculateDurationSeconds(ToolCatalog.BaseCycleSeconds(tool), Math.Max(0, GetToolSpeedBp(tool) + (int)toolSpeedBonusBp))
                : ToolCatalog.BaseCycleSeconds(tool);
            text += $" · Удар {cycle.ToString("0.00", CultureInfo.InvariantCulture).Replace('.', ',')} с";
            if (tool == ToolId.Pick)
            {
                float cd = Math.Max(ToolCatalog.HeavyCooldownMinSeconds, ToolCatalog.HeavyCooldownBaseSeconds - (_upgradeLevels[PickSpeedUpgradeIndex] * ToolCatalog.HeavyCooldownPerPickLevel));
                text += $" · ПКМ {cd.ToString("0.0", CultureInfo.InvariantCulture).Replace('.', ',')} с";
            }

            return text;
        }

        /// <summary>Movement multiplier while a heavy tool is selected (boots upgrade softens the penalty).</summary>
        public float HeavyToolMultiplier(ToolId tool, float basePenalty)
        {
            if (basePenalty >= 1f)
            {
                return 1f;
            }

            float penalty = 1f - basePenalty;
            float reduction = Math.Max(0f, Math.Min(1f, 1f - (HeavyPenaltyReductionBp / 10000f)));
            penalty *= reduction;
            return 1f - penalty;
        }

        // ------------------------------------------------------------------ XP and levels

        public void AddXp(int amount)
        {
            if (amount <= 0 || _level >= MaxLevel)
            {
                return;
            }

            int bonusBp = XpBonusBp;
            int finalAmount = bonusBp > 0 ? (int)Math.Round(amount * (1.0 + (bonusBp / 10000.0)), MidpointRounding.AwayFromZero) : amount;
            int cap = _thresholds[_thresholds.Length - 1];
            _xp = Math.Min(cap, _xp + finalAmount);
            bool leveled = false;
            while (_level < MaxLevel && _xp >= _thresholds[_level - 1])
            {
                _level++;
                _earnedPoints += PointsPerLevel;
                leveled = true;
                LevelGained?.Invoke(_level);
            }

            if (leveled || amount > 0)
            {
                Changed?.Invoke();
            }
        }

        /// <summary>Gold XP: 1 XP per full gram of cumulative mined gold; fractional grams accumulate through totalGoldDg.</summary>
        public void AddGoldXp(long totalGoldDg)
        {
            if (totalGoldDg <= 0)
            {
                return;
            }

            long target = Math.Min(int.MaxValue, totalGoldDg / 10L);
            long delta = target - _goldXpApplied;
            if (delta <= 0)
            {
                return;
            }

            if (XpBonusBp > 0)
            {
                // Apply the XP bonus proportionally so that partial grams still accumulate correctly.
                _goldXpApplied = (int)Math.Min(int.MaxValue, target);
                AddXp((int)Math.Min(int.MaxValue, Math.Round(delta * (1.0 + (XpBonusBp / 10000.0)), MidpointRounding.AwayFromZero)));
                return;
            }

            _goldXpApplied += (int)Math.Min(int.MaxValue, delta);
            AddXp((int)Math.Min(int.MaxValue, delta));
        }

        // ------------------------------------------------------------------ Upgrades

        public static UpgradeDef GetUpgradeDef(int index)
        {
            return UpgradeCatalog[index];
        }

        public int GetUpgradeLevel(int index)
        {
            return _upgradeLevels[index];
        }

        public int TotalUpgradeLevels
        {
            get
            {
                int sum = 0;
                for (int i = 0; i < UpgradeCount; i++)
                {
                    sum += _upgradeLevels[i];
                }

                return sum;
            }
        }

        public int GetUpgradePrice(int index)
        {
            int level = _upgradeLevels[index];
            if (level >= GetUpgradeMaxLevel(index))
            {
                return -1;
            }

            double growth = index == BackpackUpgradeIndex ? BackpackPriceGrowth : _balance.UpgradePriceGrowth;
            double raw = _basePrices[index] * Math.Pow(growth, level);
            return Math.Max(1, (int)Math.Round(raw, MidpointRounding.AwayFromZero));
        }

        public bool TryBuyUpgrade(int index)
        {
            if (index < 0 || index >= UpgradeCount)
            {
                return false;
            }

            int price = GetUpgradePrice(index);
            if (price < 0 || !_ledger.TrySpendCoins(price))
            {
                return false;
            }

            _upgradeLevels[index]++;
            RecalculateBonuses();
            UpgradePurchased?.Invoke(index);
            Changed?.Invoke();
            return true;
        }

        private static string Num(float value, string format)
        {
            return value.ToString(format, CultureInfo.InvariantCulture).Replace('.', ',');
        }

        public string DescribeUpgradeEffect(int index, int level)
        {
            if (index < 0 || index >= UpgradeCount)
            {
                return string.Empty;
            }

            int next = level;
            switch (UpgradeCatalog[index].Id)
            {
                case "pick_power": return level <= 0 ? "базовая сила удара кирки" : $"+{10 * next} % к силе удара";
                case "pick_radius": return level <= 0 ? "базовый радиус кирки" : $"+{6 * next} % к радиусу";
                case "pick_speed": return level <= 0 ? "базовая скорость удара и перезарядка ПКМ" : $"+{6 * next} % к скорости удара, перезарядка ПКМ −{Num(ToolCatalog.HeavyCooldownPerPickLevel * next, "0.00")} с";
                case "jack_power": return level <= 0 ? "базовая сила отбойного молотка" : $"+{7 * next} % к силе удара";
                case "jack_radius": return level <= 0 ? "базовый радиус отбойного молотка" : $"+{5 * next} % к радиусу";
                case "jack_speed": return level <= 0 ? "базовая скорость отбойного молотка" : $"+{7 * next} % к скорости";
                case "dynamite_power": return level <= 0 ? "базовая мощность взрыва" : $"+{6 * next} % к силе взрыва";
                case "dynamite_radius": return level <= 0 ? "базовый радиус взрыва" : $"+{8 * next} % к радиусу взрыва";
                case "dynamite_speed": return level <= 0 ? "базовая перезарядка динамита" : $"−{6 * next} % к перезарядке взрыва";
                case "drill_power": return level <= 0 ? "базовая сила бура" : $"+{5 * next} % к силе";
                case "drill_radius": return level <= 0 ? "базовый радиус бура" : $"+{5 * next} % к радиусу";
                case "drill_speed": return level <= 0 ? "базовая скорость бура" : $"+{7 * next} % к скорости бурения";
                case "cutter_power": return level <= 0 ? "базовая сила резака" : $"+{6 * next} % к силе";
                case "cutter_radius": return level <= 0 ? "базовый радиус резака" : $"+{6 * next} % к радиусу";
                case "cutter_speed": return level <= 0 ? "базовая скорость резака" : $"+{8 * next} % к скорости";
                case "hands":
                    if (level <= 0)
                    {
                        return "автоподбор самородков и находок выключен";
                    }

                    float radiusMeters = HandsAutoPickupBaseMeters + ((next - 1) * HandsAutoPickupStepMeters);
                    int tenths = (int)((radiusMeters * 10f) + 0.5f);
                    return $"автоподбор в радиусе {tenths / 10},{tenths % 10} м · +{10 * next} % к золоту самородков и кристаллов";
                case "lamp": return level <= 0 ? "базовое чутьё к жилам и кристаллам" : $"+{10 * next} % к радиусу чутья, +{6 * next} % к золоту жил, кристаллов и Сердца";
                case "boots": return level <= 0 ? "обычная скорость ходьбы и полный вес инструментов" : $"+{6 * next} % к скорости ходьбы, −{Math.Min(100, 15 * next)} % к тяжести инструментов";
                case "crusher": return level <= 0 ? "обычная скорость переработки руды" : $"скорость дробилки +{25 * next} % (ур. {level} из {UpgradeMaxLevel})";
                case "backpack": return level <= 0 ? $"рюкзак на {BaseBackpackCapacity} кусков руды" : $"рюкзак на {BaseBackpackCapacity + (level * BackpackCapacityPerLevel)} кусков руды";
                case "jump": return level <= 0 ? "обычная высота прыжка" : $"+{8 * next} % к высоте прыжка";
                case "run": return level <= 0 ? "обычная скорость бега" : $"+{5 * next} % к скорости бега";
                case "luck": return level <= 0 ? "золото из породы без бонуса" : $"+{6 * next} % ко всему добытому золоту";
                default: return level <= 0 ? "золото самородков и кристаллов без бонуса" : $"+{10 * next} % к золоту самородков и кристаллов";
            }
        }

        public string DescribeUpgradeNext(int index, int level)
        {
            return DescribeUpgradeEffect(index, level + 1);
        }

        // ------------------------------------------------------------------ Skills

        public static SkillNodeDef GetSkillDef(int index)
        {
            return SkillCatalog[index];
        }

        public static int CrownRequirementForBranch(BalanceConfig balance)
        {
            return balance != null && balance.CrownBranchPoints > 0 ? balance.CrownBranchPoints : 4;
        }

        public int GetSkillRank(int index)
        {
            return _skillRanks[index];
        }

        public int BranchPoints(int branch)
        {
            int start = branch * SkillsPerBranch;
            int points = 0;
            for (int i = 0; i < SkillsPerBranch; i++)
            {
                points += _skillRanks[start + i];
            }

            return points;
        }

        public bool IsCrownAvailable(int index)
        {
            SkillNodeDef def = SkillCatalog[index];
            return def.IsCrown && _skillRanks[index] == 0 && BranchPoints(def.Branch) >= CrownRequirementForBranch(_balance);
        }

        public bool IsCrownLearned(int crownIndex)
        {
            return crownIndex >= 0 && crownIndex < SkillCount && GetSkillDef(crownIndex).IsCrown && _skillRanks[crownIndex] > 0;
        }

        /// <summary>Points needed for the next rank of the skill (0 when maxed). Passive skills cost 1,1,2,2,3 for ranks 1..5; a crown costs 1.</summary>
        public int GetNextSkillCost(int index)
        {
            if (index < 0 || index >= SkillCount)
            {
                return 0;
            }

            SkillNodeDef def = SkillCatalog[index];
            int rank = _skillRanks[index];
            if (rank >= def.MaxRank)
            {
                return 0;
            }

            return def.IsCrown ? CrownPointCost : PassiveRankCosts[rank];
        }

        /// <summary>Static cost of a passive rank (rank argument is the current rank: 0..4).</summary>
        public static int PassiveRankCost(int currentRank)
        {
            return currentRank >= 0 && currentRank < PassiveRankCosts.Length ? PassiveRankCosts[currentRank] : 0;
        }

        public bool CanInvestSkill(int index, out string reason)
        {
            reason = null;
            if (index < 0 || index >= SkillCount)
            {
                reason = "Неизвестный навык";
                return false;
            }

            SkillNodeDef def = SkillCatalog[index];
            if (_skillRanks[index] >= def.MaxRank)
            {
                reason = def.IsCrown ? "Венец уже открыт" : "Максимальный ранг";
                return false;
            }

            if (def.IsCrown && BranchPoints(def.Branch) < CrownRequirementForBranch(_balance))
            {
                reason = "Нужно 4 ранга в ветке";
                return false;
            }

            int cost = GetNextSkillCost(index);
            if (FreePoints < cost)
            {
                reason = cost > 1 ? $"Нужно {cost} очка" : "Нет свободных очков";
                return false;
            }

            return true;
        }

        public bool TryInvestSkill(int index)
        {
            if (!CanInvestSkill(index, out _))
            {
                return false;
            }

            int cost = GetNextSkillCost(index);
            _skillRanks[index]++;
            _spentPoints += cost;
            RecalculateBonuses();
            SkillChanged?.Invoke(index);
            Changed?.Invoke();
            return true;
        }

        public bool TryResetSkills()
        {
            if (_spentPoints <= 0)
            {
                return false;
            }

            for (int i = 0; i < SkillCount; i++)
            {
                _skillRanks[i] = 0;
            }

            _spentPoints = 0;
            RecalculateBonuses();
            SkillChanged?.Invoke(-1);
            Changed?.Invoke();
            return true;
        }

        public void GrantBonusPoint()
        {
            _earnedPoints++;
            Changed?.Invoke();
        }

        /// <summary>Applies the collected unique findings mask (8 artifact boosts, see ArtifactCatalog).</summary>
        public void SetArtifactMask(int mask)
        {
            if (_artifactMask == mask)
            {
                return;
            }

            _artifactMask = mask;
            RecalculateBonuses();
            Changed?.Invoke();
        }

        /// <summary>QA helper (-qaCrowns): opens every crown so the active skills can be tried without a long grind.</summary>
        public void QaUnlockCrowns()
        {
            int[] crownIndexes = { 4, 9, 14 };
            for (int c = 0; c < crownIndexes.Length; c++)
            {
                int crown = crownIndexes[c];
                int branchStart = crown - 4;
                while (BranchPoints(branchStart / SkillsPerBranch) < CrownRequirementForBranch(_balance))
                {
                    int best = branchStart;
                    for (int i = 0; i < 4; i++)
                    {
                        if (_skillRanks[branchStart + i] < _skillRanks[best])
                        {
                            best = branchStart + i;
                        }
                    }

                    _skillRanks[best]++;
                    _spentPoints += PassiveRankCosts[_skillRanks[best] - 1];
                }

                if (_skillRanks[crown] == 0)
                {
                    _skillRanks[crown] = 1;
                    _spentPoints += CrownPointCost;
                }
            }

            _earnedPoints = Math.Max(_earnedPoints, _spentPoints);
            RecalculateBonuses();
            Changed?.Invoke();
        }

        public int GoldXpApplied => _goldXpApplied;

        public int[] GetUpgradeLevelsSnapshot()
        {
            var copy = new int[UpgradeCount];
            Array.Copy(_upgradeLevels, copy, copy.Length);
            return copy;
        }

        public int[] GetSkillRanksSnapshot()
        {
            var copy = new int[SkillCount];
            Array.Copy(_skillRanks, copy, copy.Length);
            return copy;
        }

        public void RestoreState(int xp, int level, int earnedPoints, int spentPoints, int goldXpApplied, int[] upgradeLevels, int[] skillRanks)
        {
            _level = Math.Max(1, Math.Min(level, MaxLevel));
            int cap = _thresholds[_thresholds.Length - 1];
            _xp = Math.Max(0, Math.Min(xp, cap));
            _earnedPoints = Math.Max(0, earnedPoints);
            _goldXpApplied = Math.Max(0, goldXpApplied);
            for (int i = 0; i < UpgradeCount; i++)
            {
                int value = upgradeLevels != null && i < upgradeLevels.Length ? upgradeLevels[i] : 0;
                _upgradeLevels[i] = Math.Max(0, Math.Min(value, GetUpgradeMaxLevel(i)));
            }

            // v2.31: spent points are derived from the real rank prices (passives 1,1,2,2,3; crown 2), not from the
            // raw number of ranks. Counting ranks made loaded saves show dozens of unspendable "free" points.
            int spent = 0;
            for (int i = 0; i < SkillCount; i++)
            {
                int value = skillRanks != null && i < skillRanks.Length ? skillRanks[i] : 0;
                int rank = Math.Max(0, Math.Min(value, SkillCatalog[i].MaxRank));
                _skillRanks[i] = rank;
                if (SkillCatalog[i].IsCrown)
                {
                    spent += rank > 0 ? CrownPointCost : 0;
                }
                else
                {
                    for (int r = 0; r < rank; r++)
                    {
                        spent += PassiveRankCosts[r];
                    }
                }
            }

            _spentPoints = Math.Max(0, Math.Min(spent, _earnedPoints));
            RecalculateBonuses();
            Changed?.Invoke();
        }

        private void RecalculateBonuses()
        {
            int pickPower = _upgradeLevels[PickPowerUpgradeIndex];
            int pickRadius = _upgradeLevels[PickRadiusUpgradeIndex];
            int pickSpeed = _upgradeLevels[PickSpeedUpgradeIndex];
            int jackPower = _upgradeLevels[JackhammerPowerUpgradeIndex];
            int jackRadius = _upgradeLevels[JackhammerRadiusUpgradeIndex];
            int jackSpeed = _upgradeLevels[JackhammerSpeedUpgradeIndex];
            int dynamitePower = _upgradeLevels[DynamitePowerUpgradeIndex];
            int dynamiteRadius = _upgradeLevels[DynamiteRadiusUpgradeIndex];
            int dynamiteSpeed = _upgradeLevels[DynamiteSpeedUpgradeIndex];
            int drillPower = _upgradeLevels[DrillPowerUpgradeIndex];
            int drillRadius = _upgradeLevels[DrillRadiusUpgradeIndex];
            int drillSpeed = _upgradeLevels[DrillSpeedUpgradeIndex];
            int cutterPower = _upgradeLevels[CutterPowerUpgradeIndex];
            int cutterRadius = _upgradeLevels[CutterRadiusUpgradeIndex];
            int cutterSpeed = _upgradeLevels[CutterSpeedUpgradeIndex];
            int hands = _upgradeLevels[HandsUpgradeIndex];
            int lamp = _upgradeLevels[LampUpgradeIndex];
            int boots = _upgradeLevels[BootsUpgradeIndex];
            int jump = _upgradeLevels[JumpUpgradeIndex];
            int run = _upgradeLevels[RunUpgradeIndex];
            int luck = _upgradeLevels[LuckUpgradeIndex];
            int sense = _upgradeLevels[SenseUpgradeIndex];

            int grip = _skillRanks[0];
            int swing = _skillRanks[1];
            int careful = _skillRanks[2];
            int wide = _skillRanks[3];
            int shine = _skillRanks[5];
            int richRock = _skillRanks[6];
            int savvy = _skillRanks[7];
            int luckSkill = _skillRanks[8];
            int lightStep = _skillRanks[10];
            int fastHands = _skillRanks[11];
            int courage = _skillRanks[13];

            // «Ловкие руки» enables automatic magnet pickup (HandsAutoPickupRadiusMeters) and boosts nuggets & crystals.
            PickupRadiusBp = grip * 1200;
            PickupSpeedBp = (grip * 800) + (fastHands * 1000);
            DigRadiusBp = wide * 500;
            ToolSpeedSkillBp = swing * 800;
            ToolPowerSkillBp = swing * 600;
            RockGoldBp = (careful * 200) + (luck * 600) + (courage * 200);
            VeinGoldBp = lamp * 600;
            NuggetCrystalGoldBp = (sense * 1000) + (luckSkill * 800) + (courage * 200) + (hands * 1000);
            JumpHeightBp = jump * 800;
            RunSpeedBp = run * 500;
            WalkSpeedBp = (lightStep * 300) + (boots * 600) + (run * 500);
            HeavyPenaltyReductionBp = boots * 1500;
            XpBonusBp = savvy * 1000;
            SenseRadiusBp = (lamp * 1000) + (shine * 2000);
            NuggetChanceBonusBp = richRock * 2000;

            // v2.31: every weapon characteristic is a separate upgrade card.
            PickPowerBp = pickPower * 1000;
            PickRadiusBp = pickRadius * 600;
            PickSpeedBp = pickSpeed * 600;
            JackhammerPowerBp = jackPower * 700;
            JackhammerRadiusBp = jackRadius * 500;
            JackhammerSpeedBp = jackSpeed * 700;
            DynamitePowerBp = dynamitePower * 600;
            DynamiteRadiusBp = dynamiteRadius * 800;
            DynamiteCooldownReductionBp = dynamiteSpeed * 600;
            DrillPowerBp = drillPower * 500;
            DrillRadiusBp = drillRadius * 500;
            DrillSpeedBp = drillSpeed * 700;
            CutterPowerBp = cutterPower * 600;
            CutterRadiusBp = cutterRadius * 600;
            CutterSpeedBp = cutterSpeed * 800;

            // Unique findings (artifactCollected): each collected finding gives its own permanent passive boost.
            if ((_artifactMask & (1 << 0)) != 0) PickPowerBp += 800;          // Золотая кирка
            if ((_artifactMask & (1 << 1)) != 0) PickupRadiusBp += 1500;      // Компас старателя
            if ((_artifactMask & (1 << 2)) != 0) SenseRadiusBp += 1500;       // Фонарь-кристалл
            if ((_artifactMask & (1 << 3)) != 0) RockGoldBp += 600;           // Золотые весы
            if ((_artifactMask & (1 << 4)) != 0) WalkSpeedBp += 500;          // Подкова удачи
            if ((_artifactMask & (1 << 5)) != 0) JumpHeightBp += 800;         // Перо ветра
            if ((_artifactMask & (1 << 6)) != 0) ToolSpeedSkillBp += 600;     // Буровой талисман
            if ((_artifactMask & (1 << 7)) != 0) XpBonusBp += 1000;           // Слиток мудрости
        }
    }
}
