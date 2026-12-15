using System;
using GoldTon.Deposits;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Player;
using GoldTon.Progression;
using GoldTon.UI;
using GoldTon.Washing;
using GoldTon.World;
using UnityEngine;

namespace GoldTon
{
    /// <summary>
    /// Scene composition root. Creates plain C# rules, wires views, owns tool/sluice state
    /// and raises completed-fact events for the HUD and tests.
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        private static readonly ToolId[] OpenTools = { ToolId.Hands, ToolId.Pan, ToolId.Shovel };

        [SerializeField] private BalanceConfig _balance;
        [SerializeField] private FirstPersonWalker _walker;
        [SerializeField] private PlayerTools _playerTools;
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private DepositView[] _deposits = Array.Empty<DepositView>();
        [SerializeField] private NuggetView[] _nuggets = Array.Empty<NuggetView>();
        [SerializeField] private SluiceAnchorView[] _anchors = Array.Empty<SluiceAnchorView>();
        [SerializeField] private SluiceView _sluiceView;
        [SerializeField] private WaterZone _waterZone;

        private GoldLedger _ledger;
        private PlayerProgression _progression;
        private GoalSystem _goals;
        private DepositGrid[] _depositGrids = Array.Empty<DepositGrid>();
        private SluiceCycle _sluiceCycle;
        private ToolId _selectedTool = ToolId.Hands;
        private SluiceAnchorView _installedPad;
        private HudState _currentHudState = HudState.Idle;

        public event Action<long> GoldCredited;

        public event Action<long, long> GoldChanged;

        public event Action<ToolId> ToolChanged;

        public event Action<HudState> HudStateChanged;

        public event Action SluiceChanged;

        public event Action<int, int> CellChanged;

        /// <summary>Raised when XP, level, coins, skill points, upgrades or skills change (HUD/menus refresh).</summary>
        public event Action ProgressChanged;

        public event Action<int> LevelGained;

        public event Action<int> GoalCompleted;

        public event Action<int> UpgradePurchased;

        public event Action<int> SkillChanged;

        public BalanceConfig Balance => _balance;

        public PlayerProgression Progression => _progression;

        public GoalSystem Goals => _goals;

        public bool IsMenuOpen { get; private set; }

        public FirstPersonWalker Walker => _walker;

        public PlayerTools PlayerTools => _playerTools;

        public long TotalGoldDg => _ledger != null ? _ledger.TotalGoldDg : 0L;

        public long Coins => _ledger != null ? _ledger.Coins : 0L;

        public ToolId SelectedTool => _selectedTool;

        public bool IsBuildMode { get; private set; }

        public bool IsRemoveMode { get; private set; }

        public bool IsSluiceInstalled => _sluiceView != null && _sluiceView.IsInstalled;

        public SluiceCycle SluiceCycle => _sluiceCycle;

        public SluiceView SluiceView => _sluiceView;

        public WaterZone WaterZone => _waterZone;

        public DepositView[] Deposits => _deposits;

        public DepositGrid[] DepositGrids => _depositGrids;

        public NuggetView[] Nuggets => _nuggets;

        public SluiceAnchorView[] Anchors => _anchors;

        public SluiceAnchorView InstalledPad => _installedPad;

        public HudState CurrentHudState => _currentHudState;

        public void Configure(
            BalanceConfig balance,
            FirstPersonWalker walker,
            PlayerTools playerTools,
            Camera playerCamera,
            DepositView[] deposits,
            NuggetView[] nuggets,
            SluiceAnchorView[] anchors,
            SluiceView sluiceView,
            WaterZone waterZone)
        {
            _balance = balance;
            _walker = walker;
            _playerTools = playerTools;
            _playerCamera = playerCamera;
            _deposits = deposits ?? Array.Empty<DepositView>();
            _nuggets = nuggets ?? Array.Empty<NuggetView>();
            _anchors = anchors ?? Array.Empty<SluiceAnchorView>();
            _sluiceView = sluiceView;
            _waterZone = waterZone;
        }

        public void SelectTool(ToolId tool)
        {
            if (tool != ToolId.Hands && tool != ToolId.Pan && tool != ToolId.Shovel)
            {
                throw new ArgumentOutOfRangeException(nameof(tool));
            }

            if (_selectedTool == tool)
            {
                return;
            }

            _selectedTool = tool;
            ToolChanged?.Invoke(_selectedTool);
        }

        public void CycleTool(int direction)
        {
            if (direction == 0)
            {
                return;
            }

            int currentIndex = Array.IndexOf(OpenTools, _selectedTool);
            int nextIndex = (currentIndex + (direction > 0 ? 1 : -1) + OpenTools.Length) % OpenTools.Length;
            SelectTool(OpenTools[nextIndex]);
        }

        /// <summary>
        /// Credits already-bonused gold (dg): updates the mined total and the spendable coin balance,
        /// then feeds XP and goal counters.
        /// </summary>
        public void CreditGold(long goldDg)
        {
            if (goldDg == 0)
            {
                return;
            }

            long total = _ledger.AddGold(goldDg);
            if (_progression != null)
            {
                _progression.AddGoldXp(total);
            }

            if (_goals != null)
            {
                _goals.RegisterTotalGold(total);
            }

            GoldCredited?.Invoke(goldDg);
            GoldChanged?.Invoke(total, _ledger.Coins);
            ProgressChanged?.Invoke();
        }

        /// <summary>
        /// Credits a finished pan portion: applies pan bonuses and counts the gold towards goal 2.
        /// </summary>
        public long CreditPanGold(long baseDg)
        {
            long credited = _progression != null ? _progression.CreditedPanGold(baseDg) : baseDg;
            CreditGold(credited);
            _goals?.RegisterPanGold(credited);
            return credited;
        }

        public bool TryCollectNugget(NuggetView nugget)
        {
            if (nugget == null || Array.IndexOf(_nuggets, nugget) < 0)
            {
                return false;
            }

            if (!nugget.TryCollect())
            {
                return false;
            }

            long credited = _progression != null ? _progression.CreditedNuggetGold(nugget.GoldDg) : nugget.GoldDg;
            CreditGold(credited);
            _goals?.RegisterNugget();
            return true;
        }

        /// <summary>
        /// Menu pause hook used by the UI overlay: while a full-screen menu is open the player tools do not read input.
        /// </summary>
        public void NotifyMenuOpen(bool isOpen)
        {
            IsMenuOpen = isOpen;
        }

        public DepositCell GetCell(int depositIndex, int cellIndex)
        {
            return _depositGrids[depositIndex].GetCell(cellIndex);
        }

        public long TakePanPortionFromCell(int depositIndex, int cellIndex)
        {
            long goldDg = _depositGrids[depositIndex].TakePanPortion(cellIndex);
            if (goldDg > 0)
            {
                _deposits[depositIndex].RefreshCell(cellIndex);
                CellChanged?.Invoke(depositIndex, cellIndex);
            }

            return goldDg;
        }

        /// <summary>
        /// Returns an unfinished pan portion to its source cell (RMB discards the sample, not the limited gold stock).
        /// </summary>
        public void ReturnPanPortionToCell(int depositIndex, int cellIndex)
        {
            if (depositIndex < 0 || depositIndex >= _depositGrids.Length)
            {
                return;
            }

            DepositGrid grid = _depositGrids[depositIndex];
            if (cellIndex < 0 || cellIndex >= grid.CellCount)
            {
                return;
            }

            grid.ReturnPortion(cellIndex);
            _deposits[depositIndex].RefreshCell(cellIndex);
        }

        public long TakeShovelLoadFromCell(int depositIndex, int cellIndex, out int portionsTaken)
        {
            long goldDg = _depositGrids[depositIndex].TakeShovelLoad(cellIndex, _balance.ShovelLoadPortions, out portionsTaken);
            if (goldDg > 0)
            {
                _deposits[depositIndex].RefreshCell(cellIndex);
                CellChanged?.Invoke(depositIndex, cellIndex);
            }

            return goldDg;
        }

        /// <summary>
        /// Puts a shovel load into the sluice. Accepts the raw (base) load gold: shovel and sluice bonuses
        /// are applied here and the load stores the credited amount.
        /// </summary>
        public bool TryAddSluiceLoad(long baseShovelGoldDg)
        {
            if (_sluiceCycle == null || !IsSluiceInstalled)
            {
                return false;
            }

            long credited = _progression != null ? _progression.CreditedShovelGold(baseShovelGoldDg) : baseShovelGoldDg;
            if (!_sluiceCycle.TryAddLoad(credited))
            {
                return false;
            }

            SluiceChanged?.Invoke();
            return true;
        }

        public long CollectSluiceConcentrate()
        {
            if (_sluiceCycle == null || !IsSluiceInstalled)
            {
                return 0L;
            }

            if (!_sluiceCycle.TryCollect(out long collectedDg))
            {
                return 0L;
            }

            CreditGold(collectedDg);
            SluiceChanged?.Invoke();
            return collectedDg;
        }

        public bool TryEnterBuildMode()
        {
            if (IsSluiceInstalled)
            {
                return false;
            }

            SetRemovalHighlight(false);
            IsRemoveMode = false;
            IsBuildMode = true;
            SetPadsHighlighted(true);
            return true;
        }

        public void EnterRemoveMode()
        {
            CancelModes();
            IsRemoveMode = true;
        }

        public void CancelModes()
        {
            IsBuildMode = false;
            IsRemoveMode = false;
            SetPadsHighlighted(false);
            if (_sluiceView != null)
            {
                _sluiceView.HideGhost();
                _sluiceView.SetRemovalHighlight(false);
            }
        }

        public bool CanPlaceSluiceAt(SluiceAnchorView pad)
        {
            return pad != null
                && Array.IndexOf(_anchors, pad) >= 0
                && !pad.IsOccupied
                && !IsSluiceInstalled;
        }

        public bool TryInstallSluice(SluiceAnchorView pad)
        {
            if (!IsBuildMode || !CanPlaceSluiceAt(pad))
            {
                return false;
            }

            _sluiceView.PlaceAt(pad.transform);
            pad.SetOccupied(true);
            _installedPad = pad;
            CancelModes();
            _goals?.RegisterSluiceInstalled();
            SluiceChanged?.Invoke();
            return true;
        }

        public bool CanRemoveSluiceNow()
        {
            return IsSluiceInstalled && _sluiceCycle != null && _sluiceCycle.IsEmpty;
        }

        public bool TryRemoveInstalledSluice()
        {
            if (!IsRemoveMode || !CanRemoveSluiceNow())
            {
                return false;
            }

            _sluiceView.Remove();
            if (_installedPad != null)
            {
                _installedPad.SetOccupied(false);
                _installedPad = null;
            }

            CancelModes();
            SluiceChanged?.Invoke();
            return true;
        }

        public void SetBuildPreview(SluiceAnchorView pad)
        {
            if (!IsBuildMode || _sluiceView == null)
            {
                _sluiceView?.HideGhost();
                return;
            }

            if (pad == null)
            {
                _sluiceView.HideGhost();
                return;
            }

            _sluiceView.ShowGhost(pad.transform, CanPlaceSluiceAt(pad));
        }

        public void SetRemovalHighlight(bool isHighlighted)
        {
            if (_sluiceView != null)
            {
                _sluiceView.SetRemovalHighlight(isHighlighted && IsRemoveMode && IsSluiceInstalled);
            }
        }

        public void ReportHudState(HudState state)
        {
            HudState nextState = state ?? HudState.Idle;
            if (HudState.HasSamePresentation(_currentHudState, nextState))
            {
                return;
            }

            _currentHudState = nextState;
            HudStateChanged?.Invoke(nextState);
        }

        private void Awake()
        {
            if (_balance == null)
            {
                Debug.LogError("GameSession: BalanceConfig is not assigned.", this);
                enabled = false;
                return;
            }

            _ledger = new GoldLedger();
            _progression = new PlayerProgression(_balance, _ledger);
            _goals = new GoalSystem(_balance);
            _progression.Changed += OnProgressionChanged;
            _progression.LevelGained += OnLevelGained;
            _progression.UpgradePurchased += OnUpgradePurchased;
            _progression.SkillChanged += OnSkillChanged;
            _goals.GoalCompleted += OnGoalCompleted;
            _goals.ProgressChanged += OnGoalsProgressChanged;
            _depositGrids = new DepositGrid[_deposits.Length];
            for (int i = 0; i < _deposits.Length; i++)
            {
                DepositView deposit = _deposits[i];
                DepositGrid grid = DepositGrid.Create(deposit.Columns, deposit.Rows, deposit.Seed, _balance);
                _depositGrids[i] = grid;
                deposit.Initialize(grid);
            }

            for (int i = 0; i < _nuggets.Length; i++)
            {
                _nuggets[i].Initialize();
            }

            for (int i = 0; i < _anchors.Length; i++)
            {
                _anchors[i].Initialize();
            }

            if (_sluiceView != null)
            {
                _sluiceView.Initialize();
            }

            _sluiceCycle = new SluiceCycle(_balance.SluiceCapacityLoads, _balance.SluiceWashSeconds);
            ApplyBonuses();

            if (_walker != null)
            {
                _walker.Initialize();
            }

            if (_playerTools != null)
            {
                _playerTools.Initialize(this, _playerCamera, _walker, _balance, _waterZone, _anchors, _sluiceView, _nuggets);
            }
        }

        private void Start()
        {
            if (_playerTools != null)
            {
                _playerTools.Tick(0f);
            }

            GoldChanged?.Invoke(TotalGoldDg, Coins);
            ToolChanged?.Invoke(_selectedTool);
            HudStateChanged?.Invoke(_currentHudState);
            ProgressChanged?.Invoke();
        }

        private void Update()
        {
            if (_ledger == null)
            {
                return;
            }
            if (Time.timeScale > 0f && _sluiceCycle != null && _sluiceCycle.Tick(Time.deltaTime))
            {
                SluiceChanged?.Invoke();
                _goals?.RegisterWashedLoads(_sluiceCycle.WashedLoadsCount);
            }

            if (_playerTools != null)
            {
                _playerTools.Tick(Time.deltaTime);
            }
        }

        private void OnProgressionChanged()
        {
            ApplyBonuses();
            ProgressChanged?.Invoke();
        }

        private void OnLevelGained(int level)
        {
            LevelGained?.Invoke(level);
        }

        private void OnUpgradePurchased(int index)
        {
            _goals?.RegisterPurchase();
            UpgradePurchased?.Invoke(index);
        }

        private void OnSkillChanged(int index)
        {
            _goals?.RegisterSkillPointsSpent(_progression.SpentPoints);
            SkillChanged?.Invoke(index);
        }

        private void OnGoalCompleted(int index)
        {
            GoalCompleted?.Invoke(index);
        }

        private void OnGoalsProgressChanged()
        {
            ProgressChanged?.Invoke();
        }

        private void ApplyBonuses()
        {
            if (_progression == null)
            {
                return;
            }

            if (_sluiceCycle != null)
            {
                _sluiceCycle.ApplyUpgrades(_progression.SluiceCapacity, _progression.SluiceWashSeconds);
            }

            if (_walker != null)
            {
                _walker.SpeedMultiplier = _progression.WalkSpeedMultiplier;
            }
        }

        private void SetPadsHighlighted(bool isHighlighted)
        {
            if (_anchors == null)
            {
                return;
            }

            for (int i = 0; i < _anchors.Length; i++)
            {
                if (_anchors[i] != null)
                {
                    _anchors[i].SetHighlighted(isHighlighted);
                }
            }
        }
    }
}
