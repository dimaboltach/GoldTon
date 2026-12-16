using System;
using System.Collections.Generic;
using GoldTon.Economy;
using GoldTon.Progression;
using GoldTon.UI;
using GoldTon.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GoldTon.Player
{
    /// <summary>
    /// Gameplay input of the mountain game: tool slots 1-7, crown keys Q/F/R, hand pickups, digging tools
    /// (pick / shovel / jackhammer / drill / cutter; RMB heavy swing for the pick) and dynamite charges.
    /// Tick is driven by GameSession; HUD state is pushed as an event only when it changes.
    /// </summary>
    public sealed class PlayerTools : MonoBehaviour
    {
        private const string MessageShovelLocked = "Лопата: купите улучшение «Лопата» в меню (Tab)";
        private const string MessageJackhammerLocked = "Отбойный молоток: купите улучшение в меню (Tab)";
        private const string MessageDynamiteLocked = "Динамит: купите улучшение в меню (Tab)";
        private const string MessageDrillLocked = "Алмазный бур: купите улучшение в меню (Tab)";
        private const string MessageCutterLocked = "Плазменный резак: купите улучшение в меню (Tab)";
        private const string MessageChargePlaced = "Заряд установлен — отходите!";
        private const string MessagePickAxe = "Возьмите инструмент (2–7)";
        private const string MessageBackpackFull = "Рюкзак полон — отнесите руду к дробилке у лагеря (E)";
        private const float CrusherInteractRange = 3.4f;

        private sealed class HudDraft
        {
            public bool IsHand;
            public bool IsRing;
            public float RingProgress;
            public HudHintKind HintKind = HudHintKind.None;
            public readonly List<HudHintRow> Rows = new List<HudHintRow>();

            public void Reset()
            {
                IsHand = false;
                IsRing = false;
                RingProgress = 0f;
                ClearHint();
            }

            public void ClearHint()
            {
                HintKind = HudHintKind.None;
                Rows.Clear();
            }

            public void SetSimpleRow(HudHintRow row)
            {
                ClearHint();
                HintKind = HudHintKind.Simple;
                Rows.Add(row);
            }

            public void SetWarningRow(string text)
            {
                ClearHint();
                HintKind = HudHintKind.Warning;
                Rows.Add(new HudHintRow(HudHintSegment.PlainText(text)));
            }

            public HudState ToState()
            {
                return new HudState(IsHand, IsRing, RingProgress, false, HintKind, null, null, null, -1f, Rows.ToArray());
            }
        }

        private struct AimInfo
        {
            public bool HasHit;
            public Vector3 HitPoint;
            public Vector3 HitNormal;
            public float Distance;
            public bool HitsMountain;
            public NuggetView Nugget;
            public ArtifactView Artifact;
        }

        private GameSession _session;
        private Camera _camera;
        private FirstPersonWalker _walker;
        private BalanceConfig _balance;
        private FirstPersonViewTools _viewTools;
        private InputAction[] _slotActions = Array.Empty<InputAction>();
        private InputAction _primaryAction;
        private InputAction _secondaryAction;
        private InputAction _qAction;
        private InputAction _fAction;
        private InputAction _rAction;
        private InputAction _interactAction;
        private readonly HudDraft _draft = new HudDraft();
        private float _cycleTimer;
        private float _dynamiteCooldown;
        private float _dynamiteCooldownTotal = 8f;
        private float _pendingFuse;
        private GameObject _chargeObject;
        private Vector3 _chargePosition;
        private UnityEngine.Object _pickupTarget;
        private float _pickupProgressSeconds;
        private bool _isInitialized;
        private bool _nearCrusher;

        public bool IsChargePending => _pendingFuse > 0f;

        public float DynamiteCooldownRemaining => _dynamiteCooldown;

        public float PickupProgress => _pickupProgressSeconds;

        public void Initialize(GameSession session, Camera playerCamera, FirstPersonWalker walker, BalanceConfig balance)
        {
            _session = session;
            _camera = playerCamera;
            _walker = walker;
            _balance = balance;
            _dynamiteCooldownTotal = session.GetDynamiteCooldownSeconds();
            _viewTools = GetComponent<FirstPersonViewTools>();
            BuildActions();
            _isInitialized = true;
        }

        private void BuildActions()
        {
            _slotActions = new InputAction[ToolCatalog.ToolCount];
            for (int i = 0; i < _slotActions.Length; i++)
            {
                _slotActions[i] = new InputAction("Slot" + (i + 1), InputActionType.Button, "<Keyboard>/" + (i + 1));
                _slotActions[i].Enable();
            }

            _primaryAction = new InputAction("Primary", InputActionType.Button, "<Mouse>/leftButton");
            _secondaryAction = new InputAction("Secondary", InputActionType.Button, "<Mouse>/rightButton");
            _qAction = new InputAction("CrownSpeed", InputActionType.Button, "<Keyboard>/q");
            _fAction = new InputAction("CrownSense", InputActionType.Button, "<Keyboard>/f");
            _rAction = new InputAction("CrownBreath", InputActionType.Button, "<Keyboard>/r");
            _interactAction = new InputAction("Interact", InputActionType.Button, "<Keyboard>/e");
            _primaryAction.Enable();
            _secondaryAction.Enable();
            _qAction.Enable();
            _fAction.Enable();
            _rAction.Enable();
            _interactAction.Enable();
        }

        private void OnDestroy()
        {
            if (_slotActions != null)
            {
                for (int i = 0; i < _slotActions.Length; i++)
                {
                    _slotActions[i]?.Disable();
                    _slotActions[i]?.Dispose();
                }
            }

            _primaryAction?.Disable();
            _primaryAction?.Dispose();
            _secondaryAction?.Disable();
            _secondaryAction?.Dispose();
            _qAction?.Disable();
            _qAction?.Dispose();
            _fAction?.Disable();
            _fAction?.Dispose();
            _rAction?.Disable();
            _interactAction?.Disable();
            _rAction?.Dispose();
            _interactAction?.Dispose();
        }

        public void Tick(float deltaTime)
        {
            if (!_isInitialized || _session == null)
            {
                return;
            }

            UpdateDynamiteTimers(deltaTime);

            if (_session.IsMenuOpen)
            {
                ResetTransient();
                ReportIdle();
                return;
            }

            HandleHotkeys();
            TickCrusher();

            if (_session.SelectedTool == ToolId.Dynamite)
            {
                AimInfo dynamiteAim = ResolveAim();
                TickDynamite(dynamiteAim, deltaTime);
                ApplyCrusherHint();
                Report();
                return;
            }

            AimInfo aim = ResolveAim();
            switch (_session.SelectedTool)
            {
                case ToolId.Hands:
                    TickHands(aim, deltaTime);
                    break;
                case ToolId.Pick:
                    TickDigging(aim, deltaTime, ToolId.Pick);
                    break;
                case ToolId.Shovel:
                    TickDigging(aim, deltaTime, ToolId.Shovel);
                    break;
                case ToolId.Jackhammer:
                    TickDigging(aim, deltaTime, ToolId.Jackhammer);
                    break;
                case ToolId.Drill:
                    TickDigging(aim, deltaTime, ToolId.Drill);
                    break;
                case ToolId.Cutter:
                    TickDigging(aim, deltaTime, ToolId.Cutter);
                    break;
            }

            ApplyCrusherHint();
            Report();
        }

        private void TickCrusher()
        {
            _nearCrusher = false;
            if (_walker == null || _session == null)
            {
                return;
            }

            Vector3 to = _session.CrusherPosition - _walker.transform.position;
            to.y = 0f;
            if (to.magnitude > CrusherInteractRange)
            {
                return;
            }

            _nearCrusher = true;
            if (_interactAction != null && _interactAction.WasPressedThisFrame() && !_session.IsCrushing)
            {
                _session.TryStartCrushing();
            }
        }

        private void ApplyCrusherHint()
        {
            if (!_nearCrusher || _session == null)
            {
                return;
            }

            if (_session.IsCrushing)
            {
                _draft.IsRing = true;
                _draft.RingProgress = _session.CrushProgress;
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText("Дробилка перерабатывает руду…")));
            }
            else if (_session.BackpackCount > 0)
            {
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("E", $"переработать руду ({_session.BackpackCount} шт.)")));
            }
            else
            {
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText("Дробилка: рюкзак пуст")));
            }
        }

        private void HandleHotkeys()
        {
            for (int i = 0; i < _slotActions.Length; i++)
            {
                if (_slotActions[i].WasPressedThisFrame())
                {
                    PressSlot((ToolId)i);
                }
            }

            if (_qAction.WasPressedThisFrame())
            {
                _session.TryActivateCrown(ActiveSkills.SlotSpeed);
            }

            if (_fAction.WasPressedThisFrame())
            {
                _session.TryActivateCrown(ActiveSkills.SlotSense);
            }

            if (_rAction.WasPressedThisFrame())
            {
                _session.TryActivateCrown(ActiveSkills.SlotBreath);
            }
        }

        private void PressSlot(ToolId tool)
        {
            if (_session.IsToolUnlocked(tool))
            {
                _cycleTimer = 0f;
                _session.SelectTool(tool);
                return;
            }

            switch (tool)
            {
                case ToolId.Shovel: _session.Notify(MessageShovelLocked); break;
                case ToolId.Jackhammer: _session.Notify(MessageJackhammerLocked); break;
                case ToolId.Dynamite: _session.Notify(MessageDynamiteLocked); break;
                case ToolId.Drill: _session.Notify(MessageDrillLocked); break;
                case ToolId.Cutter: _session.Notify(MessageCutterLocked); break;
            }
        }

        private AimInfo ResolveAim()
        {
            var aim = new AimInfo();
            if (_camera == null)
            {
                return aim;
            }

            float range = _balance != null ? _balance.InteractionRangeMeters : 3.4f;
            if (_session.SelectedTool == ToolId.Dynamite)
            {
                range += 1.6f;
            }

            Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return aim;
            }

            aim.HasHit = true;
            aim.HitPoint = hit.point;
            aim.HitNormal = hit.normal;
            aim.Distance = hit.distance;

            NuggetView nugget = hit.collider.GetComponentInParent<NuggetView>();
            if (nugget != null)
            {
                aim.Nugget = nugget;
                return aim;
            }

            ArtifactView artifact = hit.collider.GetComponentInParent<ArtifactView>();
            if (artifact != null)
            {
                aim.Artifact = artifact;
                return aim;
            }

            if (hit.collider.GetComponentInParent<MountainView>() == _session.Mountain)
            {
                aim.HitsMountain = true;
            }

            return aim;
        }

        private Vector3 StrikeCenter(AimInfo aim, float radius)
        {
            Transform cam = _camera.transform;
            return cam.position + (cam.forward * (aim.Distance + Mathf.Min(0.16f, radius * 0.35f)));
        }

        private void TickHands(AimInfo aim, float deltaTime)
        {
            if (_draft.IsHand || _pickupTarget != null)
            {
                _draft.Reset();
            }
            else
            {
                _draft.ClearHint();
            }

            bool hasTarget = (aim.Nugget != null && aim.Nugget.isActiveAndEnabled && !aim.Nugget.IsCollected)
                || (aim.Artifact != null && aim.Artifact.isActiveAndEnabled && !aim.Artifact.IsCollected);
            if (!hasTarget)
            {
                _pickupTarget = null;
                _pickupProgressSeconds = 0f;
                if (aim.HitsMountain)
                {
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText(MessagePickAxe)));
                }

                return;
            }

            Vector3 targetPosition = aim.Nugget != null ? aim.Nugget.transform.position : aim.Artifact.transform.position;
            float radius = _session.Progression.PickupRadiusMeters;
            Vector3 player = _walker != null ? _walker.transform.position : Vector3.zero;
            float dx = player.x - targetPosition.x;
            float dz = player.z - targetPosition.z;
            if ((dx * dx) + (dz * dz) > radius * radius)
            {
                _draft.SetWarningRow("Подойдите ближе");
                _pickupTarget = null;
                _pickupProgressSeconds = 0f;
                return;
            }

            _draft.IsHand = true;
            string label = aim.Artifact != null ? "Подобрать находку" : "Подобрать самородок";
            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", label)));
            if (!_primaryAction.IsPressed())
            {
                _pickupTarget = null;
                _pickupProgressSeconds = 0f;
                return;
            }

            UnityEngine.Object current = (UnityEngine.Object)aim.Artifact != null ? aim.Artifact : aim.Nugget;
            if (_pickupTarget != current)
            {
                _pickupTarget = current;
                _pickupProgressSeconds = 0f;
            }

            float duration = _session.Progression.PickupSeconds;
            _pickupProgressSeconds += deltaTime;
            _draft.IsRing = true;
            _draft.RingProgress = Mathf.Clamp01(_pickupProgressSeconds / Mathf.Max(0.01f, duration));
            if (_pickupProgressSeconds >= duration)
            {
                if (aim.Artifact != null)
                {
                    _session.TryCollectArtifact(aim.Artifact);
                }
                else
                {
                    _session.TryCollectNugget(aim.Nugget);
                }

                _pickupTarget = null;
                _pickupProgressSeconds = 0f;
                _draft.Reset();
            }
        }

        private void TickDigging(AimInfo aim, float deltaTime, ToolId tool)
        {
            _pickupTarget = null;
            _pickupProgressSeconds = 0f;
            _draft.ClearHint();
            _draft.IsHand = false;

            if (_session.IsBackpackFull)
            {
                _cycleTimer = 0f;
                _draft.IsRing = false;
                _draft.SetWarningRow(_session.IsCrushing ? "Рюкзак полон — руда уже перерабатывается" : MessageBackpackFull);
                return;
            }

            if (!aim.HitsMountain)
            {
                _cycleTimer = 0f;
                _draft.IsRing = false;
                return;
            }

            bool heavy = tool == ToolId.Pick && _secondaryAction.IsPressed();
            bool holding = tool == ToolId.Pick
                ? (_primaryAction.IsPressed() || _secondaryAction.IsPressed())
                : _primaryAction.IsPressed();

            switch (tool)
            {
                case ToolId.Pick:
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "удар"), HudHintSegment.Separator("·"), HudHintSegment.KeyText("ПКМ", "тяжёлый замах")));
                    break;
                case ToolId.Shovel:
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "копать")));
                    break;
                case ToolId.Jackhammer:
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "долбить")));
                    break;
                case ToolId.Drill:
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "бурить")));
                    break;
                case ToolId.Cutter:
                    _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "резать")));
                    break;
            }

            // Tool role hint: warn when the selected tool cannot break the aimed rock or is a poor fit, praise a great fit.
            RockMaterial aimed = AimedMaterial(aim);
            if (aimed != RockMaterial.Air)
            {
                int effectivenessBp = ToolCatalog.EffectivenessBp(tool, aimed);
                string rockName = RockCatalog.NameOf((int)aimed);
                float hintPower = _session.GetToolPower(tool) * (heavy ? ToolCatalog.HeavySwingPowerMultiplier : 1f);
                float hardness = Mathf.Max(0.2f, RockCatalog.Get(aimed).Hardness);
                float factor = hintPower * (effectivenessBp / 10000f) / hardness;
                if (factor < ToolCatalog.MinPowerToBreak)
                {
                    ToolId best = ToolCatalog.BestToolFor(aimed);
                    _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"«{rockName}»: {ToolCatalog.ToolName(tool)} не берёт — нужен {ToolCatalog.ToolName(best)}")));
                }
                else if (effectivenessBp < ToolCatalog.PoorFitThresholdBp)
                {
                    ToolId best = ToolCatalog.BestToolFor(aimed);
                    _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"«{rockName}»: {ToolCatalog.ToolName(tool)} плохо берёт — нужен {ToolCatalog.ToolName(best)}")));
                }
                else if (effectivenessBp >= 15000 && heavy == false)
                {
                    _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"«{rockName}» · {ToolCatalog.ToolName(tool)} — самое то")));
                }
            }

            if (!holding)
            {
                _cycleTimer = 0f;
                _draft.IsRing = false;
                return;
            }

            float cycle = _session.GetToolCycleSeconds(tool);
            if (heavy)
            {
                cycle *= ToolCatalog.HeavySwingCycleMultiplier;
            }

            if (cycle <= 0f)
            {
                return;
            }

            _cycleTimer += deltaTime;
            _draft.IsRing = true;
            _draft.RingProgress = Mathf.Clamp01(_cycleTimer / cycle);
            if (_cycleTimer < cycle)
            {
                return;
            }

            _cycleTimer = 0f;
            float radius = _session.GetToolRadius(tool) * (heavy ? ToolCatalog.HeavySwingRadiusMultiplier : 1f);
            float power = _session.GetToolPower(tool) * (heavy ? ToolCatalog.HeavySwingPowerMultiplier : 1f);
            Vector3 center = StrikeCenter(aim, radius);
            DigResult result = _session.Strike(center, radius, power, tool, heavy);
            if (result.AnyChange)
            {
                _session.NotifyToolFirstUse(tool);
                if (_viewTools != null)
                {
                    _viewTools.TriggerSwing(heavy ? 1.45f : (tool == ToolId.Jackhammer || tool == ToolId.Drill || tool == ToolId.Cutter ? 0.85f : 1f));
                }
            }
        }

        /// <summary>Rock type just under the crosshair (used for the tool role hint).</summary>
        private RockMaterial AimedMaterial(AimInfo aim)
        {
            MountainGrid grid = _session.MtGrid;
            if (grid == null || !aim.HitsMountain)
            {
                return RockMaterial.Air;
            }

            MountainGrid.WorldToVoxel(aim.HitPoint - (aim.HitNormal * 0.2f), out int x, out int y, out int z);
            RockMaterial material = grid.GetMaterial(x, y, z);
            if (material == RockMaterial.Air)
            {
                MountainGrid.WorldToVoxel(aim.HitPoint + (aim.HitNormal * 0.1f), out x, out y, out z);
                material = grid.GetMaterial(x, y, z);
            }

            return material;
        }

        private void TickDynamite(AimInfo aim, float deltaTime)
        {
            _pickupTarget = null;
            _pickupProgressSeconds = 0f;
            _draft.ClearHint();
            _draft.IsHand = false;

            if (_pendingFuse > 0f)
            {
                _draft.IsRing = true;
                _draft.RingProgress = 1f - Mathf.Clamp01(_pendingFuse / ToolCatalog.DynamiteFuseSeconds);
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText(MessageChargePlaced)));
                return;
            }

            if (_dynamiteCooldown > 0f)
            {
                _draft.IsRing = true;
                _draft.RingProgress = 1f - Mathf.Clamp01(_dynamiteCooldown / Mathf.Max(0.01f, _dynamiteCooldownTotal));
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText($"Динамит перезаряжается: {Mathf.CeilToInt(_dynamiteCooldown)} с")));
                return;
            }

            if (_session.IsBackpackFull)
            {
                _draft.SetWarningRow(_session.IsCrushing ? "Рюкзак полон — руда уже перерабатывается" : MessageBackpackFull);
                return;
            }

            if (!aim.HasHit)
            {
                return;
            }

            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "заложить заряд динамита")));
            if (_primaryAction.WasPressedThisFrame())
            {
                Vector3 position = aim.HitPoint + (aim.HitNormal * 0.12f);
                _chargePosition = position;
                _chargeObject = _session.SpawnDynamiteCharge(position);
                _pendingFuse = ToolCatalog.DynamiteFuseSeconds;
                _session.NotifyToolFirstUse(ToolId.Dynamite);
                _draft.IsRing = true;
                _draft.RingProgress = 0f;
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText(MessageChargePlaced)));
            }
        }

        private void UpdateDynamiteTimers(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            if (_dynamiteCooldown > 0f)
            {
                _dynamiteCooldown = Mathf.Max(0f, _dynamiteCooldown - deltaTime);
            }

            if (_pendingFuse > 0f)
            {
                _pendingFuse -= deltaTime;
                if (_pendingFuse <= 0f)
                {
                    _pendingFuse = 0f;
                    if (_chargeObject != null)
                    {
                        Destroy(_chargeObject);
                        _chargeObject = null;
                    }

                    if (_session != null)
                    {
                        _session.Explode(_chargePosition, _session.GetToolRadius(ToolId.Dynamite), _session.GetToolPower(ToolId.Dynamite));
                        _dynamiteCooldownTotal = _session.GetDynamiteCooldownSeconds();
                        _dynamiteCooldown = _dynamiteCooldownTotal;
                    }
                }
            }
        }

        private void ResetTransient()
        {
            _cycleTimer = 0f;
            _pickupTarget = null;
            _pickupProgressSeconds = 0f;
            _draft.Reset();
        }

        private void ReportIdle()
        {
            _draft.Reset();
            _session.Notify(_draft.ToState());
        }

        private void Report()
        {
            _session.Notify(_draft.ToState());
        }
    }
}
