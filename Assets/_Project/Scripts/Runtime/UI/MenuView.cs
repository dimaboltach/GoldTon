using System;
using System.Collections.Generic;
using GoldTon.Audio;
using GoldTon.Goals;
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
        God
    }

    /// <summary>
    /// Full-screen menus transferred from the approved final HTML prototype (UI Toolkit):
    /// Tab (upgrades), K (skill tree), B (build panel), Esc (pause/settings) and the final screen.
    /// Opens on Input System callbacks, pauses the world (timeScale 0, cursor released), supports
    /// keyboard navigation and pointer clicks, and renders only on state changes.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class MenuView : MonoBehaviour
    {
        private const int MenuRowCount = 8;
        private const int FinalButtonCount = 3;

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
        private InputAction _escapeAction;
        private InputAction _submitAction;
        private InputAction _upAction;
        private InputAction _downAction;
        private InputAction _leftAction;
        private InputAction _rightAction;
        private InputAction _resetAction;
        private bool _endSubscribed;
        private int _introCard;

        // Story texts (voiced by StageAudio clips 0..5 intro, 6 God mid-game, 7 finale epilogue).
        private static readonly string[][] IntroCards =
        {
            new[]
            {
                "АФРИКА. ДЕРЕВНЯ У ПОДНОЖИЯ ГОРЫ",
                "Воды нет уже третий сезон. Колодец сухой, дети смотрят на горизонт. А над деревней — огромная гора: говорят, в ней золота на целую армию."
            },
            new[]
            {
                "КОНТОРА «GOLDTON»",
                "Люди в пробковых шлемах обещают: копайте — и мы привезём воду. В договоре мелким шрифтом: золото уходит на север, вода — когда-нибудь потом. Ты — местный шахтёр. В руках пока только руки."
            },
            new[]
            {
                "КАК КОПАТЬ",
                "Руки (1) подбирают самородки и жетоны. Кирка (2): ЛКМ — удар, ПКМ — замах (держи до полного кольца и отпусти) для тяжёлого удара. Лопата берёт рыхлое, отбойник — твёрдое, бур — жилы и кристаллы, резак — Сердце. Чем глубже, тем твёрже порода."
            },
            new[]
            {
                "РЮКЗАК → ДРОБИЛКА → ФУРЫ",
                "Руда копится в рюкзаке (справа вверху). Рюкзак полон — беги к дробилке у лагеря и нажми E. Барабан перемелет руду в золото, а фура увезёт его на север. Три полные фуры — и ты увидишь, что будет."
            },
            new[]
            {
                "НАВЫКИ И ВЕНЦЫ",
                "K — навыки: три ветки — «Руки», «Чутьё», «Сноровка». За 4 ранга в ветке открывается венец: Q «Забойный азарт» — 8 с всё копается на 30 % быстрее; F «Золотой глаз» — 4 с подсказывает, где рядом жилы, кристаллы и находки; R «Второе дыхание» — 8 с бег и инструменты на 35 % быстрее."
            },
            new[]
            {
                "И ПОМНИ",
                "Tab — снаряжение и инструменты за золото. Цели — в левом верхнем углу (1/11). Бог смотрит. Иногда он вмешивается. Удачи, шахтёр!"
            }
        };

        private const string FinaleEpilogueText =
            "Бог посмотрел на три фуры, ушедшие за горизонт, и на воду, вернувшуюся в деревню. «Золото — колонизаторам. Вода — вам. Гора — снова моя», — сказал Бог. «Но если хочешь — копай дальше: я её уже восстановил».";

        private const string GodMidText =
            "Ты вскрыл Сердце горы — но гора не умерла. Бог смотрит на эту суету с небес и решает дать тебе ещё один шанс: гора восстановлена целиком — порода, жилы, кристаллы, пещеры и Сердце. Рюкзак, инструменты и золото остались при тебе.";

        // Inventory state
        private UpgradeTab _activeTab = UpgradeTab.Tools;
        private int _selectedCard;

        // Skills state
        private int _selectedSkill = 3;

        // Build state
        private int _selectedBuildRow;

        // Pause state
        private int _selectedMenuRow;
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

        private bool _pausedByFocus;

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
            StartStoryIntroIfNeeded();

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

            _session.CreditGold(10000L);
            OpenScreen(MenuScreen.Final);
        }

        private void StartStoryIntroIfNeeded()
        {
            if (_session == null || _session.IntroSeen)
            {
                return;
            }

            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-skipIntro") >= 0 || Array.IndexOf(args, "-finalScreen") >= 0 || Array.IndexOf(args, "-qaGod") >= 0)
            {
                _session.MarkIntroSeen();
                return;
            }

            if (!_session.HasPendingGodRestore)
            {
                OpenScreen(MenuScreen.Intro);
            }
        }

        private void OnDisable()
        {
            DisableActions();
            UnsubscribeSession();
            _pausedByFocus = false;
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
        /// Focus loss pauses the world and autosaves (GDD 14.4, 14.5); refocusing resumes from the same place.
        /// Batch mode (automated tests, CI) has no real window focus and is skipped.
        /// </summary>
        private void OnApplicationFocus(bool hasFocus)
        {
            if (_session == null || Application.isBatchMode)
            {
                return;
            }

            if (!hasFocus)
            {
                if (CurrentScreen == MenuScreen.None
                    && _session.Walker != null
                    && _session.Walker.IsCursorLocked
                    && !_session.IsBuildMode
                    && !_session.IsRemoveMode)
                {
                    _pausedByFocus = true;
                    _session.NotifyMenuOpen(true);
                    _session.Walker.UnlockCursor();
                    Time.timeScale = 0f;
                }

                _session.SaveNow(false);
            }
            else if (_pausedByFocus)
            {
                _pausedByFocus = false;
                Time.timeScale = 1f;
                _session.NotifyMenuOpen(false);
                _session.Walker?.LockCursor();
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
            _endSubscribed = false;
        }

        private void OnGoalCompleted(int index)
        {
            if (CurrentScreen == MenuScreen.Inventory || CurrentScreen == MenuScreen.Skills)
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
            _escapeAction?.Dispose();
            _submitAction?.Dispose();
            _upAction?.Dispose();
            _downAction?.Dispose();
            _leftAction?.Dispose();
            _rightAction?.Dispose();
            _resetAction?.Dispose();
        }

        // ------------------------------------------------------------------ Open / close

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
            // Only the Esc pause menu and the final screen stop the world. Tab / K / B keep the river,
            // the sluice washing, the fish window and active-skill timers running while the menu is open
            // (feedback 16.12.2026); player input stays blocked through IsMenuOpen and the released cursor.
            if (PausesWorld(screen))
            {
                Time.timeScale = 0f;
            }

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
                case MenuScreen.Pause:
                    _confirmReset = false;
                    _confirmChoice = 0;
                    _selectedMenuRow = 0;
                    if (_session.Walker != null)
                    {
                        _sensitivity = Mathf.InverseLerp(0.04f, 0.20f, _session.Walker.LookSensitivity);
                        _invertY = _session.Walker.InvertY;
                    }

                    _fullscreen = Screen.fullScreen;
                    break;
                case MenuScreen.Final:
                    _finalSelection = 0;
                    _finalConfirm = false;
                    _finalConfirmChoice = 0;
                    Time.timeScale = 0f;
                    _stageAudio?.PlayVoice(7);
                    break;
                case MenuScreen.Intro:
                    _introCard = 0;
                    Time.timeScale = 0f;
                    _stageAudio?.PlayVoice(0);
                    break;
                case MenuScreen.God:
                    Time.timeScale = 0f;
                    _stageAudio?.PlayVoice(6);
                    break;
            }

            Rebuild();
            ScreenChanged?.Invoke();
        }

        private static bool PausesWorld(MenuScreen screen)
        {
            return screen == MenuScreen.Pause || screen == MenuScreen.Final || screen == MenuScreen.Intro || screen == MenuScreen.God;
        }

        public void CloseScreen()
        {
            if (CurrentScreen == MenuScreen.None || _session == null)
            {
                return;
            }

            MenuScreen closed = CurrentScreen;
            CurrentScreen = MenuScreen.None;
            _overlayRoot?.Clear();
            _stageAudio?.StopVoice();
            Time.timeScale = 1f;
            if (closed == MenuScreen.Intro)
            {
                _session.MarkIntroSeen();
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
                if (evt.target == layer && (CurrentScreen == MenuScreen.Inventory || CurrentScreen == MenuScreen.Skills))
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

        private void OnInventoryPerformed(InputAction.CallbackContext context)
        {
            if (CurrentScreen == MenuScreen.Inventory)
            {
                CloseScreen();
            }
            else if (CurrentScreen == MenuScreen.None)
            {
                OpenScreen(MenuScreen.Inventory);
            }
        }

        private void OnSkillsPerformed(InputAction.CallbackContext context)
        {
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

        private void OnEscapePerformed(InputAction.CallbackContext context)
        {
            if (CurrentScreen == MenuScreen.None)
            {
                if (_session != null && (_session.IsBuildMode || _session.IsRemoveMode))
                {
                    return;
                }

                OpenScreen(MenuScreen.Pause);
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

            if (CurrentScreen == MenuScreen.Pause && _confirmReset)
            {
                _confirmReset = false;
                Rebuild();
                return;
            }

            CloseScreen();
        }

        private void OnSubmitPerformed(InputAction.CallbackContext context)
        {
            switch (CurrentScreen)
            {
                case MenuScreen.Intro:
                    AdvanceIntroCard();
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
                case MenuScreen.Pause:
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
            MoveSelection(-1, false);
        }

        private void OnDownPerformed(InputAction.CallbackContext context)
        {
            MoveSelection(1, false);
        }

        private void OnLeftPerformed(InputAction.CallbackContext context)
        {
            MoveSelection(-1, true);
        }

        private void OnRightPerformed(InputAction.CallbackContext context)
        {
            MoveSelection(1, true);
        }

        private void OnResetPerformed(InputAction.CallbackContext context)
        {
            if (CurrentScreen == MenuScreen.Skills && _session != null && _session.Progression != null)
            {
                if (_session.Progression.TryResetSkills())
                {
                    Rebuild();
                }
            }
        }

        private void MoveSelection(int direction, bool horizontal)
        {
            switch (CurrentScreen)
            {
                case MenuScreen.Intro:
                    if (direction > 0)
                    {
                        AdvanceIntroCard();
                    }
                    else if (_introCard > 0)
                    {
                        _introCard--;
                        Rebuild();
                        if (_stageAudio != null) _stageAudio.PlayVoice(_introCard);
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
                case MenuScreen.Pause:
                    MovePauseSelection(direction, horizontal);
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

        private void MovePauseSelection(int direction, bool horizontal)
        {
            if (_confirmReset)
            {
                _confirmChoice = 1 - _confirmChoice;
                Rebuild();
                return;
            }

            if (horizontal && _selectedMenuRow >= 0 && _selectedMenuRow <= 5)
            {
                AdjustPauseRow(_selectedMenuRow, direction);
                return;
            }

            _selectedMenuRow = (_selectedMenuRow + direction + MenuRowCount) % MenuRowCount;
            Rebuild();
        }

        private void AdjustPauseRow(int row, int direction)
        {
            const float step = 0.05f;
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
                case 3:
                    _sensitivity = Mathf.Clamp01(_sensitivity + (direction * step));
                    ApplySensitivity();
                    break;
                case 4:
                    _invertY = !_invertY;
                    ApplySensitivity();
                    break;
                case 5:
                    _fullscreen = !_fullscreen;
                    Screen.fullScreen = _fullscreen;
                    SaveSetting(PrefFullscreen, _fullscreen ? 1 : 0);
                    break;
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

            switch (_selectedMenuRow)
            {
                case 0:
                    CloseScreen();
                    break;
                case 4:
                case 5:
                    AdjustPauseRow(_selectedMenuRow, 1);
                    break;
                case 6:
                    _confirmReset = true;
                    _confirmChoice = 0;
                    Rebuild();
                    break;
                case 7:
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

        private static List<int> GetVisibleUpgrades(UpgradeTab tab)
        {
            var result = new List<int>(4);
            // «Руки» always come first (feedback 16.12.2026): they are slot 1 in the HUD and the first thing the player has.
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                if (PlayerProgression.GetUpgradeDef(i).Tab == tab && PlayerProgression.GetUpgradeDef(i).Id == "hands")
                {
                    result.Add(i);
                }
            }

            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                if (PlayerProgression.GetUpgradeDef(i).Tab == tab && PlayerProgression.GetUpgradeDef(i).Id != "hands")
                {
                    result.Add(i);
                }
            }

            return result;
        }

        private void AdvanceIntroCard()
        {
            if (_introCard < IntroCards.Length - 1)
            {
                _introCard++;
                Rebuild();
                if (_stageAudio != null)
                {
                    _stageAudio.PlayVoice(_introCard);
                }
            }
            else
            {
                CloseScreen();
            }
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

            _session.Progression.TryBuyUpgrade(visible[_selectedCard]);
            Rebuild();
        }

        private void InvestSelectedSkill()
        {
            if (_session == null || _session.Progression == null)
            {
                return;
            }

            _session.Progression.TryInvestSkill(_selectedSkill);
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
            chip.Add(Lbl(HudFormatting.FormatGoldCompact(coins), "win-chip-value"));
            chip.Add(Lbl("золота", "win-chip-caption"));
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
                case MenuScreen.Pause:
                    _overlayRoot.Add(BuildPauseScreen());
                    break;
                case MenuScreen.Final:
                    _overlayRoot.Add(BuildFinalScreen());
                    break;
                case MenuScreen.Intro:
                    _overlayRoot.Add(BuildIntroScreen());
                    break;
                case MenuScreen.God:
                    _overlayRoot.Add(BuildGodScreen());
                    break;
            }
        }

        // ------------------------------------------------------------------ Tab: Inventory

        private VisualElement BuildInventoryScreen()
        {
            PlayerProgression progression = _session.Progression;
            VisualElement layer = El("overlay-layer");
            RegisterBackdropClose(layer, true);
            VisualElement window = El("window");
            window.AddToClassList("win-tab");
            window.Add(BuildHead("СНАРЯЖЕНИЕ", "Улучшения покупаются за золото и действуют сразу", BuildCoinsChip(_session.Coins)));

            // Tools strip with current upgrade levels.
            VisualElement strip = Decor("tools-strip");
            List<int> toolCards = GetVisibleUpgrades(UpgradeTab.Tools);
            for (int c = 0; c < toolCards.Count; c++)
            {
                int i = toolCards[c];
                UpgradeDef def = PlayerProgression.GetUpgradeDef(i);
                VisualElement chip = Decor("tool-chip");
                VisualElement icon = Decor("tool-chip-icon");
                icon.AddToClassList(def.IconClass);
                chip.Add(icon);
                chip.Add(Lbl(def.Name, "tool-chip-name"));
                chip.Add(Lbl($"ур. {progression.GetUpgradeLevel(i)}", "tool-chip-level"));
                strip.Add(chip);
            }

            window.Add(strip);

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
                int maxLevel = progression.UpgradeMaxLevel;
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

                VisualElement pips = Decor("pips");
                for (int p = 0; p < maxLevel; p++)
                {
                    VisualElement pip = Decor("pip");
                    pip.EnableInClassList("on", p < level);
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
                    priceRow.Add(Lbl(HudFormatting.FormatGoldCompact(price), "price-value"));
                    priceCol.Add(priceRow);
                    if (!canBuy)
                    {
                        // The missing amount sits under the price on the left, so the button row keeps the same height
                        // on every card whether the player can afford it or not (feedback: text used to leave the card).
                        priceCol.Add(Lbl("Не хватает " + HudFormatting.FormatGoldCompact(missing), "price-missing"));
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
            window.Add(BuildFoot("Мир продолжает идти · золото списывается сразу · клик вне окна закрывает его", new[] { "TAB", "Закрыть" }, new[] { "ESC", "Назад" }));
            layer.Add(window);
            return layer;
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
            body.Add(Lbl((crown ? "★ " : string.Empty) + def.Name, "node-name"));
            if (crown)
            {
                string tag = rank > 0 ? "ВЕНЕЦ · ОТКРЫТ" : (crownAvailable ? "ВЕНЕЦ · ДОСТУПЕН ЗА 1 ОЧКО" : $"ВЕНЕЦ · НУЖНО {crownNeed} РАНГА В ВЕТКЕ");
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
                string status = learned ? "ОТКРЫТ" : (available ? "ДОСТУПЕН ЗА 1 ОЧКО" : $"НУЖНО {crownNeed} РАНГА В ВЕТКЕ ({Mathf.Min(branchPoints, crownNeed)}/{crownNeed})");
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
            nameRow.Add(Lbl((def.IsCrown ? "★ " : string.Empty) + def.Name, "skill-detail-name"));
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
                    nextText = "Условие выполнено — венец можно открыть за 1 очко.";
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
                ? "Занято 1 очко"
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

        // ------------------------------------------------------------------ Esc: Pause menu

        private VisualElement BuildPauseScreen()
        {
            VisualElement layer = El("overlay-layer");
            VisualElement window = El("window");
            window.AddToClassList("win-menu");
            window.Add(BuildHead("МЕНЮ", "Мир на паузе · игра автоматически сохраняется"));

            VisualElement top = Decor("menu-top");
            Button continueButton = MakeButton("Продолжить", "btn-primary btn-lg", CloseScreen);
            continueButton.AddToClassList("menu-continue");
            top.Add(continueButton);
            top.Add(Lbl("Сердце горы · v2.6", "menu-version"));
            window.Add(top);

            window.Add(Lbl("ЗВУК", "menu-section-title"));
            window.Add(BuildSliderRow(0, "Громкость: общая", _overallVolume, value =>
            {
                _overallVolume = value;
                ApplyAudioSettings();
            }));
            window.Add(BuildSliderRow(1, "Музыка", _musicVolume, value =>
            {
                _musicVolume = value;
                ApplyAudioSettings();
            }));
            window.Add(BuildSliderRow(2, "Эффекты", _sfxVolume, value =>
            {
                _sfxVolume = value;
                ApplyAudioSettings();
            }));

            window.Add(Lbl("УПРАВЛЕНИЕ", "menu-section-title"));
            window.Add(BuildSliderRow(3, "Чувствительность мыши", _sensitivity, value =>
            {
                _sensitivity = value;
                ApplySensitivity();
            }));
            window.Add(BuildToggleRow(4, "Инвертировать Y", _invertY, () =>
            {
                _invertY = !_invertY;
                ApplySensitivity();
                Rebuild();
            }));
            window.Add(BuildToggleRow(5, "Полноэкранный режим", _fullscreen, () =>
            {
                _fullscreen = !_fullscreen;
                Screen.fullScreen = _fullscreen;
                Rebuild();
            }));

            VisualElement actions = Decor("menu-actions");
            Button restartButton = MakeButton("Начать заново", "btn-danger", () =>
            {
                _confirmReset = true;
                _confirmChoice = 0;
                Rebuild();
            });
            restartButton.EnableInClassList("btn-focus", _selectedMenuRow == 6 && !_confirmReset);
            actions.Add(restartButton);
            Button exitButton = MakeButton("Выйти в Windows", null, ExitGame);
            exitButton.EnableInClassList("btn-focus", _selectedMenuRow == 7 && !_confirmReset);
            actions.Add(exitButton);
            window.Add(actions);

            if (_confirmReset)
            {
                VisualElement confirm = El("confirm");
                VisualElement textCol = Decor("confirm-text");
                textCol.Add(Lbl("Начать заново?", "confirm-line"));
                textCol.Add(Lbl("Весь прогресс будет потерян: золото, улучшения и навыки.", "confirm-line"));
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
                window.Add(confirm);
            }

            window.Add(BuildFoot("Выход в Windows сохраняет игру", new[] { "ESC", "Продолжить" }));
            layer.Add(window);
            return layer;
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
            inner.Add(Lbl($"Отгружено {HudFormatting.FormatGoldCompact(_session.ShippedGoldDg)} · фур: {_session.FullTrucks} из {GoalSystem.FinaleTrucks}", "final-sub"));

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
            AddStat(stats, HudFormatting.FormatGoldCompact(_session.TotalGoldDg), "Добыто золота", true);
            AddStat(stats, HudFormatting.FormatGoldCompact(_session.ShippedGoldDg), "Отгружено фурами", true);
            AddStat(stats, HudFormatting.FormatGrams((long)(_session.DeepestDepthMeters * 10f)) + " м", "Рекорд глубины", false);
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

        // ------------------------------------------------------------------ Intro: story cards

        private VisualElement BuildIntroScreen()
        {
            string[] card = IntroCards[Mathf.Clamp(_introCard, 0, IntroCards.Length - 1)];
            VisualElement layer = El("intro-layer");
            VisualElement inner = Decor("intro-inner");
            inner.Add(Lbl($"ИСТОРИЯ · {_introCard + 1} / {IntroCards.Length}", "intro-index"));
            inner.Add(Lbl(card[0], "intro-title"));
            inner.Add(Lbl(card[1], "intro-text"));

            VisualElement dots = Decor("intro-dots");
            for (int i = 0; i < IntroCards.Length; i++)
            {
                VisualElement dot = Decor("intro-dot");
                dot.EnableInClassList("is-active", i == _introCard);
                dot.EnableInClassList("is-done", i < _introCard);
                dots.Add(dot);
            }

            inner.Add(dots);

            VisualElement actions = Decor("intro-actions");
            Button skipButton = MakeButton("Пропустить", "btn-lg", CloseScreen);
            skipButton.AddToClassList("intro-skip");
            actions.Add(skipButton);
            Button nextButton = MakeButton(_introCard < IntroCards.Length - 1 ? "Дальше →" : "Начать копать →", "btn-primary btn-lg", AdvanceIntroCard);
            actions.Add(nextButton);
            inner.Add(actions);
            inner.Add(Lbl("ENTER / ПРОБЕЛ — дальше · ESC — пропустить · история озвучена", "intro-hint"));
            layer.Add(inner);
            return layer;
        }

        // ------------------------------------------------------------------ God: mid-game restore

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
            inner.Add(Lbl("ENTER — принять · ESC — тоже принять: Бог не обидится", "final-note"));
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
