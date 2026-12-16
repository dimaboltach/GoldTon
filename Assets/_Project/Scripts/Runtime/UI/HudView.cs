using System;
using System.Text;
using GoldTon.Goals;
using GoldTon.Progression;
using UnityEngine;
using UnityEngine.UIElements;

namespace GoldTon.UI
{
    /// <summary>
    /// In-game HUD (UI Toolkit) transferred from the approved final HTML prototype: goal, total gold,
    /// coins/level/XP, crosshair with progress ring, hint card, toasts, 7 tool slots, contextual hint
    /// and two-column key hints. Updated only from GameSession events, never polled in Update.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudView : MonoBehaviour
    {
        private const int ToolSlotCount = 7;
        private const int UnlockedToolSlots = 3;
        private const int MaxToasts = 5;
        private const long ToastLifetimeMs = 2600;

        private static readonly string[] SlotLabels = { "Руки", "Лоток", "Лопата", "Эжектор", "Гидромонитор", "Гидрофреза", "Драга" };
        private static readonly string[] SlotIconClasses = { "slot-icon--hand", "slot-icon--pan", "slot-icon--shovel", "slot-icon--ejector", "slot-icon--monitor", "slot-icon--lock", "slot-icon--lock" };
        private static readonly string[] SlotIconSwapClasses = { "slot-icon--hand", "slot-icon--pan", "slot-icon--shovel", "slot-icon--ejector", "slot-icon--monitor", "slot-icon--lock" };

        [SerializeField] private GameSession _session;
        [SerializeField] private StyleSheet _styleSheet;

        private UIDocument _document;
        private VisualElement _root;

        // Goal (top-left)
        private VisualElement _goalBlock;
        private VisualElement _goalFill;
        private Label _goalEyebrow;
        private Label _goalText;

        // Total (top-center)
        private VisualElement _totalFill;
        private Label _totalValue;
        private Label _totalGoal;
        private Label _totalPercent;

        // Status (top-right)
        private VisualElement _coinsPanel;
        private Label _coinsValue;
        private Label _levelText;
        private VisualElement _xpFill;

        // Crosshair / hint
        private VisualElement _ringMount;
        private ProgressRingElement _ring;
        private VisualElement _crosshairDot;
        private VisualElement _crosshairHand;
        private Label _washLabel;
        private VisualElement _hintCard;
        private VisualElement _hintProgressFill;
        private string _hintStructureSignature;

        // Toasts / slots / hints
        private VisualElement _toastsContainer;
        private VisualElement _slotsContainer;
        private Label _contextHint;
        private VisualElement _keyHintsContainer;
        private readonly VisualElement[] _slotItems = new VisualElement[ToolSlotCount];
        private readonly VisualElement[] _slotIcons = new VisualElement[ToolSlotCount];

        private bool _isBound;
        private bool _isSubscribed;

        public void Configure(GameSession session, StyleSheet styleSheet)
        {
            _session = session;
            _styleSheet = styleSheet;
        }

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            if (_document == null)
            {
                return;
            }

            _root = _document.rootVisualElement;
            if (_root == null)
            {
                return;
            }

            if (_styleSheet != null && !_root.styleSheets.Contains(_styleSheet))
            {
                _root.styleSheets.Add(_styleSheet);
            }

            // Development flag: the style pilot can be launched with -noHud to capture clean backdrops.
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-noHud") >= 0)
            {
                _root.style.display = DisplayStyle.None;
                return;
            }

            BindElements();
            Subscribe();
            RefreshAllFromSession();
        }

        private void OnDisable()
        {
            Unsubscribe();
        }

        private void BindElements()
        {
            _goalBlock = _root.Q<VisualElement>("goal-block");
            _goalFill = _root.Q<VisualElement>("goal-fill");
            _goalEyebrow = _root.Q<Label>("goal-eyebrow");
            _goalText = _root.Q<Label>("goal-text");

            _totalFill = _root.Q<VisualElement>("total-fill");
            _totalValue = _root.Q<Label>("total-value");
            _totalGoal = _root.Q<Label>("total-goal");
            _totalPercent = _root.Q<Label>("total-percent");

            _coinsPanel = _root.Q<VisualElement>("coins-panel");
            _coinsValue = _root.Q<Label>("coins-value");
            _levelText = _root.Q<Label>("level-text");
            _xpFill = _root.Q<VisualElement>("xp-fill");

            _ringMount = _root.Q<VisualElement>("ring-mount");
            _crosshairDot = _root.Q<VisualElement>("crosshair-dot");
            _crosshairHand = _root.Q<VisualElement>("crosshair-hand");
            _washLabel = _root.Q<Label>("wash-label");
            _hintCard = _root.Q<VisualElement>("hint-card");
            _toastsContainer = _root.Q<VisualElement>("toasts");
            _slotsContainer = _root.Q<VisualElement>("slots");
            _contextHint = _root.Q<Label>("context-hint");
            _keyHintsContainer = _root.Q<VisualElement>("key-hints");

            if (_ringMount != null)
            {
                _ring = new ProgressRingElement();
                _ring.AddToClassList("wash-ring");
                _ringMount.Add(_ring);
                _ringMount.style.display = DisplayStyle.None;
            }

            if (_crosshairHand != null)
            {
                _crosshairHand.style.display = DisplayStyle.None;
            }

            if (_washLabel != null)
            {
                _washLabel.style.display = DisplayStyle.None;
            }

            if (_hintCard != null)
            {
                _hintCard.style.display = DisplayStyle.None;
            }

            if (_contextHint != null)
            {
                _contextHint.style.display = DisplayStyle.None;
            }

            BuildSlots();
            BuildKeyHints();

            _isBound = _totalValue != null && _totalFill != null && _coinsValue != null && _crosshairDot != null
                && _slotsContainer != null && _toastsContainer != null && _goalFill != null;
        }

        private static VisualElement MakeIgnoreElement(string className)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(className))
            {
                element.AddToClassList(className);
            }

            return element;
        }

        private static Label MakeIgnoreLabel(string text, string className)
        {
            var label = new Label(text ?? string.Empty) { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(className))
            {
                label.AddToClassList(className);
            }

            return label;
        }

        private void BuildSlots()
        {
            if (_slotsContainer == null)
            {
                return;
            }

            _slotsContainer.Clear();
            for (int i = 0; i < ToolSlotCount; i++)
            {
                VisualElement item = MakeIgnoreElement("slot-item");
                item.name = "slot-item-" + (i + 1);
                VisualElement slot = MakeIgnoreElement("slot");
                Label key = MakeIgnoreLabel((i + 1).ToString(), "slot-key");
                VisualElement icon = MakeIgnoreElement("slot-icon");
                icon.AddToClassList(SlotIconClasses[i]);
                slot.Add(key);
                slot.Add(icon);
                Label label = MakeIgnoreLabel(SlotLabels[i], "slot-label");
                item.Add(slot);
                item.Add(label);
                _slotsContainer.Add(item);
                _slotItems[i] = item;
                _slotIcons[i] = icon;
            }
        }

        private void BuildKeyHints()
        {
            if (_keyHintsContainer == null)
            {
                return;
            }

            _keyHintsContainer.Clear();
            _keyHintsContainer.Add(BuildKeyColumn(new[] { new[] { "TAB", "Снаряжение" }, new[] { "K", "Навыки" }, new[] { "B", "Строительство" } }));
            _keyHintsContainer.Add(BuildKeyColumn(new[] { new[] { "X", "Убрать" }, new[] { "ESC", "Меню" }, new[] { "SPACE", "Прыжок" } }));
        }

        private static VisualElement BuildKeyColumn(string[][] rows)
        {
            VisualElement column = MakeIgnoreElement("kh-col");
            for (int i = 0; i < rows.Length; i++)
            {
                VisualElement row = MakeIgnoreElement("kh-row");
                Label key = MakeIgnoreLabel(rows[i][0], "keycap");
                key.AddToClassList("keycap--dark");
                Label text = MakeIgnoreLabel(rows[i][1], "kh-text");
                row.Add(key);
                row.Add(text);
                column.Add(row);
            }

            return column;
        }

        private void Subscribe()
        {
            if (_session == null || _isSubscribed)
            {
                return;
            }

            _session.GoldChanged += OnGoldChanged;
            _session.GoldCredited += OnGoldCredited;
            _session.ToolChanged += OnToolChanged;
            _session.HudStateChanged += OnHudStateChanged;
            _session.ProgressChanged += OnProgressChanged;
            _session.LevelGained += OnLevelGained;
            _session.GoalCompleted += OnGoalCompleted;
            _session.SluiceChanged += OnSluiceChanged;
            _session.ToastRequested += OnToastRequested;
            _session.EffectsChanged += OnEffectsChanged;
            _session.ToolUnlockChanged += OnToolUnlockChanged;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (_session == null || !_isSubscribed)
            {
                return;
            }

            _session.GoldChanged -= OnGoldChanged;
            _session.GoldCredited -= OnGoldCredited;
            _session.ToolChanged -= OnToolChanged;
            _session.HudStateChanged -= OnHudStateChanged;
            _session.ProgressChanged -= OnProgressChanged;
            _session.LevelGained -= OnLevelGained;
            _session.GoalCompleted -= OnGoalCompleted;
            _session.SluiceChanged -= OnSluiceChanged;
            _session.ToastRequested -= OnToastRequested;
            _session.EffectsChanged -= OnEffectsChanged;
            _session.ToolUnlockChanged -= OnToolUnlockChanged;
            _isSubscribed = false;
        }

        private void OnToastRequested(string text, ToastKind kind)
        {
            if (!_isBound)
            {
                return;
            }

            string toastClass = kind == ToastKind.Xp ? "toast--xp" : (kind == ToastKind.Gold ? "toast--gold" : null);
            AddToast(text, toastClass, false);
        }

        private void OnEffectsChanged()
        {
            RefreshContextHint();
        }

        private void OnToolUnlockChanged()
        {
            if (!_isBound)
            {
                return;
            }

            RefreshSlots(_session.SelectedTool);
        }

        private void RefreshAllFromSession()
        {
            if (_session == null || !_isBound)
            {
                return;
            }

            if (_totalGoal != null)
            {
                long goalDg = _session.DisplayGoalGoldDg;
                _totalGoal.text = "/ " + FormatWholeGrams(goalDg) + " г";
            }

            OnGoldChanged(_session.TotalGoldDg, _session.Coins);
            OnToolChanged(_session.SelectedTool);
            OnHudStateChanged(_session.CurrentHudState ?? HudState.Idle);
            OnProgressChanged();
        }

        // ------------------------------------------------------------------ Event handlers

        private void OnGoldChanged(long totalGoldDg, long coins)
        {
            if (!_isBound)
            {
                return;
            }

            _totalValue.text = HudFormatting.FormatGrams(totalGoldDg);
            long goalDg = _session != null ? _session.DisplayGoalGoldDg : 10000L;
            float percent = goalDg > 0L ? Mathf.Clamp((float)totalGoldDg / goalDg, 0f, 1f) * 100f : 0f;
            _totalFill.style.width = Length.Percent(percent);
            if (_totalPercent != null)
            {
                _totalPercent.text = FormatPercent(percent);
            }

            if (_coinsValue != null)
            {
                _coinsValue.text = HudFormatting.FormatInteger(coins);
            }

            RefreshContextHint();
        }

        private void OnProgressChanged()
        {
            if (!_isBound || _session == null)
            {
                return;
            }

            if (_coinsValue != null)
            {
                _coinsValue.text = HudFormatting.FormatInteger(_session.Coins);
            }

            PlayerProgression progression = _session.Progression;
            if (progression != null && _levelText != null)
            {
                if (progression.IsMaxLevel)
                {
                    _levelText.text = $"Ур. {progression.Level} · максимум";
                }
                else
                {
                    _levelText.text = $"Ур. {progression.Level} · {progression.Xp} / {progression.XpNextThreshold} XP";
                }

                if (_xpFill != null)
                {
                    float ratio = progression.IsMaxLevel ? 1f : Mathf.Clamp01((float)progression.Xp / Mathf.Max(1, progression.XpNextThreshold));
                    _xpFill.style.width = Length.Percent(ratio * 100f);
                }
            }

            RefreshGoal();
            RefreshContextHint();
        }

        private void RefreshGoal()
        {
            if (_goalEyebrow == null || _goalFill == null || _goalText == null || _session == null || _session.Goals == null)
            {
                return;
            }

            GoalView view = _session.Goals.GetCurrentGoal();
            _goalEyebrow.text = $"ЦЕЛЬ {view.Number}/{view.Total} · {view.Title.ToUpperInvariant()}";
            _goalFill.style.width = Length.Percent(Mathf.Clamp01(view.Progress) * 100f);
            _goalText.text = view.ProgressText;

            // The gold target switches from the Verkhovye 1 kg to the Porog 20 kg once Act 2 opens.
            long totalGoalDg = _session.DisplayGoalGoldDg;
            if (_totalGoal != null)
            {
                _totalGoal.text = "/ " + FormatWholeGrams(totalGoalDg) + " г";
            }

            if (_totalFill != null)
            {
                float percent = totalGoalDg > 0L ? Mathf.Clamp((float)_session.TotalGoldDg / totalGoalDg, 0f, 1f) * 100f : 0f;
                _totalFill.style.width = Length.Percent(percent);
                if (_totalPercent != null)
                {
                    _totalPercent.text = FormatPercent(percent);
                }
            }
        }

        private void RefreshContextHint()
        {
            if (_contextHint == null || _session == null || _session.Goals == null)
            {
                return;
            }

            string text = string.Empty;
            bool accent = false;

            // Active timers replace the goal hint while they run (uses the existing context-hint block, GDD 4.8, 9.3).
            ActiveSkills skills = _session.ActiveSkills;
            if (_session.IsFeverActive)
            {
                text = $"Лихорадка! ×1,5 к золоту · ещё {ActiveSkills.CeilSeconds(skills.FeverRemaining)} с";
                accent = true;
            }
            else if (skills != null && skills.IsActive(ActiveSkills.SlotSpeed))
            {
                text = $"Забойный азарт · ещё {ActiveSkills.CeilSeconds(skills.ActiveRemaining(ActiveSkills.SlotSpeed))} с";
                accent = true;
            }
            else if (skills != null && skills.IsActive(ActiveSkills.SlotBreath))
            {
                text = $"Второе дыхание · ещё {ActiveSkills.CeilSeconds(skills.ActiveRemaining(ActiveSkills.SlotBreath))} с";
                accent = true;
            }
            else if (skills != null && skills.IsActive(ActiveSkills.SlotSense))
            {
                text = $"Золотой глаз · ещё {ActiveSkills.CeilSeconds(skills.ActiveRemaining(ActiveSkills.SlotSense))} с";
                accent = true;
            }

            GoalSystem goals = _session.Goals;
            GoalView view = goals.GetCurrentGoal();
            if (!string.IsNullOrEmpty(text))
            {
                // Timer lines take priority over the goal hint.
            }
            else if (view.AllDone)
            {
                text = "Порог пройден · «Старое русло» — в следующих обновлениях";
                accent = true;
            }
            else
            {
                switch (goals.ActiveIndex)
                {
                    case 0:
                        text = "WASD — идти · ЛКМ — подобрать самородок";
                        break;
                    case 1:
                        text = "Возьмите лоток (2) и промойте породу у воды, удерживая ЛКМ";
                        break;
                    case 2:
                        text = _session.IsSluiceInstalled
                            ? "Лопата: наведитесь на залежь, удерживайте ЛКМ, чтобы набрать"
                            : "B — поставить желоб";
                        break;
                    case 3:
                        text = "Улучшения — в TAB";
                        accent = true;
                        break;
                    case 4:
                        text = "У старых корней что-то блестит";
                        break;
                    case 5:
                        if (_session.Progression != null && _session.Progression.FreePoints > 0)
                        {
                            text = "K — навыки";
                            accent = true;
                        }

                        break;
                    case 6:
                        text = "Завал на востоке разберётся, когда золота станет 1 000 г";
                        break;
                    case 7:
                        text = "За завалом Золотая гора: гидромонитор (5) размывает твёрдый пласт";
                        accent = true;
                        break;
                    case 8:
                        text = "Дно горы: копайте вглубь до золотой жилы — она у подошвы в центре";
                        accent = true;
                        break;
                    case 9:
                        text = "Эжектор (4) у воды: ЛКМ — всосать породу в желоб, ПКМ — продувка плотного гравия";
                        break;
                }
            }

            if (string.IsNullOrEmpty(text))
            {
                _contextHint.style.display = DisplayStyle.None;
                return;
            }

            _contextHint.text = text;
            _contextHint.EnableInClassList("is-accent", accent);
            _contextHint.style.display = DisplayStyle.Flex;
        }

        private void OnGoldCredited(long goldDg)
        {
            if (!_isBound || goldDg <= 0L)
            {
                return;
            }

            AddToast("+" + HudFormatting.FormatGrams(goldDg) + " г", "toast--gold", true);
        }

        private void OnLevelGained(int level)
        {
            if (!_isBound)
            {
                return;
            }

            AddToast("Новый уровень!", "toast--level", false);
            if (_coinsPanel != null)
            {
                _coinsPanel.AddToClassList("is-levelup");
                _coinsPanel.schedule.Execute(() => _coinsPanel.RemoveFromClassList("is-levelup")).StartingIn(1400);
            }
        }

        private void OnGoalCompleted(int index)
        {
            if (!_isBound)
            {
                return;
            }

            AddToast("Цель выполнена", "toast--goal", false);
        }

        private void OnSluiceChanged()
        {
            RefreshContextHint();
        }

        private void AddToast(string text, string kindClass, bool withIcon)
        {
            if (_toastsContainer == null)
            {
                return;
            }

            while (_toastsContainer.childCount >= MaxToasts)
            {
                _toastsContainer.RemoveAt(0);
            }

            VisualElement toast = MakeIgnoreElement("toast");
            if (!string.IsNullOrEmpty(kindClass))
            {
                toast.AddToClassList(kindClass);
            }

            if (withIcon)
            {
                VisualElement icon = MakeIgnoreElement("toast-icon");
                toast.Add(icon);
            }

            Label label = MakeIgnoreLabel(text, "toast-text");
            toast.Add(label);
            _toastsContainer.Add(toast);
            toast.schedule.Execute(() =>
            {
                if (toast.parent != null)
                {
                    toast.RemoveFromHierarchy();
                }
            }).StartingIn(ToastLifetimeMs);
        }

        private void OnToolChanged(ToolId tool)
        {
            if (!_isBound)
            {
                return;
            }

            RefreshSlots(tool);
        }

        private void RefreshSlots(ToolId tool)
        {
            for (int i = 0; i < ToolSlotCount; i++)
            {
                VisualElement item = _slotItems[i];
                if (item == null)
                {
                    continue;
                }

                // Slot 3 (shovel) unlocks after goal 2; slots 4-5 (ejector, hydromonitor) unlock after the Verkhovye (1 kg);
                // slots 6-7 belong to Acts 3-4.
                bool unlocked = i < 5 && _session != null && _session.IsToolUnlocked((ToolId)i);
                bool locked = !unlocked;
                bool selected = unlocked && (int)tool == i;
                item.EnableInClassList("selected", selected);
                item.EnableInClassList("locked", locked);
                if (_slotIcons[i] != null)
                {
                    for (int c = 0; c < SlotIconSwapClasses.Length; c++)
                    {
                        _slotIcons[i].RemoveFromClassList(SlotIconSwapClasses[c]);
                    }

                    _slotIcons[i].AddToClassList(locked ? "slot-icon--lock" : SlotIconClasses[i]);
                }
            }
        }

        private void OnHudStateChanged(HudState state)
        {
            if (!_isBound)
            {
                return;
            }

            bool isHand = state.IsHandCursorVisible;
            _crosshairDot.style.display = isHand ? DisplayStyle.None : DisplayStyle.Flex;
            if (_crosshairHand != null)
            {
                _crosshairHand.style.display = isHand ? DisplayStyle.Flex : DisplayStyle.None;
            }

            if (_ringMount != null && _ring != null)
            {
                bool showRing = state.IsRingVisible && !isHand;
                _ringMount.style.display = showRing ? DisplayStyle.Flex : DisplayStyle.None;
                if (showRing)
                {
                    _ring.Progress = state.RingProgress;
                }
            }

            if (_washLabel != null)
            {
                _washLabel.style.display = state.IsWashLabelVisible ? DisplayStyle.Flex : DisplayStyle.None;
            }

            ApplyHint(state);
        }

        private void ApplyHint(HudState state)
        {
            if (_hintCard == null)
            {
                return;
            }

            if (!state.HasHint)
            {
                _hintCard.style.display = DisplayStyle.None;
                _hintStructureSignature = null;
                _hintProgressFill = null;
                return;
            }

            string structureSignature = BuildHintStructureSignature(state);
            if (_hintStructureSignature != structureSignature)
            {
                RebuildHintCard(state);
                _hintStructureSignature = structureSignature;
            }

            if (_hintProgressFill != null)
            {
                float progress = state.HasHintProgress ? Mathf.Clamp01(state.HintProgress) : 0f;
                _hintProgressFill.style.width = Length.Percent(progress * 100f);
            }

            _hintCard.style.display = DisplayStyle.Flex;
        }

        private void RebuildHintCard(HudState state)
        {
            _hintCard.Clear();
            _hintProgressFill = null;
            _hintCard.ClearClassList();
            _hintCard.AddToClassList("hint-card");

            if (state.HintKind == HudHintKind.Warning)
            {
                _hintCard.AddToClassList("is-simple");
                _hintCard.AddToClassList("is-warning");
            }
            else if (state.HintKind == HudHintKind.Sluice)
            {
                _hintCard.AddToClassList("is-sluice");
            }
            else
            {
                _hintCard.AddToClassList("is-simple");
            }

            if (state.HasHintStatus)
            {
                _hintCard.AddToClassList("has-status");
            }

            if (state.HasHintTitle)
            {
                VisualElement titleRow = MakeIgnoreElement("hint-title");
                titleRow.Add(MakeIgnoreLabel(state.HintTitleMain, "hint-title-main"));
                if (!string.IsNullOrEmpty(state.HintTitleRest))
                {
                    titleRow.Add(MakeIgnoreLabel(state.HintTitleRest, "hint-title-rest"));
                }

                _hintCard.Add(titleRow);
            }

            if (state.HasHintStatus)
            {
                _hintCard.Add(MakeIgnoreLabel(state.HintStatus, "hint-status"));
            }

            if (state.HasHintProgress)
            {
                VisualElement track = MakeIgnoreElement("hint-progress");
                _hintProgressFill = MakeIgnoreElement("hint-progress-fill");
                track.Add(_hintProgressFill);
                _hintCard.Add(track);
            }

            for (int rowIndex = 0; rowIndex < state.HintRows.Count; rowIndex++)
            {
                HudHintRow row = state.HintRows[rowIndex];
                VisualElement rowElement = MakeIgnoreElement("hint-row");
                for (int segmentIndex = 0; segmentIndex < row.Segments.Count; segmentIndex++)
                {
                    HudHintSegment segment = row.Segments[segmentIndex];
                    if (segment.IsSeparator)
                    {
                        rowElement.Add(MakeIgnoreLabel(segment.SeparatorText, "hint-sep"));
                        continue;
                    }

                    if (!string.IsNullOrEmpty(segment.Prefix))
                    {
                        rowElement.Add(MakeIgnoreLabel(segment.Prefix, "hint-prefix"));
                    }

                    if (!string.IsNullOrEmpty(segment.Key))
                    {
                        rowElement.Add(MakeIgnoreLabel(segment.Key, "keycap"));
                    }

                    if (!string.IsNullOrEmpty(segment.Text))
                    {
                        rowElement.Add(MakeIgnoreLabel(segment.Text, "hint-text"));
                    }
                }

                _hintCard.Add(rowElement);
            }
        }

        private static string BuildHintStructureSignature(HudState state)
        {
            var builder = new StringBuilder(128);
            builder.Append((int)state.HintKind).Append('|');
            builder.Append(state.HintTitleMain ?? string.Empty).Append('|');
            builder.Append(state.HintTitleRest ?? string.Empty).Append('|');
            builder.Append(state.HintStatus ?? string.Empty).Append('|');
            builder.Append(state.HasHintProgress ? "1" : "0").Append('|');
            for (int rowIndex = 0; rowIndex < state.HintRows.Count; rowIndex++)
            {
                HudHintRow row = state.HintRows[rowIndex];
                for (int segmentIndex = 0; segmentIndex < row.Segments.Count; segmentIndex++)
                {
                    HudHintSegment segment = row.Segments[segmentIndex];
                    builder.Append(segment.Key ?? string.Empty).Append('\u001f');
                    builder.Append(segment.Prefix ?? string.Empty).Append('\u001f');
                    builder.Append(segment.Text ?? string.Empty).Append('\u001f');
                    builder.Append(segment.SeparatorText ?? string.Empty).Append('\u001e');
                }

                builder.Append('\u001d');
            }

            return builder.ToString();
        }

        private static string FormatPercent(long totalGoldDg, long goalDg)
        {
            float percent = goalDg > 0L ? Mathf.Clamp((float)totalGoldDg / goalDg, 0f, 1f) * 100f : 0f;
            return FormatPercent(percent);
        }

        private static string FormatPercent(float percent)
        {
            if (percent >= 99.95f)
            {
                return percent.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " %";
            }

            return Mathf.RoundToInt(percent) + " %";
        }

        private static string FormatWholeGrams(long goldDg)
        {
            if ((goldDg % 10L) == 0L)
            {
                return HudFormatting.FormatInteger(goldDg / 10L);
            }

            return HudFormatting.FormatGrams(goldDg);
        }
    }
}
