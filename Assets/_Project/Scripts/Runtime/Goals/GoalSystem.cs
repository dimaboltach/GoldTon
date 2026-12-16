using System;
using GoldTon.Economy;

namespace GoldTon.Goals
{
    /// <summary>
    /// Presentation snapshot of the current goal for the top-left HUD block.
    /// </summary>
    public readonly struct GoalView
    {
        public GoalView(int number, int total, string title, float progress, string progressText, bool allDone)
        {
            Number = number;
            Total = total;
            Title = title;
            Progress = progress;
            ProgressText = progressText;
            AllDone = allDone;
        }

        public int Number { get; }

        public int Total { get; }

        public string Title { get; }

        public float Progress { get; }

        public string ProgressText { get; }

        public bool AllDone { get; }
    }

    /// <summary>
    /// Chain of the seven MVP goals (GDD 11.3). Goals are strictly ordered, but every condition is
    /// re-evaluated retroactively: progress made before a goal becomes active still counts.
    /// </summary>
    public sealed class GoalSystem
    {
        // 7 goals of the Verkhovye (demo, GDD 11.3) + 3 Act 2 "Porog" goals of the full version:
        // soften the first hard stratum, dig down to the bottom of the Gold Mountain, reach 20 kg.
        public const int GoalCount = 10;

        private const int GoalFirstNuggets = 0;
        private const int GoalPanGold = 1;
        private const int GoalSluice = 2;
        private const int GoalFirstUpgrade = 3;
        private const int GoalRichPocket = 4;
        private const int GoalFirstSkill = 5;
        private const int GoalOneKilogram = 6;
        private const int GoalSoften = 7;
        private const int GoalMountainBottom = 8;
        private const int GoalPorogGold = 9;

        private static readonly string[] Titles =
        {
            "Первые крупинки",
            "Промыть по-настоящему",
            "Свой желоб",
            "Первое улучшение",
            "Богатое гнездо",
            "Первое очко",
            "Тонна? Пока килограмм",
            "Твёрдый пласт",
            "Дно горы",
            "Тонна? Пока 20 кг"
        };

        private readonly BalanceConfig _balance;
        private readonly bool[] _completed = new bool[GoalCount];
        private int _activeIndex;
        private int _nuggetsCollected;
        private long _panGoldDg;
        private int _washedLoads;
        private bool _sluiceInstalled;
        private int _purchases;
        private bool _richTaken;
        private int _skillPointsSpent;
        private long _totalGoldDg;
        private bool _softenRegistered;
        private int _deepestDepthLayers;

        public GoalSystem(BalanceConfig balance)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public event Action<int> GoalCompleted;

        public event Action ProgressChanged;

        public int ActiveIndex => _activeIndex;

        public bool AllDone => _activeIndex >= GoalCount;

        public int CompletedCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < GoalCount; i++)
                {
                    if (_completed[i])
                    {
                        count++;
                    }
                }

                return count;
            }
        }

        public bool IsCompleted(int index)
        {
            return index >= 0 && index < GoalCount && _completed[index];
        }

        public long PanGoldDg => _panGoldDg;

        public int WashedLoads => _washedLoads;

        public int NuggetsCollected => _nuggetsCollected;

        public bool SluiceInstalled => _sluiceInstalled;

        public bool RichTaken => _richTaken;

        public int Purchases => _purchases;

        public int SkillPointsSpent => _skillPointsSpent;

        public long TotalGoldDg => _totalGoldDg;

        public bool[] GetCompletedSnapshot()
        {
            var copy = new bool[GoalCount];
            Array.Copy(_completed, copy, copy.Length);
            return copy;
        }

        /// <summary>Restores the whole goal chain from a save without raising events.</summary>
        public void RestoreState(
            int activeIndex,
            bool[] completed,
            long panGoldDg,
            int washedLoads,
            int nuggetsCollected,
            bool sluiceInstalled,
            bool richTaken,
            int purchases,
            int skillPointsSpent,
            long totalGoldDg,
            bool softenRegistered = false,
            int deepestDepthLayers = 0)
        {
            _activeIndex = Math.Max(0, Math.Min(activeIndex, GoalCount));
            for (int i = 0; i < GoalCount; i++)
            {
                _completed[i] = completed != null && i < completed.Length && completed[i];
            }

            _panGoldDg = Math.Max(0L, panGoldDg);
            _washedLoads = Math.Max(0, washedLoads);
            _nuggetsCollected = Math.Max(0, nuggetsCollected);
            _sluiceInstalled = sluiceInstalled;
            _richTaken = richTaken;
            _purchases = Math.Max(0, purchases);
            _skillPointsSpent = Math.Max(0, skillPointsSpent);
            _totalGoldDg = Math.Max(0L, totalGoldDg);
            _softenRegistered = softenRegistered;
            _deepestDepthLayers = Math.Max(0, deepestDepthLayers);
        }

        public static string GetTitle(int index)
        {
            return Titles[index];
        }

        public void RegisterNugget()
        {
            _nuggetsCollected++;
            Update();
        }

        public void RegisterPanGold(long creditedDg)
        {
            if (creditedDg <= 0)
            {
                return;
            }

            _panGoldDg += creditedDg;
            Update();
        }

        public void RegisterSluiceInstalled()
        {
            _sluiceInstalled = true;
            Update();
        }

        public void RegisterWashedLoads(int totalWashedLoads)
        {
            if (totalWashedLoads <= _washedLoads)
            {
                return;
            }

            _washedLoads = totalWashedLoads;
            Update();
        }

        public void RegisterPurchase()
        {
            _purchases++;
            Update();
        }

        public void RegisterRichTaken()
        {
            if (_richTaken)
            {
                return;
            }

            _richTaken = true;
            Update();
        }

        public bool FishCaught { get; private set; }

        public void RegisterFishCaught()
        {
            FishCaught = true;
        }

        public bool SoftenRegistered => _softenRegistered;

        /// <summary>Act 2 goal: the player softened at least one hard rock cell.</summary>
        public void RegisterSoften()
        {
            if (_softenRegistered)
            {
                return;
            }

            _softenRegistered = true;
            Update();
        }

        public int DeepestDepthLayers => _deepestDepthLayers;

        /// <summary>Silent restore of the depth progress from a grid snapshot (no events, no goal evaluation).</summary>
        public void RestoreDepthLayers(int deepestLayers)
        {
            _deepestDepthLayers = Math.Max(0, deepestLayers);
        }

        /// <summary>Act 2 goal: deepest stratum taken from the Gold Mountain (in layers, 0 = nothing yet).</summary>
        public void RegisterDepthLayers(int deepestLayers)
        {
            int clamped = Math.Max(0, deepestLayers);
            if (clamped <= _deepestDepthLayers)
            {
                return;
            }

            _deepestDepthLayers = clamped;
            Update();
        }

        public void RestoreFishCaught(bool caught)
        {
            FishCaught = caught;
        }

        public void RegisterSkillPointsSpent(int totalSpent)
        {
            if (totalSpent == _skillPointsSpent)
            {
                return;
            }

            _skillPointsSpent = totalSpent;
            Update();
        }

        public void RegisterTotalGold(long totalDg)
        {
            if (totalDg == _totalGoldDg)
            {
                return;
            }

            _totalGoldDg = totalDg;
            Update();
        }

        private void Update()
        {
            while (_activeIndex < GoalCount && IsSatisfied(_activeIndex))
            {
                _completed[_activeIndex] = true;
                int completed = _activeIndex;
                _activeIndex++;
                GoalCompleted?.Invoke(completed);
            }

            // Every Register* call that reaches Update is a real state change (all of them guard against
            // duplicate values), so the HUD refreshes the goal block and its numeric progress.
            ProgressChanged?.Invoke();
        }

        private bool IsSatisfied(int index)
        {
            switch (index)
            {
                case GoalFirstNuggets:
                    return _nuggetsCollected >= _balance.GoalNuggets;
                case GoalPanGold:
                    return _panGoldDg >= _balance.GoalPanGoldDg;
                case GoalSluice:
                    return _sluiceInstalled && _washedLoads >= _balance.GoalSluiceLoads;
                case GoalFirstUpgrade:
                    return _purchases >= 1;
                case GoalRichPocket:
                    return _richTaken;
                case GoalFirstSkill:
                    return _skillPointsSpent >= 1;
                case GoalOneKilogram:
                    return _totalGoldDg >= _balance.GoalGoldDg;
                case GoalSoften:
                    return _softenRegistered;
                case GoalMountainBottom:
                    return _deepestDepthLayers >= _balance.MountainDepthLayers;
                case GoalPorogGold:
                    return _totalGoldDg >= _balance.GoalAct2GoldDg;
                default:
                    return false;
            }
        }

        /// <summary>
        /// Current goal snapshot for the HUD. When all goals are done it returns the finished state.
        /// </summary>
        public GoalView GetCurrentGoal()
        {
            if (_activeIndex >= GoalCount)
            {
                return new GoalView(GoalCount, GoalCount, Titles[GoalCount - 1], 1f, "Порог пройден", true);
            }

            switch (_activeIndex)
            {
                case GoalFirstNuggets:
                    return new GoalView(1, GoalCount, Titles[0], Clamp01((float)_nuggetsCollected / _balance.GoalNuggets), $"{Math.Min(_nuggetsCollected, _balance.GoalNuggets)} / {_balance.GoalNuggets} самородков", false);
                case GoalPanGold:
                    return new GoalView(2, GoalCount, Titles[1], Clamp01((float)_panGoldDg / _balance.GoalPanGoldDg), $"{FormatTenths(_panGoldDg)} / {FormatWholeGrams(_balance.GoalPanGoldDg)} г лотком", false);
                case GoalSluice:
                    return new GoalView(3, GoalCount, Titles[2], Clamp01((float)_washedLoads / _balance.GoalSluiceLoads), $"{Math.Min(_washedLoads, _balance.GoalSluiceLoads)} / {_balance.GoalSluiceLoads} загрузки", false);
                case GoalFirstUpgrade:
                    return new GoalView(4, GoalCount, Titles[3], 0f, "Купите любое улучшение (TAB)", false);
                case GoalRichPocket:
                    return new GoalView(5, GoalCount, Titles[4], 0f, "Вскройте богатый карман у старых корней", false);
                case GoalFirstSkill:
                    return new GoalView(6, GoalCount, Titles[5], 0f, "Вложите первое очко навыка (K)", false);
                case GoalOneKilogram:
                    return new GoalView(7, GoalCount, Titles[6], Clamp01((float)_totalGoldDg / _balance.GoalGoldDg), $"{FormatWholeGrams(_totalGoldDg)} / {FormatWholeGrams(_balance.GoalGoldDg)} г", false);
                case GoalSoften:
                    return new GoalView(8, GoalCount, Titles[7], 0f, "Размягчите твёрдый пласт (гидромонитор, слот 5)", false);
                case GoalMountainBottom:
                {
                    int maxLayers = Math.Max(1, _balance.MountainDepthLayers);
                    float layerHeight = _balance.MountainLayerHeightMeters;
                    float progress = Clamp01((float)_deepestDepthLayers / maxLayers);
                    return new GoalView(
                        9,
                        GoalCount,
                        Titles[8],
                        progress,
                        $"глубина {FormatMeters(_deepestDepthLayers * layerHeight)} / {FormatMeters(maxLayers * layerHeight)} м",
                        false);
                }
                default:
                    return new GoalView(10, GoalCount, Titles[9], Clamp01((float)_totalGoldDg / _balance.GoalAct2GoldDg), $"{FormatWholeGrams(_totalGoldDg)} / {FormatWholeGrams(_balance.GoalAct2GoldDg)} г", false);
            }
        }

        private static string FormatMeters(float meters)
        {
            int tenths = (int)Math.Round(meters * 10f);
            return $"{tenths / 10},{tenths % 10}";
        }

        private static float Clamp01(float value)
        {
            return value < 0f ? 0f : (value > 1f ? 1f : value);
        }

        private static string FormatTenths(long dg)
        {
            long whole = dg / 10L;
            long tenth = dg % 10L;
            return $"{whole},{tenth}";
        }

        private static string FormatWholeGrams(long dg)
        {
            // Whole grams with thin-space thousands grouping ("1 000", "20 000") to match the HUD gold block.
            string digits = (dg / 10L).ToString(System.Globalization.CultureInfo.InvariantCulture);
            var builder = new System.Text.StringBuilder(digits.Length + (digits.Length / 3));
            for (int i = 0; i < digits.Length; i++)
            {
                if (i > 0 && ((digits.Length - i) % 3) == 0)
                {
                    builder.Append(' ');
                }

                builder.Append(digits[i]);
            }

            return builder.ToString();
        }
    }
}
