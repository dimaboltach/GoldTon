using System;
using GoldTon.Economy;

namespace GoldTon.Progression
{
    public enum UpgradeTab
    {
        Tools = 0,
        Mechanization = 1,
        Washing = 2
    }

    public sealed class UpgradeDef
    {
        public UpgradeDef(int index, string id, string name, UpgradeTab tab, string iconClass, string role = "")
        {
            Index = index;
            Id = id;
            Name = name;
            Tab = tab;
            IconClass = iconClass;
            Role = role;
        }

        public int Index { get; }
        public string Id { get; }
        public string Name { get; }
        public UpgradeTab Tab { get; }
        public string IconClass { get; }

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
        public int MaxRank => IsCrown ? 1 : 2;
        public string Name { get; }
        public string ShortEffect { get; }
        public string Description { get; }
        public string NextRank { get; }
    }

    /// <summary>
    /// «Сердце горы» progression: levels 1-20, skill points, 11 upgrade cards x 5 levels (55 purchases),
    /// 3 skill branches x (4 passives x 2 ranks + crown) and the additive basis-point bonuses they give.
    /// </summary>
    public sealed class PlayerProgression
    {
        public const int UpgradeCount = 11;
        public const int SkillBranchCount = 3;
        public const int NodesPerBranch = 4;
        public const int SkillsPerBranch = 5;
        public const int SkillCount = SkillBranchCount * SkillsPerBranch;
        public const int TotalUpgradePurchases = UpgradeCount * 5;

        // Level 2..20 thresholds: ~70 000 XP at level 20 = ~7 kg of mined gold; full playthrough is 3-4 hours.
        private static readonly int[] DefaultThresholds =
        {
            100, 250, 500, 850, 1300, 1900, 2700, 3700, 5000, 6700, 8900, 11700, 15200, 19500, 25000, 32000, 41000, 53000, 70000
        };
        // Base prices of the 11 cards [pick, shovel, jackhammer, dynamite, drill, cutter, hands, lamp, boots, luck, sense] (dg).
        // Tools after the pick are unlocked by buying their card (level 1). With price growth x2.0 per level the
        // whole set of 55 purchases costs 299 925 dg (~30 kg of gold); the big mountain (52 x 38 x 52 m) holds
        // ~312 kg, but its gold is spread through tens of thousands of voxels, so earning it takes hours of digging.
        private static readonly int[] DefaultBasePrices = { 240, 210, 840, 1200, 2100, 3600, 135, 330, 240, 330, 450 };
        public const float DefaultPriceGrowth = 2.0f;

        private static readonly UpgradeDef[] UpgradeCatalog =
        {
            new UpgradeDef(0, "pick", "Кирка", UpgradeTab.Tools, "card-icon--spade", "Универсальная: камень, порода, жилы"),
            new UpgradeDef(1, "shovel", "Лопата", UpgradeTab.Tools, "card-icon--bucket", "Рыхлое: почва, песчаник, глина"),
            new UpgradeDef(2, "jackhammer", "Отбойный молоток", UpgradeTab.Tools, "card-icon--mine", "Твёрдое: сланец, гранит, базальт"),
            new UpgradeDef(3, "dynamite", "Динамит", UpgradeTab.Tools, "card-icon--chest", "Взрыв: сразу большой объём породы"),
            new UpgradeDef(4, "drill", "Алмазный бур", UpgradeTab.Tools, "card-icon--stack", "Жилы и кристаллы: быстро и точно"),
            new UpgradeDef(5, "cutter", "Плазменный резак", UpgradeTab.Tools, "card-icon--gold", "Гранит, базальт и Сердце горы"),
            new UpgradeDef(6, "hands", "Руки", UpgradeTab.Tools, "card-icon--miner", "Подбор находок и самородков"),
            new UpgradeDef(7, "lamp", "Фонарь", UpgradeTab.Mechanization, "card-icon--coins", "Чутьё к жилам и кристаллам, +золото жил"),
            new UpgradeDef(8, "boots", "Крепкая обувь", UpgradeTab.Mechanization, "card-icon--beach", "Быстрее ходьба, легче тяжёлые инструменты"),
            new UpgradeDef(9, "luck", "Старательская жилка", UpgradeTab.Washing, "card-icon--gold", "+золото из любой породы"),
            new UpgradeDef(10, "sense", "Золотое чутьё", UpgradeTab.Washing, "card-icon--stack", "+золото самородков и кристаллов")
        };

        private static readonly SkillNodeDef[] SkillCatalog =
        {
            // Branch 0: Руки (Q)
            new SkillNodeDef(0, 0, false, "Хват", "+15 % к радиусу и +10 % к скорости подбора", "Радиус и скорость подбора самородков, кристаллов и находок: +15 % к радиусу и +10 % к скорости за ранг.", "+30 % к радиусу и +20 % к скорости подбора"),
            new SkillNodeDef(1, 0, false, "Крепкий замах", "+8 % к силе удара и скорости копания", "Сила удара и скорость всех копающих инструментов: +8 % за ранг.", "+16 % к силе удара и скорости копания"),
            new SkillNodeDef(2, 0, false, "Бережная добыча", "+4 % к золоту из породы", "Золото из любой разбитой породы: +4 % за ранг.", "+4 % к золоту из породы"),
            new SkillNodeDef(3, 0, false, "Широкая жила", "+10 % к радиусу копания", "Радиус копания всех инструментов: +10 % за ранг.", "+10 % к радиусу копания"),
            new SkillNodeDef(4, 0, true, "Забойный азарт", "Q: 8 с всё на 30 % быстрее; КД 60 с", "Q: 8 с все инструменты работают на 30 % быстрее; КД 60 с.", ""),
            // Branch 1: Чутьё (F)
            new SkillNodeDef(5, 1, false, "Блеск", "+30 % к радиусу и яркости чутья", "Радиус и яркость подсветки рудных жил, кристаллов и находок: +30 % за ранг.", "+30 % к радиусу и яркости чутья"),
            new SkillNodeDef(6, 1, false, "Богатая порода", "+25 % к шансу самородка из породы", "Шанс, что из разбитой породы выпадет самородок: +25 % за ранг.", "+25 % к шансу самородка"),
            new SkillNodeDef(7, 1, false, "Старательская смекалка", "+25 % к получаемому опыту", "Получаемый опыт: +25 % за ранг.", "+25 % к опыту"),
            new SkillNodeDef(8, 1, false, "Фарт", "+10 % к золоту самородков и кристаллов", "Золото самородков и кристаллов: +10 % за ранг.", "+10 % к золоту самородков и кристаллов"),
            new SkillNodeDef(9, 1, true, "Золотой глаз", "F: 4 с чутьё на жилы, кристаллы и находки; КД 25 с", "F: на 4 с обостряет чутьё — показывает направление и расстояние до ближайших жил, кристаллов и находок; КД 25 с.", ""),
            // Branch 2: Сноровка (R)
            new SkillNodeDef(10, 2, false, "Лёгкий шаг", "+8 % к скорости ходьбы", "Скорость ходьбы: +8 % за ранг.", "+8 % к скорости ходьбы"),
            new SkillNodeDef(11, 2, false, "Быстрая рука", "−15 % к задержке подбора и смены инструмента", "Скорость подбора самородков, кристаллов и находок: +15 % за ранг.", "+15 % к скорости подбора"),
            new SkillNodeDef(12, 2, false, "Выдержка", "+15 % к длительности венцов", "Длительность активных венцов: +15 % за ранг.", "+15 % к длительности венцов"),
            new SkillNodeDef(13, 2, false, "Кураж", "+5 % ко всему добытому золоту", "Всё добытое золото: +5 % за ранг.", "+5 % ко всему добытому золоту"),
            new SkillNodeDef(14, 2, true, "Второе дыхание", "R: 8 с +35 % к скорости и инструментам; КД 45 с", "R: 8 с +35 % к скорости передвижения и работе инструментов; КД 45 с.", "")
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
        public int XpToNextLevel => IsMaxLevel ? 0 : _thresholds[_level - 1] - _xp;
        public int XpNextThreshold => IsMaxLevel ? _xp : _thresholds[_level - 1];

        // ------------------------------------------------------------------ Bonus outputs (basis points)

        public int PickupRadiusBp { get; private set; }
        public int PickupSpeedBp { get; private set; }
        public int RockGoldBp { get; private set; }
        public int VeinGoldBp { get; private set; }
        public int NuggetCrystalGoldBp { get; private set; }
        public int WalkSpeedBp { get; private set; }
        public int HeavyPenaltyReductionBp { get; private set; }
        public int DigRadiusBp { get; private set; }
        public int ToolSpeedSkillBp { get; private set; }
        public int ToolPowerSkillBp { get; private set; }
        public int XpBonusBp { get; private set; }
        public int SenseRadiusBp { get; private set; }
        public int NuggetChanceBonusBp { get; private set; }
        public int DynamiteRadiusBp { get; private set; }
        public int DynamiteCooldownReductionBp { get; private set; }
        public int PickPowerBp { get; private set; }
        public int PickRadiusBp { get; private set; }
        public int ShovelSpeedBp { get; private set; }
        public int ShovelRadiusBp { get; private set; }
        public int JackhammerSpeedBp { get; private set; }
        public int JackhammerPowerBp { get; private set; }
        public int DrillSpeedBp { get; private set; }
        public int DrillPowerBp { get; private set; }
        public int CutterSpeedBp { get; private set; }
        public int CutterRadiusBp { get; private set; }

        public float PickupRadiusMeters => _balance.NuggetPickupRadiusMeters * (1f + (PickupRadiusBp / 10000f));
        public float PickupSeconds => EconomyRules.CalculateDurationSeconds(_balance.NuggetPickupSeconds, PickupSpeedBp);
        public float WalkSpeedMultiplier => 1f + (WalkSpeedBp / 10000f);
        public int HoldDurationBonusBp => _skillRanks[12] * Math.Max(0, _balance.HoldDurationBonusBpPerRank);

        public int GetToolPowerBp(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return PickPowerBp + ToolPowerSkillBp;
                case ToolId.Shovel: return ToolPowerSkillBp;
                case ToolId.Jackhammer: return JackhammerPowerBp + ToolPowerSkillBp;
                case ToolId.Drill: return DrillPowerBp + ToolPowerSkillBp;
                case ToolId.Cutter: return ToolPowerSkillBp;
                default: return ToolPowerSkillBp;
            }
        }

        public int GetToolRadiusBp(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Pick: return PickRadiusBp + DigRadiusBp;
                case ToolId.Shovel: return ShovelRadiusBp + DigRadiusBp;
                case ToolId.Jackhammer: return DigRadiusBp;
                case ToolId.Drill: return DigRadiusBp;
                case ToolId.Cutter: return CutterRadiusBp + DigRadiusBp;
                default: return DigRadiusBp;
            }
        }

        public int GetToolSpeedBp(ToolId tool)
        {
            int speed = ToolSpeedSkillBp;
            switch (tool)
            {
                case ToolId.Shovel: return speed + ShovelSpeedBp;
                case ToolId.Jackhammer: return speed + JackhammerSpeedBp;
                case ToolId.Drill: return speed + DrillSpeedBp;
                case ToolId.Cutter: return speed + CutterSpeedBp;
                default: return speed;
            }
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
                _earnedPoints++;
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
            if (level >= UpgradeMaxLevel)
            {
                return -1;
            }

            double raw = _basePrices[index] * Math.Pow(_balance.UpgradePriceGrowth, level);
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

        public string DescribeUpgradeEffect(int index, int level)
        {
            int next = level;
            switch (index)
            {
                case 0: return level <= 0 ? "базовая сила удара и радиус кирки" : $"+{10 * next} % к силе удара, +{6 * next} % к радиусу";
                case 1: return level <= 0 ? "базовая скорость и радиус лопаты" : $"+{8 * next} % к скорости копания, +{8 * next} % к радиусу";
                case 2: return level <= 0 ? "базовая скорость и сила отбойного молотка" : $"+{8 * next} % к скорости, +{8 * next} % к силе удара";
                case 3: return level <= 0 ? "базовый радиус взрыва и перезарядка" : $"+{10 * next} % к радиусу взрыва, −{8 * next} % к перезарядке";
                case 4: return level <= 0 ? "базовая скорость и сила бура" : $"+{8 * next} % к скорости бурения, +{6 * next} % к силе";
                case 5: return level <= 0 ? "базовая скорость и радиус резака" : $"+{8 * next} % к скорости, +{6 * next} % к радиусу";
                case 6: return level <= 0 ? "базовый радиус и скорость подбора" : $"+{10 * next} % к радиусу, +{8 * next} % к скорости подбора";
                case 7: return level <= 0 ? "базовое чутьё к жилам и кристаллам" : $"+{10 * next} % к радиусу чутья, +{6 * next} % к золоту жил, кристаллов и Сердца";
                case 8: return level <= 0 ? "обычная скорость ходьбы и полный вес инструментов" : $"+{6 * next} % к скорости ходьбы, −{Math.Min(100, 15 * next)} % к тяжести инструментов";
                case 9: return level <= 0 ? "золото из породы без бонуса" : $"+{6 * next} % ко всему добытому золоту";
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
                reason = "Нужно 4 очка в ветке";
                return false;
            }

            if (FreePoints <= 0)
            {
                reason = "Нет свободных очков";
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

            _skillRanks[index]++;
            _spentPoints++;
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
                _upgradeLevels[i] = Math.Max(0, Math.Min(value, UpgradeMaxLevel));
            }

            int spent = 0;
            for (int i = 0; i < SkillCount; i++)
            {
                int value = skillRanks != null && i < skillRanks.Length ? skillRanks[i] : 0;
                _skillRanks[i] = Math.Max(0, Math.Min(value, SkillCatalog[i].MaxRank));
                spent += _skillRanks[i];
            }

            _spentPoints = Math.Max(0, Math.Min(spent, _earnedPoints));
            RecalculateBonuses();
            Changed?.Invoke();
        }

        private void RecalculateBonuses()
        {
            int pick = _upgradeLevels[0];
            int shovel = _upgradeLevels[1];
            int jack = _upgradeLevels[2];
            int dynamite = _upgradeLevels[3];
            int drill = _upgradeLevels[4];
            int cutter = _upgradeLevels[5];
            int hands = _upgradeLevels[6];
            int lamp = _upgradeLevels[7];
            int boots = _upgradeLevels[8];
            int luck = _upgradeLevels[9];
            int sense = _upgradeLevels[10];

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

            PickupRadiusBp = (hands * 1000) + (grip * 1500);
            PickupSpeedBp = (hands * 800) + (grip * 1000) + (fastHands * 1500);
            DigRadiusBp = wide * 1000;
            ToolSpeedSkillBp = swing * 800;
            ToolPowerSkillBp = swing * 600;
            RockGoldBp = (careful * 400) + (luck * 600) + (courage * 500);
            VeinGoldBp = lamp * 600;
            NuggetCrystalGoldBp = (sense * 1000) + (luckSkill * 1000) + (courage * 500);
            WalkSpeedBp = (lightStep * 800) + (boots * 600);
            HeavyPenaltyReductionBp = boots * 1500;
            XpBonusBp = savvy * 2500;
            SenseRadiusBp = (lamp * 1000) + (shine * 3000);
            NuggetChanceBonusBp = richRock * 2500;
            DynamiteRadiusBp = dynamite * 1000;
            DynamiteCooldownReductionBp = dynamite * 800;
            PickPowerBp = pick * 1000;
            PickRadiusBp = pick * 600;
            ShovelSpeedBp = shovel * 800;
            ShovelRadiusBp = shovel * 800;
            JackhammerSpeedBp = jack * 800;
            JackhammerPowerBp = jack * 800;
            DrillSpeedBp = drill * 800;
            DrillPowerBp = drill * 600;
            CutterSpeedBp = cutter * 800;
            CutterRadiusBp = cutter * 600;
        }
    }
}
