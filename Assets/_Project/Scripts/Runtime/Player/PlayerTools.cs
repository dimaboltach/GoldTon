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
    /// Gameplay input of the mountain game: tool slots 1-6, crown keys Q/F/R, hand pickups, digging tools
    /// (pick / jackhammer / drill / cutter; RMB hold-and-release heavy swing for the pick) and dynamite charges.
    /// Tick is driven by GameSession; HUD state is pushed as an event only when it changes.
    /// </summary>
    public sealed class PlayerTools : MonoBehaviour
    {
        private const string MessageJackhammerLocked = "Отбойный молоток: купите улучшение в лавке торговца (E)";
        private const string MessageDrillLocked = "Алмазный бур: купите улучшение в лавке торговца (E)";
        private const string MessageCutterLocked = "Плазменный резак: купите улучшение в лавке торговца (E)";
        private const string MessageNoDynamiteChargesFormat = "Динамит: купите заряд в лавке торговца (E) — {0} монет за штуку";
        private const string MessageChargePlaced = "Заряд установлен — отходите!";
        private const string MessagePickAxe = "Возьмите инструмент (2–6)";
        private const string MessageBackpackFull = "Рюкзак полон — отнесите руду к дробилке у лагеря (E)";
        private const float CrusherInteractRange = 3.4f;
        private const float StyleNpcInteractRange = 5.2f;
        private const float TorchRange = 4.6f;
        private const float LadderRange = 4.8f;
        private const float PlaceableCooldownSeconds = 0.25f;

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

            /// <summary>Highlighted action button (warning/accent colour) with a keycap, e.g. «E — Удалить факел».</summary>
            public void SetRemoveRow(HudHintRow row)
            {
                ClearHint();
                HintKind = HudHintKind.Warning;
                Rows.Add(row);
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
            public DroppedOreView DroppedOre;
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
        private InputAction _scrollAction;
        private InputAction _torchAction;
        private InputAction _ladderAction;
        private float _torchCooldown;
        private float _ladderCooldown;
        private float _wheelCooldown;
        private bool _waitForSecondaryRelease;
        private readonly HudDraft _draft = new HudDraft();
        private float _cycleTimer;
        private float _dynamiteCooldown;
        private float _dynamiteCooldownTotal = 8f;
        private float _pendingFuse;
        private GameObject _chargeObject;
        private Vector3 _chargePosition;
        private UnityEngine.Object _pickupTarget;
        private NuggetView _highlightedNugget;
        private ArtifactView _highlightedArtifact;
        private DroppedOreView _highlightedDroppedOre;
        private float _pickupProgressSeconds;
        private bool _isInitialized;
        private bool _nearCrusher;
        private bool _nearMerchant;
        private bool _chargingPick;
        private float _pickCharge;
        private float _heavyCooldown;
        private float _heavyCooldownTotal;

        public bool IsChargePending => _pendingFuse > 0f;

        public float DynamiteCooldownRemaining => _dynamiteCooldown;

        public float PickupProgress => _pickupProgressSeconds;

        /// <summary>0..1 swing pose of the selected tool view model (sent to co-op peers so they see the swing).</summary>
        public float SwingPose => _viewTools != null ? _viewTools.DigPose : 0f;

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
            _scrollAction = new InputAction("ScrollTool", InputActionType.Value, "<Mouse>/scroll");
            _torchAction = new InputAction("PlaceTorch", InputActionType.Button, "<Keyboard>/g");
            _ladderAction = new InputAction("PlaceLadder", InputActionType.Button, "<Keyboard>/l");
            _primaryAction.Enable();
            _secondaryAction.Enable();
            _qAction.Enable();
            _fAction.Enable();
            _rAction.Enable();
            _interactAction.Enable();
            _scrollAction.Enable();
            _torchAction.Enable();
            _ladderAction.Enable();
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
            _scrollAction?.Disable();
            _scrollAction?.Dispose();
            _torchAction?.Disable();
            _torchAction?.Dispose();
            _ladderAction?.Disable();
            _ladderAction?.Dispose();
        }

        public void Tick(float deltaTime)
        {
            if (!_isInitialized || _session == null)
            {
                return;
            }

            UpdateDynamiteTimers(deltaTime);
            if (_torchCooldown > 0f)
            {
                _torchCooldown = Mathf.Max(0f, _torchCooldown - deltaTime);
            }

            if (_ladderCooldown > 0f)
            {
                _ladderCooldown = Mathf.Max(0f, _ladderCooldown - deltaTime);
            }

            if (_walker != null)
            {
                _walker.ActionSpeedMultiplier = 1f;
            }

            if (_session.IsMenuOpen || _session.IsCutsceneActive || _session.IsChatInputActive)
            {
                ResetTransient();
                ReportIdle();
                return;
            }

            if (_session.IsPouringCrusher)
            {
                // v2.30: the player may walk away during the handoff. Walking too far from the crusher cancels the
                // unthrown remainder (GameSession checks the distance), so walking is allowed instead of locking it.
                _nearCrusher = true;
                _nearMerchant = false;
                ClearAimHighlight();
                CancelPickCharge();
                _cycleTimer = 0f;
                _draft.Reset();
                _draft.IsRing = true;
                _draft.RingProgress = _session.CrusherPourProgress;
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText("Передаю руду в дробилку… можно немного отойти")));
                Report();
                return;
            }

            HandleHotkeys(deltaTime);
            TickMagnet();

            AimInfo aim = ResolveAim();
            UpdateAimHighlight(aim);

            // Feedback 20.12.2026: aiming at a placed torch/ladder highlights the «E — Удалить факел/лестницу» button;
            // pressing E removes that object (shared for everyone in co-op via the host).
            FindPlaceableAim(out TorchLight aimTorch, out LadderView aimLadder);
            if (aimTorch != null || aimLadder != null)
            {
                _nearCrusher = false;
                _nearMerchant = false;
                _pickupTarget = null;
                _pickupProgressSeconds = 0f;
                _cycleTimer = 0f;
                CancelPickCharge();
                if (_viewTools != null)
                {
                    _viewTools.ChargeProgress = 0f;
                }

                _draft.Reset();
                _draft.SetRemoveRow(new HudHintRow(HudHintSegment.KeyText("E", aimTorch != null ? "Удалить факел" : "Удалить лестницу")));
                if (_interactAction != null && _interactAction.WasPressedThisFrame())
                {
                    if (aimTorch != null)
                    {
                        _session.TryRemoveTorch(aimTorch);
                    }
                    else if (aimLadder != null)
                    {
                        _session.TryRemoveLadder(aimLadder);
                    }
                }

                Report();
                return;
            }

            TickCrusher();
            TickMerchant();
            TickStylePavilion();
            if (_session.SelectedTool != ToolId.Hands && (aim.Nugget != null || aim.Artifact != null || aim.DroppedOre != null))
            {
                // Feedback 20.12.2026: finding/nugget aimed at with a tool was silent ("выберите 2–6") — tell the
                // player explicitly to take it with bare hands (slot 1) and highlight the pickup itself.
                _pickupTarget = null;
                _pickupProgressSeconds = 0f;
                CancelPickCharge();
                if (_viewTools != null)
                {
                    _viewTools.ChargeProgress = 0f;
                }

                _cycleTimer = 0f;
                _draft.Reset();
                string pickupLabel = aim.Artifact != null ? "взять руки (1) и подобрать находку" : aim.DroppedOre != null ? "взять руки (1) и подобрать руду" : "взять руки (1) и подобрать самородок";
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("1", pickupLabel)));
                ApplyCrusherHint();
                Report();
                return;
            }

            if (_session.SelectedTool == ToolId.Dynamite)
            {
                TickDynamite(aim, deltaTime);
                ApplyCrusherHint();
                Report();
                return;
            }

            switch (_session.SelectedTool)
            {
                case ToolId.Hands:
                    TickHands(aim, deltaTime);
                    break;
                case ToolId.Pick:
                    TickDigging(aim, deltaTime, ToolId.Pick);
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

        /// <summary>
        /// «Ловкие руки» card (feedback 19.12.2026): nuggets and findings within the card's magnet radius are collected
        /// automatically — no aiming and no holding LMB. Only items reachable in open air are pulled (not through solid
        /// rock), and only while the player is in control (not in menus/cutscenes, which Tick already filters out).
        /// </summary>
        private void TickMagnet()
        {
            if (_session == null || _walker == null)
            {
                return;
            }

            float radius = _session.Progression.HandsAutoPickupRadiusMeters;
            if (radius <= 0f)
            {
                return;
            }

            Vector3 origin = _walker.transform.position;
            Vector3 chest = origin + (Vector3.up * 1.15f);
            float radiusSq = radius * radius;

            NuggetView[] nuggets = _session.Nuggets;
            for (int i = 0; i < nuggets.Length; i++)
            {
                NuggetView nugget = nuggets[i];
                if (nugget == null || nugget.IsCollected || !nugget.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 pos = nugget.transform.position;
                Vector3 to = pos - origin;
                if ((to.x * to.x) + (to.z * to.z) > radiusSq || Mathf.Abs(to.y) > 2.6f)
                {
                    continue;
                }

                if (MagnetReachable(chest, pos))
                {
                    _session.TryCollectNugget(nugget);
                }
            }

            ArtifactView[] artifacts = _session.Artifacts;
            for (int i = 0; i < artifacts.Length; i++)
            {
                ArtifactView artifact = artifacts[i];
                if (artifact == null || artifact.IsCollected || !artifact.isActiveAndEnabled)
                {
                    continue;
                }

                Vector3 pos = artifact.transform.position;
                Vector3 to = pos - origin;
                if ((to.x * to.x) + (to.z * to.z) > radiusSq || Mathf.Abs(to.y) > 2.6f)
                {
                    continue;
                }

                if (MagnetReachable(chest, pos))
                {
                    _session.TryCollectArtifact(artifact);
                }
            }
        }

        private static bool MagnetReachable(Vector3 from, Vector3 targetPos)
        {
            Vector3 dir = targetPos - from;
            float dist = dir.magnitude;
            if (dist < 0.05f)
            {
                return true;
            }

            dir /= dist;
            if (!Physics.Raycast(from, dir, out RaycastHit hit, dist, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            // Clear line of sight: the first thing hit is the pickup itself (nugget / finding collider).
            return hit.collider.GetComponentInParent<NuggetView>() != null || hit.collider.GetComponentInParent<ArtifactView>() != null;
        }

        private void TickMerchant()
        {
            _nearMerchant = false;
            if (_session == null || _walker == null || !_session.HasMerchant)
            {
                return;
            }

            Vector3 to = _session.MerchantPosition - _walker.transform.position;
            to.y = 0f;
            if (to.magnitude > 5.2f)
            {
                return;
            }

            _nearMerchant = true;
            if (_interactAction != null && _interactAction.WasPressedThisFrame() && !_nearCrusher)
            {
                _session.TalkToMerchant();
            }
        }

        /// <summary>
        /// v2.27: the stylist NPC at the style pavilion works like the shop merchant: walking up shows his speech bubble
        /// «E — сменить внешность», E makes him wave and say a phrase, then the character customization screen opens.
        /// </summary>
        private void TickStylePavilion()
        {
            if (_session == null || _walker == null || !_session.HasStylePavilion)
            {
                return;
            }

            Vector3 anchor = _session.HasStyleNpc ? _session.StyleNpcPosition : _session.StylePavilionPosition;
            Vector3 to = anchor - _walker.transform.position;
            to.y = 0f;
            if (to.magnitude > StyleNpcInteractRange)
            {
                return;
            }

            if (_interactAction != null && _interactAction.WasPressedThisFrame() && !_nearCrusher && !_nearMerchant)
            {
                _session.TalkToStyleNpc();
            }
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
            if (_interactAction != null && _interactAction.WasPressedThisFrame() && !_session.IsCrushing && !_session.IsPouringCrusher)
            {
                _session.TryStartPouring();
            }
        }

        /// <summary>
        /// Geometric aim test against placed torches and ladders (they have no colliders, so they never block movement
        /// or digging). A torch is hit when the crosshair ray passes within 0.30 m of its handle/flame; a ladder when the
        /// ray crosses the ladder plane inside its rails/rungs, within 4 m.
        /// </summary>
        private void FindPlaceableAim(out TorchLight targetTorch, out LadderView targetLadder)
        {
            targetTorch = null;
            targetLadder = null;
            if (_camera == null || _session == null)
            {
                return;
            }

            const float maxRange = 4.0f;
            Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
            float best = float.MaxValue;

            var torches = _session.Torches;
            for (int i = 0; i < torches.Count; i++)
            {
                TorchLight torch = torches[i];
                if (torch == null)
                {
                    continue;
                }

                Vector3 basePoint = torch.transform.position + (torch.transform.up * 0.06f);
                Vector3 tipPoint = torch.transform.position + (torch.transform.up * 0.78f);
                float distance = RayToSegmentDistance(ray, basePoint, tipPoint, maxRange, out float along);
                if (along < 0.20f || along > maxRange || distance > 0.30f)
                {
                    continue;
                }

                if (along < best)
                {
                    best = along;
                    targetTorch = torch;
                    targetLadder = null;
                }
            }

            var ladders = _session.Ladders;
            for (int i = 0; i < ladders.Count; i++)
            {
                LadderView ladder = ladders[i];
                if (ladder == null)
                {
                    continue;
                }

                Vector3 localOrigin = ladder.ToLocal(ray.origin);
                Vector3 localDir = ladder.transform.InverseTransformDirection(ray.direction);
                if (Mathf.Abs(localDir.z) < 0.0005f)
                {
                    continue;
                }

                float t = (0.10f - localOrigin.z) / localDir.z;
                if (t < 0.25f || t > maxRange)
                {
                    continue;
                }

                Vector3 hit = localOrigin + (localDir * t);
                if (Mathf.Abs(hit.x) > 0.42f || hit.y < -0.10f || hit.y > ladder.Height + 0.15f)
                {
                    continue;
                }

                if (t < best)
                {
                    best = t;
                    targetLadder = ladder;
                    targetTorch = null;
                }
            }
        }

        private static float RayToSegmentDistance(Ray ray, Vector3 a, Vector3 b, float maxRayDistance, out float rayAlong)
        {
            Vector3 u = ray.direction.normalized;
            Vector3 v = b - a;
            Vector3 w = ray.origin - a;
            float aa = Vector3.Dot(u, u);
            float bb = Vector3.Dot(u, v);
            float cc = Vector3.Dot(v, v);
            float dd = Vector3.Dot(u, w);
            float ee = Vector3.Dot(v, w);
            float denom = (aa * cc) - (bb * bb);
            float s;
            float t;
            if (Mathf.Abs(denom) < 1e-6f)
            {
                s = 0f;
                t = Mathf.Clamp01(ee / Mathf.Max(1e-6f, cc));
                s = Mathf.Clamp(((bb * t) - dd) / aa, 0f, maxRayDistance);
            }
            else
            {
                s = Mathf.Clamp(((bb * ee) - (cc * dd)) / denom, 0f, maxRayDistance);
                t = Mathf.Clamp01(((aa * ee) - (bb * dd)) / denom);
            }

            rayAlong = s;
            Vector3 pRay = ray.origin + (u * s);
            Vector3 pSeg = a + (v * t);
            return Vector3.Distance(pRay, pSeg);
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
                int pending = Mathf.Max(1, _session.CrushPendingCount);
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText($"Дробилка перерабатывает руду… {pending} шт. · можно уходить")));
            }
            else if (_session.BackpackCount > 0)
            {
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("E", $"засыпать руду в корзину ({_session.BackpackCount} шт.)")));
            }
            else
            {
                _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText("Дробилка: рюкзак пуст")));
            }
        }

        private void HandleHotkeys(float deltaTime)
        {
            for (int i = 0; i < _slotActions.Length; i++)
            {
                if (_slotActions[i].WasPressedThisFrame())
                {
                    PressSlot((ToolId)i);
                }
            }

            if (_wheelCooldown > 0f)
            {
                _wheelCooldown = Mathf.Max(0f, _wheelCooldown - deltaTime);
            }

            // Mouse wheel switches to the next / previous unlocked tool (feedback 17.12.2026: wheel did nothing).
            if (_scrollAction != null)
            {
                float scrollY = _scrollAction.ReadValue<Vector2>().y;
                if (Mathf.Abs(scrollY) > 0.01f && _wheelCooldown <= 0f)
                {
                    CycleTool(scrollY > 0f ? 1 : -1);
                    _wheelCooldown = 0.09f;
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

            if (_torchAction != null && _torchAction.WasPressedThisFrame())
            {
                TryPlaceTorch();
            }

            if (_ladderAction != null && _ladderAction.WasPressedThisFrame())
            {
                TryPlaceLadder();
            }
        }

        /// <summary>G: places a burning torch on the aimed surface (within 4.6 m). Spacing (2.5 m) is enforced by the session.</summary>
        private void TryPlaceTorch()
        {
            if (_torchCooldown > 0f || _camera == null || _session == null)
            {
                return;
            }

            _torchCooldown = PlaceableCooldownSeconds;
            Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, TorchRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                _session.Notify("Факел: наведитесь на пол, стену или свод");
                return;
            }

            Vector3 position = hit.point + (hit.normal * 0.06f);
            _session.TryPlaceTorch(position, hit.normal);
        }

        /// <summary>
        /// L: places a 4 m wooden ladder against the aimed wall/slope (within 4.8 m), base at the player's feet.
        /// Ladders can also be placed while climbing to chain a taller climb.
        /// </summary>
        private void TryPlaceLadder()
        {
            if (_ladderCooldown > 0f || _camera == null || _session == null || _walker == null)
            {
                return;
            }

            _ladderCooldown = PlaceableCooldownSeconds;
            Ray ray = new Ray(_camera.transform.position, _camera.transform.forward);
            if (!Physics.Raycast(ray, out RaycastHit hit, LadderRange, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                _session.Notify("Лестница: наведитесь на стену или склон");
                return;
            }

            if (Mathf.Abs(hit.normal.y) > 0.58f)
            {
                _session.Notify("Лестница: наведитесь на стену или склон, а не на пол");
                return;
            }

            if (!_walker.IsGrounded && !_walker.IsClimbing)
            {
                _session.Notify("Лестницу можно ставить, стоя на земле или на лестнице");
                return;
            }

            Vector3 outward = hit.normal;
            outward.y = 0f;
            if (outward.sqrMagnitude < 0.01f)
            {
                _session.Notify("Лестница: нужна вертикальная стена");
                return;
            }

            outward.Normalize();
            Vector3 probeOrigin = new Vector3(hit.point.x, _walker.transform.position.y, hit.point.z) + (outward * 0.55f) + (Vector3.up * 1.0f);
            if (!Physics.Raycast(probeOrigin, -outward, out RaycastHit wallHit, 1.05f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                _session.Notify("Лестница: стена уходит из-под основания — наведитесь на стену пониже");
                return;
            }

            Vector3 basePosition = new Vector3(wallHit.point.x, _walker.transform.position.y, wallHit.point.z) + (outward * 0.06f);
            _session.TryPlaceLadder(basePosition, outward);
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
                case ToolId.Jackhammer: _session.Notify(MessageJackhammerLocked); break;
                case ToolId.Drill: _session.Notify(MessageDrillLocked); break;
                case ToolId.Cutter: _session.Notify(MessageCutterLocked); break;
            }
        }

        /// <summary>Selects the next (+1) or previous (-1) unlocked tool, wrapping around the 7 slots.</summary>
        private void CycleTool(int direction)
        {
            int count = ToolCatalog.ToolCount;
            int current = (int)_session.SelectedTool;
            for (int step = 1; step <= count; step++)
            {
                int index = ((current + (direction * step)) % count + count) % count;
                ToolId tool = (ToolId)index;
                if (_session.IsToolUnlocked(tool))
                {
                    _cycleTimer = 0f;
                    _session.SelectTool(tool);
                    return;
                }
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

            DroppedOreView droppedOre = hit.collider.GetComponentInParent<DroppedOreView>();
            if (droppedOre != null)
            {
                aim.DroppedOre = droppedOre;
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
                || (aim.Artifact != null && aim.Artifact.isActiveAndEnabled && !aim.Artifact.IsCollected)
                || (aim.DroppedOre != null && aim.DroppedOre.isActiveAndEnabled && !aim.DroppedOre.IsCollected);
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

            Vector3 targetPosition = aim.Artifact != null ? aim.Artifact.transform.position
                : aim.DroppedOre != null ? aim.DroppedOre.transform.position
                : aim.Nugget.transform.position;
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
            string label = aim.Artifact != null ? "Подобрать находку"
                : aim.DroppedOre != null ? $"Подобрать руду ({aim.DroppedOre.Pieces} шт.)"
                : "Подобрать самородок";
            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", label)));
            if (!_primaryAction.IsPressed())
            {
                _pickupTarget = null;
                _pickupProgressSeconds = 0f;
                return;
            }

            UnityEngine.Object current = (UnityEngine.Object)aim.Artifact != null ? aim.Artifact
                : (UnityEngine.Object)aim.DroppedOre != null ? aim.DroppedOre
                : aim.Nugget;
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
                else if (aim.DroppedOre != null)
                {
                    _session.TryCollectDroppedOre(aim.DroppedOre);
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
            _draft.IsRing = false;
            if (_walker != null)
            {
                _walker.ActionSpeedMultiplier = 1f;
            }

            if (tool != ToolId.Pick)
            {
                CancelPickCharge();
            }

            if (_session.IsBackpackFull)
            {
                CancelPickCharge();
                _cycleTimer = 0f;
                _draft.SetWarningRow(_session.IsCrushing ? "Рюкзак полон — руда уже перерабатывается" : MessageBackpackFull);
                return;
            }

            // Pickaxe RMB heavy swing (feedback 16.12.2026): no more spam. Hold RMB to wind up — the pick leans back,
            // the ring by the crosshair fills and walking slows down. Release on a full ring for one heavy strike
            // (+radius, +power, bigger swing); release early and the swing is simply cancelled.
            bool chargingRow = false;
            if (tool == ToolId.Pick)
            {
                bool secondaryHeld = _secondaryAction.IsPressed();
                if (_heavyCooldown > 0f)
                {
                    // Heavy swing cooldown (feedback 17.12.2026): RMB is ignored completely during the cooldown —
                    // no wind-up, no charge ring, no pickaxe lean. A button still held when the cooldown runs out
                    // must be released and pressed again, so you can never pre-hold RMB through the cooldown.
                    CancelPickCharge();
                    if (secondaryHeld)
                    {
                        _waitForSecondaryRelease = true;
                    }
                }
                else
                {
                    if (!secondaryHeld)
                    {
                        _waitForSecondaryRelease = false;
                    }

                    if (secondaryHeld && !_waitForSecondaryRelease)
                    {
                        _chargingPick = true;
                        _pickCharge = Mathf.Min(ToolCatalog.PickChargeSeconds, _pickCharge + deltaTime);
                        _cycleTimer = 0f;
                        if (_viewTools != null)
                        {
                            _viewTools.ChargeProgress = PickChargeProgress;
                        }

                        if (_walker != null)
                        {
                            _walker.ActionSpeedMultiplier = ToolCatalog.ChargeWalkMultiplier;
                        }

                        _draft.IsRing = true;
                        _draft.RingProgress = PickChargeProgress;
                        bool full = _pickCharge >= ToolCatalog.PickChargeSeconds - 0.02f;
                        _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ПКМ", full ? "заряд полон — отпустите: тяжёлый удар" : "замах… держите до полного кольца")));
                        chargingRow = true;
                    }
                    else if (_chargingPick)
                    {
                        bool full = _pickCharge >= ToolCatalog.PickChargeSeconds - 0.02f;
                        CancelPickCharge();
                        _cycleTimer = 0f;
                        if (full)
                        {
                            PerformPickStrike(aim, true);
                        }

                        return;
                    }
                }
            }

            if (tool != ToolId.Pick && !aim.HitsMountain)
            {
                _cycleTimer = 0f;
                if (_viewTools != null)
                {
                    _viewTools.ChargeProgress = 0f;
                }

                return;
            }

            if (!chargingRow)
            {
                switch (tool)
                {
                    case ToolId.Pick:
                        if (_heavyCooldown > 0f)
                        {
                            // No charge ring during the cooldown: only the timer text, so nothing looks like a wind-up.
                            _draft.IsRing = false;
                            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.PlainText($"Тяжёлый замах перезаряжается: {Mathf.CeilToInt(_heavyCooldown)} с")));
                            _draft.Rows.Add(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "удар")));
                        }
                        else
                        {
                            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", "удар"), HudHintSegment.Separator("·"), HudHintSegment.KeyText("ПКМ", "замах")));
                        }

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
            }

            // Tool role hint: warn when the selected tool cannot break the aimed rock at this depth or is a poor fit.
            // Deeper strata are tougher (MountainGrid.EffectiveHardness), so a starting pickaxe stops taking deep granite.
            if (TryAimedRock(aim, out RockMaterial aimed, out int vx, out int vy, out int vz))
            {
                int effectivenessBp = ToolCatalog.EffectivenessBp(tool, aimed);
                string rockName = RockCatalog.NameOf((int)aimed);
                float depth = _session.MtGrid != null ? _session.MtGrid.GetVoxelDepthMeters(vx, vy, vz) : 0f;
                float hardness = MountainGrid.EffectiveHardness(aimed, depth);
                float hintPower = _session.GetToolPower(tool) * ((tool == ToolId.Pick && _pickCharge >= ToolCatalog.PickChargeSeconds - 0.02f) ? ToolCatalog.HeavySwingPowerMultiplier : 1f);
                float factor = hintPower * (effectivenessBp / 10000f) / hardness;
                if (factor < ToolCatalog.MinPowerToBreak)
                {
                    ToolId best = ToolCatalog.BestToolFor(aimed);
                    if (tool == ToolId.Pick)
                    {
                        _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"«{rockName}»: кирка не берёт — улучшите кирку в лавке торговца (E) или возьмите {ToolCatalog.ToolName(best)}")));
                    }
                    else
                    {
                        _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"«{rockName}»: {ToolCatalog.ToolName(tool)} не берёт — нужен {ToolCatalog.ToolName(best)}")));
                    }
                }
                else if (effectivenessBp < ToolCatalog.PoorFitThresholdBp)
                {
                    ToolId best = ToolCatalog.BestToolFor(aimed);
                    _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"«{rockName}»: {ToolCatalog.ToolName(tool)} плохо берёт — нужен {ToolCatalog.ToolName(best)}")));
                }
                else if (effectivenessBp >= 15000 && !chargingRow && !_draft.IsRing)
                {
                    _draft.Rows.Add(new HudHintRow(HudHintSegment.PlainText($"«{rockName}» · {ToolCatalog.ToolName(tool)} — самое то")));
                }
            }

            if (chargingRow)
            {
                return;
            }

            if (!_primaryAction.IsPressed())
            {
                _cycleTimer = 0f;
                _draft.IsRing = false;
                if (_viewTools != null)
                {
                    _viewTools.ChargeProgress = 0f;
                }

                return;
            }

            float cycle = _session.GetToolCycleSeconds(tool);
            if (cycle <= 0f)
            {
                if (_viewTools != null)
                {
                    _viewTools.ChargeProgress = 0f;
                }

                return;
            }

            _cycleTimer += deltaTime;
            float cycleProgress = Mathf.Clamp01(_cycleTimer / cycle);
            // Feedback 18.12.2026: holding LMB must wind the tool up too (the same lean-back pose as the RMB charge),
            // then the swing lands when the ring is full.
            if (_viewTools != null)
            {
                _viewTools.ChargeProgress = cycleProgress * 0.92f;
            }

            _draft.IsRing = true;
            _draft.RingProgress = cycleProgress;
            if (_cycleTimer < cycle)
            {
                return;
            }

            _cycleTimer = 0f;
            PerformPickStrike(aim, false);
        }

        /// <summary>0..1 fill of the pickaxe RMB wind-up ring (also used by tests and the HUD).</summary>
        public float PickChargeProgress => Mathf.Clamp01(_pickCharge / ToolCatalog.PickChargeSeconds);

        /// <summary>True while RMB is held and the pickaxe is being wound up for a heavy swing.</summary>
        public bool IsChargingPick => _chargingPick;

        /// <summary>Seconds left until the next heavy pickaxe swing is allowed.</summary>
        public float HeavyCooldownRemaining => _heavyCooldown;

        public float HeavyCooldownProgress => _heavyCooldownTotal > 0f ? 1f - Mathf.Clamp01(_heavyCooldown / _heavyCooldownTotal) : 1f;

        private void CancelPickCharge()
        {
            _chargingPick = false;
            _pickCharge = 0f;
            if (_viewTools != null)
            {
                _viewTools.ChargeProgress = 0f;
            }
        }

        private void PerformPickStrike(AimInfo aim, bool heavy)
        {
            ToolId tool = _session.SelectedTool;
            float radius = _session.GetToolRadius(tool) * (heavy ? ToolCatalog.HeavySwingRadiusMultiplier : 1f);
            float power = _session.GetToolPower(tool) * (heavy ? ToolCatalog.HeavySwingPowerMultiplier : 1f);
            bool hitMountain = aim.HitsMountain;
            Vector3 center = StrikeCenter(aim, radius);
            // v2.30: the pickaxe can be wound up and swung even when not looking at rock/ore; only an actual hit on
            // the mountain digs, a miss simply plays the swing animation (and starts the heavy cooldown).
            DigResult result = hitMountain ? _session.Strike(center, radius, power, tool, heavy) : new DigResult();
            if (heavy)
            {
                // The heavy swing starts its cooldown whether or not the rock broke (a miss still swings the pick).
                _heavyCooldownTotal = Mathf.Max(0.1f, _session.GetHeavyCooldownSeconds());
                _heavyCooldown = _heavyCooldownTotal;
            }

            bool clientCoop = _session.IsNetworkClient;
            if (result.AnyChange || clientCoop)
            {
                // On a co-op client the strike travels to the host first; the swing is shown immediately for feedback.
                _session.NotifyToolFirstUse(tool);
                if (_viewTools != null)
                {
                    _viewTools.TriggerSwing(heavy ? 1.7f : (tool == ToolId.Jackhammer || tool == ToolId.Drill || tool == ToolId.Cutter ? 0.85f : 1f));
                }
            }
            else if (!hitMountain && _viewTools != null)
            {
                // Free swing in the air / at the ground away from the mountain: no digging, just the animation.
                _viewTools.TriggerSwing(heavy ? 1.7f : 1f);
            }
        }

        /// <summary>Rock voxel just under the crosshair (used for the tool role hint and depth-aware hardness).</summary>
        private bool TryAimedRock(AimInfo aim, out RockMaterial material, out int x, out int y, out int z)
        {
            material = RockMaterial.Air;
            x = y = z = 0;
            MountainGrid grid = _session.MtGrid;
            if (grid == null || !aim.HitsMountain)
            {
                return false;
            }

            MountainGrid.WorldToVoxel(aim.HitPoint - (aim.HitNormal * 0.2f), out x, out y, out z);
            material = grid.GetMaterial(x, y, z);
            if (material == RockMaterial.Air)
            {
                MountainGrid.WorldToVoxel(aim.HitPoint + (aim.HitNormal * 0.1f), out x, out y, out z);
                material = grid.GetMaterial(x, y, z);
            }

            return material != RockMaterial.Air;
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

            if (_session.DynamiteCharges <= 0)
            {
                _draft.SetWarningRow(string.Format(MessageNoDynamiteChargesFormat, _session.DynamitePriceCoins));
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

            _draft.SetSimpleRow(new HudHintRow(HudHintSegment.KeyText("ЛКМ", $"заложить заряд динамита (осталось: {_session.DynamiteCharges} шт.)")));
            if (_primaryAction.WasPressedThisFrame())
            {
                if (!_session.ConsumeDynamiteCharge())
                {
                    _draft.SetWarningRow(string.Format(MessageNoDynamiteChargesFormat, _session.DynamitePriceCoins));
                    return;
                }

                Vector3 normal = aim.HitNormal.sqrMagnitude < 0.0001f ? Vector3.up : aim.HitNormal.normalized;
                Vector3 position = aim.HitPoint + (normal * 0.045f);
                _chargePosition = position;
                _chargeObject = _session.SpawnDynamiteCharge(position, normal);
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

            if (_heavyCooldown > 0f)
            {
                _heavyCooldown = Mathf.Max(0f, _heavyCooldown - deltaTime);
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

        /// <summary>Highlights the nugget/finding/ore pile under the crosshair (whichever tool is selected).</summary>
        private void UpdateAimHighlight(AimInfo aim)
        {
            NuggetView nugget = aim.Nugget != null && aim.Nugget.isActiveAndEnabled && !aim.Nugget.IsCollected ? aim.Nugget : null;
            ArtifactView artifact = aim.Artifact != null && aim.Artifact.isActiveAndEnabled && !aim.Artifact.IsCollected ? aim.Artifact : null;
            DroppedOreView droppedOre = aim.DroppedOre != null && aim.DroppedOre.isActiveAndEnabled && !aim.DroppedOre.IsCollected ? aim.DroppedOre : null;

            if (_highlightedNugget != null && _highlightedNugget != nugget)
            {
                _highlightedNugget.SetHighlighted(false);
                _highlightedNugget = null;
            }

            if (_highlightedArtifact != null && _highlightedArtifact != artifact)
            {
                _highlightedArtifact.SetHighlighted(false);
                _highlightedArtifact = null;
            }

            if (_highlightedDroppedOre != null && _highlightedDroppedOre != droppedOre)
            {
                _highlightedDroppedOre.SetHighlighted(false);
                _highlightedDroppedOre = null;
            }

            if (nugget != null)
            {
                nugget.SetHighlighted(true);
                _highlightedNugget = nugget;
            }

            if (artifact != null)
            {
                artifact.SetHighlighted(true);
                _highlightedArtifact = artifact;
            }

            if (droppedOre != null)
            {
                droppedOre.SetHighlighted(true);
                _highlightedDroppedOre = droppedOre;
            }
        }

        private void ClearAimHighlight()
        {
            if (_highlightedNugget != null)
            {
                _highlightedNugget.SetHighlighted(false);
                _highlightedNugget = null;
            }

            if (_highlightedArtifact != null)
            {
                _highlightedArtifact.SetHighlighted(false);
                _highlightedArtifact = null;
            }

            if (_highlightedDroppedOre != null)
            {
                _highlightedDroppedOre.SetHighlighted(false);
                _highlightedDroppedOre = null;
            }
        }

        private void ResetTransient()
        {
            ClearAimHighlight();
            _cycleTimer = 0f;
            _waitForSecondaryRelease = false;
            _pickupTarget = null;
            _pickupProgressSeconds = 0f;
            CancelPickCharge();
            if (_walker != null)
            {
                _walker.ActionSpeedMultiplier = 1f;
            }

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
