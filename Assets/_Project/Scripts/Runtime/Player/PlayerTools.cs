using System;
using System.Collections.Generic;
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
        private const string MessageSluiceAlreadyInstalled = "Желоб уже установлен";
        private const string MessageSluiceFull = "Желоб полон — заберите концентрат (E)";
        private const string MessageRemoveNotEmpty = "Сначала заберите концентрат (E)";
        private const string MessageAimAtEquipment = "Наведитесь на своё оборудование";
        private const string MessageNoWater = "Нужна вода";
        private const string MessageShovelFull = "Лопата полна — загрузите в желоб";
        private const string TextBuildStatus = "Режим строительства";
        private const string TextRemoveStatus = "Убрать желоб";
        private const string TextRemoveAction = "Убрать";
        private const string TextCancelAction = "Отмена";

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
            public float Distance;
            public int DepositIndex;
            public int CellIndex;
            public bool HasDepositCell;
            public NuggetView Nugget;
            public SluiceAnchorView Pad;
            public bool HasInstalledSluice;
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
        private InputAction _buildAction;
        private InputAction _removeAction;
        private InputAction _escapeAction;
        private InputAction _scrollAction;
        private InputAction _slot1Action;
        private InputAction _slot2Action;
        private InputAction _slot3Action;

        private readonly HudDraft _draft = new HudDraft();
        private ToolId _lastTool = ToolId.Hands;
        private bool _isInitialized;

        private bool _panPortionActive;
        private long _panPortionGoldDg;
        private float _panProgressSeconds;
        private int _panDepositIndex = -1;
        private int _panCellIndex = -1;

        private bool _shovelHasLoad;
        private long _shovelLoadGoldDg;
        private float _digProgressSeconds;
        private int _digDepositIndex = -1;
        private int _digCellIndex = -1;

        private NuggetView _pickupNugget;
        private float _pickupProgressSeconds;

        private string _messageText;
        private float _messageSecondsRemaining;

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
            _buildAction = new InputAction("Build", InputActionType.Button, "<Keyboard>/b");
            _removeAction = new InputAction("Remove", InputActionType.Button, "<Keyboard>/x");
            _escapeAction = new InputAction("Escape", InputActionType.Button, "<Keyboard>/escape");
            _scrollAction = new InputAction("Scroll", InputActionType.Value, "<Mouse>/scroll", expectedControlType: "Vector2");
            _slot1Action = new InputAction("Slot1", InputActionType.Button, "<Keyboard>/1");
            _slot2Action = new InputAction("Slot2", InputActionType.Button, "<Keyboard>/2");
            _slot3Action = new InputAction("Slot3", InputActionType.Button, "<Keyboard>/3");

            EnableActions();
            _isInitialized = true;
        }

        public void Tick(float deltaTime)
        {
            if (!_isInitialized || _session == null || _balance == null)
            {
                return;
            }

            TickMessage(deltaTime);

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

            if (_escapeAction.WasPressedThisFrame())
            {
                if (_session.IsBuildMode || _session.IsRemoveMode)
                {
                    _session.CancelModes();
                    ClearMessage();
                }
                else
                {
                    ResetTransientProgress();
                    _walker.UnlockCursor();
                    _session.ReportHudState(HudState.Idle);
                    return;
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

            TickNormal(ResolveAim(), deltaTime);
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
                _session.SelectTool(ToolId.Shovel);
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
            if (_buildAction.WasPressedThisFrame() && !_session.IsBuildMode && !_session.IsRemoveMode)
            {
                if (_session.TryEnterBuildMode())
                {
                    ResetTransientProgress();
                    ClearMessage();
                }
                else
                {
                    ShowMessage(MessageSluiceAlreadyInstalled);
                }
            }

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
            bool canPickup = aim.Nugget != null
                && aim.Nugget.isActiveAndEnabled
                && !aim.Nugget.IsCollected
                && InteractionRules.CanPickupNugget(GetPlayerPosition(), aim.Nugget.transform.position, _balance.NuggetPickupRadiusMeters);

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
            if (_pickupProgressSeconds >= _balance.NuggetPickupSeconds)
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

            if (_secondaryAction.WasPressedThisFrame() && _panPortionActive)
            {
                ReturnPanPortion();
            }

            bool hasTargetCell = aim.HasDepositCell && !_session.GetCell(aim.DepositIndex, aim.CellIndex).IsEmpty;
            if (!_panPortionActive && hasTargetCell && isNearWater && _primaryAction.IsPressed())
            {
                TryStartPanPortion(aim.DepositIndex, aim.CellIndex);
            }

            if (_panPortionActive)
            {
                float duration = _balance.PanWashSeconds;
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
                        _session.CreditGold(_panPortionGoldDg);
                        _panPortionActive = false;
                        _panPortionGoldDg = 0L;
                        _panProgressSeconds = 0f;
                        _panDepositIndex = -1;
                        _panCellIndex = -1;

                        if (hasTargetCell && _primaryAction.IsPressed() && TryStartPanPortion(aim.DepositIndex, aim.CellIndex))
                        {
                            _draft.IsRing = true;
                            _draft.RingProgress = 0f;
                            _draft.IsWashLabel = true;
                            _draft.ClearHint();
                            return;
                        }

                        _draft.IsRing = false;
                        _draft.IsWashLabel = false;
                        if (hasTargetCell)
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

            if (hasTargetCell)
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
                    if (_session.TryAddSluiceLoad(_shovelLoadGoldDg))
                    {
                        _shovelHasLoad = false;
                        _shovelLoadGoldDg = 0L;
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
                return;
            }

            bool hasCell = aim.HasDepositCell && !_session.GetCell(aim.DepositIndex, aim.CellIndex).IsEmpty;
            bool isInDigRange = hasCell && InteractionRules.IsWithinRange(aim.Distance, _balance.ShovelRangeMeters);
            if (!isInDigRange)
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

            if (_digDepositIndex != aim.DepositIndex || _digCellIndex != aim.CellIndex)
            {
                _digDepositIndex = aim.DepositIndex;
                _digCellIndex = aim.CellIndex;
                _digProgressSeconds = 0f;
            }

            _digProgressSeconds += deltaTime;
            float duration = _balance.ShovelDigSeconds;
            _draft.IsRing = true;
            _draft.RingProgress = Mathf.Clamp01(_digProgressSeconds / duration);

            if (_digProgressSeconds < duration)
            {
                return;
            }

            long goldDg = _session.TakeShovelLoadFromCell(aim.DepositIndex, aim.CellIndex, out _);
            ResetDig();
            if (goldDg > 0)
            {
                _shovelHasLoad = true;
                _shovelLoadGoldDg = goldDg;
                _draft.IsRing = false;
                _draft.RingProgress = 0f;
                _draft.SetWarningRow(MessageShovelFull);
            }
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

            if (cycle.IsFull)
            {
                _draft.SetHint(HudHintKind.Sluice, "ЖЕЛОБ ПОЛОН", $"· {cycle.LoadCount}/{cycle.Capacity}");
                if (cycle.IsWashing && cycle.ConcentrateDg == 0)
                {
                    SetSluiceWashingStatus(cycle);
                }

                if (cycle.ConcentrateDg > 0)
                {
                    AddCollectRow(cycle.ConcentrateDg);
                }

                return;
            }

            _draft.SetHint(HudHintKind.Sluice, "ЖЕЛОБ", $"· загрузки {cycle.LoadCount}/{cycle.Capacity}");
            if (cycle.IsWashing)
            {
                SetSluiceWashingStatus(cycle);
            }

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

        private AimInfo ResolveAim()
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

            Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, _balance.InteractionRangeMeters, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return aim;
            }

            aim.HasHit = true;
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
                if (depositIndex >= 0 && deposit.TryGetCellIndex(hit.point, out int cellIndex))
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
            return true;
        }

        private void ReturnPanPortion()
        {
            if (_panDepositIndex >= 0 && _panCellIndex >= 0)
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
        }

        private Vector3 GetPlayerPosition()
        {
            return _walker != null ? _walker.transform.position : transform.position;
        }

        private void ResetTransientProgress()
        {
            ResetDig();
            ResetPickup();
        }

        private void ResetDig()
        {
            _digProgressSeconds = 0f;
            _digDepositIndex = -1;
            _digCellIndex = -1;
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
            _buildAction?.Enable();
            _removeAction?.Enable();
            _escapeAction?.Enable();
            _scrollAction?.Enable();
            _slot1Action?.Enable();
            _slot2Action?.Enable();
            _slot3Action?.Enable();
        }

        private void DisableActions()
        {
            _primaryAction?.Disable();
            _secondaryAction?.Disable();
            _interactAction?.Disable();
            _buildAction?.Disable();
            _removeAction?.Disable();
            _escapeAction?.Disable();
            _scrollAction?.Disable();
            _slot1Action?.Disable();
            _slot2Action?.Disable();
            _slot3Action?.Disable();
        }

        private void DisposeActions()
        {
            _primaryAction?.Dispose();
            _secondaryAction?.Dispose();
            _interactAction?.Dispose();
            _buildAction?.Dispose();
            _removeAction?.Dispose();
            _escapeAction?.Dispose();
            _scrollAction?.Dispose();
            _slot1Action?.Dispose();
            _slot2Action?.Dispose();
            _slot3Action?.Dispose();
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
