using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.UIElements;

namespace GoldTon.UI
{
    /// <summary>
    /// UI Toolkit HUD for stage 1. Built once in OnEnable, updated only from GameSession events.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudView : MonoBehaviour
    {
        [SerializeField] private GameSession _session;
        [SerializeField] private StyleSheet _styleSheet;

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _totalFill;
        private Label _totalValue;
        private Label _totalGoal;
        private Label _coinsValue;
        private VisualElement _ringMount;
        private ProgressRingElement _ring;
        private VisualElement _crosshairDot;
        private VisualElement _crosshairHand;
        private Label _washLabel;
        private VisualElement _hintCard;
        private Label _coinsCaption;
        private readonly VisualElement[] _slotItems = new VisualElement[3];
        private VisualElement _hintProgressFill;
        private string _hintStructureSignature;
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

            // Development flag: the style pilot can be launched with -noHud to capture clean backdrops
            // (used for the HTML UI prototype and screenshots). Normal runs never pass it.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-noHud") >= 0)
            {
                _root.style.display = DisplayStyle.None;
                return;
            }

            if (_styleSheet != null && !_root.styleSheets.Contains(_styleSheet))
            {
                _root.styleSheets.Add(_styleSheet);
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
            _totalFill = _root.Q<VisualElement>("total-fill");
            _totalValue = _root.Q<Label>("total-value");
            _totalGoal = _root.Q<Label>("total-goal");
            _coinsValue = _root.Q<Label>("coins-value");
            _coinsCaption = _root.Q<Label>("coins-caption");
            _ringMount = _root.Q<VisualElement>("ring-mount");
            _crosshairDot = _root.Q<VisualElement>("crosshair-dot");
            _crosshairHand = _root.Q<VisualElement>("crosshair-hand");
            _washLabel = _root.Q<Label>("wash-label");
            _hintCard = _root.Q<VisualElement>("hint-card");

            _slotItems[0] = _root.Q<VisualElement>("slot-item-1");
            _slotItems[1] = _root.Q<VisualElement>("slot-item-2");
            _slotItems[2] = _root.Q<VisualElement>("slot-item-3");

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

            if (_coinsCaption != null)
            {
                _coinsCaption.text = "монет";
            }

            _isBound = _totalValue != null && _totalFill != null && _coinsValue != null && _crosshairDot != null;
        }

        private void Subscribe()
        {
            if (_session == null || _isSubscribed)
            {
                return;
            }

            _session.GoldChanged += OnGoldChanged;
            _session.ToolChanged += OnToolChanged;
            _session.HudStateChanged += OnHudStateChanged;
            _isSubscribed = true;
        }

        private void Unsubscribe()
        {
            if (_session == null || !_isSubscribed)
            {
                return;
            }

            _session.GoldChanged -= OnGoldChanged;
            _session.ToolChanged -= OnToolChanged;
            _session.HudStateChanged -= OnHudStateChanged;
            _isSubscribed = false;
        }

        private void RefreshAllFromSession()
        {
            if (_session == null || !_isBound)
            {
                return;
            }

            if (_totalGoal != null)
            {
                long goalDg = _session.Balance != null ? _session.Balance.GoalGoldDg : 10000L;
                _totalGoal.text = "/ " + FormatWholeGrams(goalDg) + " г";
            }

            OnGoldChanged(_session.TotalGoldDg, _session.Coins);
            OnToolChanged(_session.SelectedTool);
            OnHudStateChanged(_session.CurrentHudState ?? HudState.Idle);
        }

        private void OnGoldChanged(long totalGoldDg, long coins)
        {
            if (!_isBound)
            {
                return;
            }

            _totalValue.text = HudFormatting.FormatGrams(totalGoldDg);
            _coinsValue.text = HudFormatting.FormatInteger(coins);
            long goalDg = _session != null && _session.Balance != null ? _session.Balance.GoalGoldDg : 10000L;
            float percent = goalDg > 0L ? Mathf.Clamp((float)totalGoldDg / goalDg, 0f, 1f) * 100f : 0f;
            _totalFill.style.width = Length.Percent(percent);
        }

        private void OnToolChanged(ToolId tool)
        {
            if (!_isBound)
            {
                return;
            }

            int selectedIndex = (int)tool;
            for (int i = 0; i < _slotItems.Length; i++)
            {
                if (_slotItems[i] != null)
                {
                    _slotItems[i].EnableInClassList("selected", i == selectedIndex);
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
                var titleRow = CreateElement("hint-title");
                titleRow.Add(CreateLabel(state.HintTitleMain, "hint-title-main"));
                if (!string.IsNullOrEmpty(state.HintTitleRest))
                {
                    titleRow.Add(CreateLabel(state.HintTitleRest, "hint-title-rest"));
                }

                _hintCard.Add(titleRow);
            }

            if (state.HasHintStatus)
            {
                _hintCard.Add(CreateLabel(state.HintStatus, "hint-status"));
            }

            if (state.HasHintProgress)
            {
                var track = CreateElement("hint-progress");
                _hintProgressFill = CreateElement("hint-progress-fill");
                track.Add(_hintProgressFill);
                _hintCard.Add(track);
            }

            for (int rowIndex = 0; rowIndex < state.HintRows.Count; rowIndex++)
            {
                HudHintRow row = state.HintRows[rowIndex];
                var rowElement = CreateElement("hint-row");
                for (int segmentIndex = 0; segmentIndex < row.Segments.Count; segmentIndex++)
                {
                    HudHintSegment segment = row.Segments[segmentIndex];
                    if (segment.IsSeparator)
                    {
                        rowElement.Add(CreateLabel(segment.SeparatorText, "hint-sep"));
                        continue;
                    }

                    if (!string.IsNullOrEmpty(segment.Prefix))
                    {
                        rowElement.Add(CreateLabel(segment.Prefix, "hint-prefix"));
                    }

                    if (!string.IsNullOrEmpty(segment.Key))
                    {
                        rowElement.Add(CreateLabel(segment.Key, "keycap"));
                    }

                    if (!string.IsNullOrEmpty(segment.Text))
                    {
                        rowElement.Add(CreateLabel(segment.Text, "hint-text"));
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

        private static VisualElement CreateElement(string className)
        {
            var element = new VisualElement
            {
                pickingMode = PickingMode.Ignore
            };
            element.AddToClassList(className);
            return element;
        }

        private static Label CreateLabel(string text, string className)
        {
            var label = new Label(text ?? string.Empty)
            {
                pickingMode = PickingMode.Ignore
            };
            label.AddToClassList(className);
            return label;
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
