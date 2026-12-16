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
        public UpgradeDef(int index, string id, string name, UpgradeTab tab, string iconKey)
        {
            Index = index;
            Id = id;
            Name = name;
            Tab = tab;
            IconKey = iconKey;
        }

        public int Index { get; }

        public string Id { get; }

        public string Name { get; }

        public UpgradeTab Tab { get; }

        public string IconKey { get; }

        public string TabName
        {
            get
            {
                switch (Tab)
                {
                    case UpgradeTab.Tools: return "Инструменты";
                    case UpgradeTab.Mechanization: return "Механизация";
                    default: return "Промывка";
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
    /// Stage 3.1 progression: XP and levels (1-6), skill points, 5 upgrade cards x 5 levels,
    /// 3 skill branches x (4 passives x 2 ranks + crown), and the additive bonuses they give to gameplay.
    /// All numbers come from BalanceConfig; bonuses are integer basis points (1 % = 100 bp).
    /// </summary>
    public sealed class PlayerProgression
    {
        public const int UpgradeCount = 5;
        public const int SkillBranchCount = 3;
        public const int NodesPerBranch = 4;
        public const int SkillsPerBranch = 5;
        public const int SkillCount = SkillBranchCount * SkillsPerBranch;
        public const int CrownSpendCost = 1;

        private static readonly int[] DefaultThresholds =
        {
            50, 150, 350, 700, 1100, 1700, 2600, 3900, 5800, 8500, 12400, 18000, 26000, 37500, 54000, 77000, 109000, 154000, 217000
        };
        private static readonly int[] DefaultBasePrices = { 80, 120, 140, 180, 160 };

        private static readonly UpgradeDef[] UpgradeCatalog =
        {
            new UpgradeDef(0, "hands", "Руки", UpgradeTab.Tools, "gold-nuggets"),
            new UpgradeDef(1, "pan", "Лоток", UpgradeTab.Tools, "empty-wood-bucket"),
            new UpgradeDef(2, "shovel", "Лопата", UpgradeTab.Tools, "trench-spade"),
            new UpgradeDef(3, "sluice", "Желоб", UpgradeTab.Mechanization, "gold-mine"),
            new UpgradeDef(4, "catcher", "Уловитель", UpgradeTab.Washing, "gold-stack")
        };

        private static readonly SkillNodeDef[] SkillCatalog =
        {
            // Branch 0: Руки (Q)
            new SkillNodeDef(0, 0, false, "Хват", "+15 % к радиусу и +10 % к скорости подбора", "Радиус и скорость подбора самородков и рыбки: +15 % к радиусу и +10 % к скорости за ранг.", "+30 % к радиусу и +20 % к скорости подбора"),
            new SkillNodeDef(1, 0, false, "Вихрь", "+8 % к скорости промывки лотком и копания", "Скорость промывки лотком и копания лопатой: +8 % за ранг.", "+16 % к скорости промывки и копания"),
            new SkillNodeDef(2, 0, false, "Чистюля", "+4 % к извлечению мелкого золота", "Извлечение мелкого золота (лоток и желоб): +4 % за ранг.", "+4 % к извлечению мелкого золота"),
            new SkillNodeDef(3, 0, false, "Набитая рука", "+10 % к объёму порции и загрузки", "Объём порции лотка и загрузки лопаты (и золото в них): +10 % за ранг.", "+10 % к объёму порции и загрузки"),
            new SkillNodeDef(4, 0, true, "Забойный азарт", "Q: 8 с всё на 30 % быстрее; КД 60 с", "Q: 8 с все действия инструментами и промывка в лотке/желобе на 30 % быстрее; КД 60 с.", ""),
            // Branch 1: Чутьё (F)
            new SkillNodeDef(5, 1, false, "Блеск", "+30 % к дальности и яркости искр", "Дальность и яркость искр и бликов самородков: +30 % за ранг.", "+30 % к дальности и яркости искр"),
            new SkillNodeDef(6, 1, false, "Шлих", "+25 % к шансу мелкого самородка", "Шанс мелкого самородка в порции лотка: +25 % за ранг; подсказка богатства в шлихе заметнее.", "+25 % к шансу мелкого самородка"),
            new SkillNodeDef(7, 1, false, "Рыбак", "+25 % к шансу и награде рыбки", "Шанс появления рыбки и её награда: +25 % за ранг.", "+25 % к шансу появления и награде"),
            new SkillNodeDef(8, 1, false, "Фарт", "+10 % к золоту самородков и гнёзд", "Золото самородков и богатых гнёзд: +10 % за ранг.", "+10 % к золоту самородков и гнёзд"),
            new SkillNodeDef(9, 1, true, "Золотой глаз", "F: 4 с подсветка богатых ячеек; КД 25 с", "F: на 4 с подсвечивает богатые ячейки и самородки сквозь породу в радиусе 8 м; КД 25 с.", ""),
            // Branch 2: Сноровка (R)
            new SkillNodeDef(10, 2, false, "Лёгкий шаг", "+8 % к скорости ходьбы", "Скорость ходьбы: +8 % за ранг; на 20 % меньше замедление в воде.", "+8 % к скорости ходьбы"),
            new SkillNodeDef(11, 2, false, "Быстрая рука", "−15 % к задержке переключения и E", "Задержка переключения инструментов и длительность E/установки: −15 % за ранг.", "−15 % к задержке переключения и E"),
            new SkillNodeDef(12, 2, false, "Выдержка", "+15 % к длительности лихорадки и навыков", "Длительность «лихорадки» и активных навыков: +15 % за ранг.", "+15 % к длительности лихорадки и навыков"),
            new SkillNodeDef(13, 2, false, "Кураж", "+5 % ко всему намытому золоту", "Всё намытое золото: +5 % за ранг.", "+5 % ко всему намытому золоту"),
            new SkillNodeDef(14, 2, true, "Второе дыхание", "R: 8 с +35 % к скорости и действиям; КД 45 с", "R: 8 с +35 % к скорости передвижения и действиям инструментами; вода не замедляет; переключение и E мгновенно; КД 45 с.", "")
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

        public int XpIntoLevel => _level <= 1 ? _xp : _xp - _thresholds[_level - 2];

        public int XpForLevelSpan
        {
            get
            {
                if (_level >= MaxLevel)
                {
                    return 1;
                }

                int previous = _level <= 1 ? 0 : _thresholds[_level - 2];
                return _thresholds[_level - 1] - previous;
            }
        }

        public int XpToNextLevel => IsMaxLevel ? 0 : _thresholds[_level - 1] - _xp;

        /// <summary>
        /// Cumulative XP needed for the next level (matches the HUD format "Ур. 3 · 260 / 350 XP");
        /// at max level equals the accumulated XP.
        /// </summary>
        public int XpNextThreshold => IsMaxLevel ? _xp : _thresholds[_level - 1];

        // ------------------------------------------------------------------ Bonus outputs (basis points)

        public int PanSpeedBp { get; private set; }

        public int ShovelSpeedBp { get; private set; }

        public int SluiceSpeedBp { get; private set; }

        public int PickupSpeedBp { get; private set; }

        public int PickupRadiusBp { get; private set; }

        public int WalkSpeedBp { get; private set; }

        public int PanGoldBp { get; private set; }

        public int ShovelGoldBp { get; private set; }

        public int SluiceGoldBp { get; private set; }

        public int NuggetGoldBp { get; private set; }

        public int SluiceCapacity { get; private set; }

        public float PanWashSeconds => EconomyRules.CalculateDurationSeconds(_balance.PanWashSeconds, PanSpeedBp);

        public float ShovelDigSeconds => EconomyRules.CalculateDurationSeconds(_balance.ShovelDigSeconds, ShovelSpeedBp);

        public float SluiceWashSeconds => EconomyRules.CalculateDurationSeconds(_balance.SluiceWashSeconds, SluiceSpeedBp);

        public float PickupRadiusMeters => _balance.NuggetPickupRadiusMeters * (1f + (PickupRadiusBp / 10000f));

        public float PickupSeconds => EconomyRules.CalculateDurationSeconds(_balance.NuggetPickupSeconds, PickupSpeedBp);

        public float WalkSpeedMultiplier => 1f + (WalkSpeedBp / 10000f);

        public long CreditedPanGold(long baseDg)
        {
            return EconomyRules.CalculateCreditedDg(baseDg, PanGoldBp, false);
        }

        public long CreditedShovelGold(long baseDg)
        {
            // Shovel bonus + sluice bonus apply together when a load goes into the sluice.
            return EconomyRules.CalculateCreditedDg(baseDg, ShovelGoldBp + SluiceGoldBp, false);
        }

        public long CreditedNuggetGold(long baseDg)
        {
            return EconomyRules.CalculateCreditedDg(baseDg, NuggetGoldBp, false);
        }

        // ------------------------------------------------------------------ XP and levels

        public void AddXp(int amount)
        {
            if (amount <= 0 || _level >= MaxLevel)
            {
                return;
            }

            int cap = _thresholds[_thresholds.Length - 1];
            _xp = Math.Min(cap, _xp + amount);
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

        /// <summary>
        /// Gold XP: 1 XP per full gram of cumulative mined gold; fractional grams accumulate through totalGoldDg.
        /// </summary>
        public void AddGoldXp(long totalGoldDg)
        {
            if (totalGoldDg <= 0)
            {
                return;
            }

            long target = Math.Min(int.MaxValue, totalGoldDg / 10L);
            int delta = (int)Math.Min(int.MaxValue, target - _goldXpApplied);
            if (delta <= 0)
            {
                return;
            }

            _goldXpApplied += delta;
            AddXp(delta);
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

        /// <summary>
        /// Price of the next level (level is the current level, 0-based), or -1 when maxed out.
        /// </summary>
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
            switch (index)
            {
                case 0:
                    return level <= 0
                        ? "базовый радиус и скорость подбора самородков"
                        : $"+{10 * level} % к радиусу и +{8 * level} % к скорости подбора самородков и рыбки";
                case 1:
                    return level <= 0
                        ? "базовая скорость промывки 7 с, извлечение без бонуса"
                        : $"+{8 * level} % к скорости промывки, +{level} % к извлечению";
                case 2:
                    return level <= 0
                        ? "копок 1,2 с, золото за загрузку без бонуса"
                        : $"+{8 * level} % к скорости копания, +{6 * level} % к золоту за загрузку";
                case 3:
                    return level <= 0
                        ? "5 загрузок, 12 с на загрузку, скорость без бонуса"
                        : $"+{6 * level} % к скорости промывки, ёмкость {SluiceCapacityForLevel(level)} загрузок";
                default:
                    return level <= 0
                        ? "извлечение лотка и желоба без бонуса"
                        : $"+{level} % к извлечению лотка, +{FormatHalf(level * 15)} % к извлечению желоба";
            }
        }

        public string DescribeUpgradeNext(int index, int level)
        {
            int next = level + 1;
            switch (index)
            {
                case 0: return $"+{10 * next} % к радиусу, +{8 * next} % к скорости подбора";
                case 1: return $"+{8 * next} % к скорости промывки, +{next} % к извлечению";
                case 2: return $"+{8 * next} % к скорости копания, +{6 * next} % к золоту за загрузку";
                case 3:
                    int from = SluiceCapacityForLevel(level);
                    int to = SluiceCapacityForLevel(next);
                    return to > from
                        ? $"+{6 * next} % к скорости промывки и +1 загрузка (до {to})"
                        : $"+{6 * next} % к скорости промывки";
                default:
                    return $"+{next} % к извлечению лотка, +{FormatHalf(next * 15)} % к извлечению желоба";
            }
        }

        private int SluiceCapacityForLevel(int level)
        {
            int capacity = Math.Max(1, _balance.SluiceCapacityLoads);
            for (int l = 1; l <= level; l++)
            {
                if (l == 1 || l == 3 || l == 5)
                {
                    capacity++;
                }
            }

            return capacity;
        }

        private static string FormatHalf(int tenths)
        {
            return (tenths / 10) + "," + (tenths % 10);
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
            return def.IsCrown
                && _skillRanks[index] == 0
                && BranchPoints(def.Branch) >= CrownRequirementForBranch(_balance);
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

        /// <summary>
        /// Grants one skill point for closing the Verkhovye (GDD 9.1: +1 point on top of the 5 level points).
        /// </summary>
        public void GrantBonusPoint()
        {
            _earnedPoints++;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ Additional derived outputs

        public int HoldDurationBonusBp => _skillRanks[12] * Math.Max(0, _balance.HoldDurationBonusBpPerRank);

        public int LuckGoldBp => _skillRanks[8] * 1000;

        public int PanMiniNuggetChanceBonusBp => _skillRanks[6] * 2500;

        public int FisherXpBonusBp => _skillRanks[7] * 2500;

        public int FisherDelayReductionBp => _skillRanks[7] * 2500;

        public int WaterSlowdownReductionBp => _skillRanks[10] * 2000;

        public bool IsCrownLearned(int crownIndex)
        {
            return crownIndex >= 0 && crownIndex < SkillCount && GetSkillDef(crownIndex).IsCrown && _skillRanks[crownIndex] > 0;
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

        /// <summary>Restores a saved progression state; out-of-range values are clamped and unknown entries skipped.</summary>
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

        // ------------------------------------------------------------------ Bonuses

        private void RecalculateBonuses()
        {
            int hands = _upgradeLevels[0];
            int pan = _upgradeLevels[1];
            int shovel = _upgradeLevels[2];
            int sluice = _upgradeLevels[3];
            int catcher = _upgradeLevels[4];

            int grip = _skillRanks[0];
            int whirl = _skillRanks[1];
            int cleaner = _skillRanks[2];
            int fullHand = _skillRanks[3];
            int luck = _skillRanks[8];
            int lightStep = _skillRanks[10];
            int courage = _skillRanks[13];

            PanSpeedBp = (pan * 800) + (whirl * 800);
            ShovelSpeedBp = (shovel * 800) + (whirl * 800);
            SluiceSpeedBp = sluice * 600;
            PickupSpeedBp = (hands * 800) + (grip * 1000);
            PickupRadiusBp = (hands * 1000) + (grip * 1500);
            WalkSpeedBp = lightStep * 800;

            PanGoldBp = (pan * 100) + (cleaner * 400) + (fullHand * 1000) + (catcher * 100) + (courage * 500);
            ShovelGoldBp = (shovel * 600) + (fullHand * 1000) + (courage * 500);
            SluiceGoldBp = (cleaner * 400) + (catcher * 150) + (courage * 500);
            NuggetGoldBp = (luck * 1000) + (courage * 500);
            SluiceCapacity = SluiceCapacityForLevel(sluice);
        }
    }
}
