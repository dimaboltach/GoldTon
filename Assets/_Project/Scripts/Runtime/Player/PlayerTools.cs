using System;
using System.Collections.Generic;
using GoldTon.Deposits;
using GoldTon.Economy;
using GoldTon.UI;
using GoldTon.Washing;
using GoldTon.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoldTon.Player
{
    /// <summary>
    /// Gameplay input and interaction for hands, pan, shovel, build mode and remove mode.
    /// Tick is driven by GameSession; HUD state is pushed as an event only when it changes.
    /// </summary>
    public sealed class PlayerTools : MonoBehaviour
    {
        private const float MessageLatchSeconds = 1.6f;
        private const string MessageSluiceFull = "Желоб полон — заберите концентрат (E)";
        private const string MessageRemoveNotEmpty = "Сначала заберите концентрат (E)";
        private const string MessageAimAtEquipment = "Наведитесь на своё оборудование";
        private const string MessageNoWater = "Нужна вода";
        private const string MessageShovelFull = "Лопата полна — загрузите в желоб";
        private const string TextBuildStatus = "Режим строительства";
        private const string TextRemoveStatus = "Убрать желоб";
        private const string TextRemoveAction = "Убрать";
        private const string TextCancelAction = "Отмена";
        private const string MessageHeapDumped = "Порода высыпана в кучу";
        private const string MessageShovelLocked = "Лопата откроется после цели «Промыть по-настоящему»";
        private const string MessageFishFar = "Подойдите ближе к золотой рыбке";
        private const string MessagePanNoClay = "Лоток не берёт глину";
        private const string MessagePanHardDense = "Твёрдая порода — сначала размягчите (гидромонитор, слот 5)";
        private const string MessageShovelHardRock = "Порода слишком плотная — размягчите гидромонитором (слот 5)";
        private const string MessageEjectorNoWater = "Эжектор работает у воды";
        private const string MessageClayNeedsMonitor = "Глину размягчает только гидромонитор (слот 5)";
        private const string MessageAlreadySoftened = "Порода уже размягчена — берите эжектор или лопату";
        private const string MessageNothingToSoften = "Здесь нечего размывать — порода рыхлая";

        private static readonly string[] LockedSlotMessages =
        {
            "Эжектор откроется в Акте 2",
            "Гидромонитор откроется в Акте 2",
            "Гидрофреза откроется в Акте 3",
            "Драга откроется в Акте 4"
        };

        private sealed class HudDraft
        {
            public bool IsHand;
            public bool IsRing;
            public float RingProgress;
            public bool IsWashLabel;
            public HudHintKind HintKind = HudHintKind.None;
            public string TitleMain;
            public string TitleRest;
            public string Status;
            public float HintProgress = -1f;
            public readonly List<HudHintRow> Rows = new List<HudHintRow>();

            public bool IsWarning => HintKind == HudHintKind.Warning;

            public void Reset()
            {
                IsHand = false;
                IsRing = false;
                RingProgress = 0f;
                IsWashLabel = false;
                ClearHint();
            }

            public void ClearHint()
            {
                HintKind = HudHintKind.None;
                TitleMain = null;
                TitleRest = null;
                Status = null;
                HintProgress = -1f;
                Rows.Clear();
            }

            public void SetSimpleRow(HudHintRow row)
            {
                ClearHint();
                HintKind = HudHintKind.Simple;
                Rows.Add(row);
            }

            public void SetSimpleRows(params HudHintRow[] rows)
            {
                ClearHint();
                HintKind = HudHintKind.Simple;
                Rows.AddRange(rows);
            }

            public void SetWarningRow(string text)
            {
                ClearHint();
                HintKind = HudHintKind.Warning;
                Rows.Add(new HudHintRow(HudHintSegment.PlainText(text)));
            }

            public void SetHint(HudHintKind kind, string titleMain, string titleRest)
            {
                ClearHint();
                HintKind = kind;
                TitleMain = titleMain;
                TitleRest = titleRest;
            }

            public HudState ToState()
            {
                return new HudState(
                    IsHand,
                    IsRing,
                    RingProgress,
                    IsWashLabel,
                    HintKind,
                    TitleMain,
                    TitleRest,
                    Status,
                    HintProgress,
                    Rows.ToArray());
            }
        }

        private struct AimInfo
        {
            public bool HasHit;
            public Vector3 HitPoint;
            public float Distance;
            public int DepositIndex;
            public int CellIndex;
            public bool HasDepositCell;
            public NuggetView Nugget;
            public SluiceAnchorView Pad;
            public bool HasInstalledSluice;
            public bool HasHeap;
            public int HeapIndex;
            public bool IsFish;
        }

        private GameSession _session;
        private Camera _camera;
        private FirstPersonWalker _walker;
        private BalanceConfig _balance;
        private WaterArea _waterArea;
        private SluiceView _sluiceView;
        private SluiceAnchorView[] _anchors = Array.Empty<SluiceAnchorView>();
        private NuggetView[] _nuggets = Array.Empty<NuggetView>();
        private InputAction _primaryAction;
        private InputAction _secondaryAction;
        private InputAction _interactAction;
        private InputAction _removeAction;
        private InputAction _escapeAction;
        private InputAction _scrollAction;
        private InputAction _slot1Action;
        private InputAction _slot2Action;
        private InputAction _slot3Action;
        private InputAction _slot4Action;
        private InputAction _slot5Action;
        private InputAction _slot6Action;
        private InputAction _slot7Action;
        private InputAction _crownQAction;
        private InputAction _crownFAction;
        private InputAction _crownRAction;

        private readonly HudDraft _draft = new HudDraft();
        private ToolId _lastTool = ToolId.Hands;
        private bool _isInitialized;

        private bool _panPortionActive;
        private long _panPortionGoldDg;
        private float _panProgressSeconds;
        private int _panDepositIndex = -1;
        private int _panCellIndex = -1;
        private bool _panFromRich;
        private bool _panFromHeap;
        private Vector3 _panHeapPosition;

        private bool _shovelHasLoad;
        private long _shovelLoadGoldDg;
        private int _shovelLoadPortions;
        private bool _shovelFromRich;
        private float _digProgressSeconds;
        private int _digDepositIndex = -1;
        private int _digCellIndex = -1;
        private int _digHeapIndex = -1;

        private NuggetView _pickupNugget;
        private float _pickupProgressSeconds;

        private string _messageText;
        private float _messageSecondsRemaining;
        private bool _waitForPrimaryRelease;

        // Act 2 tools (hydromonitor / ejector) progress and cooldown state.
        private float _burstCooldownRemaining;
        private float _soakProgressSeconds;
        private int _soakDepositIndex = -1;
        private int _soakCellIndex = -1;
        private float _suckProgressSeconds;
        private int _suckDepositIndex = -1;
        private int _suckCellIndex = -1;
        private float _blowProgressSeconds;
        private int _blowDepositIndex = -1;
        private int _blowCellIndex = -1;

        public bool HasShovelLoad => _shovelHasLoad;

        public long ShovelLoadGoldDg => _shovelLoadGoldDg;

        public bool HasPanPortion => _panPortionActive;

        public void Initialize(
            GameSession session,
            Camera playerCamera,
            FirstPersonWalker walker,
            BalanceConfig balance,
            WaterZone waterZone,
            SluiceAnchorView[] anchors,
            SluiceView sluiceView,
            NuggetView[] nuggets)
        {
            if (_isInitialized)
            {
                return;
            }

            _session = session;
            _camera = playerCamera;
            _walker = walker;
            _balance = balance;
            _waterArea = waterZone != null ? waterZone.Area : new WaterArea(Vector2.zero, Vector2.zero);
            _anchors = anchors ?? Array.Empty<SluiceAnchorView>();
            _sluiceView = sluiceView;
            _nuggets = nuggets ?? Array.Empty<NuggetView>();
            _lastTool = _session.SelectedTool;

            _primaryAction = new InputAction("Primary", InputActionType.Button, "<Mouse>/leftButton");
            _secondaryAction = new InputAction("Secondary", InputActionType.Button, "<Mouse>/rightButton");
            _interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            _removeAction = new InputAction("Remove", InputActionType.Button, "<Keyboard>/x");
            _escapeAction = new InputAction("Escape", InputActionType.Button, "<Keyboard>/escape");
            _scrollAction = new InputAction("Scroll", InputActionType.Value, "<Mouse>/scroll", expectedControlType: "Vector2");
            _slot1Action = new InputAction("Slot1", InputActionType.Button, "<Keyboard>/1");
            _slot2Action = new InputAction("Slot2", InputActionType.Button, "<Keyboard>/2");
            _slot3Action = new InputAction("Slot3", InputActionType.Button, "<Keyboard>/3");
            _slot4Action = new InputAction("Slot4", InputActionType.Button, "<Keyboard>/4");
            _slot5Action = new InputAction("Slot5", InputActionType.Button, "<Keyboard>/5");
            _slot6Action = new InputAction("Slot6", InputActionType.Button, "<Keyboard>/6");
            _slot7Action = new InputAction("Slot7", InputActionType.Button, "<Keyboard>/7");
            _crownQAction = new InputAction("CrownQ", InputActionType.Button, "<Keyboard>/q");
            _crownFAction = new InputAction("CrownF", InputActionType.Button, "<Keyboard>/f");
            _crownRAction = new InputAction("CrownR", InputActionType.Button, "<Keyboard>/r");

            EnableActions();
            _isInitialized = true;
        }

        /// <summary>
        /// Exposes the unfinished pan portion source so the save snapshot can return it (GDD 8.2, 14.2).
        /// </summary>
        public bool TryGetActivePanPortionSource(out bool fromHeap, out int depositIndex, out int cellIndex, out Vector3 heapPosition, out long portionGoldDg)
        {
            fromHeap = _panFromHeap;
            depositIndex = _panDepositIndex;
            cellIndex = _panCellIndex;
            heapPosition = _panHeapPosition;
            portionGoldDg = _panPortionGoldDg;
            return _panPortionActive && _panPortionGoldDg > 0L;
        }

        public void Tick(float deltaTime)
        {
            if (!_isInitialized || _session == null || _balance == null)
            {
                return;
            }

            TickMessage(deltaTime);

            if (_session.IsMenuOpen)
            {
                // A full-screen menu (Tab / K / B / Esc / final) pauses the world and owns the input.
                ResetTransientProgress();
                _session.ReportHudState(HudState.Idle);
                return;
            }

            if (_walker == null || !_walker.IsCursorLocked)
            {
                ResetTransientProgress();
                if (_primaryAction.WasPressedThisFrame())
                {
                    _walker?.LockCursor();
                }

                _session.ReportHudState(HudState.Idle);
                return;
            }

            HandleToolInput();

            if (_burstCooldownRemaining > 0f)
            {
                _burstCooldownRemaining = Mathf.Max(0f, _burstCooldownRemaining - deltaTime);
            }

            if (_escapeAction.WasPressedThisFrame())
            {
                // In placement / removal modes Esc cancels the mode. Otherwise the Esc pause menu is opened by MenuView.
                if (_session.IsBuildMode || _session.IsRemoveMode)
                {
                    _session.CancelModes();
                    ClearMessage();
                }
            }

            HandleModeInput();

            if (_session.IsBuildMode)
            {
                TickBuildMode(deltaTime);
                return;
            }

            if (_session.IsRemoveMode)
            {
                TickRemoveMode();
                return;
            }

            float aimRange = _balance.InteractionRangeMeters;
            if (_session.SelectedTool == ToolId.Hydromonitor)
            {
                aimRange = _session.HydromonitorRangeMeters;
            }
            else if (_session.SelectedTool == ToolId.Ejector)
            {
                aimRange = _session.EjectorRangeMeters;
            }

            TickNormal(ResolveAim(aimRange), deltaTime);
        }

        private void HandleToolInput()
        {
            if (_slot1Action.WasPressedThisFrame())
            {
                _session.SelectTool(ToolId.Hands);
            }

            if (_slot2Action.WasPressedThisFrame())
            {
                _session.SelectTool(ToolId.Pan);
            }

            if (_slot3Action.WasPressedThisFrame())
            {
                if (_session.IsToolUnlocked(ToolId.Shovel))
                {
                    _session.SelectTool(ToolId.Shovel);
                }
                else
                {
                    _session.Notify(MessageShovelLocked);
                }
            }

            if (_slot4Action.WasPressedThisFrame())
            {
                if (_session.IsToolUnlocked(ToolId.Ejector))
                {
                    _session.SelectTool(ToolId.Ejector);
                }
                else
                {
                    _session.Notify(LockedSlotMessages[0]);
                }
            }

            if (_slot5Action.WasPressedThisFrame())
            {
                if (_session.IsToolUnlocked(ToolId.Hydromonitor))
                {
                    _session.SelectTool(ToolId.Hydromonitor);
                }
                else
                {
                    _session.Notify(LockedSlotMessages[1]);
                }
            }

            if (_slot6Action.WasPressedThisFrame())
            {
                _session.Notify(LockedSlotMessages[2]);
            }

            if (_slot7Action.WasPressedThisFrame())
            {
                _session.Notify(LockedSlotMessages[3]);
            }

            if (_crownQAction.WasPressedThisFrame())
            {
                _session.TryActivateCrown(0);
            }

            if (_crownFAction.WasPressedThisFrame())
            {
                _session.TryActivateCrown(1);
            }

            if (_crownRAction.WasPressedThisFrame())
            {
                _session.TryActivateCrown(2);
            }

            Vector2 scroll = _scrollAction.ReadValue<Vector2>();
            if (scroll.y > 0.01f)
            {
                _session.CycleTool(1);
            }
            else if (scroll.y < -0.01f)
            {
                _session.CycleTool(-1);
            }

            if (_session.SelectedTool != _lastTool)
            {
                _lastTool = _session.SelectedTool;
                ResetTransientProgress();
            }
        }

        private void HandleModeInput()
        {
            // Build placement is started from the B menu (see MenuView); X toggles the removal mode here.
            if (_removeAction.WasPressedThisFrame())
            {
                ClearMessage();
                if (_session.IsRemoveMode)
                {
                    _session.CancelModes();
                }
                else
                {
                    _session.CancelModes();
                    ResetTransientProgress();
                    _session.EnterRemoveMode();
                }
            }
        }

        private void TickBuildMode(float deltaTime)
        {
            ResetTransientProgress();
            if (_secondaryAction.WasPressedThisFrame())
            {
                _session.CancelModes();
                ClearMessage();
                _session.ReportHudState(HudState.Idle);
                return;
            }

            AimInfo aim = ResolveAim();
            _session.SetBuildPreview(aim.Pad);

            if (_primaryAction.WasPressedThisFrame() && aim.Pad != null && _session.CanPlaceSluiceAt(aim.Pad))
            {
                if (_session.TryInstallSluice(aim.Pad))
                {
                    ClearMessage();
                    _session.ReportHudState(HudState.Idle);
                    return;
                }
            }

            _draft.Reset();
            _draft.SetHint(HudHintKind.Simple, null, null);
            _draft.Status = TextBuildStatus;
            _draft.Rows.Add(new HudHintRow(
                HudHintSegment.KeyText("ЛКМ", "поставить"),
                HudHintSegment.Separator("·"),
                HudHintSegment.KeyText("ПКМ", TextCancelAction)));
            ReportDraft();
        }

        private void TickRemoveMode()
        {
            ResetTransientProgress();
            if (_secondaryAction.WasPressedThisFrame())
            {
                _session.CancelModes();
                ClearMessage();
                _session.ReportHudState(HudState.Idle);
                return;
            }

            AimInfo aim = ResolveAim();
            if (!aim.HasInstalledSluice)
            {
                _session.SetRemovalHighlight(false);
                _draft.Reset();
                _draft.SetSimpleRows(
                    new HudHintRow(HudHintSegment.PlainText(MessageAimAtEquipment)),
                    new HudHintRow(HudHintSegment.KeyText("ПКМ", TextCancelAction)));
                ReportDraft();
                return;
            }

            _session.SetRemovalHighlight(true);
            if (_primaryAction.WasPressedThisFrame())
            {
                if (_session.CanRemoveSluiceNow())
                {
                    if (_session.TryRemoveInstalledSluice())
                    {
                        ClearMessage();
                        _session.ReportHudState(HudState.Idle);
                        return;
                    }
                }
                else
                {
                    ShowMessage(MessageRemoveNotEmpty);
                }
            }

            _draft.Reset();
            _draft.SetHint(HudHintKind.Simple, null, null);
            _draft.Status = TextRemoveStatus;
            _draft.Rows.Add(new HudHintRow(
                HudHintSegment.KeyText("ЛКМ", TextRemoveAction),
                HudHintSegment.Separator("·"),
                HudHintSegment.KeyText("ПКМ", TextCancelAction)));
            ReportDraft();
        }

        private void TickNormal(AimInfo aim, float deltaTime)
        {
            _draft.Reset();

            // After dumping a shovel load the still-held LMB must not instantly start digging the new heap.
            if (_waitForPrimaryRelease)
            {
                if (!_primaryAction.IsPressed())
                {
                    _waitForPrimaryRelease = false;
                }
                else
                {
                    ReportDraft();
                    return;
                }
            }

            if (_interactAction.WasPressedThisFrame() && aim.HasInstalledSluice)
            {
                if (_session.CollectSluiceConcentrate() > 0)
                {
                    ClearMessage();
                }
            }

            switch (_session.SelectedTool)
            {
                case ToolId.Hands:
                    TickHands(aim, deltaTime);
                    break;
                case ToolId.Pan:
                    TickPan(aim, deltaTime);
                    break;
                case ToolId.Shovel:
                    TickShovel(aim, deltaTime);
                    break;
                case ToolId.Ejector:
                    TickEjector(aim, deltaTime);
                    break;
                case ToolId.Hydromonitor:
                    TickHydromonitor(aim, deltaTime);
                    break;
            }

            bool isPanWashing = _panPortionActive && _draft.IsRing;
            if (aim.HasInstalledSluice && !_draft.IsWarning && !isPanWashing && _draft.HintKind == HudHintKind.None)
            {
                ApplySluiceCard();
            }

            ReportDraft();
        }

        private void TickHands(AimInfo aim, float deltaTime)
        {
            ResetDig();

            // Golden fish (GDD 6.5): hands only, within 2.5 m, LMB while aiming at it during the catch window.
            if (aim.IsFish && _session.FishEvent != null && _session.FishEvent.IsActive)
            {
                _pickupNugget = null;
                _pickupProgressSeconds = 0f;
                _draft.IsHand = true;
                float fishDistance = InteractionRules.HorizontalDistance(GetPlayerPosition(), _session.FishPosition);
                if (fishDistance <= _session.FishCatchRangeMeters)
                {
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "Поймать золотую рыбку")));
                    if (_primaryAction.WasPressedThisFrame())
                    {
                        _session.TryCatchFish();
                        _draft.IsHand = false;
                        _draft.ClearHint();
                    }
                }
                else
                {
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText(MessageFishFar)));
                }

                return;
            }

            bool canPickup = aim.Nugget != null
                && aim.Nugget.isActiveAndEnabled
                && !aim.Nugget.IsCollected
                && InteractionRules.CanPickupNugget(GetPlayerPosition(), aim.Nugget.transform.position, _session.PickupRadiusMeters);

            if (!canPickup)
            {
                _pickupNugget = null;
                _pickupProgressSeconds = 0f;
                return;
            }

            _draft.IsHand = true;
            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "Подобрать самородок")));

            if (!_primaryAction.IsPressed())
            {
                _pickupNugget = null;
                _pickupProgressSeconds = 0f;
                return;
            }

            if (_pickupNugget != aim.Nugget)
            {
                _pickupNugget = aim.Nugget;
                _pickupProgressSeconds = 0f;
            }

            _pickupProgressSeconds += deltaTime;
            if (_pickupProgressSeconds >= _session.PickupSeconds)
            {
                _session.TryCollectNugget(aim.Nugget);
                _pickupNugget = null;
                _pickupProgressSeconds = 0f;
                _draft.IsHand = false;
                _draft.ClearHint();
            }
        }

        private void TickPan(AimInfo aim, float deltaTime)
        {
            ResetDig();
            ResetPickup();

            Vector3 playerPosition = GetPlayerPosition();
            bool isNearWater = InteractionRules.IsNearWater(_waterArea, playerPosition, _balance.WaterRangeMeters);
            bool hasCell = aim.HasDepositCell && !_session.GetCell(aim.DepositIndex, aim.CellIndex).IsEmpty;
            DepositGrid targetGrid = hasCell ? _session.DepositGrids[aim.DepositIndex] : null;
            bool panAllowed = hasCell && targetGrid.CanPanTake(aim.CellIndex);
            string panBlockMessage = null;
            if (hasCell && !panAllowed)
            {
                panBlockMessage = _session.GetCell(aim.DepositIndex, aim.CellIndex).Material == DepositMaterial.Clay ? MessagePanNoClay : MessagePanHardDense;
            }

            bool hasHeapTarget = aim.HasHeap && aim.HeapIndex >= 0 && aim.HeapIndex < _session.Heaps.Count;
            bool hasTarget = panAllowed || hasHeapTarget;

            if (_secondaryAction.WasPressedThisFrame() && _panPortionActive)
            {
                ReturnPanPortion();
            }

            if (!_panPortionActive && hasTarget && isNearWater && _primaryAction.IsPressed())
            {
                if (hasHeapTarget)
                {
                    TryStartPanPortionFromHeap(aim.HeapIndex);
                }
                else
                {
                    TryStartPanPortion(aim.DepositIndex, aim.CellIndex);
                }
            }

            if (_panPortionActive)
            {
                float duration = _session.PanWashSeconds;
                float progress = Mathf.Clamp01(_panProgressSeconds / duration);

                if (!isNearWater)
                {
                    _draft.IsRing = true;
                    _draft.RingProgress = progress;
                    _draft.SetWarningRow(MessageNoWater);
                    return;
                }

                if (_primaryAction.IsPressed())
                {
                    _panProgressSeconds += deltaTime;
                    _draft.IsRing = true;
                    _draft.RingProgress = Mathf.Clamp01(_panProgressSeconds / duration);
                    _draft.IsWashLabel = true;

                    if (_panProgressSeconds >= duration)
                    {
                        _session.CreditPanGold(_panPortionGoldDg, _panFromRich);
                        DiscardPanPortion();

                        bool startedNext = hasHeapTarget
                            ? TryStartPanPortionFromHeap(aim.HeapIndex)
                            : (panAllowed && TryStartPanPortion(aim.DepositIndex, aim.CellIndex));
                        if (hasTarget && _primaryAction.IsPressed() && startedNext)
                        {
                            _draft.IsRing = true;
                            _draft.RingProgress = 0f;
                            _draft.IsWashLabel = true;
                            _draft.ClearHint();
                            return;
                        }

                        _draft.IsRing = false;
                        _draft.IsWashLabel = false;
                        if (hasTarget)
                        {
                            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "зачерпнуть")));
                        }
                    }

                    return;
                }

                _draft.IsRing = true;
                _draft.RingProgress = progress;
                _draft.IsWashLabel = false;
                _draft.SetSimpleRows(
                    new HudHintRow(HudHintSegment.PlainText("Удерживайте ЛКМ, чтобы промыть породу")),
                    new HudHintRow(HudHintSegment.KeyText("ПКМ", "слить хвосты")));
                return;
            }

            if (hasCell && !panAllowed)
            {
                _draft.SetWarningRow(panBlockMessage);
                return;
            }

            if (hasTarget)
            {
                if (!isNearWater)
                {
                    _draft.SetWarningRow(MessageNoWater);
                }
                else
                {
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "зачерпнуть")));
                }
            }
        }

        private void TickShovel(AimInfo aim, float deltaTime)
        {
            ResetPickup();

            if (aim.HasInstalledSluice)
            {
                ResetDig();
                if (_primaryAction.WasPressedThisFrame() && _shovelHasLoad)
                {
                    if (_session.TryAddSluiceLoad(_shovelLoadGoldDg, _shovelFromRich))
                    {
                        ClearShovelLoad();
                        ClearMessage();
                    }
                    else
                    {
                        ShowMessage(MessageSluiceFull);
                        _draft.SetWarningRow(MessageSluiceFull);
                    }
                }

                return;
            }

            if (_shovelHasLoad)
            {
                ResetDig();
                _draft.SetWarningRow(MessageShovelFull);
                _draft.Rows.Add(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "высыпать в кучу")));
                if (_primaryAction.WasPressedThisFrame() && aim.HasHit && !aim.HasDepositCell && aim.Pad == null && !aim.IsFish && aim.Nugget == null)
                {
                    _session.DumpHeap(aim.HitPoint, _shovelLoadGoldDg, Mathf.Max(1, _shovelLoadPortions), out _);
                    ClearShovelLoad();
                    ShowMessage(MessageHeapDumped);
                    _waitForPrimaryRelease = true;
                }

                return;
            }

            if (aim.HasHeap)
            {
                TickShovelFromHeap(aim, deltaTime);
                return;
            }

            bool hasCell = aim.HasDepositCell && !_session.GetCell(aim.DepositIndex, aim.CellIndex).IsEmpty;
            bool isInDigRange = hasCell && InteractionRules.IsWithinRange(aim.Distance, _balance.ShovelRangeMeters);
            if (!isInDigRange)
            {
                ResetDig();
                return;
            }

            if (!_session.DepositGrids[aim.DepositIndex].CanShovelTake(aim.CellIndex))
            {
                ResetDig();
                _draft.SetWarningRow(MessageShovelHardRock);
                return;
            }

            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "копнуть")));
            if (!_primaryAction.IsPressed())
            {
                ResetDig();
                return;
            }

            if (_digDepositIndex != aim.DepositIndex || _digCellIndex != aim.CellIndex)
            {
                _digDepositIndex = aim.DepositIndex;
                _digCellIndex = aim.CellIndex;
                _digHeapIndex = -1;
                _digProgressSeconds = 0f;
            }

            _digProgressSeconds += deltaTime;
            float duration = _session.ShovelDigSeconds;
            _draft.IsRing = true;
            _draft.RingProgress = Mathf.Clamp01(_digProgressSeconds / duration);

            if (_digProgressSeconds < duration)
            {
                return;
            }

            long goldDg = _session.TakeShovelLoadFromCell(aim.DepositIndex, aim.CellIndex, out int portionsTaken);
            ResetDig();
            if (goldDg > 0)
            {
                _shovelHasLoad = true;
                _shovelLoadGoldDg = goldDg;
                _shovelLoadPortions = Mathf.Max(1, portionsTaken);
                _shovelFromRich = _session.Deposits[aim.DepositIndex].IsRich;
                _draft.IsRing = false;
                _draft.RingProgress = 0f;
                _draft.SetWarningRow(MessageShovelFull);
                _draft.Rows.Add(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "высыпать в кучу")));
            }
        }

        private void TickShovelFromHeap(AimInfo aim, float deltaTime)
        {
            if (!InteractionRules.IsWithinRange(aim.Distance, _balance.ShovelRangeMeters))
            {
                ResetDig();
                return;
            }

            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "копнуть")));
            if (!_primaryAction.IsPressed())
            {
                ResetDig();
                return;
            }

            if (_digHeapIndex != aim.HeapIndex)
            {
                _digDepositIndex = -1;
                _digCellIndex = -1;
                _digHeapIndex = aim.HeapIndex;
                _digProgressSeconds = 0f;
            }

            _digProgressSeconds += deltaTime;
            float duration = _session.ShovelDigSeconds;
            _draft.IsRing = true;
            _draft.RingProgress = Mathf.Clamp01(_digProgressSeconds / duration);
            if (_digProgressSeconds < duration)
            {
                return;
            }

            long goldDg = _session.TakeShovelLoadFromHeap(aim.HeapIndex, out int portionsTaken);
            ResetDig();
            if (goldDg > 0L)
            {
                _shovelHasLoad = true;
                _shovelLoadGoldDg = goldDg;
                _shovelLoadPortions = Mathf.Max(1, portionsTaken);
                _shovelFromRich = false;
                _draft.IsRing = false;
                _draft.RingProgress = 0f;
                _draft.SetWarningRow(MessageShovelFull);
                _draft.Rows.Add(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "высыпать в кучу")));
            }
        }

        private void ClearShovelLoad()
        {
            _shovelHasLoad = false;
            _shovelLoadGoldDg = 0L;
            _shovelLoadPortions = 0;
            _shovelFromRich = false;
        }

        // ------------------------------------------------------------------ Act 2 tools: hydromonitor & ejector

        private void TickHydromonitor(AimInfo aim, float deltaTime)
        {
            ResetDig();
            ResetPickup();
            ResetSuckProgress();

            bool hasCell = aim.HasDepositCell && !_session.GetCell(aim.DepositIndex, aim.CellIndex).IsEmpty;
            bool inRange = hasCell && InteractionRules.IsWithinRange(aim.Distance, _session.HydromonitorRangeMeters);
            DepositGrid grid = hasCell ? _session.DepositGrids[aim.DepositIndex] : null;

            // RMB: area burst with a cooldown — softens every hard cell around the aimed cell at once.
            if (_secondaryAction.WasPressedThisFrame() && inRange)
            {
                if (_burstCooldownRemaining > 0f)
                {
                    ShowMessage($"Залп перезаряжается: {Mathf.CeilToInt(_burstCooldownRemaining)} с");
                }
                else
                {
                    Vector3 center = _session.Deposits[aim.DepositIndex].GetCellWorldPosition(aim.CellIndex);
                    int softened = _session.SoftenCellsInRadius(aim.DepositIndex, center, _session.HydromonitorBurstRadiusMeters);
                    _burstCooldownRemaining = _session.HydromonitorBurstCooldownSeconds;
                    ShowMessage(softened > 0 ? $"Залп: размягчено ячеек — {softened}" : "Здесь нечего размывать");
                }
            }

            if (!inRange || grid == null)
            {
                ResetSoakProgress();
                return;
            }

            if (!grid.CanSoften(aim.CellIndex))
            {
                ResetSoakProgress();
                if (_session.GetCell(aim.DepositIndex, aim.CellIndex).IsSoftenable)
                {
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText(MessageAlreadySoftened)));
                }
                else
                {
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText(MessageNothingToSoften)));
                }

                return;
            }

            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "удерживайте — размыть породу")));
            if (_burstCooldownRemaining > 0f)
            {
                _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"Залп: {Mathf.CeilToInt(_burstCooldownRemaining)} с")));
            }
            else
            {
                _draft.Rows.Add(new HudHintRow(HudHintSegment.KeyText("ПКМ", "залп по области")));
            }

            if (!_primaryAction.IsPressed())
            {
                ResetSoakProgress();
                return;
            }

            if (_soakDepositIndex != aim.DepositIndex || _soakCellIndex != aim.CellIndex)
            {
                _soakDepositIndex = aim.DepositIndex;
                _soakCellIndex = aim.CellIndex;
                _soakProgressSeconds = 0f;
            }

            _soakProgressSeconds += deltaTime;
            float duration = _session.HydromonitorSoftenSeconds;
            _draft.IsRing = true;
            _draft.RingProgress = Mathf.Clamp01(_soakProgressSeconds / duration);
            if (_soakProgressSeconds >= duration)
            {
                _session.SoftenCell(aim.DepositIndex, aim.CellIndex);
                ResetSoakProgress();
                _draft.IsRing = false;
                _draft.RingProgress = 0f;
            }
        }

        private void TickEjector(AimInfo aim, float deltaTime)
        {
            ResetDig();
            ResetPickup();
            ResetSoakProgress();

            Vector3 playerPosition = GetPlayerPosition();
            bool isNearWater = InteractionRules.IsNearWater(_waterArea, playerPosition, _balance.WaterRangeMeters);
            bool hasCell = aim.HasDepositCell && !_session.GetCell(aim.DepositIndex, aim.CellIndex).IsEmpty;
            bool inRange = hasCell && InteractionRules.IsWithinRange(aim.Distance, _session.EjectorRangeMeters);
            DepositGrid grid = hasCell ? _session.DepositGrids[aim.DepositIndex] : null;

            if (!inRange || grid == null)
            {
                ResetSuckProgress();
                ResetBlowProgress();
                return;
            }

            if (!isNearWater)
            {
                ResetSuckProgress();
                ResetBlowProgress();
                _draft.SetWarningRow(MessageEjectorNoWater);
                return;
            }

            // Hard cells cannot be sucked. Dense gravel can be blown loose with RMB (hold); clay needs the hydromonitor.
            if (!grid.CanEjectorTake(aim.CellIndex))
            {
                ResetSuckProgress();
                if (_session.GetCell(aim.DepositIndex, aim.CellIndex).Material == DepositMaterial.DenseGravel)
                {
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ПКМ", "удерживайте — продувка плотного слоя")));
                    if (!_secondaryAction.IsPressed())
                    {
                        ResetBlowProgress();
                        return;
                    }

                    if (_blowDepositIndex != aim.DepositIndex || _blowCellIndex != aim.CellIndex)
                    {
                        _blowDepositIndex = aim.DepositIndex;
                        _blowCellIndex = aim.CellIndex;
                        _blowProgressSeconds = 0f;
                    }

                    _blowProgressSeconds += deltaTime;
                    float blowDuration = _session.EjectorBlowSeconds;
                    _draft.IsRing = true;
                    _draft.RingProgress = Mathf.Clamp01(_blowProgressSeconds / blowDuration);
                    if (_blowProgressSeconds >= blowDuration)
                    {
                        _session.SoftenCell(aim.DepositIndex, aim.CellIndex);
                        ResetBlowProgress();
                    }

                    return;
                }

                ResetBlowProgress();
                _draft.SetWarningRow(MessageClayNeedsMonitor);
                return;
            }

            ResetBlowProgress();
            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "всасывать породу")));
            if (_session.IsSluiceInstalled && _session.SluiceCycle != null && _session.SluiceCycle.CanAcceptLoad)
            {
                _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"→ желоб · загрузки {_session.SluiceCycle.LoadCount}/{_session.SluiceCycle.Capacity}")));
            }
            else
            {
                _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText("→ куча (желоб не установлен или полон)")));
            }

            if (!_primaryAction.IsPressed())
            {
                ResetSuckProgress();
                return;
            }

            if (_suckDepositIndex != aim.DepositIndex || _suckCellIndex != aim.CellIndex)
            {
                _suckDepositIndex = aim.DepositIndex;
                _suckCellIndex = aim.CellIndex;
                _suckProgressSeconds = 0f;
            }

            _suckProgressSeconds += deltaTime;
            float duration = _session.EjectorSuckSeconds;
            _draft.IsRing = true;
            _draft.RingProgress = Mathf.Clamp01(_suckProgressSeconds / duration);
            if (_suckProgressSeconds < duration)
            {
                return;
            }

            _suckProgressSeconds = 0f;
            long portionGoldDg = _session.TakeEjectorPortionFromCell(aim.DepositIndex, aim.CellIndex, out bool fromRich);
            if (portionGoldDg <= 0L)
            {
                return;
            }

            bool toSluice = _session.IsSluiceInstalled
                && _session.SluiceCycle != null
                && _session.SluiceCycle.CanAcceptLoad
                && _session.TryAddSluiceLoad(portionGoldDg, fromRich);
            if (!toSluice)
            {
                // GDD 5.4: the ejector outputs into the sluice or into a heap. Without a free sluice slot the portion goes to a heap.
                Vector3 forward = _camera != null ? _camera.transform.forward : Vector3.forward;
                forward.y = 0f;
                if (forward.sqrMagnitude < 0.001f)
                {
                    forward = Vector3.forward;
                }

                forward.Normalize();
                _session.DumpHeap(playerPosition + (forward * 1.0f) + (Vector3.up * 0.02f), portionGoldDg, 1, out _);
            }
        }

        private void ResetSoakProgress()
        {
            _soakProgressSeconds = 0f;
            _soakDepositIndex = -1;
            _soakCellIndex = -1;
        }

        private void ResetSuckProgress()
        {
            _suckProgressSeconds = 0f;
            _suckDepositIndex = -1;
            _suckCellIndex = -1;
        }

        private void ResetBlowProgress()
        {
            _blowProgressSeconds = 0f;
            _blowDepositIndex = -1;
            _blowCellIndex = -1;
        }

        private void ApplySluiceCard()
        {
            SluiceCycle cycle = _session.SluiceCycle;
            if (cycle == null)
            {
                return;
            }

            if (cycle.LoadCount == 0)
            {
                _draft.SetHint(HudHintKind.Sluice, "ЖЕЛОБ", "· пусто");
                _draft.Rows.Add(new HudHintRow(HudHintSegment.PrefixedKeyText("Лопата:", "ЛКМ", "загрузить породу")));
                return;
            }

            _draft.SetHint(HudHintKind.Sluice, cycle.IsFull ? "ЖЕЛОБ ПОЛОН" : "ЖЕЛОБ", $"· загрузки {cycle.LoadCount}/{cycle.Capacity}");
            if (cycle.IsWashing)
            {
                SetSluiceWashingStatus(cycle);
            }

            // Progress of everything loaded into the trough: ready concentrate vs total loaded gold, washed loads count.
            string progress = $"Готово {HudFormatting.FormatGrams(cycle.WashedGoldDg)} г из {HudFormatting.FormatGrams(cycle.LoadedGoldDg)} г · загрузок промыто: {cycle.WashedLoadsInTrough}/{cycle.LoadCount}";
            _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText(progress)));

            if (cycle.ConcentrateDg > 0)
            {
                AddCollectRow(cycle.ConcentrateDg);
            }
        }

        private void SetSluiceWashingStatus(SluiceCycle cycle)
        {
            int seconds = Mathf.Max(1, Mathf.CeilToInt(cycle.ActiveRemainingSeconds));
            _draft.Status = $"Промывается {HudFormatting.FormatGrams(cycle.ActiveLoadGoldDg)} г · осталось {seconds} с";
            _draft.HintProgress = Mathf.Clamp01(cycle.ActiveProgress);
        }

        private void AddCollectRow(long concentrateDg)
        {
            _draft.Rows.Add(new HudHintRow(
                HudHintSegment.KeyText("E", $"Забрать концентрат · {HudFormatting.FormatGrams(concentrateDg)} г")));
        }

        private AimInfo ResolveAim(float maxDistance = -1f)
        {
            var aim = new AimInfo
            {
                DepositIndex = -1,
                CellIndex = -1
            };

            if (_camera == null)
            {
                return aim;
            }

            if (maxDistance <= 0f)
            {
                maxDistance = _balance.InteractionRangeMeters;
            }

            Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, maxDistance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return aim;
            }

            aim.HasHit = true;
            aim.HitPoint = hit.point;
            aim.Distance = hit.distance;

            if (hit.collider.TryGetComponent(out NuggetView nugget))
            {
                aim.Nugget = nugget;
                return aim;
            }

            // Collision belongs to individual cells (children of the deposit root), so look the view up the hierarchy.
            DepositView deposit = hit.collider.GetComponentInParent<DepositView>();
            if (deposit != null)
            {
                int depositIndex = Array.IndexOf(_session.Deposits, deposit);
                int cellIndex;
                if (depositIndex >= 0
                    && (deposit.TryGetCellIndexFromCollider(hit.collider, out cellIndex) || deposit.TryGetCellIndex(hit.point, out cellIndex)))
                {
                    aim.DepositIndex = depositIndex;
                    aim.CellIndex = cellIndex;
                    aim.HasDepositCell = true;
                }

                return aim;
            }

            if (hit.collider.TryGetComponent(out SluiceAnchorView pad))
            {
                aim.Pad = pad;
                return aim;
            }

            SluiceView sluice = hit.collider.GetComponentInParent<SluiceView>();
            if (sluice != null && sluice == _sluiceView && _sluiceView.IsInstalled)
            {
                aim.HasInstalledSluice = true;
                return aim;
            }

            HeapView heap = hit.collider.GetComponentInParent<HeapView>();
            if (heap != null)
            {
                int heapIndex = _session.GetHeapIndex(heap);
                if (heapIndex >= 0)
                {
                    aim.HasHeap = true;
                    aim.HeapIndex = heapIndex;
                    return aim;
                }
            }

            FishView fish = hit.collider.GetComponentInParent<FishView>();
            if (fish != null && _session.FishEvent != null && _session.FishEvent.IsActive)
            {
                aim.IsFish = true;
            }

            return aim;
        }

        private bool TryStartPanPortion(int depositIndex, int cellIndex)
        {
            long goldDg = _session.TakePanPortionFromCell(depositIndex, cellIndex);
            if (goldDg <= 0)
            {
                return false;
            }

            _panPortionActive = true;
            _panPortionGoldDg = goldDg;
            _panProgressSeconds = 0f;
            _panDepositIndex = depositIndex;
            _panCellIndex = cellIndex;
            _panFromRich = depositIndex >= 0 && depositIndex < _session.Deposits.Length && _session.Deposits[depositIndex].IsRich;
            _panFromHeap = false;
            _panHeapPosition = Vector3.zero;
            return true;
        }

        private bool TryStartPanPortionFromHeap(int heapIndex)
        {
            long goldDg = _session.TakePanPortionFromHeap(heapIndex, out Vector3 heapPosition);
            if (goldDg <= 0L)
            {
                return false;
            }

            _panPortionActive = true;
            _panPortionGoldDg = goldDg;
            _panProgressSeconds = 0f;
            _panDepositIndex = -1;
            _panCellIndex = -1;
            _panFromRich = false;
            _panFromHeap = true;
            _panHeapPosition = heapPosition;
            return true;
        }

        private void ReturnPanPortion()
        {
            if (_panFromHeap)
            {
                _session.ReturnPanPortionToHeap(_panHeapPosition, _panPortionGoldDg);
            }
            else if (_panDepositIndex >= 0 && _panCellIndex >= 0)
            {
                _session.ReturnPanPortionToCell(_panDepositIndex, _panCellIndex);
            }

            DiscardPanPortion();
        }

        private void DiscardPanPortion()
        {
            _panPortionActive = false;
            _panPortionGoldDg = 0L;
            _panProgressSeconds = 0f;
            _panDepositIndex = -1;
            _panCellIndex = -1;
            _panFromRich = false;
            _panFromHeap = false;
            _panHeapPosition = Vector3.zero;
        }

        private Vector3 GetPlayerPosition()
        {
            return _walker != null ? _walker.transform.position : transform.position;
        }

        private void ResetTransientProgress()
        {
            ResetDig();
            ResetPickup();
            ResetSoakProgress();
            ResetSuckProgress();
            ResetBlowProgress();
        }

        private void ResetDig()
        {
            _digProgressSeconds = 0f;
            _digDepositIndex = -1;
            _digCellIndex = -1;
            _digHeapIndex = -1;
        }

        private void ResetPickup()
        {
            _pickupNugget = null;
            _pickupProgressSeconds = 0f;
        }

        private void TickMessage(float deltaTime)
        {
            if (_messageSecondsRemaining <= 0f)
            {
                return;
            }

            _messageSecondsRemaining -= deltaTime;
            if (_messageSecondsRemaining <= 0f)
            {
                _messageSecondsRemaining = 0f;
                _messageText = null;
            }
        }

        private void ShowMessage(string text)
        {
            _messageText = text;
            _messageSecondsRemaining = MessageLatchSeconds;
        }

        private void ClearMessage()
        {
            _messageText = null;
            _messageSecondsRemaining = 0f;
        }

        private void ReportDraft()
        {
            _session.ReportHudState(ApplyMessage(_draft.ToState()));
        }

        private HudState ApplyMessage(HudState state)
        {
            if (_messageSecondsRemaining <= 0f || string.IsNullOrEmpty(_messageText))
            {
                return state;
            }

            return new HudState(
                state.IsHandCursorVisible,
                state.IsRingVisible,
                state.RingProgress,
                state.IsWashLabelVisible,
                HudHintKind.Warning,
                null,
                null,
                null,
                -1f,
                new[] { new HudHintRow(HudHintSegment.PlainText(_messageText)) });
        }

        private void EnableActions()
        {
            _primaryAction?.Enable();
            _secondaryAction?.Enable();
            _interactAction?.Enable();
            _removeAction?.Enable();
            _escapeAction?.Enable();
            _scrollAction?.Enable();
            _slot1Action?.Enable();
            _slot2Action?.Enable();
            _slot3Action?.Enable();
            _slot4Action?.Enable();
            _slot5Action?.Enable();
            _slot6Action?.Enable();
            _slot7Action?.Enable();
            _crownQAction?.Enable();
            _crownFAction?.Enable();
            _crownRAction?.Enable();
        }

        private void DisableActions()
        {
            _primaryAction?.Disable();
            _secondaryAction?.Disable();
            _interactAction?.Disable();
            _removeAction?.Disable();
            _escapeAction?.Disable();
            _scrollAction?.Disable();
            _slot1Action?.Disable();
            _slot2Action?.Disable();
            _slot3Action?.Disable();
            _slot4Action?.Disable();
            _slot5Action?.Disable();
            _slot6Action?.Disable();
            _slot7Action?.Disable();
            _crownQAction?.Disable();
            _crownFAction?.Disable();
            _crownRAction?.Disable();
        }

        private void DisposeActions()
        {
            _primaryAction?.Dispose();
            _secondaryAction?.Dispose();
            _interactAction?.Dispose();
            _removeAction?.Dispose();
            _escapeAction?.Dispose();
            _scrollAction?.Dispose();
            _slot1Action?.Dispose();
            _slot2Action?.Dispose();
            _slot3Action?.Dispose();
            _slot4Action?.Dispose();
            _slot5Action?.Dispose();
            _slot6Action?.Dispose();
            _slot7Action?.Dispose();
            _crownQAction?.Dispose();
            _crownFAction?.Dispose();
            _crownRAction?.Dispose();
        }

        private void OnEnable()
        {
            if (_isInitialized)
            {
                EnableActions();
            }
        }

        private void OnDisable()
        {
            DisableActions();
        }

        private void OnDestroy()
        {
            DisposeActions();
        }
    }
}
