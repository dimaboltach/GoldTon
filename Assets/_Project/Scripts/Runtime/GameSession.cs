using System;
using System.Collections.Generic;
using GoldTon.Deposits;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Player;
using GoldTon.Progression;
using GoldTon.Save;
using GoldTon.UI;
using GoldTon.Washing;
using GoldTon.World;
using UnityEngine;

namespace GoldTon
{
    public enum ToastKind
    {
        Default = 0,
        Xp = 1,
        Gold = 2
    }

    /// <summary>
    /// Scene composition root. Creates plain C# rules (economy, progression, goals, heaps, fish event,
    /// save/load), wires views, owns tool/sluice state and raises completed-fact events for the HUD and tests.
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        private const float AutosaveIntervalSeconds = 30f;
        private const float SaveToastThrottleSeconds = 4f;
        private const float FishY = -0.06f;

        private static readonly ToolId[] ToolOrder = { ToolId.Hands, ToolId.Pan, ToolId.Shovel, ToolId.Ejector, ToolId.Hydromonitor };

        [SerializeField] private BalanceConfig _balance;
        [SerializeField] private FirstPersonWalker _walker;
        [SerializeField] private PlayerTools _playerTools;
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private DepositView[] _deposits = Array.Empty<DepositView>();
        [SerializeField] private NuggetView[] _nuggets = Array.Empty<NuggetView>();
        [SerializeField] private SluiceAnchorView[] _anchors = Array.Empty<SluiceAnchorView>();
        [SerializeField] private SluiceView _sluiceView;
        [SerializeField] private WaterZone _waterZone;
        [SerializeField] private HeapView _heapTemplate;
        [SerializeField] private Transform _dynamicRoot;
        [SerializeField] private NuggetView _nuggetTemplate;
        [SerializeField] private GameObject _richHint;
        [SerializeField] private GameObject _act2Gate;
        [SerializeField] private Vector3 _respawnPosition = new Vector3(-6.9f, 0.02f, -2.9f);
        [SerializeField] private float _respawnYaw = 20f;

        private GoldLedger _ledger;
        private PlayerProgression _progression;
        private GoalSystem _goals;
        private ActiveSkills _activeSkills;
        private HeapStore _heaps;
        private FishEvent _fishEvent;
        private SaveStore _saveStore;
        private readonly List<HeapView> _heapViews = new List<HeapView>();
        private readonly List<NuggetView> _dynamicNuggets = new List<NuggetView>();
        private DepositGrid[] _depositGrids = Array.Empty<DepositGrid>();
        private SluiceCycle _sluiceCycle;
        private ToolId _selectedTool = ToolId.Hands;
        private SluiceAnchorView _installedPad;
        private HudState _currentHudState = HudState.Idle;
        private bool _panUsed;
        private bool _shovelUsed;
        private bool _sluiceUsed;
        private bool _closingBonusGranted;
        private bool _bottomBonusGranted;
        private bool _porogBonusGranted;
        private bool _richNestOpened;
        private int _mountainIndex = -1;
        private int _announcedDepthLayers;
        private float _playTimeSeconds;
        private float _autosaveTimer;
        private float _lastSaveToastTime = -100f;
        private bool _pendingLoadFailureNotice;
        private Vector3 _fishPosition;
        private bool _richHighlightActive;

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

        /// <summary>Additional HUD toast requested by gameplay (XP, fish, rich nest, save indicator).</summary>
        public event Action<string, ToastKind> ToastRequested;

        /// <summary>Raised when fever / active crowns start, tick (once per displayed second) or end.</summary>
        public event Action EffectsChanged;

        /// <summary>Raised when a new tool or the sluice becomes available (goal 2).</summary>
        public event Action ToolUnlockChanged;

        public event Action FishAppeared;

        public event Action FishEscaped;

        public event Action FishCaught;

        public BalanceConfig Balance => _balance;

        public PlayerProgression Progression => _progression;

        public GoalSystem Goals => _goals;

        public ActiveSkills ActiveSkills => _activeSkills;

        public FishEvent FishEvent => _fishEvent;

        public HeapStore Heaps => _heaps;

        public IReadOnlyList<HeapView> HeapViews => _heapViews;

        public IReadOnlyList<NuggetView> DynamicNuggets => _dynamicNuggets;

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

        public float PlayTimeSeconds => _playTimeSeconds;

        public Vector3 FishPosition => _fishPosition;

        public float FishCatchRangeMeters => _balance != null ? _balance.FishCatchRangeMeters : 2.5f;

        public bool IsFeverActive => _activeSkills != null && _activeSkills.IsFeverActive;

        /// <summary>Goal 2 unlocks the shovel and the sluice (GDD 5.3, 11.3).</summary>
        public bool IsSluiceUnlocked => _goals != null && _goals.IsCompleted(1);

        public bool IsToolUnlocked(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Hands:
                case ToolId.Pan:
                    return true;
                case ToolId.Shovel:
                    return _goals != null && _goals.IsCompleted(1);
                case ToolId.Ejector:
                case ToolId.Hydromonitor:
                    // Full version: the Act 2 tools open after the Verkhovye is closed (1 kg, GDD 3.1, 5.2).
                    return _goals != null && _goals.IsCompleted(6);
                default:
                    return false;
            }
        }

        public float PanWashSeconds => EconomyRules.CalculateDurationSeconds(_balance.PanWashSeconds, _progression.PanSpeedBp + ToolSpeedBonusBp);

        public float ShovelDigSeconds => EconomyRules.CalculateDurationSeconds(_balance.ShovelDigSeconds, _progression.ShovelSpeedBp + ToolSpeedBonusBp);

        public float SluiceWashSeconds => EconomyRules.CalculateDurationSeconds(_balance.SluiceWashSeconds, _progression.SluiceSpeedBp + ToolSpeedBonusBp);

        public float PickupRadiusMeters => _progression.PickupRadiusMeters;

        public float PickupSeconds => _progression.PickupSeconds;

        public float HydromonitorSoftenSeconds => EconomyRules.CalculateDurationSeconds(_balance.HydromonitorSoftenSeconds, ToolSpeedBonusBp);

        public float EjectorSuckSeconds => EconomyRules.CalculateDurationSeconds(_balance.EjectorSuckSeconds, ToolSpeedBonusBp);

        public float EjectorBlowSeconds => EconomyRules.CalculateDurationSeconds(_balance.EjectorBlowSeconds, ToolSpeedBonusBp);

        public float HydromonitorRangeMeters => _balance.HydromonitorRangeMeters;

        public float EjectorRangeMeters => _balance.EjectorRangeMeters;

        public float HydromonitorBurstRadiusMeters => _balance.HydromonitorBurstRadiusMeters;

        public float HydromonitorBurstCooldownSeconds => _balance.HydromonitorBurstCooldownSeconds;

        /// <summary>Gold target shown on the HUD: 1 kg in the Verkhovye, 20 kg once the Porog (Act 2) is open.</summary>
        public long DisplayGoalGoldDg => _goals != null && _goals.IsCompleted(6) && _balance != null ? _balance.GoalAct2GoldDg : (_balance != null ? _balance.GoalGoldDg : 10000L);

        private int ToolSpeedBonusBp => _activeSkills != null ? _activeSkills.ToolSpeedBonusBp : 0;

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

        /// <summary>Scene references for runtime-spawned content (heaps, mini nuggets, rich pocket hint).</summary>
        public void ConfigureExtras(HeapView heapTemplate, Transform dynamicRoot, NuggetView nuggetTemplate, GameObject richHint)
        {
            _heapTemplate = heapTemplate;
            _dynamicRoot = dynamicRoot;
            _nuggetTemplate = nuggetTemplate;
            _richHint = richHint;
        }

        /// <summary>Boulder jam between the Verkhovye and the Porog: blocks the valley until the 1 kg goal is closed.</summary>
        public void ConfigureAct2Gate(GameObject gate)
        {
            _act2Gate = gate;
        }

        /// <summary>Fallback spawn point near the camp (used for a new game and for invalid saved positions).</summary>
        public void ConfigureRespawn(Vector3 position, float yawDegrees)
        {
            _respawnPosition = position;
            _respawnYaw = yawDegrees;
        }

        public void SelectTool(ToolId tool)
        {
            if (tool != ToolId.Hands && tool != ToolId.Pan && tool != ToolId.Shovel && tool != ToolId.Ejector && tool != ToolId.Hydromonitor)
            {
                throw new ArgumentOutOfRangeException(nameof(tool));
            }

            if (!IsToolUnlocked(tool) || _selectedTool == tool)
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

            var unlocked = new List<ToolId>(ToolOrder.Length);
            for (int i = 0; i < ToolOrder.Length; i++)
            {
                if (IsToolUnlocked(ToolOrder[i]))
                {
                    unlocked.Add(ToolOrder[i]);
                }
            }

            int currentIndex = unlocked.IndexOf(_selectedTool);
            if (currentIndex < 0)
            {
                currentIndex = 0;
            }

            int nextIndex = (currentIndex + (direction > 0 ? 1 : -1) + unlocked.Count) % unlocked.Count;
            SelectTool(unlocked[nextIndex]);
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
        /// Credits a finished pan portion: applies pan (and rich-nest "Фарт") bonuses, fever, counts the gold
        /// towards goal 2, awards the first-use XP once and may drop a mini nugget into the pan.
        /// </summary>
        public long CreditPanGold(long baseDg, bool fromRich = false)
        {
            int bonusBp = _progression.PanGoldBp + (fromRich ? _progression.LuckGoldBp : 0);
            long credited = EconomyRules.CalculateCreditedDg(baseDg, bonusBp, IsFeverActive);
            CreditGold(credited);
            _goals?.RegisterPanGold(credited);
            if (!_panUsed)
            {
                _panUsed = true;
                GrantXp(_balance.XpFirstToolUse);
            }

            RollPanMiniNugget();
            return credited;
        }

        public bool TryCollectNugget(NuggetView nugget)
        {
            if (nugget == null)
            {
                return false;
            }

            bool isStatic = Array.IndexOf(_nuggets, nugget) >= 0;
            if (!isStatic && !_dynamicNuggets.Contains(nugget))
            {
                return false;
            }

            if (!nugget.TryCollect())
            {
                return false;
            }

            long credited = EconomyRules.CalculateCreditedDg(nugget.GoldDg, _progression.NuggetGoldBp, IsFeverActive);
            CreditGold(credited);
            _goals?.RegisterNugget();
            ToastRequested?.Invoke("Самородок +" + HudFormatting.FormatGrams(nugget.GoldDg) + " г", ToastKind.Default);
            GrantXp(_balance.XpPerNugget);
            return true;
        }

        /// <summary>Awards a fixed XP amount and raises the "+N XP" toast.</summary>
        public void GrantXp(int amount, string explicitToast = null)
        {
            if (_progression == null || amount <= 0)
            {
                return;
            }

            _progression.AddXp(amount);
            ToastRequested?.Invoke(explicitToast ?? ("+" + amount + " XP"), ToastKind.Xp);
        }

        /// <summary>
        /// Menu pause hook used by the UI overlay: while a full-screen menu is open the player tools do not read input.
        /// </summary>
        public void NotifyMenuOpen(bool isOpen)
        {
            IsMenuOpen = isOpen;
        }

        /// <summary>Requests a plain HUD toast from gameplay code (locked slots, crown feedback, etc.).</summary>
        public void Notify(string text, ToastKind kind = ToastKind.Default)
        {
            if (!string.IsNullOrEmpty(text))
            {
                ToastRequested?.Invoke(text, kind);
            }
        }

        public int GetHeapIndex(HeapView view)
        {
            return view != null ? _heapViews.IndexOf(view) : -1;
        }

        // ------------------------------------------------------------------ Deposits / heaps / nuggets

        public DepositCell GetCell(int depositIndex, int cellIndex)
        {
            return _depositGrids[depositIndex].GetCell(cellIndex);
        }

        public long TakePanPortionFromCell(int depositIndex, int cellIndex)
        {
            // Material rules (GDD 6.2): the pan never takes clay, and dense gravel must be softened first.
            if (depositIndex < 0 || depositIndex >= _depositGrids.Length || !_depositGrids[depositIndex].CanPanTake(cellIndex))
            {
                return 0L;
            }

            long goldDg = _depositGrids[depositIndex].TakePanPortion(cellIndex);
            if (goldDg > 0)
            {
                _deposits[depositIndex].RefreshCell(cellIndex);
                CellChanged?.Invoke(depositIndex, cellIndex);
                NotifyRichOpenedIfNeeded(depositIndex);
                NotifyMountainProgress(depositIndex);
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

        /// <summary>Softens one hard clay / dense gravel cell (hydromonitor jet / burst or ejector air blast).</summary>
        public bool SoftenCell(int depositIndex, int cellIndex)
        {
            if (depositIndex < 0 || depositIndex >= _depositGrids.Length)
            {
                return false;
            }

            if (!_depositGrids[depositIndex].Soften(cellIndex))
            {
                return false;
            }

            _deposits[depositIndex].RefreshCell(cellIndex);
            CellChanged?.Invoke(depositIndex, cellIndex);
            _goals?.RegisterSoften();
            return true;
        }

        /// <summary>Hydromonitor RMB burst: softens every hard cell of the deposit within the radius. Returns the cells softened.</summary>
        public int SoftenCellsInRadius(int depositIndex, Vector3 worldCenter, float radius)
        {
            if (depositIndex < 0 || depositIndex >= _depositGrids.Length)
            {
                return 0;
            }

            DepositGrid grid = _depositGrids[depositIndex];
            DepositView deposit = _deposits[depositIndex];
            float radiusSquared = radius * radius;
            int softened = 0;
            for (int i = 0; i < grid.CellCount; i++)
            {
                if (!grid.IsHardAt(i) || grid.GetCell(i).IsEmpty)
                {
                    continue;
                }

                Vector3 cellWorld = deposit.GetCellWorldPosition(i);
                float dx = cellWorld.x - worldCenter.x;
                float dy = cellWorld.y - worldCenter.y;
                float dz = cellWorld.z - worldCenter.z;
                if ((dx * dx) + (dy * dy) + (dz * dz) <= radiusSquared && SoftenCell(depositIndex, i))
                {
                    softened++;
                }
            }

            return softened;
        }

        /// <summary>
        /// Ejector suction: takes one portion from a loose / softened cell (turns nothing into gold yet — the caller
        /// routes the portion into the sluice or a heap, GDD 5.4). Returns 0 when the cell cannot be sucked.
        /// </summary>
        public long TakeEjectorPortionFromCell(int depositIndex, int cellIndex, out bool fromRich)
        {
            fromRich = false;
            if (depositIndex < 0 || depositIndex >= _depositGrids.Length)
            {
                return 0L;
            }

            DepositGrid grid = _depositGrids[depositIndex];
            if (!grid.CanEjectorTake(cellIndex))
            {
                return 0L;
            }

            long goldDg = grid.TakeOnePortion(cellIndex);
            if (goldDg > 0L)
            {
                _deposits[depositIndex].RefreshCell(cellIndex);
                CellChanged?.Invoke(depositIndex, cellIndex);
                NotifyRichOpenedIfNeeded(depositIndex);
                NotifyMountainProgress(depositIndex);
                fromRich = _deposits[depositIndex].IsRich;
            }

            return goldDg;
        }

        public long TakeShovelLoadFromCell(int depositIndex, int cellIndex, out int portionsTaken)
        {
            portionsTaken = 0;
            // Hard clay / dense gravel has to be softened (hydromonitor or ejector air blast) before the shovel bites.
            if (depositIndex < 0 || depositIndex >= _depositGrids.Length || !_depositGrids[depositIndex].CanShovelTake(cellIndex))
            {
                return 0L;
            }

            long goldDg = _depositGrids[depositIndex].TakeShovelLoad(cellIndex, _balance.ShovelLoadPortions, out portionsTaken);
            if (goldDg > 0)
            {
                _deposits[depositIndex].RefreshCell(cellIndex);
                CellChanged?.Invoke(depositIndex, cellIndex);
                NotifyRichOpenedIfNeeded(depositIndex);
                NotifyShovelLoadTaken();
                NotifyMountainProgress(depositIndex);
            }

            return goldDg;
        }

        /// <summary>
        /// Gold Mountain depth tracker: announces every new depth record with a toast (horizon name) and feeds
        /// the "Дно горы" goal. Depths are counted from the original surface of the column the rock came from.
        /// </summary>
        private void NotifyMountainProgress(int depositIndex)
        {
            if (_mountainIndex < 0 || depositIndex != _mountainIndex || _goals == null)
            {
                return;
            }

            int layers = _depositGrids[_mountainIndex].DeepestDepthTaken;
            if (layers <= 0)
            {
                return;
            }

            _goals.RegisterDepthLayers(layers);
            if (layers > _announcedDepthLayers)
            {
                _announcedDepthLayers = layers;
                float meters = layers * _balance.MountainLayerHeightMeters;
                ToastRequested?.Invoke($"Глубина {FormatDepthMeters(meters)} м · {DepthHorizonName(layers - 1)}", ToastKind.Default);
            }
        }

        private static string FormatDepthMeters(float meters)
        {
            int tenths = Mathf.RoundToInt(meters * 10f);
            return $"{tenths / 10},{tenths % 10}";
        }

        /// <summary>Human name of the Gold Mountain stratum: 0 = surface, 4 = gold vein core.</summary>
        public static string DepthHorizonName(int depthFromTop)
        {
            switch (depthFromTop)
            {
                case 0:
                    return "Золотоносный песок";
                case 1:
                    return "Гравий";
                case 2:
                    return "Глина";
                case 3:
                    return "Плотный гравий";
                case 4:
                    return "Золотая жила";
                default:
                    return "Порода";
            }
        }

        private void NotifyRichOpenedIfNeeded(int depositIndex)
        {
            if (depositIndex < 0 || depositIndex >= _deposits.Length || !_deposits[depositIndex].IsRich || _richNestOpened)
            {
                return;
            }

            _richNestOpened = true;
            _goals?.RegisterRichTaken();
            UpdateRichHintVisibility();
            ToastRequested?.Invoke("Богатое гнездо", ToastKind.Default);
            GrantXp(_balance.XpRichNest);
        }

        private void NotifyShovelLoadTaken()
        {
            if (_shovelUsed)
            {
                return;
            }

            _shovelUsed = true;
            GrantXp(_balance.XpFirstToolUse);
        }

        /// <summary>Dumps a shovel load into a heap at the hit ground point (creates or merges into the nearest heap).</summary>
        public int DumpHeap(Vector3 worldPosition, long goldDg, int portions, out bool merged)
        {
            int index = _heaps.AddDump(worldPosition.x, worldPosition.y, worldPosition.z, goldDg, portions, out merged);
            if (index >= 0)
            {
                SyncHeapViews();
                if (merged)
                {
                    ToastRequested?.Invoke("Порода слита с ближайшей кучей", ToastKind.Default);
                }
            }

            return index;
        }

        public long TakePanPortionFromHeap(int heapIndex, out Vector3 heapPosition)
        {
            heapPosition = Vector3.zero;
            if (heapIndex < 0 || heapIndex >= _heaps.Count)
            {
                return 0L;
            }

            HeapEntry entry = _heaps.Heaps[heapIndex];
            heapPosition = new Vector3(entry.X, entry.Y, entry.Z);
            if (!_heaps.TryTakePortion(heapIndex, out long goldDg))
            {
                return 0L;
            }

            SyncHeapViews();
            return goldDg;
        }

        /// <summary>Puts an unfinished pan portion back into its source heap (RMB discard tails).</summary>
        public void ReturnPanPortionToHeap(Vector3 heapPosition, long goldDg)
        {
            if (goldDg <= 0L)
            {
                return;
            }

            _heaps.ReturnPortion(heapPosition.x, heapPosition.y, heapPosition.z, goldDg);
            SyncHeapViews();
        }

        public long TakeShovelLoadFromHeap(int heapIndex, out int portionsTaken)
        {
            portionsTaken = 0;
            if (heapIndex < 0 || heapIndex >= _heaps.Count)
            {
                return 0L;
            }

            long goldDg = _heaps.TakeLoad(heapIndex, _balance.ShovelLoadPortions, out portionsTaken);
            if (goldDg > 0L)
            {
                SyncHeapViews();
                NotifyShovelLoadTaken();
            }

            return goldDg;
        }

        private void SyncHeapViews()
        {
            while (_heapViews.Count > _heaps.Count)
            {
                int last = _heapViews.Count - 1;
                HeapView extra = _heapViews[last];
                _heapViews.RemoveAt(last);
                if (extra != null)
                {
                    Destroy(extra.gameObject);
                }
            }

            while (_heapViews.Count < _heaps.Count && _heapTemplate != null)
            {
                HeapView view = Instantiate(_heapTemplate, _dynamicRoot);
                view.gameObject.SetActive(true);
                _heapViews.Add(view);
            }

            int count = Mathf.Min(_heapViews.Count, _heaps.Count);
            for (int i = 0; i < count; i++)
            {
                HeapEntry heap = _heaps.Heaps[i];
                HeapView view = _heapViews[i];
                if (view == null)
                {
                    continue;
                }

                view.transform.position = new Vector3(heap.X, heap.Y, heap.Z);
                view.SetAmount(heap.PortionGoldDg.Count, 10);
            }
        }

        /// <summary>Spawns a mini nugget that fell into the pan near the player (GDD 6.4: chance per pan portion).</summary>
        public NuggetView SpawnPanMiniNugget(long goldDg)
        {
            if (_nuggetTemplate == null || _dynamicRoot == null || _walker == null || goldDg <= 0L)
            {
                return null;
            }

            Vector3 flatForward = _walker.transform.forward;
            flatForward.y = 0f;
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = Vector3.forward;
            }

            flatForward.Normalize();
            Vector3 position = _walker.transform.position + (flatForward * 0.9f) + (Vector3.up * 0.16f);
            position.x = Mathf.Clamp(position.x, -11.5f, 17.5f);
            NuggetView nugget = Instantiate(_nuggetTemplate, _dynamicRoot);
            nugget.gameObject.SetActive(true);
            nugget.transform.position = position;
            nugget.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            nugget.Configure(goldDg);
            nugget.Initialize();
            _dynamicNuggets.Add(nugget);
            RefreshRichHighlightOnNewNugget(nugget);
            ToastRequested?.Invoke("В лотке блеснул самородок!", ToastKind.Gold);
            return nugget;
        }

        private void RollPanMiniNugget()
        {
            int chanceBp = _balance.PanMiniNuggetChanceBp + (_progression != null ? _progression.PanMiniNuggetChanceBonusBp : 0);
            if (chanceBp <= 0 || UnityEngine.Random.Range(0, 10000) >= chanceBp)
            {
                return;
            }

            int goldMin = Mathf.Max(1, _balance.PanMiniNuggetGoldMinDg);
            int goldMax = Mathf.Max(goldMin, _balance.PanMiniNuggetGoldMaxDg);
            SpawnPanMiniNugget(UnityEngine.Random.Range(goldMin, goldMax + 1));
        }

        // ------------------------------------------------------------------ Sluice

        /// <summary>
        /// Puts a shovel load into the sluice. Accepts the raw (base) load gold: shovel and sluice bonuses
        /// (and fever) are applied here and the load stores the credited amount.
        /// </summary>
        public bool TryAddSluiceLoad(long baseShovelGoldDg, bool fromRich = false)
        {
            if (_sluiceCycle == null || !IsSluiceInstalled)
            {
                return false;
            }

            int bonusBp = _progression.ShovelGoldBp + _progression.SluiceGoldBp + (fromRich ? _progression.LuckGoldBp : 0);
            long credited = EconomyRules.CalculateCreditedDg(baseShovelGoldDg, bonusBp, IsFeverActive);
            if (!_sluiceCycle.TryAddLoad(credited))
            {
                return false;
            }

            if (!_sluiceUsed)
            {
                _sluiceUsed = true;
                GrantXp(_balance.XpFirstToolUse);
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
            SaveNow(true);
            return collectedDg;
        }

        public bool TryEnterBuildMode()
        {
            if (IsSluiceInstalled || !IsSluiceUnlocked)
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
                && !IsSluiceInstalled
                && IsSluiceUnlocked;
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
            SaveNow(true);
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
            SaveNow(true);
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

        // ------------------------------------------------------------------ Crowns, fever, fish

        /// <summary>Crown indices inside the 15-node skill tree: Q = "Забойный азарт" (4), F = "Золотой глаз" (9), R = "Второе дыхание" (14).</summary>
        public static int CrownIndexForSlot(int slot)
        {
            return slot >= 0 && slot < ActiveSkills.CrownCount ? 4 + (slot * PlayerProgression.SkillsPerBranch) : -1;
        }

        public bool TryActivateCrown(int slot)
        {
            if (_activeSkills == null || _progression == null)
            {
                return false;
            }

            int index = CrownIndexForSlot(slot);
            if (index < 0)
            {
                return false;
            }

            SkillNodeDef def = PlayerProgression.GetSkillDef(index);
            if (!_progression.IsCrownLearned(index))
            {
                ToastRequested?.Invoke($"Венец «{def.Name}» не открыт", ToastKind.Default);
                return false;
            }

            float holdMultiplier = 1f + (_progression.HoldDurationBonusBp / 10000f);
            float duration;
            float cooldown;
            switch (slot)
            {
                case ActiveSkills.SlotSpeed:
                    duration = _balance.CrownSpeedSeconds * holdMultiplier;
                    cooldown = _balance.CrownSpeedCooldownSeconds;
                    break;
                case ActiveSkills.SlotSense:
                    duration = _balance.CrownSenseSeconds * holdMultiplier;
                    cooldown = _balance.CrownSenseCooldownSeconds;
                    break;
                default:
                    duration = _balance.CrownBreathSeconds * holdMultiplier;
                    cooldown = _balance.CrownBreathCooldownSeconds;
                    break;
            }

            if (!_activeSkills.TryActivate(slot, true, duration, cooldown))
            {
                float remaining = _activeSkills.CooldownRemaining(slot);
                ToastRequested?.Invoke(remaining > 0f ? $"Перезарядка: {ActiveSkills.CeilSeconds(remaining)} с" : "Навык уже активен", ToastKind.Default);
                return false;
            }

            ApplyBonuses();
            UpdateRichHighlight();
            ToastRequested?.Invoke(def.Name + "!", ToastKind.Gold);
            EffectsChanged?.Invoke();
            return true;
        }

        public bool TryCatchFish()
        {
            if (_fishEvent == null || _fishEvent.Stage != FishStage.Active)
            {
                return false;
            }

            return _fishEvent.TryCatch();
        }

        private float ReduceDelay(float baseSeconds)
        {
            if (_progression == null)
            {
                return baseSeconds;
            }

            float factor = 1f - Mathf.Clamp01(_progression.FisherDelayReductionBp / 10000f);
            return baseSeconds * factor;
        }

        private float FeverSecondsWithHold()
        {
            float holdMultiplier = 1f + (_progression != null ? _progression.HoldDurationBonusBp / 10000f : 0f);
            return _balance.FeverSeconds * holdMultiplier;
        }

        private void OnFishAppearedInternal()
        {
            _fishPosition = ComputeFishSpawnPosition();
            FishAppeared?.Invoke();
            ToastRequested?.Invoke("Золотая рыбка! Успейте поймать", ToastKind.Gold);
        }

        private void OnFishEscapedInternal()
        {
            FishEscaped?.Invoke();
            ToastRequested?.Invoke("Золотая рыбка уплыла", ToastKind.Default);
        }

        private void OnFishCaughtInternal()
        {
            FishCaught?.Invoke();
            _goals?.RegisterFishCaught();
            _activeSkills.StartFever(FeverSecondsWithHold());
            ToastRequested?.Invoke("Золотая рыбка!", ToastKind.Gold);
            int xp = (int)((((long)_balance.XpFishBase * (10000 + _progression.FisherXpBonusBp)) + 5000L) / 10000L);
            GrantXp(Mathf.Max(1, xp));
            EffectsChanged?.Invoke();
            SaveNow(true);
        }

        private Vector3 ComputeFishSpawnPosition()
        {
            Vector3 player = _walker != null ? _walker.transform.position : Vector3.zero;
            const float waterEdgeZ = 3.05f;
            float targetDistance = (_balance.FishAppearMinDistance + _balance.FishAppearMaxDistance) * 0.5f;
            float dz = waterEdgeZ - player.z;
            float dx = dz >= targetDistance ? 0f : Mathf.Sqrt(Mathf.Max(0f, (targetDistance * targetDistance) - (dz * dz)));
            float bestX = Mathf.Clamp(player.x + dx, -10.5f, 16.0f);
            float bestScore = -1f;
            for (int attempt = 0; attempt < 4; attempt++)
            {
                float sign = attempt < 2 ? 1f : -1f;
                float magnitude = attempt % 2 == 0 ? dx : targetDistance;
                float candidateX = Mathf.Clamp(player.x + (sign * magnitude), -10.5f, 16.0f);
                float ddx = candidateX - player.x;
                float distance = Mathf.Sqrt((ddx * ddx) + (dz * dz));
                // Prefer candidates close to the middle of the 6-10 m band.
                float score = -Mathf.Abs(distance - targetDistance);
                if (distance >= _balance.FishAppearMinDistance - 0.6f && distance <= _balance.FishAppearMaxDistance + 1.5f)
                {
                    score += 100f;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestX = candidateX;
                }
            }

            return new Vector3(bestX, FishY, waterEdgeZ);
        }

        private void UpdateRichHighlight()
        {
            bool active = _activeSkills != null && _activeSkills.HasRichSense;
            if (_richHighlightActive == active)
            {
                return;
            }

            _richHighlightActive = active;
            for (int i = 0; i < _deposits.Length; i++)
            {
                if (_deposits[i] != null)
                {
                    _deposits[i].SetHighlighted(active);
                }
            }

            for (int i = 0; i < _nuggets.Length; i++)
            {
                if (_nuggets[i] != null)
                {
                    _nuggets[i].SetHighlighted(active);
                }
            }

            for (int i = 0; i < _dynamicNuggets.Count; i++)
            {
                if (_dynamicNuggets[i] != null)
                {
                    _dynamicNuggets[i].SetHighlighted(active);
                }
            }
        }

        private void RefreshRichHighlightOnNewNugget(NuggetView nugget)
        {
            if (_richHighlightActive && nugget != null)
            {
                nugget.SetHighlighted(true);
            }
        }

        private void UpdateRichHintVisibility()
        {
            if (_richHint == null)
            {
                return;
            }

            bool show = _goals != null && _goals.IsCompleted(3) && !_richNestOpened;
            if (_richHint.activeSelf != show)
            {
                _richHint.SetActive(show);
            }
        }

        // ------------------------------------------------------------------ Save / load

        public bool SaveNow(bool showIndicator = true)
        {
            if (_saveStore == null || _ledger == null)
            {
                return false;
            }

            bool saved = _saveStore.Save(BuildSaveData());
            if (saved && showIndicator)
            {
                float now = Time.unscaledTime;
                if (now - _lastSaveToastTime >= SaveToastThrottleSeconds)
                {
                    _lastSaveToastTime = now;
                    ToastRequested?.Invoke("Сохранено", ToastKind.Default);
                }
            }

            return saved;
        }

        public void DeleteSave()
        {
            _saveStore?.Delete();
        }

        private SaveData BuildSaveData()
        {
            var data = new SaveData
            {
                playTimeSeconds = _playTimeSeconds,
                totalGoldDg = _ledger.TotalGoldDg,
                coins = _ledger.Coins,
                xp = _progression.Xp,
                level = _progression.Level,
                earnedPoints = _progression.EarnedPoints,
                spentPoints = _progression.SpentPoints,
                goldXpApplied = _progression.GoldXpApplied,
                upgradeLevels = _progression.GetUpgradeLevelsSnapshot(),
                skillRanks = _progression.GetSkillRanksSnapshot(),
                goalActiveIndex = _goals.ActiveIndex,
                goalCompleted = _goals.GetCompletedSnapshot(),
                goalPanGoldDg = _goals.PanGoldDg,
                goalWashedLoads = _goals.WashedLoads,
                goalNuggetsCollected = _goals.NuggetsCollected,
                goalRichTaken = _goals.RichTaken,
                goalSluiceInstalled = _goals.SluiceInstalled,
                goalPurchases = _goals.Purchases,
                goalSkillPointsSpent = _goals.SkillPointsSpent,
                goalTotalGoldDg = _goals.TotalGoldDg,
                goalSoftenRegistered = _goals.SoftenRegistered,
                goalDeepestDepthLayers = _goals.DeepestDepthLayers,
                fishCaught = _goals.FishCaught,
                panUsed = _panUsed,
                shovelUsed = _shovelUsed,
                sluiceUsed = _sluiceUsed,
                closingBonusGranted = _closingBonusGranted,
                bottomBonusGranted = _bottomBonusGranted,
                porogBonusGranted = _porogBonusGranted,
                richNestOpened = _richNestOpened,
                fishStage = (int)_fishEvent.Stage,
                fishTimeRemaining = _fishEvent.TimeRemaining
            };

            if (_walker != null)
            {
                Vector3 pos = _walker.transform.position;
                data.playerX = pos.x;
                data.playerY = pos.y;
                data.playerZ = pos.z;
                data.playerYaw = _walker.transform.eulerAngles.y;
                data.cameraPitch = _walker.PitchDegrees;
            }

            data.deposits = new DepositSave[_depositGrids.Length];
            for (int i = 0; i < _depositGrids.Length; i++)
            {
                DepositGridSnapshot snapshot = _depositGrids[i].GetSnapshot();
                data.deposits[i] = new DepositSave
                {
                    portionsRemaining = snapshot.PortionsRemaining,
                    softened = snapshot.Softened,
                    portionGoldDg = snapshot.PortionGoldDg,
                    initialPortions = snapshot.InitialPortions,
                    materials = snapshot.Materials,
                    depths = snapshot.Depths,
                    columnHeights = snapshot.ColumnHeights,
                    deepestDepthTaken = snapshot.DeepestDepthTaken
                };
            }

            data.nuggetsCollected = new bool[_nuggets.Length];
            for (int i = 0; i < _nuggets.Length; i++)
            {
                data.nuggetsCollected[i] = _nuggets[i] != null && _nuggets[i].IsCollected;
            }

            var dynamicSaves = new List<DynamicNuggetSave>();
            for (int i = 0; i < _dynamicNuggets.Count; i++)
            {
                NuggetView nugget = _dynamicNuggets[i];
                if (nugget == null)
                {
                    continue;
                }

                Vector3 pos = nugget.transform.position;
                dynamicSaves.Add(new DynamicNuggetSave
                {
                    x = pos.x,
                    y = pos.y,
                    z = pos.z,
                    goldDg = nugget.GoldDg,
                    collected = nugget.IsCollected
                });
            }

            data.dynamicNuggets = dynamicSaves.ToArray();

            var heapSaves = new List<HeapSave>();
            for (int i = 0; i < _heaps.Count; i++)
            {
                HeapEntry heap = _heaps.Heaps[i];
                heapSaves.Add(new HeapSave
                {
                    x = heap.X,
                    y = heap.Y,
                    z = heap.Z,
                    portionGoldDg = heap.PortionGoldDg.ToArray()
                });
            }

            // An unfinished pan portion returns to its source in the snapshot (never lost on exit/reload, GDD 8.2, 14.2).
            if (_playerTools != null && _playerTools.TryGetActivePanPortionSource(
                    out bool fromHeap,
                    out int depositIndex,
                    out int cellIndex,
                    out Vector3 heapPosition,
                    out long portionGoldDg))
            {
                if (fromHeap)
                {
                    HeapSave target = null;
                    for (int i = 0; i < heapSaves.Count; i++)
                    {
                        float dx = heapSaves[i].x - heapPosition.x;
                        float dz = heapSaves[i].z - heapPosition.z;
                        if ((dx * dx) + (dz * dz) < 0.2f)
                        {
                            target = heapSaves[i];
                            break;
                        }
                    }

                    if (target == null)
                    {
                        target = new HeapSave { x = heapPosition.x, y = heapPosition.y, z = heapPosition.z, portionGoldDg = Array.Empty<int>() };
                        heapSaves.Add(target);
                    }

                    var portions = new List<int>(target.portionGoldDg) { (int)Math.Min(int.MaxValue, portionGoldDg) };
                    target.portionGoldDg = portions.ToArray();
                }
                else if (depositIndex >= 0 && depositIndex < data.deposits.Length)
                {
                    int[] portions = data.deposits[depositIndex].portionsRemaining;
                    if (cellIndex >= 0 && cellIndex < portions.Length)
                    {
                        portions[cellIndex] += 1;
                    }
                }
            }

            data.heaps = heapSaves.ToArray();

            var sluiceSave = new SluiceSave
            {
                installed = IsSluiceInstalled,
                padIndex = IsSluiceInstalled && _installedPad != null ? Array.IndexOf(_anchors, _installedPad) : -1,
                washedLoadsCount = _sluiceCycle != null ? _sluiceCycle.WashedLoadsCount : 0
            };
            int loadCount = _sluiceCycle != null ? _sluiceCycle.LoadCount : 0;
            sluiceSave.loadGoldDg = new long[loadCount];
            sluiceSave.loadRemainingSeconds = new float[loadCount];
            sluiceSave.loadWashed = new bool[loadCount];
            for (int i = 0; i < loadCount; i++)
            {
                _sluiceCycle.GetLoad(i, out long loadGold, out float remaining, out bool washed);
                sluiceSave.loadGoldDg[i] = loadGold;
                sluiceSave.loadRemainingSeconds[i] = remaining;
                sluiceSave.loadWashed[i] = washed;
            }

            data.sluice = sluiceSave;
            return data;
        }

        private void LoadSavedGame()
        {
            if (_saveStore == null)
            {
                return;
            }

            SaveLoadResult result = _saveStore.Load();
            if (result.Loaded && result.Data != null)
            {
                ApplySaveData(result.Data);
            }
            else if (result.Failed)
            {
                _pendingLoadFailureNotice = true;
            }
        }

        private void ApplySaveData(SaveData data)
        {
            _ledger.Restore(data.totalGoldDg, data.coins);
            _progression.RestoreState(data.xp, data.level, data.earnedPoints, data.spentPoints, data.goldXpApplied, data.upgradeLevels, data.skillRanks);
            _goals.RestoreState(
                data.goalActiveIndex,
                data.goalCompleted,
                data.goalPanGoldDg,
                data.goalWashedLoads,
                data.goalNuggetsCollected,
                data.goalSluiceInstalled,
                data.goalRichTaken,
                data.goalPurchases,
                data.goalSkillPointsSpent,
                data.goalTotalGoldDg,
                data.goalSoftenRegistered || (data.goalCompleted != null && data.goalCompleted.Length > 7 && data.goalCompleted[7]),
                data.goalDeepestDepthLayers);
            _goals.RestoreFishCaught(data.fishCaught);
            _playTimeSeconds = Mathf.Max(0f, data.playTimeSeconds);
            _panUsed = data.panUsed;
            _shovelUsed = data.shovelUsed;
            _sluiceUsed = data.sluiceUsed;
            _closingBonusGranted = data.closingBonusGranted;
            _bottomBonusGranted = data.bottomBonusGranted || (data.goalCompleted != null && data.goalCompleted.Length > 8 && data.goalCompleted[8]);
            _porogBonusGranted = data.porogBonusGranted || (data.goalCompleted != null && data.goalCompleted.Length > 9 && data.goalCompleted[9]);
            _richNestOpened = data.richNestOpened;
            int restoredMountainDepth = 0;

            if (data.deposits != null)
            {
                for (int i = 0; i < _depositGrids.Length && i < data.deposits.Length; i++)
                {
                    DepositSave saved = data.deposits[i];
                    DepositGrid grid = _depositGrids[i];
                    if (saved == null)
                    {
                        continue;
                    }

                    bool restored = false;
                    if (saved.portionGoldDg != null && saved.portionGoldDg.Length == grid.CellCount
                        && saved.initialPortions != null && saved.initialPortions.Length == grid.CellCount
                        && saved.materials != null && saved.materials.Length == grid.CellCount
                        && saved.depths != null && saved.depths.Length == grid.CellCount
                        && saved.portionsRemaining != null && saved.portionsRemaining.Length == grid.CellCount)
                    {
                        var snapshot = new DepositGridSnapshot
                        {
                            PortionsRemaining = saved.portionsRemaining,
                            PortionGoldDg = saved.portionGoldDg,
                            InitialPortions = saved.initialPortions,
                            Materials = saved.materials,
                            Depths = saved.depths,
                            Softened = saved.softened,
                            ColumnHeights = saved.columnHeights,
                            DeepestDepthTaken = saved.deepestDepthTaken
                        };
                        restored = grid.RestoreSnapshot(snapshot);
                    }
                    else if (saved.portionsRemaining != null && saved.portionsRemaining.Length == grid.CellCount)
                    {
                        // v1/v2 fallback: flat deposits (rich pocket) had no per-cell snapshot.
                        grid.RestorePortions(saved.portionsRemaining);
                        grid.RestoreSoften(saved.softened);
                        restored = true;
                    }

                    if (restored)
                    {
                        _deposits[i].RefreshAll();
                        if (i == _mountainIndex)
                        {
                            restoredMountainDepth = grid.DeepestDepthTaken;
                        }
                    }
                }
            }

            if (restoredMountainDepth > _goals.DeepestDepthLayers)
            {
                _goals.RestoreDepthLayers(restoredMountainDepth);
            }

            _announcedDepthLayers = _mountainIndex >= 0 && _mountainIndex < _depositGrids.Length
                ? Math.Max(restoredMountainDepth, _depositGrids[_mountainIndex].DeepestDepthTaken)
                : 0;

            if (data.nuggetsCollected != null)
            {
                for (int i = 0; i < _nuggets.Length && i < data.nuggetsCollected.Length; i++)
                {
                    if (_nuggets[i] != null)
                    {
                        _nuggets[i].RestoreCollected(data.nuggetsCollected[i]);
                    }
                }
            }

            if (data.dynamicNuggets != null)
            {
                for (int i = 0; i < data.dynamicNuggets.Length; i++)
                {
                    DynamicNuggetSave saved = data.dynamicNuggets[i];
                    if (saved == null || saved.collected || saved.goldDg <= 0L)
                    {
                        continue;
                    }

                    RestoreDynamicNugget(new Vector3(saved.x, saved.y, saved.z), saved.goldDg);
                }
            }

            if (data.heaps != null)
            {
                for (int i = 0; i < data.heaps.Length; i++)
                {
                    HeapSave saved = data.heaps[i];
                    if (saved != null && saved.portionGoldDg != null && saved.portionGoldDg.Length > 0)
                    {
                        _heaps.RestoreHeap(saved.x, saved.y, saved.z, saved.portionGoldDg);
                    }
                }

                SyncHeapViews();
            }

            if (data.sluice != null && data.sluice.installed && data.sluice.padIndex >= 0 && data.sluice.padIndex < _anchors.Length && _sluiceView != null)
            {
                SluiceAnchorView pad = _anchors[data.sluice.padIndex];
                if (pad != null && !pad.IsOccupied)
                {
                    _sluiceView.PlaceAt(pad.transform);
                    pad.SetOccupied(true);
                    _installedPad = pad;
                }

                _sluiceCycle.ClearLoads();
                int count = Mathf.Min(
                    data.sluice.loadGoldDg != null ? data.sluice.loadGoldDg.Length : 0,
                    Mathf.Min(
                        data.sluice.loadRemainingSeconds != null ? data.sluice.loadRemainingSeconds.Length : 0,
                        data.sluice.loadWashed != null ? data.sluice.loadWashed.Length : 0));
                for (int i = 0; i < count; i++)
                {
                    _sluiceCycle.RestoreLoad(data.sluice.loadGoldDg[i], data.sluice.loadRemainingSeconds[i], data.sluice.loadWashed[i]);
                }

                _sluiceCycle.RestoreCounters(data.sluice.washedLoadsCount);
            }

            _fishEvent.SetDelays(ReduceDelay(_balance.FishInitialDelaySeconds), ReduceDelay(_balance.FishReturnDelaySeconds));
            _fishEvent.Restore((FishStage)Mathf.Clamp(data.fishStage, 0, 4), data.fishTimeRemaining);

            if (_walker != null)
            {
                var savedPosition = new Vector3(data.playerX, data.playerY, data.playerZ);
                Vector3 position = IsValidPlayerPosition(savedPosition) ? savedPosition : _respawnPosition;
                float yaw = position == savedPosition ? data.playerYaw : _respawnYaw;
                float pitch = position == savedPosition ? data.cameraPitch : 0f;
                _walker.RestorePose(position, yaw, pitch);
            }

            ApplyBonuses();
            UpdateRichHintVisibility();
            ApplyAct2GateState();
        }

        private void RestoreDynamicNugget(Vector3 position, long goldDg)
        {
            if (_nuggetTemplate == null || _dynamicRoot == null)
            {
                return;
            }

            NuggetView nugget = Instantiate(_nuggetTemplate, _dynamicRoot);
            nugget.gameObject.SetActive(true);
            nugget.transform.position = position;
            nugget.Configure(goldDg);
            nugget.Initialize();
            _dynamicNuggets.Add(nugget);
        }

        private bool IsValidPlayerPosition(Vector3 position)
        {
            if (position.x < -11.6f || position.x > 47.8f || position.z < -6.2f || position.z > 16.2f || position.y < -0.7f || position.y > 2.6f)
            {
                return false;
            }

            // Do not spawn inside solid geometry (deposit cells, rocks, trunks); fall back to the camp spawn.
            return !Physics.CheckSphere(position + (Vector3.up * 0.9f), 0.32f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        // ------------------------------------------------------------------ Lifecycle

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
            _activeSkills = new ActiveSkills();
            _activeSkills.ConfigureBonuses(_balance.CrownSpeedBonusBp, _balance.CrownBreathBonusBp);
            _heaps = new HeapStore(_balance.MaxHeaps, _balance.HeapMergeRadiusMeters);
            _fishEvent = new FishEvent(_balance.FishInitialDelaySeconds, _balance.FishCatchWindowSeconds, _balance.FishReturnDelaySeconds);
            _fishEvent.Appeared += OnFishAppearedInternal;
            _fishEvent.Escaped += OnFishEscapedInternal;
            _fishEvent.Caught += OnFishCaughtInternal;
            _saveStore = new SaveStore();

            _progression.Changed += OnProgressionChanged;
            _progression.LevelGained += OnLevelGained;
            _progression.UpgradePurchased += OnUpgradePurchased;
            _progression.SkillChanged += OnSkillChanged;
            _goals.GoalCompleted += OnGoalCompleted;
            _goals.ProgressChanged += OnGoalsProgressChanged;

            _depositGrids = new DepositGrid[_deposits.Length];
            _mountainIndex = -1;
            for (int i = 0; i < _deposits.Length; i++)
            {
                DepositView deposit = _deposits[i];
                DepositGrid grid = deposit.CreateGrid(_balance);
                _depositGrids[i] = grid;
                deposit.Initialize(grid);
                if (deposit.IsMountain)
                {
                    _mountainIndex = i;
                }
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

            LoadSavedGame();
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
            EffectsChanged?.Invoke();

            if (_pendingLoadFailureNotice)
            {
                _pendingLoadFailureNotice = false;
                ToastRequested?.Invoke("Не удалось загрузить сохранение — начинаем заново", ToastKind.Default);
            }
        }

        private void Update()
        {
            if (_ledger == null)
            {
                return;
            }

            if (Time.timeScale > 0f)
            {
                float dt = Time.deltaTime;
                _playTimeSeconds += dt;
                _autosaveTimer += dt;
                if (_autosaveTimer >= AutosaveIntervalSeconds)
                {
                    _autosaveTimer = 0f;
                    SaveNow(true);
                }

                if (_fishEvent != null)
                {
                    _fishEvent.Tick(dt);
                }

                if (_activeSkills != null && _activeSkills.Tick(dt))
                {
                    ApplyBonuses();
                    UpdateRichHighlight();
                    EffectsChanged?.Invoke();
                }

                if (_sluiceCycle != null && _sluiceCycle.Tick(dt))
                {
                    SluiceChanged?.Invoke();
                    _goals?.RegisterWashedLoads(_sluiceCycle.WashedLoadsCount);
                }
            }

            if (_playerTools != null)
            {
                _playerTools.Tick(Time.deltaTime);
            }
        }

        private void OnApplicationQuit()
        {
            SaveNow(false);
        }

        private void OnProgressionChanged()
        {
            ApplyBonuses();
            _fishEvent?.SetDelays(ReduceDelay(_balance.FishInitialDelaySeconds), ReduceDelay(_balance.FishReturnDelaySeconds));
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
            SaveNow(true);
        }

        private void OnSkillChanged(int index)
        {
            _goals?.RegisterSkillPointsSpent(_progression.SpentPoints);
            SkillChanged?.Invoke(index);
            SaveNow(true);
        }

        private void OnGoalCompleted(int index)
        {
            switch (index)
            {
                case 1:
                    ToastRequested?.Invoke("Открыто: Лопата (3) и Желоб (B)", ToastKind.Default);
                    ToolUnlockChanged?.Invoke();
                    break;
                case 2:
                    _fishEvent.Unlock();
                    break;
                case 3:
                    UpdateRichHintVisibility();
                    break;
                case 6:
                    if (!_closingBonusGranted)
                    {
                        _closingBonusGranted = true;
                        GrantXp(_balance.XpCloseVerkhovye);
                        _progression.GrantBonusPoint();
                    }

                    // Full version: the Verkhovye is closed, the boulder jam is cleared and the Act 2 tools open.
                    ApplyAct2GateState();
                    ToolUnlockChanged?.Invoke();
                    ToastRequested?.Invoke("Завал разобран · открыт «Порог»: Эжектор (4) и Гидромонитор (5)", ToastKind.Default);
                    break;
                case 8:
                    // Reaching the bottom of the Gold Mountain: one-time XP bonus.
                    if (!_bottomBonusGranted)
                    {
                        _bottomBonusGranted = true;
                        GrantXp(_balance.XpMountainBottom);
                        ToastRequested?.Invoke($"Дно горы! Золотая жила вскрыта · +{_balance.XpMountainBottom} XP", ToastKind.Xp);
                    }

                    break;
                case 9:
                    if (!_porogBonusGranted)
                    {
                        _porogBonusGranted = true;
                        GrantXp(_balance.XpClosePorog);
                        _progression.GrantBonusPoint();
                    }

                    break;
            }

            GoalCompleted?.Invoke(index);
            SaveNow(true);
        }

        /// <summary>The boulder jam is solid while the 1 kg goal is open and disappears once it is completed.</summary>
        private void ApplyAct2GateState()
        {
            if (_act2Gate != null)
            {
                _act2Gate.SetActive(_goals == null || !_goals.IsCompleted(6));
            }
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
                _sluiceCycle.ApplyUpgrades(_progression.SluiceCapacity, SluiceWashSeconds);
            }

            if (_walker != null)
            {
                int movementBp = _activeSkills != null ? _activeSkills.MovementBonusBp : 0;
                _walker.SpeedMultiplier = _progression.WalkSpeedMultiplier * (1f + (movementBp / 10000f));
                _walker.WaterSlowdownReductionBp = _progression.WaterSlowdownReductionBp;
                _walker.IgnoreWaterSlowdown = _activeSkills != null && _activeSkills.HasWaterImmunity;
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
