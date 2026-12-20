using System;
using System.Collections.Generic;
using System.Text;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Network;
using GoldTon.Progression;
using GoldTon.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace GoldTon.UI
{
    /// <summary>
    /// In-game HUD (UI Toolkit): goal (top-left), mined gold + depth bar (top-center), coins/level/XP (top-right),
    /// crosshair with progress ring, hint card, toasts, 6 tool slots, contextual hints and key hints + co-op nameplates,
    /// connect/disconnect feed and chat (v2.23).
    /// Updated only from GameSession events, never polled in Update.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudView : MonoBehaviour
    {
        private const int ToolSlotCount = ToolCatalog.ToolCount;
        private const int MaxToasts = 5;
        private const long ToastLifetimeMs = 2600;

        private static readonly string[] SlotLabels = { "Руки", "Кирка", "Отбойник", "Динамит", "Бур", "Резак" };
        private static readonly string[] SlotIconClasses = { "slot-icon--hand", "slot-icon--pick", "slot-icon--jack", "slot-icon--dynamite", "slot-icon--drill", "slot-icon--cutter" };

        [SerializeField] private GameSession _session;
        [SerializeField] private StyleSheet _styleSheet;

        private UIDocument _document;
        private VisualElement _root;
        private VisualElement _hudRoot;

        private VisualElement _goalFill;
        private Label _goalEyebrow;
        private Label _goalText;
        private VisualElement _totalFill;
        private Label _totalValue;
        private Label _totalGoal;
        private Label _totalPercent;
        private VisualElement _coinsPanel;
        private Label _coinsValue;
        private Label _levelText;
        private VisualElement _xpFill;
        private VisualElement _backpackRow;
        private Label _backpackText;
        private VisualElement _backpackFill;
        private Label _backpackState;
        private Label _backpackGold;
        private Label _orePopup;
        private bool _hudHiddenByState;
        private VisualElement _coachTip;
        private Label _coachArrow;
        private Label _coachText;
        private VisualElement _cinemaOverlay;
        private Label _cinemaEyebrow;
        private Label _cinemaCaption;
        private VisualElement _skyChip;
        private VisualElement _merchantBubble;
        private Label _merchantBubbleText;
        private bool _merchantBubbleShown;
        private string _merchantBubblePhrase = string.Empty;
        private VisualElement _styleBubble;
        private Label _styleBubbleText;
        private bool _styleBubbleShown;
        private string _styleBubblePhrase = string.Empty;
        private Label _skyTime;
        private Label _skyWeather;
        private string _skySignature;
        private Label _torchCount;
        private Label _ladderCount;
        private string _coachPlacementClass;
        private int _orePopupPieces;
        private long _orePopupGoldDg;
        private float _orePopupLastTime = -10f;
        private int _orePopupGeneration;
        private VisualElement _ringMount;
        private ProgressRingElement _ring;
        private VisualElement _crosshairDot;
        private VisualElement _crosshairHand;
        private Label _washLabel;
        private VisualElement _hintCard;
        private VisualElement _hintProgressFill;
        private string _hintStructureSignature;
        private VisualElement _toastsContainer;
        private VisualElement _slotsContainer;
        private Label _contextHint;
        private VisualElement _keyHintsContainer;
        private readonly VisualElement[] _slotItems = new VisualElement[ToolSlotCount];
        private readonly VisualElement[] _slotIcons = new VisualElement[ToolSlotCount];
        private VisualElement _nameplateLayer;
        private readonly Dictionary<int, Label> _nameplateLabels = new Dictionary<int, Label>();
        private readonly List<NetworkSession.RemoteAvatarInfo> _nameplateBuffer = new List<NetworkSession.RemoteAvatarInfo>();
        private readonly HashSet<int> _nameplateSeen = new HashSet<int>();
        private VisualElement _chatPanel;
        private VisualElement _coopFeed;
        private Label _chatPrompt;
        private TextField _chatInput;
        private InputAction _chatAction;
        private bool _chatOpen;
        private int _chatOpenedFrame = -1;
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

            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-noHud") >= 0)
            {
                _root.style.display = DisplayStyle.None;
                return;
            }

            _hudRoot = _root.Q<VisualElement>("hud-root");
            BindElements();
            Subscribe();
            RefreshAllFromSession();
        }

        private void RefreshAllFromSession()
        {
            if (_session == null || !_isBound)
            {
                return;
            }

            RefreshTotalBlock();
            OnGoldChanged(_session.TotalGoldDg, _session.Coins);
            RefreshSlots(_session.SelectedTool);
            RefreshBackpack();
            RefreshPlaceableChip();
            RefreshHudVisibility();
            RefreshCinemaOverlay();
            RefreshTutorialTip();
            OnHudStateChanged(_session.CurrentHudState ?? HudState.Idle);
            OnProgressChanged();
        }

        /// <summary>Left-side chips: remaining torches / ladders this player may still place (v2.22: 10 / 5).</summary>
        private void RefreshPlaceableChip()
        {
            if (_session == null)
            {
                return;
            }

            if (_torchCount != null)
            {
                int torches = _session.TorchRemaining;
                _torchCount.text = $"Факелы (G): {torches} из {GameSession.TorchLimitPerPlayer}";
                _torchCount.EnableInClassList("is-empty", torches <= 0);
            }

            if (_ladderCount != null)
            {
                int ladders = _session.LadderRemaining;
                _ladderCount.text = $"Лестницы (L): {ladders} из {GameSession.LadderLimitPerPlayer}";
                _ladderCount.EnableInClassList("is-empty", ladders <= 0);
            }
        }

        private void OnDisable()
        {
            CloseChat(false);
            if (_chatAction != null)
            {
                _chatAction.performed -= OnChatActionPerformed;
                _chatAction.Disable();
                _chatAction.Dispose();
                _chatAction = null;
            }

            Unsubscribe();
        }

        private void BindElements()
        {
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
            _backpackRow = _root.Q<VisualElement>("backpack-row");
            _backpackText = _root.Q<Label>("backpack-text");
            _backpackFill = _root.Q<VisualElement>("backpack-fill");
            _backpackState = _root.Q<Label>("backpack-state");
            _backpackGold = _root.Q<Label>("backpack-gold");
            _orePopup = _root.Q<Label>("ore-popup");
            _coachTip = _root.Q<VisualElement>("coach-tip");
            _coachArrow = _root.Q<Label>("coach-arrow");
            _coachText = _root.Q<Label>("coach-text");
            _cinemaOverlay = _root.Q<VisualElement>("cinema-overlay");
            _cinemaEyebrow = _root.Q<Label>("cinema-eyebrow");
            _cinemaCaption = _root.Q<Label>("cinema-caption");
            if (_cinemaOverlay != null) _cinemaOverlay.style.display = DisplayStyle.None;
            _skyChip = _root.Q<VisualElement>("sky-chip");
            _skyTime = _root.Q<Label>("sky-time");
            _skyWeather = _root.Q<Label>("sky-weather");
            _torchCount = _root.Q<Label>("torch-count");
            _ladderCount = _root.Q<Label>("ladder-count");
            _merchantBubble = _root.Q<VisualElement>("merchant-bubble");
            _merchantBubbleText = _root.Q<Label>("merchant-bubble-text");
            if (_merchantBubble != null)
            {
                _merchantBubble.style.display = DisplayStyle.None;
                _merchantBubble.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(-100f, LengthUnit.Percent));
            }
            _styleBubble = _root.Q<VisualElement>("style-bubble");
            _styleBubbleText = _root.Q<Label>("style-bubble-text");
            if (_styleBubble != null)
            {
                _styleBubble.style.display = DisplayStyle.None;
                _styleBubble.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(-100f, LengthUnit.Percent));
            }
            _ringMount = _root.Q<VisualElement>("ring-mount");
            _crosshairDot = _root.Q<VisualElement>("crosshair-dot");
            _crosshairHand = _root.Q<VisualElement>("crosshair-hand");
            _washLabel = _root.Q<Label>("wash-label");
            _hintCard = _root.Q<VisualElement>("hint-card");
            _toastsContainer = _root.Q<VisualElement>("toasts");
            _slotsContainer = _root.Q<VisualElement>("slots");
            _contextHint = _root.Q<Label>("context-hint");
            _keyHintsContainer = _root.Q<VisualElement>("key-hints");
            _nameplateLayer = _root.Q<VisualElement>("nameplate-layer");
            _chatPanel = _root.Q<VisualElement>("chat-panel");
            _coopFeed = _root.Q<VisualElement>("coop-feed");
            _chatPrompt = _root.Q<Label>("chat-prompt");
            if (_chatPanel != null)
            {
                _chatInput = new TextField { name = "chat-input", maxLength = 120 };
                _chatInput.AddToClassList("chat-input");
                _chatInput.textEdition.placeholder = "Сообщение…  Enter — отправить, Esc — отмена";
                _chatInput.style.display = DisplayStyle.None;
                _chatInput.RegisterCallback<KeyDownEvent>(OnChatKeyDown, TrickleDown.TrickleDown);
                _chatPanel.Add(_chatInput);
                _chatPanel.style.display = DisplayStyle.None;
            }

            if (_chatAction == null)
            {
                _chatAction = new InputAction("OpenChat", InputActionType.Button, "<Keyboard>/enter");
                _chatAction.AddBinding("<Keyboard>/numpadEnter");
                _chatAction.performed += OnChatActionPerformed;
                _chatAction.Enable();
            }

            if (_ringMount != null)
            {
                _ring = new ProgressRingElement();
                _ring.AddToClassList("wash-ring");
                _ringMount.Add(_ring);
                _ringMount.style.display = DisplayStyle.None;
            }

            if (_crosshairHand != null) _crosshairHand.style.display = DisplayStyle.None;
            if (_orePopup != null) _orePopup.style.display = DisplayStyle.None;
            if (_coachTip != null) _coachTip.style.display = DisplayStyle.None;
            if (_washLabel != null) _washLabel.style.display = DisplayStyle.None;
            if (_hintCard != null) _hintCard.style.display = DisplayStyle.None;
            if (_contextHint != null) _contextHint.style.display = DisplayStyle.None;

            BuildSlots();
            BuildKeyHints();
            _root.schedule.Execute(() =>
            {
                RefreshHudVisibility();
                RefreshCinemaOverlay();
                RefreshSkyChip();
                RefreshPlaceableChip();
                RefreshCoopUi();
            }).Every(100);
            _root.schedule.Execute(RefreshMerchantBubble).Every(16);
            _root.schedule.Execute(RefreshStyleBubble).Every(16);
            _root.schedule.Execute(RefreshNameplates).Every(16);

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
            // v2.29: «Сеть», «Прыжок», «Присесть» and «Меню» are no longer advertised in the bottom-right hints —
            // network and audio/controls live in the main / pause menu, movement is taught in the controls tab.
            _keyHintsContainer.Add(BuildKeyColumn(new[] { new[] { "E", "Магазин" }, new[] { "K", "Навыки" }, new[] { "J", "Задания" }, new[] { "H", "Справочник" }, new[] { "G", "Факел" } }));
            _keyHintsContainer.Add(BuildKeyColumn(new[] { new[] { "Q", "Азарт" }, new[] { "F", "Глаз" }, new[] { "R", "Дыхание" }, new[] { "L", "Лестница" } }));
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
            _session.ToolChanged += OnToolChanged;
            _session.HudStateChanged += OnHudStateChanged;
            _session.ProgressChanged += OnProgressChanged;
            _session.LevelGained += OnLevelGained;
            _session.GoalCompleted += OnGoalCompleted;
            _session.ToastRequested += OnToastRequested;
            _session.EffectsChanged += OnEffectsChanged;
            _session.ToolUnlockChanged += OnToolUnlockChanged;
            _session.BackpackChanged += OnBackpackChanged;
            _session.OreGained += OnOreGained;
            _session.OreHandedOff += OnOreHandedOff;
            _session.CrushCompleted += OnCrushCompleted;
            _session.TutorialChanged += OnTutorialChanged;
            _session.IntroFilmStarted += OnIntroFilmStateChanged;
            _session.IntroFilmFinished += OnIntroFilmStateChanged;
            _session.FinaleCutsceneStarted += OnIntroFilmStateChanged;
            _session.FinaleReady += OnIntroFilmStateChanged;
            _session.ChatMessageReceived += OnChatMessageReceived;
            _session.CoopFeedReceived += OnCoopFeedReceived;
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
            _session.ProgressChanged -= OnProgressChanged;
            _session.LevelGained -= OnLevelGained;
            _session.GoalCompleted -= OnGoalCompleted;
            _session.ToastRequested -= OnToastRequested;
            _session.EffectsChanged -= OnEffectsChanged;
            _session.ToolUnlockChanged -= OnToolUnlockChanged;
            _session.BackpackChanged -= OnBackpackChanged;
            _session.OreGained -= OnOreGained;
            _session.OreHandedOff -= OnOreHandedOff;
            _session.CrushCompleted -= OnCrushCompleted;
            _session.TutorialChanged -= OnTutorialChanged;
            _session.IntroFilmStarted -= OnIntroFilmStateChanged;
            _session.IntroFilmFinished -= OnIntroFilmStateChanged;
            _session.FinaleCutsceneStarted -= OnIntroFilmStateChanged;
            _session.FinaleReady -= OnIntroFilmStateChanged;
            _session.ChatMessageReceived -= OnChatMessageReceived;
            _session.CoopFeedReceived -= OnCoopFeedReceived;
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
            RefreshHudVisibility();
            RefreshCinemaOverlay();
            RefreshContextHint();
        }

        /// <summary>Shows the letterbox caption bars while a live cinematic fly-through film is playing.</summary>
        private void RefreshCinemaOverlay()
        {
            if (_cinemaOverlay == null || _session == null)
            {
                return;
            }

            bool visible = _session.IsCinemaOverlayVisible;
            _cinemaOverlay.style.display = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (!visible)
            {
                return;
            }

            if (_cinemaEyebrow != null) _cinemaEyebrow.text = _session.CinemaEyebrow;
            if (_cinemaCaption != null) _cinemaCaption.text = _session.CinemaCaption;
        }

        private void OnToolUnlockChanged()
        {
            if (!_isBound || _session == null)
            {
                return;
            }

            RefreshSlots(_session.SelectedTool);
        }

        private void OnTutorialChanged()
        {
            RefreshTutorialTip();
        }

        /// <summary>Top-left sky chip: in-game clock and current weather (day/night + rain / snow / storm ...).</summary>
        private void RefreshSkyChip()
        {
            if (_skyChip == null || _session == null)
            {
                return;
            }

            WeatherView weather = _session.Weather;
            if (weather == null)
            {
                _skyChip.style.display = DisplayStyle.None;
                return;
            }

            string time = weather.TimeLabel;
            string label = weather.WeatherLabel;
            string signature = time + "|" + label + "|" + (weather.IsNight ? "1" : "0");
            if (signature == _skySignature)
            {
                return;
            }

            _skySignature = signature;
            if (_skyTime != null) _skyTime.text = time;
            if (_skyWeather != null) _skyWeather.text = label;
            _skyChip.EnableInClassList("is-night", weather.IsNight);
        }

        /// <summary>
        /// Speech bubble anchored above the camp merchant's head (feedback 18.12.2026): projects his world position to
        /// the screen every frame. When the player approaches it shows «E — открыть магазин»; while he talks the phrase
        /// appears in the same bubble above his head instead of in the right-hand toast column.
        /// </summary>
        private void RefreshMerchantBubble()
        {
            if (_merchantBubble == null || _session == null)
            {
                return;
            }

            Camera camera = _session.PlayerCamera;
            bool show = _session.HasMerchant && camera != null && _root.panel != null
                && !_session.IsMenuOpen && !_session.IsFilmPlaying && _session.Walker != null;
            float distance = 999f;
            if (show)
            {
                Vector3 playerPos = _session.Walker.transform.position;
                Vector3 toNpc = _session.MerchantPosition - playerPos;
                toNpc.y = 0f;
                distance = toNpc.magnitude;
                string phrase = _session.MerchantPhraseText;
                show = distance <= 9.5f || !string.IsNullOrEmpty(phrase);
                if (show)
                {
                    var world = new Vector3(_session.MerchantPosition.x, _session.MerchantPosition.y + 2.42f, _session.MerchantPosition.z);
                    Vector3 viewport = camera.WorldToViewportPoint(world);
                    show = viewport.z > 0.15f;
                    if (show)
                    {
                        Vector2 panelPoint = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, world, camera);
                        _merchantBubble.style.left = panelPoint.x;
                        _merchantBubble.style.top = panelPoint.y;
                        if (phrase != _merchantBubblePhrase)
                        {
                            _merchantBubblePhrase = phrase;
                            if (_merchantBubbleText != null) _merchantBubbleText.text = phrase;
                            _merchantBubble.EnableInClassList("has-phrase", !string.IsNullOrEmpty(phrase));
                        }
                    }
                }
            }

            if (show != _merchantBubbleShown)
            {
                _merchantBubbleShown = show;
                _merchantBubble.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        /// <summary>
        /// v2.27: speech bubble above the stylist at the style pavilion. Works like the merchant bubble: «E — сменить
        /// внешность» on approach, and his phrase appears in the same bubble after talking; the character screen opens
        /// on E immediately.
        /// </summary>
        private void RefreshStyleBubble()
        {
            if (_styleBubble == null || _session == null)
            {
                return;
            }

            Camera camera = _session.PlayerCamera;
            bool show = _session.HasStyleNpc && camera != null && _root.panel != null
                && !_session.IsMenuOpen && !_session.IsFilmPlaying && _session.Walker != null;
            if (show)
            {
                Vector3 playerPos = _session.Walker.transform.position;
                Vector3 toNpc = _session.StyleNpcPosition - playerPos;
                toNpc.y = 0f;
                float distance = toNpc.magnitude;
                string phrase = _session.StyleNpcPhraseText;
                show = distance <= 9.5f || !string.IsNullOrEmpty(phrase);
                if (show)
                {
                    var world = new Vector3(_session.StyleNpcPosition.x, _session.StyleNpcPosition.y + 2.82f, _session.StyleNpcPosition.z);
                    Vector3 viewport = camera.WorldToViewportPoint(world);
                    show = viewport.z > 0.15f;
                    if (show)
                    {
                        Vector2 panelPoint = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, world, camera);
                        _styleBubble.style.left = panelPoint.x;
                        _styleBubble.style.top = panelPoint.y;
                        if (phrase != _styleBubblePhrase)
                        {
                            _styleBubblePhrase = phrase;
                            if (_styleBubbleText != null) _styleBubbleText.text = phrase;
                            _styleBubble.EnableInClassList("has-phrase", !string.IsNullOrEmpty(phrase));
                        }
                    }
                }
            }

            if (show != _styleBubbleShown)
            {
                _styleBubbleShown = show;
                _styleBubble.style.display = show ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void OnIntroFilmStateChanged()
        {
            // During a film the HUD is hidden completely: only the fly-through, the letterbox captions and a skip button.
            RefreshHudVisibility();
            RefreshCinemaOverlay();
            RefreshTutorialTip();
        }

        private void RefreshHudVisibility()
        {
            if (_hudRoot != null && _session != null)
            {
                // v2.29: the starting main menu shows the live game world as a clean backdrop, so the HUD hides
                // together with the intro/finale films; it returns as soon as gameplay starts.
                bool hide = _session.IsFilmPlaying || _session.FrontEndMenuActive;
                if (hide == _hudHiddenByState)
                {
                    return;
                }

                _hudHiddenByState = hide;
                _hudRoot.style.display = hide ? DisplayStyle.None : DisplayStyle.Flex;
            }
        }

        /// <summary>
        /// Small coach-mark tip with an arrow pointing at the HUD element it explains (feedback 16.12.2026:
        /// instead of big story cards — a tiny modal anchored to the thing it is about).
        /// </summary>
        private void RefreshTutorialTip()
        {
            if (_coachTip == null || _coachText == null || _session == null)
            {
                return;
            }

            if (_session.IntroFilmActive || _session.FrontEndMenuActive || !_session.HasTutorialTip)
            {
                _coachTip.style.display = DisplayStyle.None;
                return;
            }

            string placement;
            string arrow;
            string text;
            switch (_session.TutorialStep)
            {
                case 0:
                    placement = "coach-tip--pick";
                    arrow = "▼";
                    text = "Кирка (2): ЛКМ — удар. ПКМ — держи до кольца и отпусти: тяжёлый удар.";
                    break;
                case 1:
                    placement = "coach-tip--backpack";
                    arrow = "▲";
                    text = "Руда копится в рюкзаке. Полон — неси к дробилке у лагеря (E).";
                    break;
                case 2:
                    placement = "coach-tip--keys";
                    arrow = "▼";
                    text = "K — навыки и венцы. J — задания. H — справочник.";
                    break;
                default:
                    placement = "coach-tip--money";
                    arrow = "▲";
                    text = "Золото ушло на север — тебе деньги. Улучшения — у торговца в лагере (E).";
                    break;
            }

            if (_coachPlacementClass != placement)
            {
                if (!string.IsNullOrEmpty(_coachPlacementClass))
                {
                    _coachTip.RemoveFromClassList(_coachPlacementClass);
                }

                _coachPlacementClass = placement;
                _coachTip.AddToClassList(placement);
            }

            _coachArrow.text = arrow;
            _coachText.text = text;
            _coachTip.style.display = DisplayStyle.Flex;
        }

        private void OnBackpackChanged()
        {
            RefreshBackpack();
        }

        /// <summary>Floating feedback next to the backpack: what exactly the last strike put into it.</summary>
        private void OnOreGained(int pieces, long goldDg)
        {
            if (!_isBound || pieces <= 0)
            {
                return;
            }

            float now = Time.unscaledTime;
            if (now - _orePopupLastTime > 0.55f)
            {
                _orePopupPieces = 0;
                _orePopupGoldDg = 0L;
            }

            _orePopupPieces += pieces;
            _orePopupGoldDg += goldDg;
            _orePopupLastTime = now;
            ShowOrePopup($"+{_orePopupPieces} руды · +{HudFormatting.FormatGoldCompact(_orePopupGoldDg)}", false, 1600);
        }

        /// <summary>v2.29: immediate feedback at the new backpack bar when the load is handed over to the crusher.</summary>
        private void OnOreHandedOff(int pieces, long goldDg)
        {
            if (!_isBound || pieces <= 0)
            {
                return;
            }

            _orePopupPieces = 941; // keep the next OreGained popup from merging with this handoff message
            _orePopupGoldDg = 0L;
            ShowOrePopup($"В дробилку: {pieces} руды · {HudFormatting.FormatGoldKg(goldDg)}", false, 1800);
        }

        private void OnCrushCompleted(int pieces, long goldDg)
        {
            if (!_isBound || goldDg <= 0L)
            {
                return;
            }

            _orePopupPieces = 0;
            _orePopupGoldDg = 0L;
            ShowOrePopup($"Продано: +{HudFormatting.FormatGoldKg(goldDg)} → +{HudFormatting.FormatMoney(EconomyRules.GoldToMoney(goldDg))} мон.", true, 2200);
        }

        private void ShowOrePopup(string text, bool gold, int hideAfterMs)
        {
            if (_orePopup == null)
            {
                return;
            }

            _orePopup.text = text;
            _orePopup.EnableInClassList("is-gold", gold);
            _orePopup.AddToClassList("is-visible");
            _orePopup.style.display = DisplayStyle.Flex;
            int generation = ++_orePopupGeneration;
            _orePopup.schedule.Execute(() =>
            {
                if (generation == _orePopupGeneration && _orePopup != null)
                {
                    _orePopup.RemoveFromClassList("is-visible");
                }
            }).StartingIn(hideAfterMs);
            _orePopup.schedule.Execute(() =>
            {
                if (generation == _orePopupGeneration && _orePopup != null)
                {
                    _orePopup.style.display = DisplayStyle.None;
                }
            }).StartingIn(hideAfterMs + 260);
        }

        // ------------------------------------------------------------------ Co-op feed, chat and nameplates (v2.23)

        private void RefreshCoopUi()
        {
            if (_chatPanel == null || _session == null)
            {
                return;
            }

            NetworkSession net = _session.Network;
            bool coop = net != null && net.IsConnected;
            _chatPanel.style.display = coop ? DisplayStyle.Flex : DisplayStyle.None;
            if (!coop && _chatOpen)
            {
                CloseChat(false);
            }

            if (_chatPrompt != null)
            {
                _chatPrompt.style.display = coop && !_chatOpen && !_session.IsMenuOpen ? DisplayStyle.Flex : DisplayStyle.None;
            }
        }

        private void OnChatActionPerformed(InputAction.CallbackContext context)
        {
            if (_chatOpen || _session == null || _session.IsMenuOpen || _session.IsFilmPlaying)
            {
                return;
            }

            NetworkSession net = _session.Network;
            if (net == null || !net.IsConnected || _chatInput == null)
            {
                return;
            }

            OpenChat();
        }

        private void OpenChat()
        {
            if (_chatOpen || _chatInput == null || _session == null)
            {
                return;
            }

            _chatOpen = true;
            _chatOpenedFrame = Time.frameCount;
            _session.NotifyChatInputActive(true);
            _session.Walker?.UnlockCursor();
            if (_chatPrompt != null) _chatPrompt.style.display = DisplayStyle.None;
            _chatInput.style.display = DisplayStyle.Flex;
            _chatInput.SetValueWithoutNotify(string.Empty);
            _chatInput.Focus();
        }

        private void CloseChat(bool submit)
        {
            if (!_chatOpen)
            {
                return;
            }

            string text = _chatInput != null ? _chatInput.value : string.Empty;
            _chatOpen = false;
            if (_session != null)
            {
                _session.NotifyChatInputActive(false);
            }

            if (_chatInput != null)
            {
                _chatInput.Blur();
                _chatInput.SetValueWithoutNotify(string.Empty);
                _chatInput.style.display = DisplayStyle.None;
            }

            if (_session != null && !_session.IsMenuOpen)
            {
                _session.Walker?.LockCursor();
                if (submit && !string.IsNullOrWhiteSpace(text))
                {
                    _session.SendChatMessage(text);
                }
            }

            RefreshCoopUi();
        }

        private void OnChatKeyDown(KeyDownEvent evt)
        {
            if (!_chatOpen || Time.frameCount == _chatOpenedFrame)
            {
                // Ignore the Enter keydown that opened the chat in this same frame.
                return;
            }

            if (evt.keyCode == KeyCode.Return || evt.keyCode == KeyCode.KeypadEnter)
            {
                evt.StopImmediatePropagation();
                CloseChat(true);
            }
            else if (evt.keyCode == KeyCode.Escape)
            {
                evt.StopImmediatePropagation();
                CloseChat(false);
            }
        }

        private void OnChatMessageReceived(string sender, string text)
        {
            AddChatLine($"{sender}: {text}", true);
        }

        private void OnCoopFeedReceived(string text)
        {
            AddChatLine(text, false);
        }

        private void AddChatLine(string text, bool chat)
        {
            if (_coopFeed == null || string.IsNullOrEmpty(text))
            {
                return;
            }

            Label line = MakeIgnoreLabel(text, "chat-line");
            line.AddToClassList(chat ? "chat-line--chat" : "chat-line--feed");
            _coopFeed.Add(line);
            while (_coopFeed.childCount > 6)
            {
                _coopFeed.RemoveAt(0);
            }
        }

        private void RefreshNameplates()
        {
            if (_nameplateLayer == null || _session == null)
            {
                return;
            }

            NetworkSession net = _session.Network;
            Camera camera = _session.PlayerCamera;
            bool show = net != null && net.IsConnected && camera != null && _root != null && _root.panel != null
                && !_session.IsMenuOpen && !_session.IsFilmPlaying;
            if (!show)
            {
                HideAllNameplates();
                return;
            }

            net.GetRemoteAvatars(_nameplateBuffer);
            _nameplateSeen.Clear();
            for (int i = 0; i < _nameplateBuffer.Count; i++)
            {
                NetworkSession.RemoteAvatarInfo info = _nameplateBuffer[i];
                if (!_nameplateLabels.TryGetValue(info.Id, out Label label) || label == null)
                {
                    label = MakeIgnoreLabel(info.Name, "nameplate");
                    label.style.translate = new Translate(new Length(-50f, LengthUnit.Percent), new Length(-100f, LengthUnit.Percent));
                    _nameplateLayer.Add(label);
                    _nameplateLabels[info.Id] = label;
                }

                Vector3 viewport = camera.WorldToViewportPoint(info.HeadPosition);
                bool visible = viewport.z > 0.15f && viewport.z < 70f;
                if (!visible)
                {
                    if (label.style.display != DisplayStyle.None)
                    {
                        label.style.display = DisplayStyle.None;
                    }

                    continue;
                }

                if (label.text != info.Name)
                {
                    label.text = info.Name;
                }

                Vector2 panelPoint = RuntimePanelUtils.CameraTransformWorldToPanel(_root.panel, info.HeadPosition, camera);
                label.style.left = panelPoint.x;
                label.style.top = panelPoint.y;
                if (label.style.display != DisplayStyle.Flex)
                {
                    label.style.display = DisplayStyle.Flex;
                }

                _nameplateSeen.Add(info.Id);
            }

            if (_nameplateLabels.Count != _nameplateSeen.Count)
            {
                var stale = new List<int>();
                foreach (KeyValuePair<int, Label> pair in _nameplateLabels)
                {
                    if (!_nameplateSeen.Contains(pair.Key))
                    {
                        if (pair.Value != null)
                        {
                            pair.Value.RemoveFromHierarchy();
                        }

                        stale.Add(pair.Key);
                    }
                }

                for (int i = 0; i < stale.Count; i++)
                {
                    _nameplateLabels.Remove(stale[i]);
                }
            }
        }

        private void HideAllNameplates()
        {
            foreach (KeyValuePair<int, Label> pair in _nameplateLabels)
            {
                if (pair.Value != null && pair.Value.style.display != DisplayStyle.None)
                {
                    pair.Value.style.display = DisplayStyle.None;
                }
            }
        }

        private void RefreshBackpack()
        {
            if (!_isBound || _session == null)
            {
                return;
            }

            int capacity = Mathf.Max(1, _session.BackpackCapacity);
            int count = Mathf.Clamp(_session.BackpackCount, 0, capacity);
            bool pouring = _session.IsPouringCrusher;
            bool crushing = _session.IsCrushing;
            if (_backpackText != null)
            {
                _backpackText.text = $"{count} / {capacity}";
            }

            if (_backpackFill != null)
            {
                _backpackFill.style.width = Length.Percent(Mathf.Clamp01(count / (float)capacity) * 100f);
            }

            if (_backpackGold != null)
            {
                _backpackGold.text = count > 0 ? HudFormatting.FormatGoldKg(_session.BackpackGoldDg) : HudFormatting.FormatGoldKg(0L);
            }

            if (_backpackState != null)
            {
                string state;
                if (pouring)
                {
                    state = "Передаю руду в дробилку…";
                }
                else if (crushing && count <= 0)
                {
                    state = "Руда в дробилке · переработка…";
                }
                else if (count <= 0)
                {
                    state = "Пусто — копайте породу";
                }
                else if (count >= capacity)
                {
                    state = "Полон — несите к дробилке (E)";
                }
                else if (count * 4 >= capacity * 3)
                {
                    state = "Почти полон — пора к дробилке";
                }
                else
                {
                    state = "Готово к сдаче у дробилки (E)";
                }

                _backpackState.text = state;
            }

            if (_backpackRow != null)
            {
                _backpackRow.EnableInClassList("is-full", count >= capacity);
                _backpackRow.EnableInClassList("is-busy", pouring || crushing);
                _backpackRow.EnableInClassList("is-pouring", pouring);
                _backpackRow.EnableInClassList("is-empty", count <= 0 && !pouring && !crushing);
            }
        }

        private void OnGoldChanged(long totalGoldDg, long coins)
        {
            if (!_isBound)
            {
                return;
            }

            _totalValue.text = HudFormatting.FormatGoldKgNumber(totalGoldDg);
            if (_coinsValue != null)
            {
                _coinsValue.text = HudFormatting.FormatMoney(coins);
            }
        }

        private void RefreshTotalBlock()
        {
            if (_session == null)
            {
                return;
            }

            double meters = _session.DeepestDepthMeters;
            float target = _session.Balance != null ? Mathf.Max(1f, _session.Balance.DepthBarTargetMeters) : 16f;
            float percent = Mathf.Clamp01((float)meters / target) * 100f;
            if (_totalGoal != null)
            {
                _totalGoal.text = $"кг · глубина {FormatMeters(meters)} м";
            }

            if (_totalFill != null)
            {
                _totalFill.style.width = Length.Percent(percent);
            }

            if (_totalPercent != null)
            {
                _totalPercent.text = (percent >= 99.95f ? percent.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') : Mathf.RoundToInt(percent).ToString()) + " %";
            }
        }

        private void OnProgressChanged()
        {
            if (!_isBound || _session == null)
            {
                return;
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

            _totalValue.text = HudFormatting.FormatGoldKgNumber(_session.TotalGoldDg);
            if (_coinsValue != null)
            {
                _coinsValue.text = HudFormatting.FormatMoney(_session.Coins);
            }

            RefreshTotalBlock();
            RefreshGoal();
            RefreshContextHint();
            RefreshBackpack();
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
        }

        private void RefreshContextHint()
        {
            if (_contextHint == null || _session == null || _session.Goals == null)
            {
                return;
            }

            string text = string.Empty;
            bool accent = false;
            ActiveSkills skills = _session.ActiveSkills;
            if (_session.IsSenseActive)
            {
                text = $"{_session.SenseText} · ещё {ActiveSkills.CeilSeconds(_session.SenseRemaining)} с";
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

            GoalSystem goals = _session.Goals;
            GoalView view = goals.GetCurrentGoal();
            if (string.IsNullOrEmpty(text))
            {
                if (view.AllDone)
                {
                    text = $"Три фуры ушли · вода пришла в деревню · находок: {_session.CountArtifactsFound()} из {World.MountainLayout.ArtifactCount}";
                    accent = true;
                }
                else
                {
                    switch (goals.ActiveIndex)
                    {
                        case GoalSystem.GoalBlocks:
                            text = "Возьмите кирку (2) и бейте по породе: ЛКМ — удар, ПКМ — замах (держите до кольца и отпустите)";
                            break;
                        case GoalSystem.GoalFirstGold:
                            text = "Ищите золотые вкрапления и жилы — они дают больше золота";
                            break;
                        case GoalSystem.GoalVein:
                            text = "Золотая жила блестит золотыми вкраплениями — разбейте её";
                            break;
                        case GoalSystem.GoalCave:
                            text = "Пещеры спрятаны внутри горы — копайте вглубь";
                            break;
                        case GoalSystem.GoalArtifact:
                            text = "Старательские жетоны блестят в пещерах — подберите рукой (1)";
                            break;
                        case GoalSystem.GoalDepth:
                            text = "Копайте вглубь: каждый метр глубины приближает к Сердцу горы";
                            break;
                        case GoalSystem.GoalKilogram:
                            text = "Чем глубже порода, тем богаче жилы и кристаллы";
                            break;
                        case GoalSystem.GoalCrystals:
                            text = "Кристаллы растут друзами глубоко в породе — разбейте пять";
                            break;
                        case GoalSystem.GoalCollector:
                            // v2.25: no bottom-left hint about findings for the Collector goal (removed on request).
                            text = string.Empty;
                            break;
                        case GoalSystem.GoalTrucks:
                            text = "Отнесите руду к дробилке у лагеря (E): три полные фуры — 60 кг";

                            accent = true;
                            break;
                        default:
                            text = "Сердце горы — в самой глубине по центру";
                            accent = true;
                            break;
                    }
                }
            }

            if (string.IsNullOrEmpty(text))
            {
                _contextHint.text = string.Empty;
                _contextHint.style.display = DisplayStyle.None;
                return;
            }

            _contextHint.text = text;
            _contextHint.EnableInClassList("is-accent", accent);
            _contextHint.style.display = DisplayStyle.Flex;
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
                toast.Add(MakeIgnoreElement("toast-icon"));
            }

            toast.Add(MakeIgnoreLabel(text, "toast-text"));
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

                bool unlocked = _session != null && _session.IsToolUnlocked((ToolId)i);
                bool locked = !unlocked;
                bool selected = unlocked && (int)tool == i;
                item.EnableInClassList("selected", selected);
                item.EnableInClassList("locked", locked);
                if (_slotIcons[i] != null)
                {
                    for (int c = 0; c < SlotIconClasses.Length; c++)
                    {
                        _slotIcons[i].RemoveFromClassList(SlotIconClasses[c]);
                    }

                    _slotIcons[i].RemoveFromClassList("slot-icon--lock");
                    _slotIcons[i].AddToClassList(locked ? "slot-icon--lock" : SlotIconClasses[i]);
                }
            }
        }

        private void OnHudStateChanged(HudState state)
        {
            if (!_isBound || state == null)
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
            _hintCard.AddToClassList("is-simple");
            if (state.HintKind == HudHintKind.Warning)
            {
                _hintCard.AddToClassList("is-warning");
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
            var builder = new StringBuilder(96);
            builder.Append((int)state.HintKind).Append('|');
            for (int rowIndex = 0; rowIndex < state.HintRows.Count; rowIndex++)
            {
                HudHintRow row = state.HintRows[rowIndex];
                for (int segmentIndex = 0; segmentIndex < row.Segments.Count; segmentIndex++)
                {
                    HudHintSegment segment = row.Segments[segmentIndex];
                    builder.Append(segment.Key ?? string.Empty).Append('\u001f');
                    builder.Append(segment.Text ?? string.Empty).Append('\u001f');
                    builder.Append(segment.SeparatorText ?? string.Empty).Append('\u001e');
                }

                builder.Append('\u001d');
            }

            return builder.ToString();
        }

        private static string FormatMeters(double meters)
        {
            int tenths = (int)Math.Round(Math.Max(0.0, meters) * 10.0);
            return $"{tenths / 10},{tenths % 10}";
        }
    }
}
