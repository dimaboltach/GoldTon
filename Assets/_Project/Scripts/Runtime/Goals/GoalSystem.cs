using System;
using GoldTon.Economy;

namespace GoldTon.Goals
{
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
    /// Chain of eleven goals of «Сердце горы»: ten steps through the mountain and the final «Три фуры» (three full
    /// trucks of crushed gold shipped, 20 kg each = 60 kg). Goals are strictly ordered, but every condition is
    /// re-evaluated retroactively, so progress made before a goal becomes active still counts.
    /// </summary>
    public sealed class GoalSystem
    {
        public const int GoalCount = 11;
        /// <summary>Gold in one full truck (dg): 200 000 dg = 20 000 displayed kg (1 displayed kg = 10 dg, v2.30).</summary>
        public const long TruckGoldDg = 200000L;
        public const int FinaleTrucks = 3;
        public const long FinaleGoldDg = TruckGoldDg * FinaleTrucks;
        public const int GoalBlocks = 0;
        public const int GoalFirstGold = 1;
        public const int GoalVein = 2;
        public const int GoalCave = 3;
        public const int GoalArtifact = 4;
        public const int GoalDepth = 5;
        public const int GoalKilogram = 6;
        public const int GoalCrystals = 7;
        public const int GoalCollector = 8;
        public const int GoalHeart = 9;
        public const int GoalTrucks = 10;

        private static readonly string[] Titles =
        {
            "Первый удар",
            "Первое золото",
            "Золотая жила",
            "Тайны внутри",
            "Первая находка",
            "Глубже",
            "Тонна",
            "Кристаллы",
            "Коллекционер",
            "Сердце горы",
            "Три фуры"
        };

        private static readonly string[] Descriptions =
        {
            "Разбейте первый кусок породы киркой (ЛКМ).",
            "Продайте руду в дробилке на 30 кг золота — получите первые деньги.",
            "Найдите и разбейте золотую жилу.",
            "Вскройте любую пещеру внутри горы.",
            "Найдите в пещере старательский жетон и подберите его руками (1).",
            "Окопайтесь на 5 м вглубь.",
            "Добудьте и продайте 1 000 кг золота.",
            "Разбейте 5 кристаллов в глубине породы.",
            "Соберите 3 находки-жетона.",
            "Вскройте Сердце горы в самом центре. Бог вмешается один раз.",
            "Отправьте три полные фуры — 60 000 кг отгруженного золота."
        };

        private readonly BalanceConfig _balance;
        private readonly bool[] _completed = new bool[GoalCount];
        private int _activeIndex;
        private int _blocksBroken;
        private long _totalGoldDg;
        private int _veinVoxels;
        private int _cavesOpened;
        private int _artifactsFound;
        private float _depthMeters;
        private int _crystalVoxels;
        private bool _heartBroken;
        private long _shippedGoldDg;

        public GoalSystem(BalanceConfig balance)
        {
            _balance = balance ?? throw new ArgumentNullException(nameof(balance));
        }

        public event Action<int> GoalCompleted;
        public event Action ProgressChanged;

        public int ActiveIndex => _activeIndex;
        public bool AllDone => _activeIndex >= GoalCount;
        public int BlocksBroken => _blocksBroken;
        public long TotalGoldDg => _totalGoldDg;
        public int VeinVoxels => _veinVoxels;
        public int CavesOpened => _cavesOpened;
        public int ArtifactsFound => _artifactsFound;
        public float DepthMeters => _depthMeters;
        public int CrystalVoxels => _crystalVoxels;
        public bool HeartBroken => _heartBroken;
        /// <summary>Gold (dg) crushed and loaded onto trucks at the yard: the finale counts 60 kg of shipped gold.</summary>
        public long ShippedGoldDg => _shippedGoldDg;

        /// <summary>How many full 20 kg trucks the shipped gold fills (0..3 for the finale display).</summary>
        public int FullTrucks => (int)Math.Min(FinaleTrucks, _shippedGoldDg / TruckGoldDg);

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

        public bool[] GetCompletedSnapshot()
        {
            var copy = new bool[GoalCount];
            Array.Copy(_completed, copy, copy.Length);
            return copy;
        }

        public void RestoreState(
            int activeIndex,
            bool[] completed,
            int blocksBroken,
            long totalGoldDg,
            int veinVoxels,
            int cavesOpened,
            int artifactsFound,
            float depthMeters,
            int crystalVoxels,
            bool heartBroken,
            long shippedGoldDg)
        {
            _activeIndex = Math.Max(0, Math.Min(activeIndex, GoalCount));
            for (int i = 0; i < GoalCount; i++)
            {
                _completed[i] = completed != null && i < completed.Length && completed[i];
            }

            _blocksBroken = Math.Max(0, blocksBroken);
            _totalGoldDg = Math.Max(0L, totalGoldDg);
            _veinVoxels = Math.Max(0, veinVoxels);
            _cavesOpened = Math.Max(0, cavesOpened);
            _artifactsFound = Math.Max(0, artifactsFound);
            _depthMeters = Math.Max(0f, depthMeters);
            _crystalVoxels = Math.Max(0, crystalVoxels);
            _heartBroken = heartBroken;
            _shippedGoldDg = Math.Max(0L, shippedGoldDg);
        }

        public static string GetTitle(int index) => Titles[index];

        public static string GetDescription(int index) => index >= 0 && index < Descriptions.Length ? Descriptions[index] : string.Empty;

        public void RegisterBlocks(int totalBlocks)
        {
            if (totalBlocks <= _blocksBroken)
            {
                return;
            }

            _blocksBroken = totalBlocks;
            Update();
        }

        public void RegisterTotalGold(long totalGoldDg)
        {
            if (totalGoldDg <= _totalGoldDg)
            {
                return;
            }

            _totalGoldDg = totalGoldDg;
            Update();
        }

        public void RegisterVeinVoxels(int total)
        {
            if (total <= _veinVoxels)
            {
                return;
            }

            _veinVoxels = total;
            Update();
        }

        public void RegisterCavesOpened(int total)
        {
            if (total <= _cavesOpened)
            {
                return;
            }

            _cavesOpened = total;
            Update();
        }

        public void RegisterArtifactsFound(int total)
        {
            if (total <= _artifactsFound)
            {
                return;
            }

            _artifactsFound = total;
            Update();
        }

        public void RegisterDepth(float meters)
        {
            if (meters <= _depthMeters + 0.001f)
            {
                return;
            }

            _depthMeters = meters;
            Update();
        }

        public void RegisterCrystalVoxels(int total)
        {
            if (total <= _crystalVoxels)
            {
                return;
            }

            _crystalVoxels = total;
            Update();
        }

        public void RegisterHeartBroken()
        {
            if (_heartBroken)
            {
                return;
            }

            _heartBroken = true;
            Update();
        }

        public void RegisterShippedGold(long shippedGoldDg)
        {
            if (shippedGoldDg <= _shippedGoldDg)
            {
                return;
            }

            _shippedGoldDg = shippedGoldDg;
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

            ProgressChanged?.Invoke();
        }

        private bool IsSatisfied(int index)
        {
            switch (index)
            {
                case GoalBlocks: return _blocksBroken >= 1;
                case GoalFirstGold: return _totalGoldDg >= 300L;
                case GoalVein: return _veinVoxels >= 1;
                case GoalCave: return _cavesOpened >= 1;
                case GoalArtifact: return _artifactsFound >= 1;
                case GoalDepth: return _depthMeters >= 5f;
                case GoalKilogram: return _totalGoldDg >= 10000L;
                case GoalCrystals: return _crystalVoxels >= 5;
                case GoalCollector: return _artifactsFound >= 3;
                case GoalHeart: return _heartBroken;
                case GoalTrucks: return _shippedGoldDg >= FinaleGoldDg;
                default: return false;
            }
        }

        public GoalView GetCurrentGoal()
        {
            if (_activeIndex >= GoalCount)
            {
                return new GoalView(GoalCount, GoalCount, Titles[GoalCount - 1], 1f, "Три фуры ушли — вода пришла в деревню", true);
            }

            switch (_activeIndex)
            {
                case GoalBlocks:
                    return new GoalView(1, GoalCount, Titles[0], 0f, "Разбейте первый кусок породы (ЛКМ)", false);
                case GoalFirstGold:
                    return new GoalView(2, GoalCount, Titles[1], Clamp01((float)_totalGoldDg / 300f), $"{GoldTon.UI.HudFormatting.FormatGoldKg(_totalGoldDg)} / 30 кг", false);
                case GoalVein:
                    return new GoalView(3, GoalCount, Titles[2], 0f, "Найдите и разбейте золотую жилу — она блестит золотыми вкраплениями", false);
                case GoalCave:
                    return new GoalView(4, GoalCount, Titles[3], 0f, "Вскройте пещеру внутри горы", false);
                case GoalArtifact:
                    return new GoalView(5, GoalCount, Titles[4], 0f, "Найдите старательский жетон и подберите его (ЛКМ)", false);
                case GoalDepth:
                    return new GoalView(6, GoalCount, Titles[5], Clamp01(_depthMeters / 5f), $"глубина {FormatMeters(_depthMeters)} / 5,0 м", false);
                case GoalKilogram:
                    return new GoalView(7, GoalCount, Titles[6], Clamp01((float)_totalGoldDg / 10000f), $"{GoldTon.UI.HudFormatting.FormatGoldKg(_totalGoldDg)} / 1 000 кг", false);
                case GoalCrystals:
                    return new GoalView(8, GoalCount, Titles[7], Clamp01((float)_crystalVoxels / 5f), $"{Math.Min(_crystalVoxels, 5)} / 5 кристаллов", false);
                case GoalCollector:
                    return new GoalView(9, GoalCount, Titles[8], Clamp01((float)_artifactsFound / 3f), $"найдено {Math.Min(_artifactsFound, 8)} из 8 · нужно 3", false);
                case GoalHeart:
                    return new GoalView(10, GoalCount, Titles[9], 0f, "Докопайтесь до Сердца горы в самой глубине по центру", false);
                default:
                    return new GoalView(11, GoalCount, Titles[10], Clamp01((float)_shippedGoldDg / FinaleGoldDg),
                        $"отгружено {GoldTon.UI.HudFormatting.FormatGoldKg(_shippedGoldDg)} из 60 000 кг · фур: {Math.Min(FinaleTrucks, (int)(_shippedGoldDg / TruckGoldDg))} / {FinaleTrucks}", false);
            }
        }

        private static float Clamp01(float value)
        {
            return value < 0f ? 0f : (value > 1f ? 1f : value);
        }

        private static string FormatMeters(float meters)
        {
            int tenths = (int)Math.Round(meters * 10f);
            return $"{tenths / 10},{tenths % 10}";
        }

        private static string FormatGrams(long dg)
        {
            long whole = Math.Max(0L, dg) / 10L;
            string digits = whole.ToString(System.Globalization.CultureInfo.InvariantCulture);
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
