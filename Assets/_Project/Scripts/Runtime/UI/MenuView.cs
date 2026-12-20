using System;
using System.Collections.Generic;
using GoldTon.Audio;
using System.Net;
using System.Net.Sockets;
using GoldTon.Goals;
using GoldTon.Network;
using GoldTon.Progression;
using GoldTon.World;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GoldTon.UI
{
    public enum MenuScreen
    {
        None,
        Inventory,
        Skills,
        Build,
        Pause,
        Final,
        Intro,
        God,
        Quests,
        Almanac,
        Network,
        Character,
        MainMenu
    }

    /// <summary>
    /// Full-screen menus transferred from the approved final HTML prototype (UI Toolkit):
    /// merchant shop (upgrades, E at the camp merchant), K (skill tree), Esc (pause/settings),
    /// quests/almanac/network and the final screen. The shop is the only place upgrades are sold;
    /// Tab no longer opens it from anywhere. Opens on Input System callbacks, pauses the world where
    /// needed (timeScale 0, cursor released), supports keyboard navigation and pointer clicks, and
    /// renders only on state changes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuView : MonoBehaviour
    {
        private const int FinalButtonCount = 3;
        private const int MenuTabCount = 3;
        private const string MenuVersion = "v2.31";
        private static readonly string[] MenuTabNames = { "Музыка", "Управление", "Сеть" };

        private static readonly string[] CardIconClasses = { "card-icon--gold", "card-icon--bucket", "card-icon--spade", "card-icon--mine", "card-icon--stack" };
        private static readonly string[] BranchIconClasses = { "branch-icon--gold", "branch-icon--miner", "branch-icon--spade" };
        private static readonly string[] NodeGoldClasses = { "node-icon--gold", "node-icon--miner-gold", "node-icon--spade-gold" };
        private static readonly string[] NodeMutedClasses = { "node-icon--muted", "node-icon--miner-muted", "node-icon--spade-muted" };
        private static readonly string[] LevelTitles =
        {
            "Новичок", "Новичок", "Новичок", "Новичок",
            "Старатель", "Старатель", "Старатель", "Старатель",
            "Промывальщик", "Промывальщик", "Промывальщик", "Промывальщик",
            "Мастер", "Мастер", "Мастер", "Мастер",
            "Легенда горы", "Легенда горы", "Легенда горы", "Легенда горы"
        };

        [SerializeField] private GameSession _session;
        [SerializeField] private StyleSheet _styleSheet;
        [SerializeField] private StageAudio _stageAudio;

        private UIDocument _document;
        private VisualElement _overlayRoot;
        private InputAction _inventoryAction;
        private InputAction _skillsAction;
        private InputAction _buildAction;
        private InputAction _questsAction;
        private InputAction _almanacAction;
        private InputAction _networkAction;
        private InputAction _escapeAction;
        private InputAction _submitAction;
        private InputAction _upAction;
        private InputAction _downAction;
        private InputAction _leftAction;
        private InputAction _rightAction;
        private InputAction _resetAction;
        private bool _endSubscribed;
        private int _almanacTab;
        private string _networkIp = "127.0.0.1";

        // Short texts only (feedback 16.12.2026: «текста намного меньше надо», без озвучки).
        private const string FinaleEpilogueText =
            "«Золото — колонизаторам. Вода — вам. Гора снова моя. Но хочешь — копай дальше: я её уже восстановил».";

        private const string GodMidText =
            "Гора восстановлена целиком: порода, жилы, кристаллы, пещеры и Сердце. Рюкзак, инструменты и деньги остались при тебе.";

        private const string IntroCaption1 = "Африка. Деревня без воды уже третий сезон.";
        private const string IntroCaption2 = "Рядом — гора с золотом. Контора «GoldTon» платит за него деньгами.";

        // Inventory state
        private UpgradeTab _activeTab = UpgradeTab.Tools;
        private int _selectedCard;
        // v2.31: weapons are upgraded separately — the Tools tab shows one weapon at a time and its stat cards.
        private ToolId _selectedWeapon = ToolId.Pick;

        // Skills state
        private int _selectedSkill = 3;

        // Build state
        private int _selectedBuildRow;

        // Main / pause menu state
        private int _selectedMenuRow;
        private int _menuTab;
        private MenuScreen _almanacReturnScreen = MenuScreen.None;
        private bool _confirmReset;
        private int _confirmChoice;
        private float _overallVolume = 0.8f;
        private float _musicVolume = 0.6f;
        private float _sfxVolume = 0.75f;
        private float _sensitivity = 0.5f;
        private bool _invertY;
        private bool _fullscreen = true;

        // Final screen state
        private int _finalSelection;
        private bool _finalConfirm;
        private int _finalConfirmChoice;

        private const string PrefOverallVolume = "gt_volume_overall";
        private const string PrefMusicVolume = "gt_volume_music";
        private const string PrefSfxVolume = "gt_volume_sfx";
        private const string PrefSensitivity = "gt_sensitivity";
        private const string PrefInvertY = "gt_invert_y";
        private const string PrefFullscreen = "gt_fullscreen";

        public MenuScreen CurrentScreen { get; private set; } = MenuScreen.None;

        public bool IsOpen => CurrentScreen != MenuScreen.None;

        public event Action ScreenChanged;

        public void Configure(GameSession session, StyleSheet styleSheet, StageAudio stageAudio)
        {
            _session = session;
            _styleSheet = styleSheet;
            _stageAudio = stageAudio;
        }

        // ------------------------------------------------------------------ Lifecycle

        private void Awake()
        {
            // Alt-Tab must not stop the game (v2.23): keep simulating in the background and keep reading input.
            Application.runInBackground = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            BuildActions();
            LoadSettings();
        }

        private void OnEnable()
        {
            _document = GetComponent<UIDocument>();
            if (_document != null)
            {
                VisualElement root = _document.rootVisualElement;
                if (root != null)
                {
                    if (_styleSheet != null && !root.styleSheets.Contains(_styleSheet))
                    {
                        root.styleSheets.Add(_styleSheet);
                    }

                    _overlayRoot = root.Q<VisualElement>("overlay-root");
                }
            }

            SubscribeSession();
            EnableActions();
        }

        private void Start()
        {
            ApplySettingsOnStart();

            if (_session != null && _session.FrontEndMenuActive && CurrentScreen == MenuScreen.None)
            {
                // v2.29: every normal launch opens on the main menu with the live game world as its backdrop.
                OpenScreen(MenuScreen.MainMenu);
                int qaTab = ParseQaMenuTab();
                if (qaTab >= 0 && qaTab != _menuTab)
                {
                    _menuTab = qaTab;
                    _selectedMenuRow = GetMenuControlCount();
                    Rebuild();
                }

                return;
            }

            if (_session != null && _session.IntroFilmActive && CurrentScreen == MenuScreen.None)
            {
                // The intro film may have started before this Start ran: show its minimal caption overlay.
                OpenScreen(MenuScreen.Intro);
            }

            string[] commandArgs = Environment.GetCommandLineArgs();
            if (_session != null && Array.IndexOf(commandArgs, "-qaGod") >= 0)
            {
                // QA preview of God's mid-game restore screen.
                OpenScreen(MenuScreen.God);
                return;
            }

            if (_session == null || Array.IndexOf(commandArgs, "-finalScreen") < 0)
            {
                return;
            }

            // QA flag (like -noHud): previews the final screen without playing through the whole mountain.
            int collected = 0;
            NuggetView[] nuggets = _session.Nuggets;
            for (int i = 0; i < nuggets.Length && collected < 5; i++)
            {
                if (_session.TryCollectNugget(nuggets[i]))
                {
                    collected++;
                }
            }

            _session.CreditGold(50000L);
            OpenScreen(MenuScreen.Final);
        }

        private void OnDisable()
        {
            DisableActions();
            UnsubscribeSession();
            if (CurrentScreen != MenuScreen.None)
            {
                CurrentScreen = MenuScreen.None;
                _session?.NotifyMenuOpen(false);
                Time.timeScale = 1f;
            }
        }

        private void OnDestroy()
        {
            DisposeActions();
        }

        /// <summary>
        /// Alt-Tab no longer pauses the world (v2.23): the game keeps running in the background while unfocused; a
        /// focus loss only autosaves quietly.
        /// </summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            if (_session == null || Application.isBatchMode)
            {
                return;
            }

            if (!hasFocus)
            {
                _session.SaveNow(false);
            }
        }

        // ------------------------------------------------------------------ Settings persistence

        private void LoadSettings()
        {
            _overallVolume = PlayerPrefs.GetFloat(PrefOverallVolume, _overallVolume);
            _musicVolume = PlayerPrefs.GetFloat(PrefMusicVolume, _musicVolume);
            _sfxVolume = PlayerPrefs.GetFloat(PrefSfxVolume, _sfxVolume);
            _sensitivity = PlayerPrefs.GetFloat(PrefSensitivity, _sensitivity);
            _invertY = PlayerPrefs.GetInt(PrefInvertY, _invertY ? 1 : 0) != 0;
            _fullscreen = PlayerPrefs.GetInt(PrefFullscreen, Screen.fullScreen ? 1 : 0) != 0;
        }

        private void ApplySettingsOnStart()
        {
            AudioListener.volume = Mathf.Clamp01(_overallVolume);
            _stageAudio?.SetVolumeScales(_musicVolume, _sfxVolume, _sfxVolume);
            ApplySensitivity(false);
            if (!Application.isBatchMode && PlayerPrefs.HasKey(PrefFullscreen) && Screen.fullScreen != _fullscreen)
            {
                Screen.fullScreen = _fullscreen;
            }
        }

        private static void SaveSetting(string key, float value)
        {
            PlayerPrefs.SetFloat(key, value);
        }

        private static void SaveSetting(string key, int value)
        {
            PlayerPrefs.SetInt(key, value);
        }

        private void SubscribeSession()
        {
            if (_session == null || _endSubscribed)
            {
                return;
            }

            _session.GoalCompleted += OnGoalCompleted;
            _session.GodRestoreRequested += OnGodRestoreRequested;
            _session.FinaleReady += OnFinaleReady;
            _session.IntroFilmStarted += OnIntroFilmStarted;
            _session.IntroFilmFinished += OnIntroFilmFinished;
            _session.CoopStateChanged += OnCoopStateChanged;
            _session.ShopRequested += OnShopRequested;
            _session.StyleRequested += OnStyleRequested;
            _endSubscribed = true;
        }

        private void UnsubscribeSession()
        {
            if (_session == null || !_endSubscribed)
            {
                return;
            }

            _session.GoalCompleted -= OnGoalCompleted;
            _session.GodRestoreRequested -= OnGodRestoreRequested;
            _session.FinaleReady -= OnFinaleReady;
            _session.IntroFilmStarted -= OnIntroFilmStarted;
            _session.IntroFilmFinished -= OnIntroFilmFinished;
            _session.CoopStateChanged -= OnCoopStateChanged;
            _session.ShopRequested -= OnShopRequested;
            _session.StyleRequested -= OnStyleRequested;
            _endSubscribed = false;
        }

        private void OnGoalCompleted(int index)
        {
            if (CurrentScreen == MenuScreen.Inventory || CurrentScreen == MenuScreen.Skills)
            {
                Rebuild();
            }
        }

        private void OnIntroFilmStarted()
        {
            if (CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.Intro);
            }
        }

        private void OnIntroFilmFinished()
        {
            if (CurrentScreen == MenuScreen.Intro)
            {
                CloseScreen();
            }
        }

        /// <summary>The player pressed E at the camp merchant: open the shop (upgrades) screen. Upgrades are sold only here.</summary>
        private void OnShopRequested()
        {
            if (_session == null)
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Pause)
            {
                CloseScreen();
            }

            if (CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.Inventory);
            }
            else if (CurrentScreen == MenuScreen.Inventory)
            {
                Rebuild();
            }
        }

        /// <summary>The player pressed E at the camp style pavilion: open the standalone character customization screen.</summary>
        private void OnStyleRequested()
        {
            if (_session == null)
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Pause)
            {
                CloseScreen();
            }

            if (CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.Character);
            }
            else if (CurrentScreen == MenuScreen.Character)
            {
                Rebuild();
            }
        }

        private void OnCoopStateChanged()
        {
            if (CurrentScreen == MenuScreen.Inventory || CurrentScreen == MenuScreen.Skills || CurrentScreen == MenuScreen.Network)
            {
                Rebuild();
            }
        }

        /// <summary>Mid-game: the Heart is broken, God visits once and offers to restore the mountain.</summary>
        private void OnGodRestoreRequested()
        {
            if (_session == null || _session.GodRestored || !_session.HasPendingGodRestore)
            {
                return;
            }

            _overlayRoot?.schedule.Execute(() =>
            {
                if (CurrentScreen == MenuScreen.None && _session != null && _session.HasPendingGodRestore && !_session.GodRestored)
                {
                    OpenScreen(MenuScreen.God);
                }
            }).StartingIn(450);
        }

        /// <summary>The finale cutscene (three trucks leave, water arrives) is over: show the God epilogue.</summary>
        private void OnFinaleReady()
        {
            if (CurrentScreen == MenuScreen.None || CurrentScreen == MenuScreen.Intro)
            {
                OpenScreen(MenuScreen.Final);
            }
        }

        // ------------------------------------------------------------------ Input actions

        private void BuildActions()
        {
            _inventoryAction = new InputAction("Inventory", InputActionType.Button, "<Keyboard>/tab");
            _skillsAction = new InputAction("Skills", InputActionType.Button, "<Keyboard>/k");
            _buildAction = new InputAction("BuildMenu", InputActionType.Button, "<Keyboard>/b");
            _questsAction = new InputAction("Quests", InputActionType.Button, "<Keyboard>/j");
            _almanacAction = new InputAction("Almanac", InputActionType.Button, "<Keyboard>/h");
            _networkAction = new InputAction("Network", InputActionType.Button, "<Keyboard>/n");
            _escapeAction = new InputAction("MenuEscape", InputActionType.Button, "<Keyboard>/escape");
            _submitAction = new InputAction("MenuSubmit", InputActionType.Button, "<Keyboard>/enter");
            _submitAction.AddBinding("<Keyboard>/numpadEnter");
            _submitAction.AddBinding("<Keyboard>/space");
            _upAction = new InputAction("MenuUp", InputActionType.Button, "<Keyboard>/upArrow");
            _upAction.AddBinding("<Keyboard>/w");
            _downAction = new InputAction("MenuDown", InputActionType.Button, "<Keyboard>/downArrow");
            _downAction.AddBinding("<Keyboard>/s");
            _leftAction = new InputAction("MenuLeft", InputActionType.Button, "<Keyboard>/leftArrow");
            _leftAction.AddBinding("<Keyboard>/a");
            _rightAction = new InputAction("MenuRight", InputActionType.Button, "<Keyboard>/rightArrow");
            _rightAction.AddBinding("<Keyboard>/d");
            _resetAction = new InputAction("MenuReset", InputActionType.Button, "<Keyboard>/r");

            _inventoryAction.performed += OnInventoryPerformed;
            _skillsAction.performed += OnSkillsPerformed;
            _buildAction.performed += OnBuildPerformed;
            _questsAction.performed += OnQuestsPerformed;
            _almanacAction.performed += OnAlmanacPerformed;
            _networkAction.performed += OnNetworkPerformed;
            _escapeAction.performed += OnEscapePerformed;
            _submitAction.performed += OnSubmitPerformed;
            _upAction.performed += OnUpPerformed;
            _downAction.performed += OnDownPerformed;
            _leftAction.performed += OnLeftPerformed;
            _rightAction.performed += OnRightPerformed;
            _resetAction.performed += OnResetPerformed;
        }

        private void EnableActions()
        {
            _inventoryAction?.Enable();
            _skillsAction?.Enable();
            _buildAction?.Enable();
            _questsAction?.Enable();
            _almanacAction?.Enable();
            _networkAction?.Enable();
            _escapeAction?.Enable();
            _submitAction?.Enable();
            _upAction?.Enable();
            _downAction?.Enable();
            _leftAction?.Enable();
            _rightAction?.Enable();
            _resetAction?.Enable();
        }

        private void DisableActions()
        {
            _inventoryAction?.Disable();
            _skillsAction?.Disable();
            _buildAction?.Disable();
            _questsAction?.Disable();
            _almanacAction?.Disable();
            _networkAction?.Disable();
            _escapeAction?.Disable();
            _submitAction?.Disable();
            _upAction?.Disable();
            _downAction?.Disable();
            _leftAction?.Disable();
            _rightAction?.Disable();
            _resetAction?.Disable();
        }

        private void DisposeActions()
        {
            _inventoryAction?.Dispose();
            _skillsAction?.Dispose();
            _buildAction?.Dispose();
            _questsAction?.Dispose();
            _almanacAction?.Dispose();
            _networkAction?.Dispose();
            _escapeAction?.Dispose();
            _submitAction?.Dispose();
            _upAction?.Dispose();
            _downAction?.Dispose();
            _leftAction?.Dispose();
            _rightAction?.Dispose();
            _resetAction?.Dispose();
        }

        // ------------------------------------------------------------------ Open / close

        private static int ParseQaMenuTab()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-qaMenuTab");
            if (index < 0 || index + 1 >= args.Length)
            {
                return -1;
            }

            switch (args[index + 1].Trim().ToLowerInvariant())
            {
                case "music":
                case "0":
                    return 0;
                case "controls":
                case "1":
                    return 1;
                case "network":
                case "2":
                    return 2;
                default:
                    return -1;
            }
        }

        public void OpenScreen(MenuScreen screen)
        {
            if (_session == null || _overlayRoot == null || CurrentScreen == screen || CurrentScreen == MenuScreen.Final)
            {
                return;
            }

            if (screen == MenuScreen.Inventory || screen == MenuScreen.Skills || screen == MenuScreen.Build)
            {
                if (_session.IsBuildMode || _session.IsRemoveMode)
                {
                    return;
                }
            }

            CurrentScreen = screen;
            _session.CancelModes();
            _session.NotifyMenuOpen(true);
            _session.Walker?.UnlockCursor();
            // Only the main / Esc pause menu, quests, almanac, network and the final screen stop the world. The
            // merchant shop, K, the style pavilion and the intro film keep the world (and active-skill timers)
            // running while the menu is open; player input stays blocked through IsMenuOpen and the released cursor.
            Time.timeScale = PausesWorld(screen) ? 0f : 1f;

            switch (screen)
            {
                case MenuScreen.Inventory:
                    _activeTab = UpgradeTab.Tools;
                    _selectedCard = 0;
                    break;
                case MenuScreen.Skills:
                    _selectedSkill = 3;
                    break;
                case MenuScreen.Build:
                    _selectedBuildRow = 0;
                    break;
                case MenuScreen.MainMenu:
                case MenuScreen.Pause:
                case MenuScreen.Network:
                    _menuTab = screen == MenuScreen.Network ? 2 : 0;
                    _confirmReset = false;
                    _confirmChoice = 0;
                    RefreshMenuSettingsFromSession();
                    _selectedMenuRow = GetMenuControlCount();
                    break;
                case MenuScreen.Final:
                    _finalSelection = 0;
                    _finalConfirm = false;
                    _finalConfirmChoice = 0;
                    Time.timeScale = 0f;
                    break;
                case MenuScreen.Intro:
                    // Film overlay: the world keeps running, only a minimal caption bar and a skip button are drawn.
                    break;
                case MenuScreen.God:
                    Time.timeScale = 0f;
                    break;
                case MenuScreen.Quests:
                    Time.timeScale = 0f;
                    break;
                case MenuScreen.Almanac:
                    _almanacTab = 0;
                    Time.timeScale = 0f;
                    break;
            }

            Rebuild();
            ScreenChanged?.Invoke();
        }

        private void RefreshMenuSettingsFromSession()
        {
            if (_session != null && _session.Walker != null)
            {
                _sensitivity = Mathf.InverseLerp(0.04f, 0.20f, _session.Walker.LookSensitivity);
                _invertY = _session.Walker.InvertY;
            }

            _fullscreen = Screen.fullScreen;
        }

        private static bool PausesWorld(MenuScreen screen)
        {
            return screen == MenuScreen.MainMenu || screen == MenuScreen.Pause || screen == MenuScreen.Final
                || screen == MenuScreen.God || screen == MenuScreen.Quests || screen == MenuScreen.Almanac
                || screen == MenuScreen.Network;
        }

        /// <summary>
        /// Closes the current overlay. On the starting main menu this acts as the primary «Играть» / «Продолжить»
        /// action (the intro film may open next); every other screen simply resumes gameplay.
        /// </summary>
        public void CloseScreen()
        {
            if (CurrentScreen == MenuScreen.MainMenu)
            {
                PlayFromMainMenu();
                return;
            }

            CloseScreenCore();
        }

        /// <summary>v2.29: «Играть» / «Продолжить» on the starting main menu.</summary>
        public void PlayFromMainMenu()
        {
            if (CurrentScreen != MenuScreen.MainMenu || _session == null)
            {
                return;
            }

            bool introStarted = _session.StartFromMainMenu();
            if (introStarted)
            {
                // Fresh profile: switch from the main menu straight to the cinematic intro film overlay.
                OpenScreen(MenuScreen.Intro);
                return;
            }

            CloseScreenCore();
        }

        private void CloseScreenCore()
        {
            if (CurrentScreen == MenuScreen.None || _session == null)
            {
                return;
            }

            MenuScreen closed = CurrentScreen;
            MenuScreen returnTo = closed == MenuScreen.Almanac ? _almanacReturnScreen : MenuScreen.None;
            if (closed == MenuScreen.Almanac)
            {
                _almanacReturnScreen = MenuScreen.None;
            }

            CurrentScreen = MenuScreen.None;
            _overlayRoot?.Clear();
            Time.timeScale = 1f;
            if (closed == MenuScreen.Intro)
            {
                _session.FinishIntroFilm();
            }
            else if (closed == MenuScreen.God)
            {
                _session.NotifyMenuOpen(false);
                _session.CompleteGodRestore();
                _session.NotifyMenuOpen(false);
            }

            _session.NotifyMenuOpen(false);
            _session.Walker?.LockCursor();
            ScreenChanged?.Invoke();

            // v2.30: the almanac opened from the main / pause menu returns to that menu.
            if (returnTo != MenuScreen.None && CurrentScreen == MenuScreen.None)
            {
                OpenScreen(returnTo);
                return;
            }

            // If the Heart was broken while a menu was open, God's visit is shown as soon as the menu closes.
            if (_session.HasPendingGodRestore && !_session.GodRestored && CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.God);
            }
        }

        /// <summary>Modal windows close on a click outside the window: the window is a child of the full-screen layer.</summary>
        private void RegisterBackdropClose(VisualElement layer, bool showCross)
        {
            layer.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == layer && (CurrentScreen == MenuScreen.Inventory || CurrentScreen == MenuScreen.Skills
                    || CurrentScreen == MenuScreen.Quests || CurrentScreen == MenuScreen.Almanac || CurrentScreen == MenuScreen.Network
                    || CurrentScreen == MenuScreen.Character))
                {
                    CloseScreen();
                }
            });
            if (!showCross)
            {
                return;
            }

            VisualElement closeButton = new Button(() => CloseScreen()) { text = "✕" };
            closeButton.AddToClassList("modal-close");
            closeButton.tooltip = "Закрыть (Esc)";
            closeButton.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            layer.Add(closeButton);
        }

        /// <summary>Pause menu rescue button: return to the respawn point for free, keeping every resource.</summary>
        private void ReturnToStart()
        {
            if (_session == null)
            {
                return;
            }

            CloseScreen();
            _session.ReturnToStartPosition();
        }

        private void RestartGame()
        {
            Time.timeScale = 1f;
            _session.NotifyMenuOpen(false);
            _session.DeleteSave();
            Scene scene = SceneManager.GetActiveScene();
            SceneManager.LoadScene(scene.buildIndex);
        }

        private void ExitGame()
        {
            _session.SaveNow(false);
            Time.timeScale = 1f;
            _session.NotifyMenuOpen(false);
            Application.Quit();
        }

        // ------------------------------------------------------------------ Input handlers

        private bool IsChatTyping => _session != null && _session.IsChatInputActive;

        private bool IsOverlayTextFieldFocused()
        {
            if (_overlayRoot == null)
            {
                return false;
            }

            FocusController focus = _overlayRoot.focusController;
            return focus != null && focus.focusedElement is TextField;
        }

        private void OnInventoryPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping)
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Inventory)
            {
                CloseScreen();
            }
            else if (CurrentScreen == MenuScreen.None)
            {
                // Upgrades are sold only by the camp merchant (E). Tab no longer opens the shop remotely:
                // it just reminds the player where to go.
                _session?.NotifyShopOnlyHint();
            }
        }

        private void OnSkillsPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || (IsOverlayTextFieldFocused() && "OnSkillsPerformed" != "OnEscapePerformed"))
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Skills)
            {
                CloseScreen();
            }
            else if (CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.Skills);
            }
        }

        private void OnBuildPerformed(InputAction.CallbackContext context)
        {
            // «Сердце горы»: no buildable equipment in this world; the build key is unused.
        }

        private void OnQuestsPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || (IsOverlayTextFieldFocused() && "OnQuestsPerformed" != "OnEscapePerformed"))
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Quests)
            {
                CloseScreen();
            }
            else if (CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.Quests);
            }
        }

        private void OnAlmanacPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || (IsOverlayTextFieldFocused() && "OnAlmanacPerformed" != "OnEscapePerformed"))
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Almanac)
            {
                CloseScreen();
            }
            else if (CurrentScreen == MenuScreen.None)
            {
                _almanacReturnScreen = MenuScreen.None;
                OpenScreen(MenuScreen.Almanac);
            }
        }

        private void OnNetworkPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || (IsOverlayTextFieldFocused() && "OnNetworkPerformed" != "OnEscapePerformed"))
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Network)
            {
                CloseScreen();
            }
            else if (CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.Network);
            }
        }

        private void OnEscapePerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || (IsOverlayTextFieldFocused() && "OnEscapePerformed" != "OnEscapePerformed"))
            {
                return;
            }

            if (CurrentScreen == MenuScreen.None)
            {
                if (_session != null && (_session.IsBuildMode || _session.IsRemoveMode))
                {
                    return;
                }

                OpenScreen(MenuScreen.Pause);
                return;
            }

            if (CurrentScreen == MenuScreen.MainMenu)
            {
                // The starting main menu stays open until the player chooses «Играть» / «Выйти».
                if (_confirmReset)
                {
                    _confirmReset = false;
                    Rebuild();
                }

                return;
            }

            if (CurrentScreen == MenuScreen.Intro || CurrentScreen == MenuScreen.God)
            {
                CloseScreen();
                return;
            }

            if (CurrentScreen == MenuScreen.Final)
            {
                if (_finalConfirm)
                {
                    _finalConfirm = false;
                    Rebuild();
                }

                return;
            }

            if ((CurrentScreen == MenuScreen.Pause || CurrentScreen == MenuScreen.Network) && _confirmReset)
            {
                _confirmReset = false;
                Rebuild();
                return;
            }

            CloseScreen();
        }

        private void OnSubmitPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || (IsOverlayTextFieldFocused() && "OnSubmitPerformed" != "OnEscapePerformed"))
            {
                return;
            }

            if (CurrentScreen == MenuScreen.None)
            {
                if (_session != null && _session.HasTutorialTip)
                {
                    _session.DismissTutorialTip();
                }

                return;
            }

            switch (CurrentScreen)
            {
                case MenuScreen.Intro:
                    CloseScreen();
                    break;
                case MenuScreen.God:
                    CloseScreen();
                    break;
                case MenuScreen.Inventory:
                    BuySelectedCard();
                    break;
                case MenuScreen.Skills:
                    InvestSelectedSkill();
                    break;
                case MenuScreen.Build:
                    TryInstallSluiceFromMenu();
                    break;
                case MenuScreen.MainMenu:
                case MenuScreen.Pause:
                case MenuScreen.Network:
                    ActivateSelectedMenuRow();
                    break;
                case MenuScreen.Final:
                    if (_finalConfirm)
                    {
                        if (_finalConfirmChoice == 1)
                        {
                            RestartGame();
                        }
                        else
                        {
                            _finalConfirm = false;
                            Rebuild();
                        }
                    }
                    else
                    {
                        ActivateFinalButton(_finalSelection);
                    }

                    break;
            }
        }

        private void OnUpPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || IsOverlayTextFieldFocused())
            {
                return;
            }

            MoveSelection(-1, false);
        }

        private void OnDownPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || IsOverlayTextFieldFocused())
            {
                return;
            }

            MoveSelection(1, false);
        }

        private void OnLeftPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || IsOverlayTextFieldFocused())
            {
                return;
            }

            MoveSelection(-1, true);
        }

        private void OnRightPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || IsOverlayTextFieldFocused())
            {
                return;
            }

            MoveSelection(1, true);
        }

        private void OnResetPerformed(InputAction.CallbackContext context)
        {
            if (IsChatTyping || IsOverlayTextFieldFocused())
            {
                return;
            }

            if (CurrentScreen == MenuScreen.Skills && _session != null && _session.Progression != null)
            {
                _session.TryResetSkillsNet();
                Rebuild();
            }
        }

        private void MoveSelection(int direction, bool horizontal)
        {
            switch (CurrentScreen)
            {
                case MenuScreen.Intro:
                case MenuScreen.Quests:
                case MenuScreen.Almanac:
                case MenuScreen.Character:
                    // Static reading/customization screens: Esc / click outside closes them; options are clicked.
                    if (CurrentScreen == MenuScreen.Almanac && horizontal)
                    {
                        _almanacTab = (((_almanacTab + direction) % 5) + 5) % 5;
                        Rebuild();
                    }

                    break;
                case MenuScreen.Inventory:
                    if (horizontal)
                    {
                        ShiftTab(direction);
                    }
                    else
                    {
                        int count = GetVisibleUpgrades(_activeTab).Count;
                        if (count > 0)
                        {
                            _selectedCard = (_selectedCard + direction + count) % count;
                            Rebuild();
                        }
                    }

                    break;
                case MenuScreen.Skills:
                    _selectedSkill = (_selectedSkill + direction + PlayerProgression.SkillCount) % PlayerProgression.SkillCount;
                    Rebuild();
                    break;
                case MenuScreen.Build:
                    _selectedBuildRow = (_selectedBuildRow + direction + 3) % 3;
                    Rebuild();
                    break;
                case MenuScreen.MainMenu:
                case MenuScreen.Pause:
                case MenuScreen.Network:
                    MoveMainMenuSelection(direction, horizontal);
                    break;
                case MenuScreen.Final:
                    if (_finalConfirm)
                    {
                        _finalConfirmChoice = 1 - _finalConfirmChoice;
                    }
                    else
                    {
                        _finalSelection = (_finalSelection + direction + FinalButtonCount) % FinalButtonCount;
                    }

                    Rebuild();
                    break;
            }
        }

        private bool IsStartupMainMenu => CurrentScreen == MenuScreen.MainMenu;

        // Settings occupy rows 0..2 on the «Музыка» and «Управление» tabs; the «Сеть» tab has none. Action
        // buttons (Играть / Продолжить, Вернуться на старт, Начать заново, Выйти) follow as the last rows.
        private int GetMenuControlCount()
        {
            return _menuTab == 2 ? 0 : 3;
        }

        private int GetMenuActionCount()
        {
            return IsStartupMainMenu ? 4 : 5;
        }

        private void SwitchMenuTab(int tab)
        {
            int next = Mathf.Clamp(tab, 0, MenuTabCount - 1);
            if (next == _menuTab)
            {
                return;
            }

            _menuTab = next;
            _confirmReset = false;
            _selectedMenuRow = GetMenuControlCount();
            Rebuild();
        }

        private void MoveMainMenuSelection(int direction, bool horizontal)
        {
            if (_confirmReset)
            {
                _confirmChoice = 1 - _confirmChoice;
                Rebuild();
                return;
            }

            int controlCount = GetMenuControlCount();
            int total = controlCount + GetMenuActionCount();
            if (horizontal && _selectedMenuRow >= 0 && _selectedMenuRow < controlCount)
            {
                AdjustMainMenuRow(_selectedMenuRow, direction);
                return;
            }

            _selectedMenuRow = (((_selectedMenuRow + direction) % total) + total) % total;
            Rebuild();
        }

        private void AdjustMainMenuRow(int row, int direction)
        {
            const float step = 0.05f; // 5 % volume / sensitivity step
            if (_menuTab == 0)
            {
                switch (row)
                {
                    case 0:
                        _overallVolume = Mathf.Clamp01(_overallVolume + (direction * step));
                        ApplyAudioSettings();
                        break;
                    case 1:
                        _musicVolume = Mathf.Clamp01(_musicVolume + (direction * step));
                        ApplyAudioSettings();
                        break;
                    case 2:
                        _sfxVolume = Mathf.Clamp01(_sfxVolume + (direction * step));
                        ApplyAudioSettings();
                        break;
                }
            }
            else if (_menuTab == 1)
            {
                switch (row)
                {
                    case 0:
                        _sensitivity = Mathf.Clamp01(_sensitivity + (direction * step));
                        ApplySensitivity();
                        break;
                    case 1:
                        _invertY = !_invertY;
                        ApplySensitivity();
                        break;
                    case 2:
                        _fullscreen = !_fullscreen;
                        Screen.fullScreen = _fullscreen;
                        SaveSetting(PrefFullscreen, _fullscreen ? 1 : 0);
                        break;
                }
            }

            Rebuild();
        }

        private void ActivateSelectedMenuRow()
        {
            if (_confirmReset)
            {
                if (_confirmChoice == 1)
                {
                    RestartGame();
                }
                else
                {
                    _confirmReset = false;
                    Rebuild();
                }

                return;
            }

            int controlCount = GetMenuControlCount();
            if (_selectedMenuRow < controlCount)
            {
                AdjustMainMenuRow(_selectedMenuRow, 1);
                return;
            }

            int action = _selectedMenuRow - controlCount;
            if (IsStartupMainMenu)
            {
                switch (action)
                {
                    case 0:
                        PlayFromMainMenu();
                        break;
                    case 1:
                        OpenAlmanacFromMenu();
                        break;
                    case 2:
                        _confirmReset = true;
                        _confirmChoice = 0;
                        Rebuild();
                        break;
                    case 3:
                        ExitGame();
                        break;
                }

                return;
            }

            switch (action)
            {
                case 0:
                    CloseScreen();
                    break;
                case 1:
                    OpenAlmanacFromMenu();
                    break;
                case 2:
                    ReturnToStart();
                    break;
                case 3:
                    _confirmReset = true;
                    _confirmChoice = 0;
                    Rebuild();
                    break;
                case 4:
                    ExitGame();
                    break;
            }
        }

        private void ApplyAudioSettings()
        {
            AudioListener.volume = Mathf.Clamp01(_overallVolume);
            _stageAudio?.SetVolumeScales(_musicVolume, _sfxVolume, _sfxVolume);
            SaveSetting(PrefOverallVolume, _overallVolume);
            SaveSetting(PrefMusicVolume, _musicVolume);
            SaveSetting(PrefSfxVolume, _sfxVolume);
        }

        private void ApplySensitivity(bool persist = true)
        {
            if (_session != null && _session.Walker != null)
            {
                _session.Walker.LookSensitivity = Mathf.Lerp(0.04f, 0.20f, _sensitivity);
                _session.Walker.InvertY = _invertY;
            }

            if (persist)
            {
                SaveSetting(PrefSensitivity, _sensitivity);
                SaveSetting(PrefInvertY, _invertY ? 1 : 0);
            }
        }

        // ------------------------------------------------------------------ Actions

        private List<int> GetVisibleUpgrades(UpgradeTab tab)
        {
            if (tab == UpgradeTab.Tools)
            {
                return GetWeaponUpgrades(_selectedWeapon);
            }

            var result = new List<int>(8);
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                UpgradeDef def = PlayerProgression.GetUpgradeDef(i);
                if (def.Tab == tab && !def.Tool.HasValue)
                {
                    result.Add(i);
                }
            }

            return result;
        }

        /// <summary>Cards belonging to one weapon (v2.31): power, radius and speed/cooldown (or the single hands card).</summary>
        private static List<int> GetWeaponUpgrades(ToolId weapon)
        {
            var result = new List<int>(3);
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                UpgradeDef def = PlayerProgression.GetUpgradeDef(i);
                if (def.Tool.HasValue && def.Tool.Value == weapon)
                {
                    result.Add(i);
                }
            }

            return result;
        }

        private static int FindUpgradeIndex(ToolId weapon, UpgradeStat stat)
        {
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                UpgradeDef def = PlayerProgression.GetUpgradeDef(i);
                if (def.Tool.HasValue && def.Tool.Value == weapon && def.Stat == stat)
                {
                    return i;
                }
            }

            return -1;
        }

        private void ShiftTab(int direction)
        {
            _activeTab = (UpgradeTab)((((int)_activeTab + direction) + 3) % 3);
            _selectedCard = 0;
            Rebuild();
        }

        private void BuySelectedCard()
        {
            if (_session == null || _session.Progression == null)
            {
                return;
            }

            List<int> visible = GetVisibleUpgrades(_activeTab);
            if (_selectedCard < 0 || _selectedCard >= visible.Count)
            {
                return;
            }

            _session.TryBuyUpgradeNet(visible[_selectedCard]);
            Rebuild();
        }

        private void InvestSelectedSkill()
        {
            if (_session == null || _session.Progression == null)
            {
                return;
            }

            _session.TryInvestSkillNet(_selectedSkill);
            Rebuild();
        }

        private void TryInstallSluiceFromMenu()
        {
            if (_session == null || _session.IsSluiceInstalled || !_session.IsSluiceUnlocked)
            {
                return;
            }

            if (_selectedBuildRow != 0)
            {
                return;
            }

            CloseScreen();
            _session.TryEnterBuildMode();
        }

        private void ActivateFinalButton(int index)
        {
            switch (index)
            {
                case 0:
                    // «Играть ещё» after the God epilogue: God restores the mountain a second time, free play goes on.
                    _session?.ContinueAfterFinale();
                    CloseScreen();
                    break;
                case 1:
                    _finalConfirm = true;
                    _finalConfirmChoice = 0;
                    Rebuild();
                    break;
                case 2:
                    ExitGame();
                    break;
            }
        }

        // ------------------------------------------------------------------ Element helpers

        private static VisualElement El(string className)
        {
            var element = new VisualElement();
            if (!string.IsNullOrEmpty(className))
            {
                element.AddToClassList(className);
            }

            return element;
        }

        private static VisualElement Decor(string className)
        {
            var element = new VisualElement { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(className))
            {
                element.AddToClassList(className);
            }

            return element;
        }

        private static Label Lbl(string text, string className)
        {
            var label = new Label(text ?? string.Empty) { pickingMode = PickingMode.Ignore };
            if (!string.IsNullOrEmpty(className))
            {
                label.AddToClassList(className);
            }

            return label;
        }

        private static Label Keycap(string key, bool dark)
        {
            Label label = Lbl(key, "keycap");
            if (dark)
            {
                label.AddToClassList("keycap--dark");
            }

            return label;
        }

        private static Button MakeButton(string text, string variantClass, Action onClick)
        {
            var button = new Button(() => onClick?.Invoke()) { text = text };
            button.AddToClassList("btn");
            if (!string.IsNullOrEmpty(variantClass))
            {
                string[] parts = variantClass.Split(' ');
                for (int i = 0; i < parts.Length; i++)
                {
                    if (!string.IsNullOrEmpty(parts[i]))
                    {
                        button.AddToClassList(parts[i]);
                    }
                }
            }

            return button;
        }

        private static VisualElement BuildCoinsChip(long coins)
        {
            VisualElement chip = Decor("win-chip");
            VisualElement badge = Decor("coin-badge");
            badge.Add(Decor("coin-icon"));
            chip.Add(badge);
            chip.Add(Lbl(HudFormatting.FormatMoney(coins), "win-chip-value"));
            chip.Add(Lbl("монет", "win-chip-caption"));
            return chip;
        }

        private static VisualElement BuildFoot(string leftText, params string[][] hints)
        {
            VisualElement foot = Decor("win-foot");
            foot.Add(Lbl(leftText, "foot-text"));
            VisualElement hintsRow = Decor("foot-hints");
            for (int i = 0; i < hints.Length; i++)
            {
                VisualElement hint = Decor("foot-hint");
                hint.Add(Keycap(hints[i][0], true));
                hint.Add(Lbl(hints[i][1], "foot-hint-text"));
                hintsRow.Add(hint);
            }

            foot.Add(hintsRow);
            return foot;
        }

        private static VisualElement BuildHead(string title, string subtitle, VisualElement right = null)
        {
            VisualElement head = Decor("win-head");
            VisualElement textCol = Decor("win-head-text");
            textCol.Add(Lbl(title, "win-title"));
            if (!string.IsNullOrEmpty(subtitle))
            {
                textCol.Add(Lbl(subtitle, "win-sub"));
            }

            head.Add(textCol);
            if (right != null)
            {
                head.Add(right);
            }

            return head;
        }

        // ------------------------------------------------------------------ Rebuild router

        private void Rebuild()
        {
            if (_overlayRoot == null)
            {
                return;
            }

            _overlayRoot.Clear();
            switch (CurrentScreen)
            {
                case MenuScreen.Inventory:
                    _overlayRoot.Add(BuildInventoryScreen());
                    break;
                case MenuScreen.Skills:
                    _overlayRoot.Add(BuildSkillsScreen());
                    break;
                case MenuScreen.Build:
                    _overlayRoot.Add(BuildBuildScreen());
                    break;
                case MenuScreen.MainMenu:
                case MenuScreen.Pause:
                case MenuScreen.Network:
                    _overlayRoot.Add(BuildMainMenuScreen());
                    break;
                case MenuScreen.Final:
                    _overlayRoot.Add(BuildFinalScreen());
                    break;
                case MenuScreen.Intro:
                    _overlayRoot.Add(BuildIntroFilmOverlay());
                    break;
                case MenuScreen.God:
                    _overlayRoot.Add(BuildGodScreen());
                    break;
                case MenuScreen.Quests:
                    _overlayRoot.Add(BuildQuestsScreen());
                    break;
                case MenuScreen.Almanac:
                    _overlayRoot.Add(BuildAlmanacScreen());
                    break;
                case MenuScreen.Character:
                    _overlayRoot.Add(BuildCharacterScreen());
                    break;
            }
        }

        // ------------------------------------------------------------------ Merchant shop: upgrades (Inventory)

        private VisualElement BuildInventoryScreen()
        {
            PlayerProgression progression = _session.Progression;
            VisualElement layer = El("overlay-layer");
            RegisterBackdropClose(layer, true);
            VisualElement window = El("window");
            window.AddToClassList("win-tab");
            VisualElement shopHeadRight = Decor("shop-head-right");
            shopHeadRight.Add(BuildCoinsChip(_session.Coins));
            int dynamitePrice = _session.DynamitePriceCoins;
            Button buyDynamiteButton = MakeButton($"Динамит: {_session.DynamiteCharges} шт. · +1 за {dynamitePrice}", "btn-sm", () =>
            {
                _session.TryBuyDynamiteChargeNet();
                Rebuild();
            });
            buyDynamiteButton.name = "buy-dynamite-btn";
            buyDynamiteButton.AddToClassList("dyn-buy-btn");
            buyDynamiteButton.SetEnabled(_session.Coins >= dynamitePrice && _session.DynamiteCharges < 999);
            shopHeadRight.Add(buyDynamiteButton);
            window.Add(BuildHead("МАГАЗИН ТОРГОВЦА", "Улучшения покупаются за деньги и действуют сразу", shopHeadRight));

            // v2.31: weapon selector chips — each weapon has separate power / radius / speed upgrade cards.
            if (_activeTab == UpgradeTab.Tools)
            {
                VisualElement strip = Decor("tools-strip");
                ToolId[] weaponOrder = { ToolId.Hands, ToolId.Pick, ToolId.Jackhammer, ToolId.Dynamite, ToolId.Drill, ToolId.Cutter };
                for (int w = 0; w < weaponOrder.Length; w++)
                {
                    ToolId weapon = weaponOrder[w];
                    UpgradeDef primary = PlayerProgression.GetUpgradeDef(ToolCatalog.UpgradeCardIndex(weapon));
                    VisualElement chip = El("tool-chip");
                    chip.name = "weapon-chip-" + weapon;
                    chip.EnableInClassList("is-active", weapon == _selectedWeapon);
                    chip.pickingMode = PickingMode.Position;
                    chip.RegisterCallback<ClickEvent>(evt =>
                    {
                        if (_selectedWeapon != weapon)
                        {
                            _selectedWeapon = weapon;
                            _selectedCard = 0;
                            Rebuild();
                        }
                    });
                    VisualElement icon = Decor("tool-chip-icon");
                    icon.AddToClassList(primary.IconClass);
                    chip.Add(icon);
                    chip.Add(Lbl(ToolCatalog.ShortName(weapon), "tool-chip-name"));
                    chip.Add(Lbl($"ур. {progression.GetToolLevelTotal(weapon)}", "tool-chip-level"));
                    strip.Add(chip);
                }

                window.Add(strip);
                window.Add(BuildWeaponStatsPanel(progression, _selectedWeapon));
            }

            // Tabs.
            VisualElement tabs = Decor("tabs");
            for (int t = 0; t < 3; t++)
            {
                var tab = (UpgradeTab)t;
                string tabName = tab == UpgradeTab.Tools ? "Инструменты" : (tab == UpgradeTab.Mechanization ? "Снаряжение" : "Удача");
                Button tabButton = MakeButton(tabName, null, () =>
                {
                    _activeTab = tab;
                    _selectedCard = 0;
                    Rebuild();
                });
                tabButton.AddToClassList("tab");
                tabButton.EnableInClassList("is-active", tab == _activeTab);
                tabs.Add(tabButton);
            }

            window.Add(tabs);

            // Cards.
            VisualElement cards = Decor("cards");
            List<int> visible = GetVisibleUpgrades(_activeTab);
            for (int v = 0; v < visible.Count; v++)
            {
                int upgradeIndex = visible[v];
                int visibleIndex = v;
                UpgradeDef def = PlayerProgression.GetUpgradeDef(upgradeIndex);
                int level = progression.GetUpgradeLevel(upgradeIndex);
                int maxLevel = progression.GetUpgradeMaxLevel(upgradeIndex);
                int price = progression.GetUpgradePrice(upgradeIndex);
                bool isMax = price < 0;
                long missing = isMax ? 0L : price - _session.Coins;
                bool canBuy = !isMax && missing <= 0L;

                VisualElement card = El("card");
                card.EnableInClassList("is-max", isMax);
                card.EnableInClassList("is-focus", visibleIndex == _selectedCard);
                card.RegisterCallback<ClickEvent>(evt =>
                {
                    if (_selectedCard != visibleIndex)
                    {
                        _selectedCard = visibleIndex;
                        Rebuild();
                    }
                });

                VisualElement cardHead = Decor("card-head");
                VisualElement cardIcon = Decor("card-icon");
                VisualElement cardIconImage = Decor("card-icon-image");
                cardIconImage.AddToClassList(def.IconClass);
                cardIcon.Add(cardIconImage);
                cardHead.Add(cardIcon);
                VisualElement nameCol = Decor(null);
                nameCol.Add(Lbl(def.Name, "card-name"));
                nameCol.Add(Lbl(def.TabName.ToUpperInvariant(), "card-tab"));
                cardHead.Add(nameCol);
                card.Add(cardHead);

                // Wide full-width level bars (v2.22): one flexible segment per level, no tiny squares.
                VisualElement pips = Decor("pips");
                for (int p = 0; p < maxLevel; p++)
                {
                    VisualElement pip = Decor("pip");
                    pip.EnableInClassList("on", p < level);
                    if (p == maxLevel - 1)
                    {
                        pip.style.marginRight = 0f;
                    }

                    pips.Add(pip);
                }

                card.Add(pips);
                if (!string.IsNullOrEmpty(def.Role))
                {
                    card.Add(Lbl(def.Role, "card-role"));
                }

                card.Add(Lbl($"Ур. {level} из {maxLevel}", "card-level"));
                card.Add(Lbl("Сейчас: " + progression.DescribeUpgradeEffect(upgradeIndex, level), "card-effect"));
                Label nextLabel = Lbl(isMax ? "Максимум" : "Дальше: " + progression.DescribeUpgradeNext(upgradeIndex, level), "card-next");
                nextLabel.EnableInClassList("is-max", isMax);
                card.Add(nextLabel);

                VisualElement buy = Decor("card-buy");
                VisualElement priceCol = Decor("card-buy-col");
                if (isMax)
                {
                    priceCol.Add(Lbl("Максимум", "price-value"));
                    buy.Add(priceCol);
                    Button maxButton = MakeButton("Максимум", null, null);
                    maxButton.AddToClassList("card-btn");
                    maxButton.SetEnabled(false);
                    buy.Add(maxButton);
                }
                else
                {
                    VisualElement priceRow = Decor("price");
                    priceRow.Add(Decor("price-icon"));
                    priceRow.Add(Lbl(HudFormatting.FormatMoney(price), "price-value"));
                    priceCol.Add(priceRow);
                    if (!canBuy)
                    {
                        // The missing amount sits under the price on the left, so the button row keeps the same height
                        // on every card whether the player can afford it or not (feedback: text used to leave the card).
                        priceCol.Add(Lbl("Не хватает " + HudFormatting.FormatMoney(missing) + " мон.", "price-missing"));
                    }

                    buy.Add(priceCol);
                    Button buyButton = MakeButton("Купить", canBuy ? "btn-primary" : null, () =>
                    {
                        _selectedCard = visibleIndex;
                        BuySelectedCard();
                    });
                    buyButton.AddToClassList("card-btn");
                    buyButton.SetEnabled(canBuy);
                    buy.Add(buyButton);
                }

                card.Add(buy);
                cards.Add(card);
            }

            window.Add(cards);
            window.Add(BuildFoot("Лавка в лагере · мир продолжает идти · клик вне окна закрывает его", new[] { "ESC", "Закрыть" }));
            layer.Add(window);
            return layer;
        }

        /// <summary>v2.31: live characteristics of the selected weapon (power, radius, speed/cooldown + card levels).</summary>
        private VisualElement BuildWeaponStatsPanel(PlayerProgression progression, ToolId tool)
        {
            VisualElement panel = Decor("tool-stats");
            panel.name = "tool-stats";
            VisualElement head = Decor("tool-stats-head");
            UpgradeDef primary = PlayerProgression.GetUpgradeDef(ToolCatalog.UpgradeCardIndex(tool));
            VisualElement icon = Decor("tool-stats-icon");
            icon.AddToClassList(primary.IconClass);
            head.Add(icon);
            head.Add(Lbl("ХАРАКТЕРИСТИКИ · " + ToolCatalog.ShortName(tool).ToUpperInvariant(), "tool-stats-title"));
            head.Add(Lbl(progression.DescribeToolStats(tool, _session != null ? _session.ToolSpeedBonusBp : 0), "tool-stats-line"));
            panel.Add(head);

            VisualElement blocks = Decor("tool-stats-blocks");
            if (tool == ToolId.Hands)
            {
                int level = progression.GetUpgradeLevel(PlayerProgression.HandsUpgradeIndex);
                blocks.Add(BuildStatBlock("АВТОПОДБОР", level > 0 ? FormatStat(progression.HandsAutoPickupRadiusMeters, "0.0") + " м" : "выкл", $"ур. {level} / 12"));
                blocks.Add(BuildStatBlock("РАДИУС ПОДБОРА", FormatStat(progression.PickupRadiusMeters, "0.0") + " м", "навыки и находки"));
                blocks.Add(BuildStatBlock("ЗОЛОТО НАХОДОК", $"+{level * 10} %", $"ур. {level} / 12"));
            }
            else
            {
                int powerLevel = progression.GetUpgradeLevel(FindUpgradeIndex(tool, UpgradeStat.Power));
                int radiusLevel = progression.GetUpgradeLevel(FindUpgradeIndex(tool, UpgradeStat.Radius));
                int speedLevel = progression.GetUpgradeLevel(FindUpgradeIndex(tool, UpgradeStat.Speed));
                float power = _session != null ? _session.GetToolPower(tool) : ToolCatalog.BasePower(tool);
                float radius = _session != null ? _session.GetToolRadius(tool) : ToolCatalog.BaseRadius(tool);
                blocks.Add(BuildStatBlock("СИЛА", FormatStat(power, "0.0#"), $"ур. {powerLevel} / 12"));
                blocks.Add(BuildStatBlock("РАДИУС", FormatStat(radius, "0.00") + " м", $"ур. {radiusLevel} / 12"));
                if (tool == ToolId.Dynamite)
                {
                    float cooldown = _session != null ? _session.GetDynamiteCooldownSeconds() : ToolCatalog.DynamiteBaseCooldownSeconds;
                    blocks.Add(BuildStatBlock("ПЕРЕЗАРЯДКА", FormatStat(cooldown, "0.0") + " с", $"ур. {speedLevel} / 12"));
                }
                else
                {
                    float cycle = _session != null ? _session.GetToolCycleSeconds(tool) : ToolCatalog.BaseCycleSeconds(tool);
                    blocks.Add(BuildStatBlock(tool == ToolId.Pick ? "СКОРОСТЬ УДАРА" : "СКОРОСТЬ", FormatStat(cycle, "0.00") + " с", $"ур. {speedLevel} / 12"));
                }
            }

            panel.Add(blocks);
            return panel;
        }

        private static string FormatStat(float value, string format)
        {
            return value.ToString(format, System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
        }

        private static VisualElement BuildStatBlock(string title, string value, string sub)
        {
            VisualElement block = Decor("tool-stat");
            block.Add(Lbl(title, "tool-stat-title"));
            block.Add(Lbl(value, "tool-stat-value"));
            block.Add(Lbl(sub, "tool-stat-sub"));
            return block;
        }

        // ------------------------------------------------------------------ K: Skills

        private VisualElement BuildSkillsScreen()
        {
            PlayerProgression progression = _session.Progression;
            VisualElement layer = El("overlay-layer");
            RegisterBackdropClose(layer, true);
            VisualElement window = El("window");
            window.AddToClassList("win-skills");
            window.Add(BuildHead("НАВЫКИ", "Каждый ранг стоит всё больше очков · сброс бесплатный в любой момент"));

            VisualElement columns = Decor("skill-cols");
            for (int b = 0; b < PlayerProgression.SkillBranchCount; b++)
            {
                int branchIndex = b;
                int branchPoints = progression.BranchPoints(b);
                int crownNeed = PlayerProgression.CrownRequirementForBranch(_session.Balance);
                bool crownReady = branchPoints >= crownNeed;
                VisualElement branch = Decor("branch");

                VisualElement head = Decor("branch-head");
                VisualElement branchIcon = Decor("branch-icon");
                branchIcon.AddToClassList(BranchIconClasses[b]);
                if (crownReady)
                {
                    branchIcon.AddToClassList("is-ready");
                }

                head.Add(branchIcon);
                head.Add(Lbl(PlayerProgression.BranchNames[b], "branch-name"));
                head.Add(Keycap(PlayerProgression.BranchKeys[b], true));
                VisualElement progress = Decor("branch-progress");
                progress.Add(Lbl($"{branchPoints} / {crownNeed} до венца", "branch-progress-main"));
                progress.Add(Lbl(crownReady ? "венец доступен" : "рангов в ветке", "branch-progress-sub"));
                head.Add(progress);
                branch.Add(head);

                int firstIndex = b * PlayerProgression.SkillsPerBranch;
                for (int n = 0; n < PlayerProgression.NodesPerBranch; n++)
                {
                    int skillIndex = firstIndex + n;
                    branch.Add(BuildSkillNode(skillIndex, b, progression, false));
                }

                branch.Add(BuildSkillNode(firstIndex + PlayerProgression.NodesPerBranch, b, progression, true));
                columns.Add(branch);
            }

            window.Add(columns);
            window.Add(BuildCrownStrip(progression));
            window.Add(BuildSkillDetail(progression));

            VisualElement foot = Decor("win-foot");
            VisualElement points = Decor(null);
            points.style.flexDirection = FlexDirection.Row;
            points.style.alignItems = Align.Center;
            points.Add(Lbl("Свободных очков: ", "points-text"));
            points.Add(Lbl(progression.FreePoints.ToString(), "points-value"));
            foot.Add(points);
            VisualElement resetWrap = Decor(null);
            Button resetButton = MakeButton("Сбросить навыки · бесплатно", "btn-sm", () =>
            {
                if (_session.Progression.TryResetSkills())
                {
                    Rebuild();
                }
            });
            resetButton.SetEnabled(progression.SpentPoints > 0);
            resetWrap.Add(resetButton);
            foot.Add(resetWrap);
            VisualElement hints = Decor("foot-hints");
            VisualElement hint = Decor("foot-hint");
            hint.Add(Keycap("ESC", true));
            hint.Add(Lbl("Назад", "foot-hint-text"));
            hints.Add(hint);
            foot.Add(hints);
            window.Add(foot);

            layer.Add(window);
            return layer;
        }

        private VisualElement BuildSkillNode(int skillIndex, int branchIndex, PlayerProgression progression, bool crown)
        {
            SkillNodeDef def = PlayerProgression.GetSkillDef(skillIndex);
            int rank = progression.GetSkillRank(skillIndex);
            bool crownAvailable = crown && progression.IsCrownAvailable(skillIndex);
            int crownNeed = PlayerProgression.CrownRequirementForBranch(_session.Balance);

            VisualElement node = El("node");
            if (crown)
            {
                node.AddToClassList("node--crown");
                node.EnableInClassList("is-available", crownAvailable);
                node.EnableInClassList("is-locked", rank == 0 && !crownAvailable);
            }
            else
            {
                node.EnableInClassList("is-locked", rank == 0);
            }

            node.EnableInClassList("is-selected", skillIndex == _selectedSkill);
            node.RegisterCallback<ClickEvent>(evt =>
            {
                _selectedSkill = skillIndex;
                Rebuild();
            });

            VisualElement icon = Decor("node-icon");
            if (crown)
            {
                icon.AddToClassList(rank > 0 || crownAvailable ? "node-icon--stack-gold" : "node-icon--stack-muted");
            }
            else
            {
                icon.AddToClassList(rank > 0 ? NodeGoldClasses[branchIndex] : NodeMutedClasses[branchIndex]);
            }

            node.Add(icon);

            VisualElement body = Decor("node-body");
            body.Add(Lbl(def.Name, "node-name"));
            if (crown)
            {
                string tag = rank > 0 ? "ВЕНЕЦ · ОТКРЫТ" : (crownAvailable ? $"ВЕНЕЦ · ДОСТУПЕН ЗА {PlayerProgression.CrownPointCost} ОЧКА" : $"ВЕНЕЦ · НУЖНО {crownNeed} РАНГА В ВЕТКЕ");
                body.Add(Lbl(tag, "node-crown-tag"));
            }

            body.Add(Lbl(def.ShortEffect, "node-effect"));
            node.Add(body);

            if (crown)
            {
                if (rank > 0)
                {
                    VisualElement pips = Decor("node-pips");
                    VisualElement pip = Decor("node-pip");
                    pip.AddToClassList("on");
                    pips.Add(pip);
                    node.Add(pips);
                }
                else if (crownAvailable)
                {
                    node.Add(Decor("node-pips"));
                }
                else
                {
                    node.Add(Decor("node-lock"));
                }
            }
            else
            {
                VisualElement pips = Decor("node-pips");
                for (int p = 0; p < def.MaxRank; p++)
                {
                    VisualElement pip = Decor("node-pip");
                    pip.EnableInClassList("on", p < rank);
                    pips.Add(pip);
                }

                node.Add(pips);
            }

            // Inline invest button right on the node: one click on "+" selects and invests a point.
            if (progression.CanInvestSkill(skillIndex, out _))
            {
                int nextCost = progression.GetNextSkillCost(skillIndex);
                Button addButton = MakeButton(nextCost > 1 ? "+" + nextCost : "+", "btn-primary", () =>
                {
                    _selectedSkill = skillIndex;
                    InvestSelectedSkill();
                });
                addButton.AddToClassList("node-add");
                addButton.tooltip = nextCost > 1 ? $"Вложить {nextCost} очка" : "Вложить 1 очко";
                addButton.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
                node.Add(addButton);
            }

            return node;
        }

        /// <summary>Three explained crown cards (feedback 16.12.2026: players did not understand what Q/F/R are).</summary>
        private VisualElement BuildCrownStrip(PlayerProgression progression)
        {
            VisualElement strip = Decor("crown-strip");
            int crownNeed = PlayerProgression.CrownRequirementForBranch(_session.Balance);
            for (int b = 0; b < PlayerProgression.SkillBranchCount; b++)
            {
                int branchIndex = b;
                int crownIndex = (b * PlayerProgression.SkillsPerBranch) + PlayerProgression.NodesPerBranch;
                SkillNodeDef def = PlayerProgression.GetSkillDef(crownIndex);
                bool learned = progression.IsCrownLearned(crownIndex);
                int branchPoints = progression.BranchPoints(b);
                bool available = progression.IsCrownAvailable(crownIndex);

                VisualElement card = El("crown-card");
                card.EnableInClassList("is-open", learned);
                card.EnableInClassList("is-ready", !learned && available);
                card.EnableInClassList("is-locked", !learned && !available);
                card.RegisterCallback<ClickEvent>(evt =>
                {
                    _selectedSkill = crownIndex;
                    Rebuild();
                });
                VisualElement head = Decor("crown-card-head");
                head.Add(Keycap(PlayerProgression.BranchKeys[b], true));
                head.Add(Lbl(def.Name, "crown-card-name"));
                string status = learned ? "ОТКРЫТ" : (available ? $"ДОСТУПЕН ЗА {PlayerProgression.CrownPointCost} ОЧКА" : $"НУЖНО {crownNeed} РАНГА В ВЕТКЕ ({Mathf.Min(branchPoints, crownNeed)}/{crownNeed})");
                head.Add(Lbl(status, "crown-card-status"));
                card.Add(head);
                card.Add(Lbl(def.ShortEffect, "crown-card-effect"));
                card.Add(Lbl(def.Description, "crown-card-desc"));
                strip.Add(card);
            }

            return strip;
        }

        private VisualElement BuildSkillDetail(PlayerProgression progression)
        {
            SkillNodeDef def = PlayerProgression.GetSkillDef(_selectedSkill);
            int rank = progression.GetSkillRank(_selectedSkill);
            int branchIndex = def.Branch;
            int branchPoints = progression.BranchPoints(branchIndex);
            int crownNeed = PlayerProgression.CrownRequirementForBranch(_session.Balance);
            bool canInvest = progression.CanInvestSkill(_selectedSkill, out string reason);

            VisualElement detail = Decor("skill-detail");
            VisualElement iconWrap = Decor("skill-detail-icon");
            VisualElement icon = Decor("skill-detail-icon-image");
            bool active = rank > 0 || canInvest;
            if (def.IsCrown)
            {
                icon.AddToClassList(active ? "node-icon--stack-gold" : "node-icon--stack-muted");
            }
            else
            {
                icon.AddToClassList(rank > 0 || canInvest ? NodeGoldClasses[branchIndex] : NodeMutedClasses[branchIndex]);
            }

            iconWrap.Add(icon);
            detail.Add(iconWrap);

            VisualElement main = Decor("skill-detail-main");
            VisualElement nameRow = Decor(null);
            nameRow.style.flexDirection = FlexDirection.Row;
            nameRow.style.alignItems = Align.Center;
            nameRow.Add(Lbl(def.Name, "skill-detail-name"));
            string rankLabel = def.IsCrown ? (rank > 0 ? "открыт" : "не открыт") : $"ранг {rank} / {def.MaxRank}";
            nameRow.Add(Lbl(rankLabel, "skill-detail-rank"));
            main.Add(nameRow);
            main.Add(Lbl(def.Description, "skill-detail-desc"));

            string nextText;
            bool warn = false;
            if (def.IsCrown)
            {
                if (rank > 0)
                {
                    nextText = "Активный навык открыт: " + def.ShortEffect + ".";
                }
                else if (branchPoints < crownNeed)
                {
                    nextText = $"Нужно {crownNeed} ранга в ветке «{PlayerProgression.BranchNames[branchIndex]}» (набрано {branchPoints} / {crownNeed}).";
                    warn = true;
                }
                else
                {
                    nextText = $"Условие выполнено — венец можно открыть за {PlayerProgression.CrownPointCost} очка.";
                }
            }
            else if (rank >= def.MaxRank)
            {
                nextText = "Максимальный ранг.";
            }
            else
            {
                nextText = "Следующий ранг: " + def.NextRank + ".";
            }

            Label nextLabel = Lbl(nextText, "skill-detail-next");
            nextLabel.EnableInClassList("is-warn", warn || (!canInvest && reason == "Нет свободных очков"));
            main.Add(nextLabel);
            detail.Add(main);

            VisualElement side = Decor("skill-detail-side");
            int nextSkillCost = progression.GetNextSkillCost(_selectedSkill);
            string costText = def.IsCrown && rank > 0
                ? $"Занято {PlayerProgression.CrownPointCost} очка"
                : (nextSkillCost <= 0 ? "Максимум" : $"Стоимость: {nextSkillCost} " + (nextSkillCost == 1 ? "очко" : "очка"));
            side.Add(Lbl(costText, "skill-cost"));
            string buttonText;
            if (def.IsCrown && rank > 0)
            {
                buttonText = "Открыт";
            }
            else if (!def.IsCrown && rank >= def.MaxRank)
            {
                buttonText = "Максимальный ранг";
            }
            else if (!canInvest)
            {
                buttonText = def.IsCrown && branchPoints < crownNeed ? $"Нужно {crownNeed} ранга в ветке" : (reason ?? "Недоступно");
            }
            else
            {
                buttonText = nextSkillCost > 1 ? $"Вложить {nextSkillCost} очка" : "Вложить 1 очко";
            }

            Button investButton = MakeButton(buttonText, canInvest ? "btn-primary" : null, InvestSelectedSkill);
            investButton.SetEnabled(canInvest);
            side.Add(investButton);
            detail.Add(side);
            return detail;
        }

        // ------------------------------------------------------------------ B: Build

        private VisualElement BuildBuildScreen()
        {
            bool installed = _session.IsSluiceInstalled;
            bool unlocked = _session.IsSluiceUnlocked;
            VisualElement layer = El("overlay-layer");
            VisualElement window = El("window");
            window.AddToClassList("win-build");
            window.Add(BuildHead("СТРОИТЕЛЬСТВО", "Выберите оборудование, затем наведитесь на площадку у воды"));

            VisualElement list = Decor("build-list");

            // Row 0: sluice (locked until goal 2 "Промыть по-настоящему" is completed, GDD 11.2-11.3).
            VisualElement sluiceRow = El("build-row");
            sluiceRow.EnableInClassList("is-active", unlocked && !installed && _selectedBuildRow == 0);
            if (!unlocked)
            {
                sluiceRow.AddToClassList("is-locked");
            }

            sluiceRow.RegisterCallback<ClickEvent>(evt =>
            {
                if (_selectedBuildRow != 0)
                {
                    _selectedBuildRow = 0;
                    Rebuild();
                }
            });
            VisualElement sluiceIcon = Decor("build-icon");
            VisualElement sluiceImage = Decor("build-icon-image");
            sluiceImage.AddToClassList(!unlocked ? "build-icon--muted-mine" : (installed ? "build-icon--cream-mine" : "build-icon--gold-mine"));
            sluiceIcon.Add(sluiceImage);
            sluiceRow.Add(sluiceIcon);
            VisualElement sluiceBody = Decor("build-body");
            sluiceBody.Add(Lbl("Желоб", "build-name"));
            sluiceBody.Add(Lbl("5 загрузок · 12 с на загрузку · до 22–27 г за цикл · ставится на площадку у воды", "build-desc"));
            sluiceRow.Add(sluiceBody);
            VisualElement sluiceSide = Decor("build-side");
            if (!unlocked)
            {
                Label lockedChip = Lbl("Откроется после цели 2", "chip");
                lockedChip.AddToClassList("chip--locked");
                sluiceSide.Add(lockedChip);
            }
            else
            {
                // One status only: the chip shows the state; the "Установить" button is shown only while the sluice is not placed
                // (feedback 16.12.2026: the installed state used to duplicate "Установлен" in both the chip and a disabled button).
                Label statusChip = Lbl(installed ? "Установлен" : "Не установлен", "chip");
                statusChip.AddToClassList(installed ? "chip--installed" : "chip--free");
                sluiceSide.Add(statusChip);
                if (!installed)
                {
                    Button installButton = MakeButton("Установить", "btn-primary", TryInstallSluiceFromMenu);
                    sluiceSide.Add(installButton);
                }
            }

            sluiceRow.Add(sluiceSide);
            list.Add(sluiceRow);

            // Row 1: rocking pan (act 2).
            list.Add(BuildLockedBuildRow(1, "Качающийся лоток", "4 порции · качается сам · 18 с/порцию · 3–4 г за порцию", "Откроется в Акте 2", "build-icon--muted-bucket"));
            // Row 2: wash gate (act 3).
            list.Add(BuildLockedBuildRow(2, "Промывочный шлюз", "8 загрузок · 8 с/загрузку · 4–6 г за загрузку", "Откроется в Акте 3", "build-icon--muted-stack"));

            window.Add(list);
            const string buildFootNote = "На каждый тип оборудования — один экземпляр · перенос и удаление бесплатны";
            if (!unlocked)
            {
                window.Add(BuildFoot("Желоб откроется после цели «Промыть по-настоящему»", new[] { "ESC", "Закрыть" }));
            }
            else if (installed)
            {
                window.Add(BuildFoot(buildFootNote, new[] { "ESC", "Закрыть" }));
            }
            else
            {
                window.Add(BuildFoot(buildFootNote, new[] { "ENTER", "Установить" }, new[] { "ESC", "Закрыть" }));
            }

            layer.Add(window);
            return layer;
        }

        private VisualElement BuildLockedBuildRow(int rowIndex, string name, string description, string lockedText, string iconClass)
        {
            VisualElement row = El("build-row");
            row.AddToClassList("is-locked");
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (_selectedBuildRow != rowIndex)
                {
                    _selectedBuildRow = rowIndex;
                    Rebuild();
                }
            });
            VisualElement icon = Decor("build-icon");
            VisualElement iconImage = Decor("build-icon-image");
            iconImage.AddToClassList(iconClass);
            icon.Add(iconImage);
            row.Add(icon);
            VisualElement body = Decor("build-body");
            body.Add(Lbl(name, "build-name"));
            body.Add(Lbl(description, "build-desc"));
            row.Add(body);
            VisualElement side = Decor("build-side");
            Label lockedChip = Lbl(lockedText, "chip");
            lockedChip.AddToClassList("chip--locked");
            side.Add(lockedChip);
            row.Add(side);
            return row;
        }

        // ------------------------------------------------------------------ Main / Esc pause menu (v2.29)

        /// <summary>
        /// Unified main menu (startup, Esc pause and N network): the live game world stays visible behind the
        /// translucent layer, the left column holds the title and game actions, the right column has the three
        /// tabs «Музыка», «Управление» and «Сеть».
        /// </summary>
        private VisualElement BuildMainMenuScreen()
        {
            bool startup = IsStartupMainMenu;
            VisualElement layer = El("overlay-layer");
            layer.name = "main-menu-layer";
            layer.AddToClassList("main-menu-layer");

            VisualElement root = Decor("main-menu-root");
            root.name = "main-menu-root";
            root.Add(BuildMainMenuBrand(startup));
            root.Add(BuildMainMenuSide(startup));
            layer.Add(root);
            return layer;
        }

        private VisualElement BuildMainMenuBrand(bool startup)
        {
            VisualElement brand = El("main-menu-brand");
            brand.Add(Lbl("GOLDTON · СЕРДЦЕ ГОРЫ", "main-menu-eyebrow"));
            brand.Add(Lbl("СЕРДЦЕ ГОРЫ", "main-menu-title"));

            VisualElement actions = Decor("main-menu-actions");
            int controlCount = GetMenuControlCount();

            if (startup)
            {
                Button play = MakeButton(_session.HasExistingSave ? "Продолжить" : "Играть", "btn-primary btn-xl", PlayFromMainMenu);
                play.name = "main-menu-play-button";
                play.AddToClassList("main-menu-btn");
                play.EnableInClassList("btn-focus", _selectedMenuRow == controlCount && !_confirmReset);
                actions.Add(play);

                Button almanac = MakeButton("Справочник", "btn-lg", OpenAlmanacFromMenu);
                almanac.name = "main-menu-almanac-button";
                almanac.AddToClassList("main-menu-btn");
                almanac.EnableInClassList("btn-focus", _selectedMenuRow == controlCount + 1 && !_confirmReset);
                actions.Add(almanac);

                Button restart = MakeButton("Начать заново", "btn-lg", () =>
                {
                    _confirmReset = true;
                    _confirmChoice = 0;
                    Rebuild();
                });
                restart.name = "main-menu-restart-button";
                restart.AddToClassList("main-menu-btn");
                restart.EnableInClassList("btn-focus", _selectedMenuRow == controlCount + 2 && !_confirmReset);
                actions.Add(restart);

                Button exit = MakeButton("Выйти в Windows", "btn-lg", ExitGame);
                exit.name = "main-menu-exit-button";
                exit.AddToClassList("main-menu-btn");
                exit.EnableInClassList("btn-focus", _selectedMenuRow == controlCount + 3 && !_confirmReset);
                actions.Add(exit);
            }
            else
            {
                Button resume = MakeButton("Продолжить", "btn-primary btn-xl", CloseScreen);
                resume.name = "main-menu-play-button";
                resume.AddToClassList("main-menu-btn");
                resume.EnableInClassList("btn-focus", _selectedMenuRow == controlCount && !_confirmReset);
                actions.Add(resume);

                Button almanac = MakeButton("Справочник", "btn-lg", OpenAlmanacFromMenu);
                almanac.name = "main-menu-almanac-button";
                almanac.AddToClassList("main-menu-btn");
                almanac.EnableInClassList("btn-focus", _selectedMenuRow == controlCount + 1 && !_confirmReset);
                actions.Add(almanac);

                Button returnButton = MakeButton("Вернуться на старт", "btn-lg", ReturnToStart);
                returnButton.name = "pause-return-start-button";
                returnButton.AddToClassList("main-menu-btn");
                returnButton.EnableInClassList("btn-focus", _selectedMenuRow == controlCount + 2 && !_confirmReset);
                actions.Add(returnButton);

                Button restart = MakeButton("Начать заново", "btn-danger btn-lg", () =>
                {
                    _confirmReset = true;
                    _confirmChoice = 0;
                    Rebuild();
                });
                restart.name = "pause-restart-button";
                restart.AddToClassList("main-menu-btn");
                restart.EnableInClassList("btn-focus", _selectedMenuRow == controlCount + 3 && !_confirmReset);
                actions.Add(restart);

                Button exit = MakeButton("Выйти в Windows", "btn-lg", ExitGame);
                exit.name = "main-menu-exit-button";
                exit.AddToClassList("main-menu-btn");
                exit.EnableInClassList("btn-focus", _selectedMenuRow == controlCount + 4 && !_confirmReset);
                actions.Add(exit);
            }

            brand.Add(actions);

            if (_confirmReset)
            {
                VisualElement confirm = El("confirm");
                confirm.AddToClassList("main-menu-confirm");
                VisualElement textCol = Decor("confirm-text");
                textCol.Add(Lbl("Начать заново?", "confirm-line"));
                textCol.Add(Lbl("Весь прогресс будет потерян: золото, улучшения, навыки и открытая гора.", "confirm-line"));
                confirm.Add(textCol);
                Button cancelButton = MakeButton("Отмена", "btn-ghost btn-sm", () =>
                {
                    _confirmReset = false;
                    Rebuild();
                });
                cancelButton.EnableInClassList("btn-focus", _confirmChoice == 0);
                confirm.Add(cancelButton);
                Button confirmButton = MakeButton("Да, начать заново", "btn-solid-danger btn-sm", RestartGame);
                confirmButton.EnableInClassList("btn-focus", _confirmChoice == 1);
                confirm.Add(confirmButton);
                brand.Add(confirm);
            }

            brand.Add(Lbl("Сердце горы · " + MenuVersion, "main-menu-version"));
            return brand;
        }

        private VisualElement BuildMainMenuSide(bool startup)
        {
            VisualElement side = El("main-menu-side");
            VisualElement head = Decor("main-menu-side-head");
            head.Add(Lbl("МЕНЮ", "main-menu-kicker"));
            head.Add(Lbl("Музыка, управление и совместная игра", "main-menu-side-title"));
            side.Add(head);

            VisualElement tabs = Decor("tabs");
            tabs.AddToClassList("main-menu-tabs");
            for (int i = 0; i < MenuTabCount; i++)
            {
                int tab = i;
                Button tabButton = MakeButton(MenuTabNames[i], null, () => SwitchMenuTab(tab));
                tabButton.name = "menu-tab-" + i;
                tabButton.AddToClassList("tab");
                tabButton.EnableInClassList("is-active", _menuTab == i);
                tabs.Add(tabButton);
            }

            side.Add(tabs);

            VisualElement content = Decor("main-menu-tab-content");
            switch (_menuTab)
            {
                case 0:
                    BuildMusicTabContent(content);
                    break;
                case 1:
                    BuildControlsTabContent(content);
                    break;
                default:
                    content.Add(BuildNetworkTabContent(_session.Network));
                    break;
            }

            side.Add(content);
            return side;
        }

        private void BuildMusicTabContent(VisualElement content)
        {
            content.Add(Lbl("ЗВУК", "menu-section-title first"));
            content.Add(Lbl("Общая громкость, музыка и эффекты. Изменения слышны сразу и сохраняются между запусками.", "main-menu-tab-desc"));
            content.Add(BuildSliderRow(0, "Общая громкость", _overallVolume, value =>
            {
                _overallVolume = value;
                ApplyAudioSettings();
            }));
            content.Add(BuildSliderRow(1, "Музыка", _musicVolume, value =>
            {
                _musicVolume = value;
                ApplyAudioSettings();
            }));
            content.Add(BuildSliderRow(2, "Эффекты", _sfxVolume, value =>
            {
                _sfxVolume = value;
                ApplyAudioSettings();
            }));
        }

        /// <summary>v2.30: «Справочник» is now a dedicated button in the main / pause menu. Closing the almanac returns
        /// to the menu it was opened from instead of dropping straight into the world.</summary>
        private void OpenAlmanacFromMenu()
        {
            if (_session == null || CurrentScreen == MenuScreen.Almanac)
            {
                return;
            }

            _almanacReturnScreen = CurrentScreen;
            OpenScreen(MenuScreen.Almanac);
        }

        private void BuildControlsTabContent(VisualElement content)
        {
            content.Add(Lbl("УПРАВЛЕНИЕ", "menu-section-title first"));
            content.Add(Lbl("Чувствительность мыши и основные клавиши. Подробности по инструментам — в «Справочнике» (кнопка в меню).", "main-menu-tab-desc"));
            content.Add(BuildSliderRow(0, "Чувствительность мыши", _sensitivity, value =>
            {
                _sensitivity = value;
                ApplySensitivity();
            }));
            content.Add(BuildToggleRow(1, "Инвертировать Y", _invertY, () =>
            {
                _invertY = !_invertY;
                ApplySensitivity();
                Rebuild();
            }));
            content.Add(BuildToggleRow(2, "Полноэкранный режим", _fullscreen, () =>
            {
                _fullscreen = !_fullscreen;
                Screen.fullScreen = _fullscreen;
                SaveSetting(PrefFullscreen, _fullscreen ? 1 : 0);
                Rebuild();
            }));

            content.Add(Lbl("КЛАВИШИ И МЫШЬ", "menu-section-title"));
            VisualElement grid = Decor("controls-grid");
            AddControlHint(grid, "WASD", "идти · у лестницы W/S — вверх и вниз");
            AddControlHint(grid, "Мышь", "осмотреться");
            AddControlHint(grid, "ЛКМ", "удар инструментом · подобрать руду и находки");
            AddControlHint(grid, "ПКМ", "замах кирки: держать до кольца и отпустить");
            AddControlHint(grid, "1–6 · колесо", "выбрать инструмент");
            AddControlHint(grid, "Пробел", "прыжок");
            AddControlHint(grid, "Ctrl / C", "присесть");
            AddControlHint(grid, "E", "дробилка · торговец · стилист");
            AddControlHint(grid, "G · L", "поставить факел · лестницу");
            AddControlHint(grid, "Q · F · R", "активные венцы");
            AddControlHint(grid, "K · J", "навыки · задания");
            AddControlHint(grid, "Enter", "чат в кооперативе");
            AddControlHint(grid, "Esc", "меню и пауза");
            content.Add(grid);
        }

        private static void AddControlHint(VisualElement parent, string key, string text)
        {
            VisualElement row = Decor("controls-row");
            row.Add(Lbl(key, "controls-key"));
            row.Add(Lbl(text, "controls-text"));
            parent.Add(row);
        }

        private VisualElement BuildSliderRow(int rowIndex, string label, float value01, Action<float> onChanged)
        {
            VisualElement row = El("menu-row");
            row.EnableInClassList("is-focus", _selectedMenuRow == rowIndex && !_confirmReset);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (_selectedMenuRow != rowIndex)
                {
                    _selectedMenuRow = rowIndex;
                    Rebuild();
                }
            });
            row.Add(Lbl(label, "menu-label"));

            VisualElement slider = El("slider");
            VisualElement track = Decor("slider-track");
            VisualElement fill = Decor("slider-fill");
            fill.style.width = Length.Percent(value01 * 100f);
            track.Add(fill);
            slider.Add(track);
            VisualElement knob = Decor("slider-knob");
            knob.style.left = Length.Percent(value01 * 100f);
            slider.Add(knob);
            Label valueLabel = Lbl(Mathf.RoundToInt(value01 * 100f).ToString(), "menu-value");
            row.Add(slider);
            row.Add(valueLabel);

            bool dragging = false;
            Action<float> applyFromLocalX = x =>
            {
                float width = slider.resolvedStyle.width;
                if (width <= 1f)
                {
                    return;
                }

                float next = Mathf.Clamp01(Mathf.Round((x / width) * 20f) / 20f);
                fill.style.width = Length.Percent(next * 100f);
                knob.style.left = Length.Percent(next * 100f);
                valueLabel.text = Mathf.RoundToInt(next * 100f).ToString();
                onChanged(next);
            };

            slider.RegisterCallback<PointerDownEvent>(evt =>
            {
                dragging = true;
                _selectedMenuRow = rowIndex;
                slider.CapturePointer(evt.pointerId);
                applyFromLocalX(evt.localPosition.x);
                evt.StopPropagation();
            });
            slider.RegisterCallback<PointerMoveEvent>(evt =>
            {
                if (dragging)
                {
                    applyFromLocalX(evt.localPosition.x);
                }
            });
            slider.RegisterCallback<PointerUpEvent>(evt =>
            {
                if (dragging)
                {
                    dragging = false;
                    slider.ReleasePointer(evt.pointerId);
                }
            });

            return row;
        }

        private VisualElement BuildToggleRow(int rowIndex, string label, bool value, Action onClick)
        {
            VisualElement row = El("menu-row");
            row.EnableInClassList("is-focus", _selectedMenuRow == rowIndex && !_confirmReset);
            row.RegisterCallback<ClickEvent>(evt =>
            {
                if (_selectedMenuRow != rowIndex)
                {
                    _selectedMenuRow = rowIndex;
                }

                onClick?.Invoke();
            });
            Label text = Lbl(label, "menu-label");
            text.style.width = 0;
            text.style.flexGrow = 1;
            row.Add(text);
            VisualElement toggle = El("toggle");
            toggle.EnableInClassList("on", value);
            toggle.Add(Decor("toggle-dot"));
            toggle.RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                _selectedMenuRow = rowIndex;
                onClick?.Invoke();
            });
            row.Add(toggle);
            return row;
        }

        // ------------------------------------------------------------------ Final screen

        private VisualElement BuildFinalScreen()
        {
            PlayerProgression progression = _session.Progression;
            VisualElement layer = Decor("final-layer");
            VisualElement inner = Decor("final-inner");
            inner.Add(Lbl("ФИНАЛ · ТРИ ФУРЫ УШЛИ", "final-eyebrow"));
            inner.Add(Lbl("Золото ушло. Вода пришла.", "final-title"));
            inner.Add(Lbl($"Отгружено {HudFormatting.FormatGoldKg(_session.ShippedGoldDg)} · фур: {_session.FullTrucks} из {GoalSystem.FinaleTrucks}", "final-sub"));

            VisualElement epilogue = Decor("final-epilogue");
            epilogue.Add(Lbl("СЛОВО БОГА", "final-epilogue-title"));
            epilogue.Add(Lbl(FinaleEpilogueText, "final-epilogue-text"));
            inner.Add(epilogue);

            VisualElement stats = Decor("final-stats");
            int collectedNuggets = 0;
            for (int i = 0; i < _session.Nuggets.Length; i++)
            {
                if (_session.Nuggets[i] != null && _session.Nuggets[i].IsCollected)
                {
                    collectedNuggets++;
                }
            }

            int upgradeLevels = 0;
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                upgradeLevels += progression.GetUpgradeLevel(i);
            }

            int level = progression.Level;
            string title = LevelTitles[Mathf.Clamp(level - 1, 0, LevelTitles.Length - 1)];
            int elapsedSeconds = Mathf.Max(0, Mathf.RoundToInt(_session.PlayTimeSeconds));
            string timeText = $"{elapsedSeconds / 60:00}:{elapsedSeconds % 60:00}";

            AddStat(stats, timeText, "Время в игре", false);
            AddStat(stats, HudFormatting.FormatGoldKg(_session.TotalGoldDg), "Добыто золота", true);
            AddStat(stats, HudFormatting.FormatGoldKg(_session.ShippedGoldDg), "Отгружено фурами", true);
            AddStat(stats, HudFormatting.FormatMeters(_session.DeepestDepthMeters) + " м", "Рекорд глубины", false);
            AddStat(stats, HudFormatting.FormatMoney(_session.Coins), "Денег в кошельке", false);
            AddStat(stats, collectedNuggets.ToString(), "Самородков собрано", false);
            AddStat(stats, _session.CrystalsFound.ToString(), "Кристаллов добыто", false);
            AddStat(stats, $"{_session.CountArtifactsFound()} из {MountainLayout.ArtifactCount}", "Находок найдено", false);
            AddStat(stats, $"{upgradeLevels} из {PlayerProgression.TotalUpgradePurchases}", "Уровней улучшений", false);
            AddStat(stats, progression.SpentPoints.ToString(), "Очков навыков вложено", false);
            AddStat(stats, $"{_session.Goals.CompletedCount} / {GoalSystem.GoalCount}", "Целей выполнено", false);
            inner.Add(stats);

            VisualElement actions = Decor("final-actions");
            string[] labels = { "Играть ещё", "Начать заново", "Выйти" };
            string[] variants = { "btn-primary btn-xl", "btn-lg", "btn-lg" };
            for (int i = 0; i < FinalButtonCount; i++)
            {
                int index = i;
                Button button = MakeButton(labels[i], variants[i], () => ActivateFinalButton(index));
                button.EnableInClassList("btn-focus", !_finalConfirm && _finalSelection == i);
                actions.Add(button);
            }

            inner.Add(actions);

            if (_finalConfirm)
            {
                VisualElement confirm = El("confirm final-confirm");
                VisualElement confirmText = Decor("confirm-text");
                confirmText.Add(Lbl("Начать заново?", "confirm-line"));
                confirmText.Add(Lbl("Весь прогресс и сохранение будут удалены.", "confirm-line"));
                confirm.Add(confirmText);
                Button cancelButton = MakeButton("Отмена", "btn-ghost btn-sm", () =>
                {
                    _finalConfirm = false;
                    Rebuild();
                });
                cancelButton.EnableInClassList("btn-focus", _finalConfirmChoice == 0);
                confirm.Add(cancelButton);
                Button confirmButton = MakeButton("Да, начать заново", "btn-solid-danger btn-sm", RestartGame);
                confirmButton.EnableInClassList("btn-focus", _finalConfirmChoice == 1);
                confirm.Add(confirmButton);
                inner.Add(confirm);
            }

            inner.Add(Lbl("«Играть ещё» — Бог восстановит гору ещё раз, и можно копать дальше без целей: ищи все находки, кристаллы и улучшения.", "final-note"));
            layer.Add(inner);
            return layer;
        }

        // ------------------------------------------------------------------ J: Quests journal

        private VisualElement BuildQuestsScreen()
        {
            GoalSystem goals = _session.Goals;
            VisualElement layer = El("overlay-layer");
            RegisterBackdropClose(layer, true);
            VisualElement window = El("window");
            window.AddToClassList("win-quests");
            window.Add(BuildHead("ЗАДАНИЯ", "Все цели по порядку: выполненные, текущая и закрытые", BuildCoinsChip(_session.Coins)));

            ScrollView scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("quest-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            VisualElement list = Decor("quest-list");
            GoalView current = goals.GetCurrentGoal();
            for (int i = 0; i < GoalSystem.GoalCount; i++)
            {
                bool done = goals.IsCompleted(i);
                bool active = !done && i == goals.ActiveIndex;
                bool locked = !done && !active;

                VisualElement row = El("quest-row");
                row.EnableInClassList("is-done", done);
                row.EnableInClassList("is-active", active);
                row.EnableInClassList("is-locked", locked);

                VisualElement badge = Decor("quest-badge");
                badge.Add(Lbl(done ? "✓" : (i + 1).ToString(), "quest-badge-text"));
                row.Add(badge);

                VisualElement body = Decor("quest-body");
                body.Add(Lbl($"{i + 1}. {GoalSystem.GetTitle(i)}", "quest-title"));
                if (locked)
                {
                    body.Add(Lbl("Закрыто · " + GoalSystem.GetDescription(i), "quest-desc"));
                }
                else
                {
                    body.Add(Lbl(GoalSystem.GetDescription(i), "quest-desc"));
                }

                if (active)
                {
                    VisualElement progress = Decor("quest-progress");
                    VisualElement track = Decor("quest-track");
                    VisualElement fill = Decor("quest-fill");
                    fill.style.width = Length.Percent(Mathf.Clamp01(current.Progress) * 100f);
                    track.Add(fill);
                    progress.Add(track);
                    if (!string.Equals(current.ProgressText, GoalSystem.GetDescription(i)))
                    {
                        progress.Add(Lbl(current.ProgressText, "quest-progress-text"));
                    }

                    body.Add(progress);
                }

                row.Add(body);

                string status = done ? "ВЫПОЛНЕНО" : (active ? "СЕЙЧАС" : "ЗАКРЫТО");
                Label statusLabel = Lbl(status, "quest-status");
                row.Add(statusLabel);
                list.Add(row);
            }

            scroll.Add(list);
            window.Add(scroll);
            window.Add(BuildFoot("Цели открываются по очереди · J / ESC — закрыть", new[] { "J", "Закрыть" }, new[] { "ESC", "Назад" }));
            layer.Add(window);
            return layer;
        }

        // ------------------------------------------------------------------ H: Almanac (справочник)

        private static readonly string[] AlmanacTabNames = { "Инструменты", "Венцы", "Снаряжение", "Породы", "Памятка" };

        private VisualElement BuildAlmanacScreen()
        {
            VisualElement layer = El("overlay-layer");
            RegisterBackdropClose(layer, true);
            VisualElement window = El("window");
            window.AddToClassList("win-almanac");
            window.Add(BuildHead("СПРАВОЧНИК", "Инструменты, венцы, снаряжение и породы — всё в одном месте", BuildCoinsChip(_session.Coins)));

            VisualElement tabs = Decor("tabs");
            for (int i = 0; i < AlmanacTabNames.Length; i++)
            {
                int tab = i;
                Button tabButton = MakeButton(AlmanacTabNames[i], null, () =>
                {
                    _almanacTab = tab;
                    Rebuild();
                });
                tabButton.AddToClassList("tab");
                tabButton.EnableInClassList("is-active", tab == _almanacTab);
                tabs.Add(tabButton);
            }

            window.Add(tabs);

            ScrollView scroll = new ScrollView(ScrollViewMode.Vertical);
            scroll.AddToClassList("almanac-scroll");
            scroll.horizontalScrollerVisibility = ScrollerVisibility.Hidden;
            VisualElement content = Decor("almanac-content");
            content.style.width = 1254f;
            switch (_almanacTab)
            {
                case 0:
                    BuildAlmanacTools(content);
                    break;
                case 1:
                    BuildAlmanacCrowns(content);
                    break;
                case 2:
                    BuildAlmanacGear(content);
                    break;
                case 3:
                    BuildAlmanacRocks(content);
                    break;
                default:
                    BuildAlmanacMemo(content);
                    break;
            }

            scroll.Add(content);
            window.Add(scroll);
            window.Add(BuildFoot("A/D — раздел · H / ESC — закрыть · справочник доступен с самого начала", new[] { "A", "D", "Разделы" }, new[] { "H", "Закрыть" }));
            layer.Add(window);
            return layer;
        }

        private static VisualElement AlmanacCard(VisualElement parent, string iconClass, string title, string subtitle, string text, bool wide = false)
        {
            VisualElement card = Decor("almanac-card");
            card.EnableInClassList("is-wide", wide);
            VisualElement iconWrap = Decor("card-icon");
            VisualElement iconImage = Decor("card-icon-image");
            iconImage.AddToClassList(iconClass);
            iconWrap.Add(iconImage);
            card.Add(iconWrap);
            VisualElement body = Decor("almanac-body");
            body.Add(Lbl(title, "almanac-title"));
            if (!string.IsNullOrEmpty(subtitle))
            {
                body.Add(Lbl(subtitle, "almanac-sub"));
            }

            body.Add(Lbl(text, "almanac-text"));
            card.Add(body);
            parent.Add(card);
            return card;
        }

        private void BuildAlmanacTools(VisualElement content)
        {
            ToolId[] order = { ToolId.Hands, ToolId.Pick, ToolId.Jackhammer, ToolId.Dynamite, ToolId.Drill, ToolId.Cutter };
            for (int i = 0; i < order.Length; i++)
            {
                ToolId tool = order[i];
                UpgradeDef def = PlayerProgression.GetUpgradeDef(ToolCatalog.UpgradeCardIndex(tool));
                UpgradeDef handsDef = PlayerProgression.GetUpgradeDef(PlayerProgression.HandsUpgradeIndex);
                string iconClass = tool == ToolId.Hands ? handsDef.IconClass : def.IconClass;
                string name = tool == ToolId.Hands ? "Ловкие руки" : ToolCatalog.ShortName(tool);
                AlmanacCard(content, iconClass, name, ToolCatalog.RoleText(tool), ToolAlmanacText(tool));
            }
        }

        private static string ToolAlmanacText(ToolId tool)
        {
            switch (tool)
            {
                case ToolId.Hands:
                    return "Подбирают самородки и жетоны (держите ЛКМ). По камню бьют слабо: почву и песчаник берут, плотную породу — нет. Карточка «Ловкие руки» включает автоподбор самородков и находок в радиусе 2,2 м (+0,4 м за уровень) и повышает золото из самородков и кристаллов на 10 % за уровень.";
                case ToolId.Pick:
                    return "Главный универсальный инструмент. ЛКМ — удар. ПКМ — замах: держите до полного кольца (1,2 с) и отпустите — тяжёлый удар (радиус ×1,55, сила ×1,45). После тяжёлого удара перезарядка 3 с; её сокращают карточка «Кирка · Скорость» (−0,25 с за уровень) и навык «Крепкий замах» (−0,1 с за ранг). Отдельные карточки: «Кирка · Сила» (+10 % силы за уровень), «Кирка · Радиус» (+6 % радиуса за уровень), «Кирка · Скорость» (+6 % скорости удара и −0,25 с к перезарядке ПКМ). Глубокий гранит и базальт слабой кирке не по силам.";
                case ToolId.Jackhammer:
                    return "Твёрдая порода: сланец, гранит, базальт (×1,85–2,0). Быстро долбит глубокие пласты, где кирке не хватает силы. Отдельные карточки: «Отбойник · Сила» (+7 % силы за уровень), «Отбойник · Радиус» (+5 % радиуса за уровень), «Отбойник · Скорость» (+7 % скорости за уровень).";
                case ToolId.Dynamite:
                    return "Самый дорогой путь прокачки. Заряды покупаются в лавке торговца поштучно: 300 монет за первый, каждый следующий дороже на 150 монет, и тратятся по одному при закладке по ЛКМ. Заряд ложится на поверхность, фитиль 1,8 с — отходите! Взрыв выносит большой объём породы. Отдельные карточки: «Динамит · Сила» (+6 % мощности за уровень), «Динамит · Радиус» (+8 % радиуса за уровень), «Динамит · Перезарядка» (−6 % перезарядки за уровень; база 10 с).";
                case ToolId.Drill:
                    return "Жилы и кристаллы: ×2,05 по золотым жилам и ×2,4 по кристаллам. Точно и быстро берёт то, что кирке даётся тяжело. Отдельные карточки: «Бур · Сила» (+5 % силы за уровень), «Бур · Радиус» (+5 % радиуса за уровень), «Бур · Скорость» (+7 % скорости бурения за уровень).";
                case ToolId.Cutter:
                    return "Самое твёрдое: гранит, базальт и Сердце горы (×2,5). Только им или динамитом вскрывается Сердце. Отдельные карточки: «Резак · Сила» (+6 % силы за уровень), «Резак · Радиус» (+6 % радиуса за уровень), «Резак · Скорость» (+8 % скорости резания за уровень).";
                default:
                    return string.Empty;
            }
        }

        private void BuildAlmanacCrowns(VisualElement content)
        {
            content.Add(Lbl("Венец — активный навык ветки. Чтобы открыть венец, наберите 4 ранга в его ветке и вложите 2 очка в сам венец. Нажмите клавишу в игре, чтобы активировать. Цена рангов растёт: 1, 1, 2, 2, 3 очка. Навык «Выдержка» (+8 % за ранг) продлевает действие всех венцов. Всего за уровни даётся 114 очков — ровно столько стоит всё дерево навыков (12 пассивных по 9 очков и 3 венца по 2), поэтому свободных очков не остаётся.", "almanac-p"));
            int[] crowns = { 4, 9, 14 };
            for (int i = 0; i < crowns.Length; i++)
            {
                SkillNodeDef def = PlayerProgression.GetSkillDef(crowns[i]);
                string key = PlayerProgression.BranchKeys[def.Branch];
                AlmanacCard(content, "card-icon--stack", $"{key} · {def.Name}", def.ShortEffect,
                    "Ветка «" + PlayerProgression.BranchNames[def.Branch] + "». " + def.Description + " Нажмите " + key + " в игре: внизу экрана появится таймер действия, а после — время перезарядки.", true);
            }

            content.Add(Lbl("ПАССИВНЫЕ ВЕТКИ", "almanac-section"));
            for (int b = 0; b < PlayerProgression.SkillBranchCount; b++)
            {
                int first = b * PlayerProgression.SkillsPerBranch;
                string text = string.Empty;
                for (int n = 0; n < PlayerProgression.NodesPerBranch; n++)
                {
                    SkillNodeDef node = PlayerProgression.GetSkillDef(first + n);
                    text += (n > 0 ? "\n" : string.Empty) + "• " + node.Name + " — " + node.ShortEffect + ".";
                }

                AlmanacCard(content, "branch-icon--gold", PlayerProgression.BranchNames[b] + " · " + PlayerProgression.BranchKeys[b], "4 пассивных навыка по 5 рангов", text);
            }
        }

        private void BuildAlmanacGear(VisualElement content)
        {
            string[] ids = { "lamp", "boots", "crusher", "jump", "run", "backpack", "luck", "sense" };
            string[] texts =
            {
                "Шире чутьё к жилам и кристаллам: +10 % радиуса за уровень. Жилы, кристаллы и Сердце дают +6 % золота за уровень. 12 уровней: +120 % радиуса и +72 % золота.",
                "Ходьба быстрее: +6 % скорости за уровень. Тяжёлые инструменты легче: −15 % к замедлению за уровень (до −75 % на 5 уровне, дальше — только скорость). 12 уровней: +72 % скорости.",
                "Скорость переработки руды в дробилке: +25 % за уровень (до ×4,0 на 12 уровне). Чем больше руды в корзине, тем дольше идёт переработка.",
                "+8 % к высоте прыжка за уровень (база 0,75 м → 1,47 м на 12 уровне). Легче запрыгивать на уступы и выбираться из ям.",
                "+5 % к скорости бега за уровень. На 12 уровнях: +60 % — складывается с «Крепкой обувью» и навыком «Лёгкий шаг».",
                "Стартовый рюкзак — 80 кусков руды, каждый уровень добавляет +30 (до 440 на 12 уровне). Полный рюкзак не даёт копать — несите руду к дробилке.",
                "+6 % ко всему добытому золоту за уровень: руда в рюкзаке, самородки, кристаллы. На 12 уровнях: +72 %.",
                "+10 % к золоту самородков и кристаллов за уровень. На 12 уровнях: +120 %."
            };
            for (int i = 0; i < ids.Length; i++)
            {
                for (int c = 0; c < PlayerProgression.UpgradeCount; c++)
                {
                    UpgradeDef def = PlayerProgression.GetUpgradeDef(c);
                    if (def.Id == ids[i])
                    {
                        AlmanacCard(content, def.IconClass, def.Name, def.Role + " · база " + HudFormatting.FormatMoney(_session.Balance != null && _session.Balance.UpgradeBasePrices.Length > c ? _session.Balance.UpgradeBasePrices[c] : 0) + " мон.", texts[i]);
                    }
                }
            }

            content.Add(Lbl("Все карточки покупаются за деньги только в лавке торговца в лагере (подойди и нажми E). У каждого оружия теперь отдельные карточки на силу, радиус и скорость (у динамита — сила взрыва, радиус и перезарядка): вкладка «Инструменты» показывает характеристики выбранного оружия и его карточки. Каждый следующий уровень карточки стоит в 1,35 раза дороже (у «Рюкзака» — ×1,3); у каждой карточки 12 уровней, всего 24 карточки и 288 покупок. Кирка — самый дешёвый первый инструмент; отбойник, бур и резак дороже, а динамит — самый дорогой путь (1700 / 1500 / 1400 монет за базу). Заряды динамита покупаются там же поштучно: 300 монет за первый, +150 за каждый следующий.", "almanac-p"));
        }

        private void BuildAlmanacRocks(VisualElement content)
        {
            string[] notes =
            {
                string.Empty,
                "Верхний слой. Осыпается в выработки, копается любым инструментом; кирка — универсальный выбор.",
                "Мягкий пласт под почвой. Хорошо идёт кирке, отбойник берёт хуже.",
                "Плотнее песчаника; с глубиной твердеет — кирка справляется, пока хватает силы.",
                "Первый по-настоящему твёрдый пласт: кирка берёт, но медленнее; отбойник — его стихия.",
                "Гранит: с глубиной твердеет настолько, что стартовая кирка его не берёт. Нужна прокачанная кирка или отбойник.",
                "Самый твёрдый пласт. Нужен отбойник (или очень сильная кирка/резак); глубокий базальт слабой кирке недоступен.",
                "Золотая жила: 6–13 г золота с вокселя. Лучший инструмент — бур (×2,2), кирка тоже справляется.",
                "Кристаллы: 9–18 г золота с вокселя, растут только на глубине от 3,5 м. Лучший инструмент — бур (×2,6).",
                "Сердце горы: 80 г золота с вокселя. Вскрывается резаком (×2,5) или динамитом; кирке не по силам."
            };
            content.Add(Lbl("Чем глубже порода, тем она твёрже: пласты (почва…базальт) прибавляют до +90 % твёрдости на глубине 26 м. Жилы, кристаллы и Сердце имеют свою твёрдость.", "almanac-p"));
            for (int m = (int)World.RockMaterial.Soil; m <= (int)World.RockMaterial.HeartGold; m++)
            {
                var material = (World.RockMaterial)m;
                World.RockSpec spec = World.RockCatalog.Get(material);
                string gold = spec.GoldMinDg == spec.GoldMaxDg ? (spec.GoldMinDg / 10.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " г" : $"{spec.GoldMinDg / 10.0:0.#}–{spec.GoldMaxDg / 10.0:0.#} г";
                string title = spec.Name;
                string subtitle = $"Твёрдость {spec.Hardness.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)} · золото {gold} с вокселя · лучший инструмент: {ToolCatalog.ToolName(ToolCatalog.BestToolFor(material))}";
                AlmanacCard(content, "rock-dot rock-dot--" + material.ToString().ToLowerInvariant(), title, subtitle, notes[m], true);
            }
        }

        private void BuildAlmanacMemo(VisualElement content)
        {
            content.Add(Lbl("ЗОЛОТО И ДЕНЬГИ", "almanac-section"));
            content.Add(Lbl("• Золото измеряется в целых килограммах: 1 кг = 1 монета.\n• Руда копится в рюкзаке. Дробилка у лагеря (E) продаёт руду: золото уезжает на фуре, а тебе капают деньги.\n• На деньги покупаются инструменты, снаряжение и удача — только в лавке торговца в лагере (E). Цена каждого следующего уровня ×1,35 (у рюкзака ×1,3), у карточек по 12 уровней.\n• Три полные фуры — это 60 000 кг отгруженного золота. Когда они уйдут, ты увидишь финал.", "almanac-p"));
            content.Add(Lbl("БОГ", "almanac-section"));
            content.Add(Lbl("• Вскроешь Сердце горы — Бог проснётся и один раз восстановит гору целиком: породу, жилы, кристаллы, пещеры, Сердце и самородки. Прогресс, инструменты и деньги остаются.\n• После эпилога нажми «Играть ещё» — Бог восстановит гору ещё раз, и можно копать дальше без целей.", "almanac-p"));
            content.Add(Lbl("УПРАВЛЕНИЕ", "almanac-section"));
            content.Add(Lbl("WASD — идти (у лестницы W — карабкаться вверх, S — спускаться) · ПРОБЕЛ — прыжок (в воздухе сохраняется инерция) · CTRL / C — присесть\nЛКМ — удар / подобрать · ПКМ — замах кирки (держать до кольца, отпустить — удар)\n1–6 или колесо мыши — инструменты · E — дробилка / торговец · G — факел · L — лестница · Q / F / R — венцы · K — навыки · J — задания · H — справочник · ENTER — чат в коопе · ESC — меню («Вернуться на старт», если застрял)", "almanac-p"));
        }

        // ------------------------------------------------------------------ Intro: story cards

        private VisualElement BuildIntroFilmOverlay()
        {
            // The film itself (live multi-shot camera fly-through) and its letterbox captions are drawn by HudView's
            // cinema overlay; this layer only provides the small skip button and click-anywhere-to-skip.
            VisualElement layer = El("film-layer");
            layer.RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.target == layer)
                {
                    CloseScreen();
                }
            });
            Button skipButton = MakeButton("Пропустить (ESC)", "btn-sm film-skip", CloseScreen);
            skipButton.RegisterCallback<ClickEvent>(evt => evt.StopPropagation());
            layer.Add(skipButton);
            return layer;
        }

        private static string LocalIPv4()
        {
            try
            {
                foreach (IPAddress address in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
                {
                    if (address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address))
                    {
                        return address.ToString();
                    }
                }
            }
            catch (Exception)
            {
                // no network adapters
            }

            return "127.0.0.1";
        }

        private VisualElement BuildNetworkScreen()
        {
            NetworkSession net = _session.Network;
            VisualElement layer = El("overlay-layer");
            RegisterBackdropClose(layer, true);
            VisualElement window = El("window");
            window.AddToClassList("win-network");
            window.Add(BuildHead("СЕТЬ · КООП", "Хост и друзья по локальной сети или IP · порт 7777", BuildCoinsChip(_session.Coins)));
            window.Add(BuildNetworkTabContent(net));
            window.Add(BuildFoot("N / ESC — закрыть · ENTER в игре — чат · подключённые видят друг друга, ники и копают одну гору", new[] { "N", "Закрыть" }, new[] { "ESC", "Назад" }));
            layer.Add(window);
            return layer;
        }

        private VisualElement BuildNetworkTabContent(NetworkSession net)
        {
            VisualElement content = Decor("net-content");
            VisualElement card = Decor("net-card");
            card.Add(Lbl("Ваш IP для друзей: " + LocalIPv4(), "net-ip"));
            card.Add(Lbl("Один ПК — введите 127.0.0.1. Хост хранит общий мир, прогресс и магазин; у сервера отдельное сохранение, ваша одиночная игра не смешивается с ним. При первом запуске хоста Windows спросит доступ к сети — нажмите «Разрешить».", "net-desc"));
            content.Add(card);

            VisualElement statusRow = Decor("net-status-row");
            VisualElement dot = Decor("net-dot");
            dot.EnableInClassList("is-online", net != null && net.IsConnected);
            statusRow.Add(dot);
            statusRow.Add(Lbl(net != null ? net.Status : "Не подключено", "net-status"));
            content.Add(statusRow);

            TextField nickField = new TextField("Ваш ник") { value = _session.LocalNickname, maxLength = 16 };
            nickField.name = "nickname-field";
            nickField.AddToClassList("net-field");
            nickField.RegisterValueChangedCallback(evt => _session.SetLocalNickname(evt.newValue));
            content.Add(nickField);

            TextField ipField = new TextField("IP хоста") { value = _networkIp };
            ipField.name = "network-ip-field";
            ipField.AddToClassList("net-field");
            ipField.RegisterValueChangedCallback(evt => _networkIp = evt.newValue);
            content.Add(ipField);

            if (net != null && net.IsConnected)
            {
                List<NetworkSession.CoopPlayerInfo> players = net.GetPlayers();
                VisualElement playersCard = Decor("net-card");
                playersCard.Add(Lbl($"Игроков в сети: {Mathf.Max(players.Count, net.PlayerCount)} · вы: {_session.LocalNickname}", "net-ip"));
                for (int i = 0; i < players.Count; i++)
                {
                    NetworkSession.CoopPlayerInfo info = players[i];
                    string suffix = (info.IsHost ? " · хост" : string.Empty) + (info.IsLocal ? " · это вы" : string.Empty);
                    playersCard.Add(Lbl("• " + info.Name + suffix, "net-desc"));
                }

                content.Add(playersCard);
            }

            VisualElement actions = Decor("net-actions");
            bool connected = net != null && (net.IsHost || net.IsClient);
            Button hostButton = MakeButton("Создать игру (хост)", "btn-primary", () =>
            {
                _session.StartCoopHost(NetworkSession.DefaultPort);
                Rebuild();
            });
            hostButton.name = "network-host-button";
            hostButton.SetEnabled(!connected);
            hostButton.AddToClassList("net-btn");
            actions.Add(hostButton);
            Button joinButton = MakeButton("Подключиться", null, () =>
            {
                _session.JoinCoop(string.IsNullOrWhiteSpace(_networkIp) ? "127.0.0.1" : _networkIp.Trim(), NetworkSession.DefaultPort);
                Rebuild();
            });
            joinButton.name = "network-join-button";
            joinButton.SetEnabled(!connected);
            joinButton.AddToClassList("net-btn");
            actions.Add(joinButton);
            Button leaveButton = MakeButton("Отключиться", null, () =>
            {
                _session.LeaveCoop();
                Rebuild();
            });
            leaveButton.name = "network-leave-button";
            leaveButton.SetEnabled(connected);
            leaveButton.AddToClassList("net-btn");
            actions.Add(leaveButton);
            content.Add(actions);
            return content;
        }

        /// <summary>
        /// v2.26: standalone character customization screen opened at the camp style pavilion (E), no longer inside
        /// the co-op network window. Live preview + seven palette rows; changes save immediately and sync to co-op.
        /// </summary>
        private VisualElement BuildCharacterScreen()
        {
            VisualElement layer = El("overlay-layer");
            RegisterBackdropClose(layer, true);
            VisualElement window = El("window");
            window.AddToClassList("win-character");
            window.Add(BuildHead("ПАВИЛЬОН СТИЛЯ", "Соберите свой образ · изменения сохраняются и сразу видны друзьям в коопе"));
            window.Add(BuildCharacterLayout());
            window.Add(BuildFoot("Изменения сохраняются сразу · подключённые игроки сразу видят новый образ", new[] { "ESC", "Назад" }));
            layer.Add(window);
            return layer;
        }

        private VisualElement BuildCharacterLayout()
        {
            CharacterLook look = _session.LocalLook.Sanitized();
            VisualElement layout = Decor("char-layout");

            VisualElement previewCard = Decor("char-preview-card");
            previewCard.Add(Lbl("ВАШ ПЕРСОНАЖ", "char-preview-title"));
            VisualElement stage = Decor("char-preview-stage");
            var preview = new CharacterPreviewView();
            preview.SetLook(look);
            stage.Add(preview);
            previewCard.Add(stage);
            previewCard.Add(Lbl("Так вас увидят друзья в коопе", "char-preview-hint"));
            layout.Add(previewCard);

            VisualElement options = Decor("char-options");
            AddLookRow(options, "Тон кожи", "skin", CharacterLookCatalog.SkinToneLabels, look.SkinTone, CharacterLookCatalog.SkinTones, index =>
            {
                CharacterLook next = _session.LocalLook.Sanitized();
                next.SkinTone = index;
                ApplyCharacterLook(next);
            });
            AddLookRow(options, "Цвет глаз", "eye", CharacterLookCatalog.EyeColorLabels, look.EyeColor, CharacterLookCatalog.EyeColors, index =>
            {
                CharacterLook next = _session.LocalLook.Sanitized();
                next.EyeColor = index;
                ApplyCharacterLook(next);
            });
            AddLookRow(options, "Причёска", "hairstyle", CharacterLookCatalog.HairStyleLabels, look.HairStyle, null, index =>
            {
                CharacterLook next = _session.LocalLook.Sanitized();
                next.HairStyle = index;
                ApplyCharacterLook(next);
            });
            AddLookRow(options, "Цвет волос", "haircolor", CharacterLookCatalog.HairColorLabels, look.HairColor, CharacterLookCatalog.HairColors, index =>
            {
                CharacterLook next = _session.LocalLook.Sanitized();
                next.HairColor = index;
                ApplyCharacterLook(next);
            });
            AddLookRow(options, "Головной убор", "headwear", CharacterLookCatalog.HeadwearLabels, look.Headwear, null, index =>
            {
                CharacterLook next = _session.LocalLook.Sanitized();
                next.Headwear = index;
                ApplyCharacterLook(next);
            });
            AddLookRow(options, "Цвет формы", "uniform", CharacterLookCatalog.UniformColorLabels, look.UniformColor, CharacterLookCatalog.UniformColors, index =>
            {
                CharacterLook next = _session.LocalLook.Sanitized();
                next.UniformColor = index;
                ApplyCharacterLook(next);
            });
            AddLookRow(options, "Цвет рюкзака", "backpack", CharacterLookCatalog.BackpackColorLabels, look.BackpackColor, CharacterLookCatalog.BackpackColors, index =>
            {
                CharacterLook next = _session.LocalLook.Sanitized();
                next.BackpackColor = index;
                ApplyCharacterLook(next);
            });
            layout.Add(options);
            return layout;
        }

        private static void AddLookRow(VisualElement parent, string title, string key, string[] labels, int selected, Color[] swatches, Action<int> onSelect)
        {
            VisualElement group = Decor("look-group");
            group.Add(Lbl(title, "look-group-title"));
            VisualElement row = Decor("look-row");
            for (int i = 0; i < labels.Length; i++)
            {
                int index = i;
                VisualElement chip = El("look-chip");
                chip.name = "look-" + key + "-" + i;
                chip.EnableInClassList("is-active", i == selected);
                if (swatches != null && i < swatches.Length)
                {
                    VisualElement swatch = Decor("look-swatch");
                    swatch.style.backgroundColor = swatches[i];
                    chip.Add(swatch);
                }

                chip.Add(Lbl(labels[i], "look-chip-label"));
                chip.RegisterCallback<ClickEvent>(evt =>
                {
                    evt.StopPropagation();
                    onSelect(index);
                });
                row.Add(chip);
            }

            group.Add(row);
            parent.Add(group);
        }

        private void ApplyCharacterLook(CharacterLook look)
        {
            _session.SetLocalLook(look);
            Rebuild();
        }

        private VisualElement BuildGodScreen()
        {
            VisualElement layer = Decor("final-layer");
            VisualElement inner = Decor("god-inner");
            VisualElement halo = Decor("god-halo");
            halo.Add(Lbl("✦", "god-symbol"));
            inner.Add(halo);
            inner.Add(Lbl("СЕРЕДИНА ПУТИ · СЕРДЦЕ ГОРЫ ВСКРЫТО", "final-eyebrow"));
            inner.Add(Lbl("Бог проснулся", "god-title"));
            inner.Add(Lbl(GodMidText, "god-text"));
            Button continueButton = MakeButton("Идти дальше", "btn-primary btn-xl", CloseScreen);
            inner.Add(continueButton);
            inner.Add(Lbl("ENTER — принять · ESC — тоже принять", "final-note"));
            layer.Add(inner);
            return layer;
        }

        private static void AddStat(VisualElement parent, string value, string label, bool gold)
        {
            VisualElement stat = Decor("stat");
            if (gold)
            {
                stat.AddToClassList("is-gold");
            }

            stat.Add(Lbl(value, "stat-value"));
            stat.Add(Lbl(label, "stat-label"));
            parent.Add(stat);
        }
    }
}
