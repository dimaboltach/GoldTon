using System;
using System.Collections.Generic;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Network;
using GoldTon.Player;
using GoldTon.Progression;
using GoldTon.Save;
using GoldTon.UI;
using GoldTon.World;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GoldTon
{
    public enum ToastKind
    {
        Default = 0,
        Xp = 1,
        Gold = 2
    }

    /// <summary>
    /// Scene composition root of «Сердце горы»: owns the mountain grid, economy/progression/goals/skills/save rules,
    /// processes digs and explosions (gold, XP, toasts, collapses, cave discoveries, the Heart) and raises
    /// completed-fact events for HUD, audio, particles and tests.
    /// </summary>
    public sealed class GameSession : MonoBehaviour
    {
        private static readonly ToolId[] ToolOrder = { ToolId.Hands, ToolId.Pick, ToolId.Jackhammer, ToolId.Dynamite, ToolId.Drill, ToolId.Cutter };
        private const float AutosaveIntervalSeconds = 30f;
        private const float SaveToastThrottleSeconds = 4f;
        private const float NuggetDropChanceBp = 300f;
        private const int RockNuggetMinDg = 3;
        private const int RockNuggetMaxDg = 10;
        private const int MilestoneXpBase = 100;

        [SerializeField] private BalanceConfig _balance;
        [SerializeField] private FirstPersonWalker _walker;
        [SerializeField] private PlayerTools _playerTools;
        [SerializeField] private Camera _playerCamera;
        [SerializeField] private MountainView _mountain;
        [SerializeField] private StageFx _fx;
        [SerializeField] private NuggetView[] _nuggets = Array.Empty<NuggetView>();
        [SerializeField] private ArtifactView[] _artifacts = Array.Empty<ArtifactView>();
        [SerializeField] private GameObject _dynamiteTemplate;
        [SerializeField] private GameObject _torchTemplate;
        [SerializeField] private GameObject _ladderTemplate;
        [SerializeField] private Transform _dynamicRoot;
        [SerializeField] private Vector3 _respawnPosition = new Vector3(-3f, 0.05f, -9.5f);
        [SerializeField] private float _respawnYaw = 0f;
        [SerializeField] private Vector3 _crusherPosition = new Vector3(-4.5f, 0f, -27.5f);

        private GoldLedger _ledger;
        private PlayerProgression _progression;
        private GoalSystem _goals;
        private ActiveSkills _activeSkills;
        private SaveStore _saveStore;
        // Co-op profile isolation (v2.23): the host server uses its own save slot (save_coop.*), clients never write
        // the single-player save while in a server session, and leaving a co-op session reloads the single-player world.
        private bool _coopHostProfile;
        private bool _coopClientJoined;
        private bool _pendingCoopJoin;
        private bool _suppressLocalSave;
        private bool _coopSwitchingRole;
        private bool _reloadToSinglePlayer;
        private MountainGrid _grid;
        private ToolId _selectedTool = ToolId.Hands;
        private HudState _currentHudState = HudState.Idle;
        private float _playTimeSeconds;
        private float _autosaveTimer;
        private float _lastSaveToastTime = -100f;
        private bool _pendingLoadFailureNotice;
        private bool _qaAllTools;
        private bool _qaApplied;
        private float _qaConvoyCountdown;
        private float _qaTruckCountdown;
        private NetworkSession _network;
        private WeatherView _weather;
        [SerializeField] private MerchantNpcView _merchant;
        [SerializeField] private Vector3 _merchantPosition;
        // Standalone style pavilion in the camp (v2.26): E opens the character customization screen.
        // v2.27: a flamboyant stylist NPC (unique materials + phrases) stands at the pavilion like the shop merchant.
        [SerializeField] private bool _hasStylePavilion;
        [SerializeField] private Vector3 _stylePavilionPosition;
        [SerializeField] private MerchantNpcView _styleNpc;
        [SerializeField] private Vector3 _styleNpcPosition;
        private int _styleTalkIndex;
        private string _stylePhraseText = string.Empty;
        private float _stylePhraseTimer;
        private static readonly string[] StyleNpcPhrases =
        {
            "Добро пожаловать в «Павильон стиля»! Одежда — это настроение, а не просто ткань.",
            "Хочешь новый образ? Глаза, причёска, головной убор, форма и даже цвет рюкзака — всё подберём!",
            "Попробуй другой цвет формы — в коопе друзья сразу заметят обновку.",
            "Рюкзак — тоже часть образа! Восемь цветов на выбор, хоть под цвет каски.",
            "Кирка киркой, а стиль — по расписанию. Заходи, покажу, что тебе к лицу.",
            "Усы — не обязательны, а вот хорошее настроение — да. Выбирай образ смелее!"
        };
        private int _merchantTalkIndex;
        private float _shopOpenDelay;
        private float _shopHintCooldown;
        private string _merchantPhraseText = string.Empty;
        private float _merchantPhraseTimer;
        private static readonly string[] MerchantPhrases =
        {
            "Привет-привет! Снова за покупками и улучшениями?",
            "Кирка, отбойник, динамит — всё есть. Выбирай, что по карману!",
            "Золото — на дробилку, монеты — мне. Так и живём!",
            "Поглубже копать — покрепче порода. Улучшай инструмент!",
            "Загляни в «Навыки» (K): венцы Q, F и R — сила шахтёра.",
            "Заходи ещё, старатель! Лавка всегда открыта."
        };
        private bool _introFilmActive;
        private float _introFilmTime;
        private const float IntroFilmSeconds = 8.5f;
        private int _tutorialStep;
        private bool _finaleVillagePhaseStarted;
        private const float FinaleVillageSwitchSeconds = 3.8f;
        private const float FinaleVillageShotSeconds = 9.5f;
        private const float FinaleCutsceneSeconds = FinaleVillageSwitchSeconds + FinaleVillageShotSeconds;
        private int _backpackCount;
        private long _backpackGoldDg;
        private string _pendingBackpackOverflowToast;
        private bool _chatInputActive;
        private int _dynamiteCharges;
        private int _dynamiteBought;
        private readonly List<DroppedOreView> _droppedOres = new List<DroppedOreView>();
        private int _droppedOreVariantCounter;
        private bool _pourActive;
        private float _pourRemaining;
        private float _pourTotal;
        private float _pourEmitTimer;
        private int _pourPieces;
        private long _pourGoldDg;
        private int _pourChunksTotal;
        private int _pourChunksEmitted;
        private int _pourTransferredPieces;
        private long _pourTransferredGoldDg;
        private bool _crushActive;
        private int _crushPendingCount;
        private long _crushPendingGoldDg;
        private float _crushRemaining;
        private float _crushTotal;
        private int _announcedMeter;
        private int _visitedStrataMask;
        private int _crystalsFound;
        private bool[] _toolUsed = new bool[ToolCatalog.ToolCount];
        private string _senseText;
        private float _senseRemaining;
        private float _senseDuration;
        private long _shippedGoldDg;
        private bool _godRestored;
        private bool _finaleSeen;
        private bool _introSeen;
        private bool _pendingGodRestore;
        private bool _finaleCutsceneActive;
        private float _finaleCutsceneRemaining;
        private float _finaleCutsceneTotal;

        // Placed torches and ladders (persisted in the save; torches enforce a minimum spacing to prevent light spam).
        // v2.22: each player has their own quota — 10 torches and 5 ladders; the left HUD chip shows what is left.
        public const float MinTorchSpacingMeters = 2.5f;
        public const float LadderHeightMeters = 4.0f;
        public const float LadderWidthMeters = 0.62f;
        public const int TorchLimitPerPlayer = 10;
        public const int LadderLimitPerPlayer = 5;
        /// <summary>v2.30: during handoff the player may step away a little; past this distance from the crusher the
        /// transfer stops and the ore that was not thrown yet stays in the backpack.</summary>
        public const float CrusherPourMaxRange = 4.2f;
        private const int MaxPlacedTorches = 400; // absolute safety cap for old saves / many-player lobbies
        private const int MaxPlacedLadders = 200;
        private readonly List<TorchLight> _torches = new List<TorchLight>();
        private readonly List<int> _torchOwners = new List<int>();
        private readonly List<LadderView> _ladders = new List<LadderView>();
        private readonly List<int> _ladderOwners = new List<int>();
        private float _torchSupportTimer;

        // Assigned by Act01SceneBuilder and serialized in the scene: these references must survive the scene reload
        // (plain private fields without [SerializeField] came back null at runtime, so the crusher/trucks/village did nothing).
        [SerializeField] private YardView _yard;
        [SerializeField] private VillageView _village;
        [SerializeField] private ArtifactStandView _artifactStand;

        public event Action<long, long> GoldChanged;
        public event Action<ToolId> ToolChanged;
        public event Action<HudState> HudStateChanged;
        public event Action ProgressChanged;
        public event Action<int> LevelGained;
        public event Action<int> GoalCompleted;
        public event Action<int> UpgradePurchased;
        public event Action<int> SkillChanged;
        public event Action<string, ToastKind> ToastRequested;
        public event Action EffectsChanged;
        public event Action ToolUnlockChanged;
        public event Action<int, Vector3, bool> BlockDug;
        public event Action<Vector3, float> Exploded;
        public event Action<Vector3, int> Collapsed;
        public event Action<int> ArtifactCollected;
        public event Action<Vector3> CrystalBroken;
        public event Action BackpackChanged;
        /// <summary>Raised for every dig/explosion strike that puts ore into the backpack (pieces, gold value in dg).</summary>
        public event Action<int, long> OreGained;
        /// <summary>Raised the instant the backpack load is handed over to the crusher (pieces, gold value in dg).</summary>
        public event Action<int, long> OreHandedOff;
        public event Action CrushStarted;
        /// <summary>Co-op: another player's crusher started; StageAudio plays a timed loop for this many seconds.</summary>
        public event Action<float> CrushFxStarted;
        /// <summary>Raised when a crusher batch is done: pieces crushed and gold (dg) credited to the wallet.</summary>
        public event Action<int, long> CrushCompleted;
        public event Action GodRestoreRequested;
        public event Action IntroFilmStarted;
        public event Action IntroFilmFinished;
        public event Action TutorialChanged;
        public event Action FinaleCutsceneStarted;
        public event Action FinaleReady;
        public event Action MountainRestored;
        /// <summary>Raised on a co-op client when the host's shared state is applied (used to refresh open menus).</summary>
        public event Action CoopStateChanged;
        /// <summary>Co-op chat line: sender nickname and message text.</summary>
        public event Action<string, string> ChatMessageReceived;
        /// <summary>Co-op feed line: player connected / disconnected (shown bottom-left in the HUD).</summary>
        public event Action<string> CoopFeedReceived;

        /// <summary>Raised when the player talks to the camp merchant: MenuView opens the shop / upgrades screen.</summary>
        public event Action ShopRequested;

        /// <summary>Raised at the camp style pavilion (E): MenuView opens the character customization screen.</summary>
        public event Action StyleRequested;

        public BalanceConfig Balance => _balance;
        public PlayerProgression Progression => _progression;
        public GoalSystem Goals => _goals;
        public ActiveSkills ActiveSkills => _activeSkills;
        public bool IsMenuOpen { get; private set; }
        /// <summary>True while the starting main menu (with the live game world behind it) is waiting for «Играть».</summary>
        public bool FrontEndMenuActive { get; private set; }
        /// <summary>True when a save file was loaded at startup (used for the main menu's «Продолжить» label).</summary>
        public bool HasExistingSave { get; private set; }
        // Legacy UI hooks kept as harmless stubs: the mountain world has no buildable equipment or water sluice.
        public bool IsBuildMode => false;
        public bool IsRemoveMode => false;
        public bool IsSluiceInstalled => false;
        public bool IsSluiceUnlocked => false;
        public void CancelModes() { }
        public bool TryEnterBuildMode() => false;
        public FirstPersonWalker Walker => _walker;
        public Camera PlayerCamera => _playerCamera;
        public NetworkSession Network => _network;

        public WeatherView Weather => _weather;

        public Vector3 StartPosition => _respawnPosition;
        public YardView Yard => _yard;
        public int TorchCount => _torches.Count;
        public int LadderCount => _ladders.Count;
        public IReadOnlyList<TorchLight> Torches => _torches;
        public IReadOnlyList<LadderView> Ladders => _ladders;
        /// <summary>Player id that owns this machine's local placements: host/single-player = 0, co-op clients = peer id.</summary>
        public int LocalOwnerId => _network != null && _network.IsConnectedClient ? Mathf.Max(0, _network.LocalPlayerId) : 0;
        public int LocalTorchCount => CountOwnedTorches(LocalOwnerId);
        public int LocalLadderCount => CountOwnedLadders(LocalOwnerId);
        /// <summary>How many more torches this player may still place (of <see cref="TorchLimitPerPlayer"/>).</summary>
        public int TorchRemaining => Mathf.Max(0, TorchLimitPerPlayer - LocalTorchCount);
        /// <summary>How many more ladders this player may still place (of <see cref="LadderLimitPerPlayer"/>).</summary>
        public int LadderRemaining => Mathf.Max(0, LadderLimitPerPlayer - LocalLadderCount);

        public int CountOwnedTorches(int ownerId)
        {
            int count = 0;
            for (int i = 0; i < _torchOwners.Count; i++)
            {
                if (_torchOwners[i] == ownerId)
                {
                    count++;
                }
            }

            return count;
        }

        public int CountOwnedLadders(int ownerId)
        {
            int count = 0;
            for (int i = 0; i < _ladderOwners.Count; i++)
            {
                if (_ladderOwners[i] == ownerId)
                {
                    count++;
                }
            }

            return count;
        }

        public int GetTorchOwner(int index)
        {
            return index >= 0 && index < _torchOwners.Count ? _torchOwners[index] : 0;
        }

        public int GetLadderOwner(int index)
        {
            return index >= 0 && index < _ladderOwners.Count ? _ladderOwners[index] : 0;
        }

        public bool HasMerchant => _merchant != null;

        public Vector3 MerchantPosition => _merchantPosition;

        /// <summary>Standalone camp style pavilion (v2.26): controls proximity E interaction hint and opening the screen.</summary>
        public bool HasStylePavilion => _hasStylePavilion;

        public Vector3 StylePavilionPosition => _stylePavilionPosition;

        public void ConfigureStylePavilion(Vector3 pavilionPosition, MerchantNpcView styleNpc, Vector3 npcPosition)
        {
            _stylePavilionPosition = pavilionPosition;
            _styleNpc = styleNpc;
            _styleNpcPosition = npcPosition;
            _hasStylePavilion = true;
        }

        public void OpenStylePavilion()
        {
            StyleRequested?.Invoke();
        }

        /// <summary>Stylist NPC at the style pavilion (v2.27): turns to the player, waves and says his phrases.</summary>
        public bool HasStyleNpc => _styleNpc != null;

        public Vector3 StyleNpcPosition => _styleNpcPosition;

        public string StyleNpcPhraseText => _stylePhraseTimer > 0f ? _stylePhraseText : string.Empty;

        /// <summary>What the merchant is saying right now (shown in a speech bubble above his head, not as a side toast).</summary>
        public string MerchantPhraseText => _merchantPhraseTimer > 0f ? _merchantPhraseText : string.Empty;
        public bool IsNetworkHost => _network != null && _network.IsHost;
        public bool IsNetworkClient => _network != null && _network.IsConnectedClient;
        public PlayerTools PlayerTools => _playerTools;
        public MountainView Mountain => _mountain;
        public MountainGrid MtGrid => _grid;
        public long TotalGoldDg => _ledger != null ? _ledger.TotalGoldDg : 0L;
        public long Coins => _ledger != null ? _ledger.Coins : 0L;
        public ToolId SelectedTool => _selectedTool;
        public HudState CurrentHudState => _currentHudState;
        public float PlayTimeSeconds => _playTimeSeconds;
        public NuggetView[] Nuggets => _nuggets;
        public ArtifactView[] Artifacts => _artifacts;
        public float DeepestDepthMeters => _grid != null ? _grid.DeepestDepthMeters : 0f;
        public int BlocksBroken => _grid != null ? _grid.BlocksBroken : 0;
        public int CrystalsFound => _crystalsFound;
        public bool IsSenseActive => _senseRemaining > 0f;
        public string SenseText => _senseRemaining > 0f ? _senseText : null;
        public float SenseRemaining => _senseRemaining;

        // ---- Backpack & processing yard (ore is carried in the backpack and only turns into coins at the crusher)
        public int BackpackCount => _backpackCount;
        public long BackpackGoldDg => _backpackGoldDg;
        public int BackpackCapacity => _progression != null ? _progression.BackpackCapacity : PlayerProgression.BaseBackpackCapacity;
        public bool IsBackpackFull => _backpackCount >= BackpackCapacity;
        public bool IsCrushing => _crushActive;
        public float CrushProgress => _crushActive && _crushTotal > 0f ? 1f - Mathf.Clamp01(_crushRemaining / _crushTotal) : 0f;
        public Vector3 CrusherPosition => _crusherPosition;
        public long BackpackValue => _backpackGoldDg;
        public int CrushPendingCount => _crushPendingCount;
        /// <summary>Shared stock of single-use dynamite charges bought in the merchant shop (v2.23).</summary>
        public int DynamiteCharges => _dynamiteCharges;
        /// <summary>How many dynamite charges were bought in total: every purchase raises the next price (v2.28).</summary>
        public int DynamiteBought => _dynamiteBought;
        /// <summary>Current price of one dynamite charge: base 30 coins + 15 coins per previous purchase.</summary>
        public int DynamitePriceCoins => ToolCatalog.DynamitePrice(_dynamiteBought);
        /// <summary>Ore piles lying on the ground (dynamite overflow beyond the backpack), pickable with bare hands.</summary>
        public IReadOnlyList<DroppedOreView> DroppedOres => _droppedOres;
        public int DroppedOreCount => _droppedOres.Count;
        public int MountainSeed => _grid != null ? _grid.Seed : 0;
        /// <summary>True while the player is handing ore to the crusher; walking away cancels the unthrown remainder.</summary>
        public bool IsPouringCrusher => _pourActive;
        /// <summary>True while the co-op chat TextField has keyboard focus: gameplay input and menus are suppressed.</summary>
        public bool IsChatInputActive => _chatInputActive;
        public void NotifyChatInputActive(bool active) => _chatInputActive = active;
        public float CrusherPourProgress => _pourActive && _pourTotal > 0f ? 1f - Mathf.Clamp01(_pourRemaining / _pourTotal) : 0f;
        /// <summary>Total size of the load planned for the current handoff (v2.30: ore leaves the backpack per thrown chunk).</summary>
        public int PourPieces => _pourActive ? _pourPieces : 0;
        /// <summary>Gold value (dg) of the load planned for the current handoff.</summary>
        public long PourGoldDg => _pourActive ? _pourGoldDg : 0L;
        /// <summary>Pieces already thrown into the hopper during the active handoff.</summary>
        public int PourTransferredPieces => _pourActive ? _pourTransferredPieces : 0;
        /// <summary>Gold value (dg) already thrown into the hopper during the active handoff.</summary>
        public long PourTransferredGoldDg => _pourActive ? _pourTransferredGoldDg : 0L;
        public int PourChunksTotal => _pourActive ? _pourChunksTotal : 0;
        public int PourChunksEmitted => _pourActive ? _pourChunksEmitted : 0;
        public float CrusherLevelMultiplier => _progression != null ? _progression.CrusherSpeedMultiplier : 1f;
        public long ShippedGoldDg => _shippedGoldDg;
        public int FullTrucks => (int)Math.Min(GoalSystem.FinaleTrucks, _shippedGoldDg / GoalSystem.TruckGoldDg);
        public bool GodRestored => _godRestored;
        public bool FinaleSeen => _finaleSeen;
        public bool IntroSeen => _introSeen;
        public bool IsCutsceneActive => _finaleCutsceneActive;
        /// <summary>Intro film (dry village with sad villagers) is playing on the cinematic camera.</summary>
        public bool IntroFilmActive => _introFilmActive;
        /// <summary>Any film on the cinematic camera is playing (intro film, finale village shot or its QA preview): the HUD hides.</summary>
        public bool IsFilmPlaying => _introFilmActive || (_finaleCutsceneActive && _finaleVillagePhaseStarted) || (_village != null && _village.IsPreviewActive);

        /// <summary>Letterbox captions for the live cinematic fly-through films (no video files are shipped).</summary>
        public bool IsCinemaOverlayVisible => _introFilmActive || (_finaleCutsceneActive && _finaleVillagePhaseStarted);

        public string CinemaEyebrow => _introFilmActive ? "АФРИКА · ДЕРЕВНЯ У ПОДНОЖИЯ ГОРЫ" : "ФИНАЛ · ТРИ ФУРЫ УШЛИ";

        public string CinemaCaption
        {
            get
            {
                if (_introFilmActive)
                {
                    float t = Mathf.Max(0f, _introFilmTime);
                    if (t < 3.0f) return "Африка. Деревня без воды уже третий сезон.";
                    if (t < 5.5f) return "Колодец сухой. А рядом — гора, в которой золото.";
                    return "Контора «GoldTon» обещает воду. В обмен на золото.";
                }

                if (_finaleCutsceneActive && _finaleVillagePhaseStarted)
                {
                    float t = Mathf.Max(0f, (FinaleCutsceneSeconds - _finaleCutsceneRemaining) - FinaleVillageSwitchSeconds);
                    if (t < 3.0f) return "Три фуры ушли на север. В деревню пришла вода.";
                    if (t < 6.0f) return "Вода вернулась в деревню.";
                    return "«Золото — колонизаторам. Вода — вам. Гора снова моя».";
                }

                return string.Empty;
            }
        }
        public float IntroFilmProgress => _introFilmActive ? Mathf.Clamp01(_introFilmTime / IntroFilmSeconds) : 1f;
        /// <summary>Step of the small coach-mark tip (0 pick controls, 1 backpack, 2 keys, 3 money, 4 all done).</summary>
        public int TutorialStep => _tutorialStep;
        public bool HasTutorialTip => _tutorialStep >= 0 && _tutorialStep < 4;
        public bool HasPendingGodRestore => _pendingGodRestore;
        public float FinaleCutsceneProgress => _finaleCutsceneActive && _finaleCutsceneTotal > 0f ? 1f - Mathf.Clamp01(_finaleCutsceneRemaining / _finaleCutsceneTotal) : 0f;

        public void Configure(
            BalanceConfig balance,
            FirstPersonWalker walker,
            PlayerTools playerTools,
            Camera playerCamera,
            MountainView mountain,
            StageFx fx,
            NuggetView[] nuggets,
            ArtifactView[] artifacts)
        {
            _balance = balance;
            _walker = walker;
            _playerTools = playerTools;
            _playerCamera = playerCamera;
            _mountain = mountain;
            _fx = fx;
            _nuggets = nuggets ?? Array.Empty<NuggetView>();
            _artifacts = artifacts ?? Array.Empty<ArtifactView>();
        }

        public void ConfigureRespawn(Vector3 position, float yawDegrees)
        {
            _respawnPosition = position;
            _respawnYaw = yawDegrees;
        }

        public void ConfigureDynamite(GameObject template, Transform dynamicRoot)
        {
            _dynamiteTemplate = template;
            _dynamicRoot = dynamicRoot;
        }

        public void ConfigurePlaceables(GameObject torchTemplate, GameObject ladderTemplate)
        {
            _torchTemplate = torchTemplate;
            _ladderTemplate = ladderTemplate;
        }

        /// <summary>Pause menu «Вернуться на старт»: free teleport back to the respawn point (stuck rescue, keeps all resources).</summary>
        public void ReturnToStartPosition()
        {
            if (_walker == null)
            {
                return;
            }

            _walker.RestorePose(_respawnPosition, _respawnYaw, 0f);
            SaveNow(false);
            ToastRequested?.Invoke("Возврат на старт — ресурсы, улучшения и прогресс сохранены", ToastKind.Default);
        }

        public void ConfigureYard(YardView yard, Vector3 crusherPosition)
        {
            _yard = yard;
            _crusherPosition = crusherPosition;
        }

        public void ConfigureArtifactStand(ArtifactStandView artifactStand)
        {
            _artifactStand = artifactStand;
            RefreshArtifactBoost();
        }

        /// <summary>Local nickname for co-op (stored in PlayerPrefs by NetworkSession).</summary>
        public string LocalNickname => _network != null ? _network.Nickname : "Шахтёр";

        public void SetLocalNickname(string nickname)
        {
            if (_network != null)
            {
                _network.Nickname = nickname;
            }
        }

        /// <summary>Local co-op character customization (v2.24): skin tone, eyes, hair, headwear and uniform colour.</summary>
        public CharacterLook LocalLook => _network != null ? _network.Look : CharacterLook.Default;

        public void SetLocalLook(CharacterLook look)
        {
            if (_network != null)
            {
                _network.Look = look;
            }
        }

        public void ConfigureMerchant(MerchantNpcView merchant, Vector3 position)
        {
            _merchant = merchant;
            _merchantPosition = position;
        }

        /// <summary>
        /// Player pressed E at the merchant: he waves, says the next shop phrase (toast) and the shop / upgrades screen
        /// is requested. Upgrades are sold only here; Tab no longer opens the shop remotely.
        /// </summary>
        public void TalkToMerchant()
        {
            if (_merchant == null)
            {
                return;
            }

            _merchant.Wave();
            string phrase = MerchantPhrases[_merchantTalkIndex % MerchantPhrases.Length];
            _merchantTalkIndex++;
            // The phrase appears in a speech bubble above the merchant's head (HudView projects his world position
            // onto the screen); it stays there for a while, so it is visible again as soon as the shop closes.
            _merchantPhraseText = phrase;
            _merchantPhraseTimer = 6.0f;
            // Feedback 18.12.2026: the shop opens IMMEDIATELY on E — no waiting delay.
            _shopOpenDelay = 0f;
            ShopRequested?.Invoke();
        }

        /// <summary>
        /// Player pressed E at the stylist in the style pavilion: he waves, says the next style phrase (shown in the
        /// bubble above his head, like the merchant) and the character customization screen opens immediately.
        /// </summary>
        public void TalkToStyleNpc()
        {
            if (_styleNpc == null)
            {
                OpenStylePavilion();
                return;
            }

            _styleNpc.Wave();
            string phrase = StyleNpcPhrases[_styleTalkIndex % StyleNpcPhrases.Length];
            _styleTalkIndex++;
            _stylePhraseText = phrase;
            _stylePhraseTimer = 6.0f;
            StyleRequested?.Invoke();
        }

        /// <summary>Pressed Tab outside the merchant: reminds the player that upgrades are sold only in the camp shop.</summary>
        public void NotifyShopOnlyHint()
        {
            if (_shopHintCooldown > 0f)
            {
                return;
            }

            _shopHintCooldown = 2.5f;
            ToastRequested?.Invoke("Улучшения продаются только в лавке торговца в лагере — подойди и нажми E", ToastKind.Default);
        }

        public void ConfigureStory(VillageView village)
        {
            _village = village;
        }

        /// <summary>
        /// Rotation of a placed dynamite charge: the bundle lies flat on the surface (its sticks run along the surface
        /// tangent, local Z = surface normal), with a slight deterministic yaw so charges do not all look identical.
        /// </summary>
        public static Quaternion ComputeDynamiteRotation(Vector3 normal, Vector3 position)
        {
            if (normal.sqrMagnitude < 0.0001f)
            {
                normal = Vector3.up;
            }

            normal.Normalize();
            Vector3 tangent = Vector3.ProjectOnPlane(Vector3.forward, normal);
            if (tangent.sqrMagnitude < 0.01f)
            {
                tangent = Vector3.ProjectOnPlane(Vector3.right, normal);
            }

            if (tangent.sqrMagnitude < 0.0001f)
            {
                tangent = Vector3.right;
            }

            tangent.Normalize();
            float yawOffset = (Mathf.Repeat((position.x * 37.7f) + (position.z * 19.3f) + (position.y * 11.1f), 50f) - 25f) * 0.5f;
            Vector3 lying = Quaternion.AngleAxis(yawOffset, normal) * tangent;
            return Quaternion.LookRotation(normal, lying);
        }

        /// <summary>Spawns the dynamite charge visual (template authored in the scene) lying on the surface at a world point.</summary>
        public GameObject SpawnDynamiteCharge(Vector3 position)
        {
            return SpawnDynamiteCharge(position, Vector3.up);
        }

        public GameObject SpawnDynamiteCharge(Vector3 position, Vector3 normal)
        {
            if (_dynamiteTemplate == null)
            {
                return null;
            }

            if (normal.sqrMagnitude < 0.0001f)
            {
                normal = Vector3.up;
            }

            normal.Normalize();
            Quaternion rotation = ComputeDynamiteRotation(normal, position);
            GameObject charge = Instantiate(_dynamiteTemplate, position, rotation, _dynamicRoot != null ? _dynamicRoot : transform);
            charge.transform.rotation = rotation;
            charge.SetActive(true);
            if (_network != null)
            {
                if (_network.IsConnectedClient)
                {
                    _network.SendDynamitePlaced(position, normal);
                }
                else
                {
                    _network.OnLocalDynamitePlaced(position, normal);
                }
            }

            return charge;
        }

        /// <summary>Client: another player placed dynamite — spawn the same visual charge lying on the surface.</summary>
        public GameObject SpawnRemoteDynamiteCharge(Vector3 position)
        {
            return SpawnRemoteDynamiteCharge(position, Vector3.up);
        }

        public GameObject SpawnRemoteDynamiteCharge(Vector3 position, Vector3 normal)
        {
            if (_dynamiteTemplate == null)
            {
                return null;
            }

            if (normal.sqrMagnitude < 0.0001f)
            {
                normal = Vector3.up;
            }

            normal.Normalize();
            Quaternion rotation = ComputeDynamiteRotation(normal, position);
            GameObject charge = Instantiate(_dynamiteTemplate, position, rotation, _dynamicRoot != null ? _dynamicRoot : transform);
            charge.transform.rotation = rotation;
            charge.name = "RemoteDynamite";
            charge.SetActive(true);
            charge.AddComponent<DynamiteVisual>().Configure(ToolCatalog.DynamiteFuseSeconds + 0.15f);
            return charge;
        }

        /// <summary>True when a torch at this point would break the 2.5 m spacing rule (no light spam in one spot).</summary>
        public bool IsTooCloseToTorch(Vector3 position)
        {
            float limitSq = MinTorchSpacingMeters * MinTorchSpacingMeters;
            for (int i = 0; i < _torches.Count; i++)
            {
                TorchLight torch = _torches[i];
                if (torch != null && (torch.transform.position - position).sqrMagnitude < limitSq)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Places a torch at a world point (oriented along the surface normal). Enforces spacing and this player's quota (10).</summary>
        public bool TryPlaceTorch(Vector3 position, Vector3 normal)
        {
            return TryPlaceTorchForOwner(position, normal, LocalOwnerId);
        }

        /// <summary>Host: a co-op client asked to place a torch — validate against that client's own quota (10) and broadcast it.</summary>
        public void NetHostHandleTorchRequest(int requesterId, Vector3 position, Vector3 normal)
        {
            TryPlaceTorchForOwner(position, normal, Mathf.Max(0, requesterId));
        }

        private bool TryPlaceTorchForOwner(Vector3 position, Vector3 normal, int ownerId)
        {
            if (_torchTemplate == null)
            {
                return false;
            }

            if (normal.sqrMagnitude < 0.0001f)
            {
                normal = Vector3.up;
            }

            normal.Normalize();
            if (IsTooCloseToTorch(position))
            {
                ToastRequested?.Invoke("Слишком близко к другому факелу — между факелами нужно не меньше 2,5 м", ToastKind.Default);
                return false;
            }

            if (CountOwnedTorches(ownerId) >= TorchLimitPerPlayer)
            {
                ToastRequested?.Invoke($"Лимит факелов: {TorchLimitPerPlayer} на игрока — уберите лишний факел (E)", ToastKind.Default);
                return false;
            }

            if (_torches.Count >= MaxPlacedTorches)
            {
                ToastRequested?.Invoke("Достигнут предел факелов на этой карте", ToastKind.Default);
                return false;
            }

            if (_network != null && _network.IsConnectedClient)
            {
                // Co-op client: the host validates and broadcasts TORCH|ownerId to all players (shared torches).
                _network.SendTorchRequest(position, normal);
                return true;
            }

            if (!SpawnTorchObject(position, normal, ownerId))
            {
                return false;
            }

            ToastRequested?.Invoke("Факел установлен", ToastKind.Default);
            _network?.OnLocalTorchPlaced(position, normal, ownerId);
            SaveNow(false);
            return true;
        }

        /// <summary>Client: host placed a torch (or confirmed ours) — spawn it locally with its owner id and show the toast.</summary>
        public void ApplyNetworkTorch(Vector3 position, Vector3 normal, int ownerId = 0)
        {
            if (_network == null || !_network.IsConnectedClient || IsTooCloseToTorch(position))
            {
                return;
            }

            if (SpawnTorchObject(position, normal, ownerId))
            {
                ToastRequested?.Invoke("Факел установлен", ToastKind.Default);
            }
        }

        private bool SpawnTorchObject(Vector3 position, Vector3 normal, int ownerId)
        {
            if (_torchTemplate == null)
            {
                return false;
            }

            if (normal.sqrMagnitude < 0.0001f)
            {
                normal = Vector3.up;
            }

            normal.Normalize();
            GameObject torchObject = Instantiate(_torchTemplate, position, Quaternion.FromToRotation(Vector3.up, normal), _dynamicRoot != null ? _dynamicRoot : transform);
            torchObject.name = "Torch_" + _torches.Count;
            torchObject.SetActive(true);
            TorchLight torch = torchObject.GetComponent<TorchLight>();
            if (torch == null)
            {
                Destroy(torchObject);
                return false;
            }

            _torches.Add(torch);
            _torchOwners.Add(ownerId);
            return true;
        }

        /// <summary>Places a 4 m ladder with its base at basePosition, leaning on a wall whose outward normal is horizontal (5 per player).</summary>
        public bool TryPlaceLadder(Vector3 basePosition, Vector3 outwardNormal)
        {
            return TryPlaceLadderForOwner(basePosition, outwardNormal, LocalOwnerId);
        }

        /// <summary>Host: a co-op client asked to place a ladder — validate against that client's own quota (5) and broadcast it.</summary>
        public void NetHostHandleLadderRequest(int requesterId, Vector3 basePosition, Vector3 outwardNormal)
        {
            TryPlaceLadderForOwner(basePosition, outwardNormal, Mathf.Max(0, requesterId));
        }

        private bool TryPlaceLadderForOwner(Vector3 basePosition, Vector3 outwardNormal, int ownerId)
        {
            if (_ladderTemplate == null)
            {
                return false;
            }

            outwardNormal.y = 0f;
            if (outwardNormal.sqrMagnitude < 0.01f)
            {
                return false;
            }

            outwardNormal.Normalize();
            for (int i = 0; i < _ladders.Count; i++)
            {
                LadderView other = _ladders[i];
                if (other != null && (other.BasePosition - basePosition).sqrMagnitude < 0.36f)
                {
                    ToastRequested?.Invoke("Слишком близко к другой лестнице", ToastKind.Default);
                    return false;
                }
            }

            if (CountOwnedLadders(ownerId) >= LadderLimitPerPlayer)
            {
                ToastRequested?.Invoke($"Лимит лестниц: {LadderLimitPerPlayer} на игрока — уберите лишнюю лестницу (E)", ToastKind.Default);
                return false;
            }

            if (_ladders.Count >= MaxPlacedLadders)
            {
                ToastRequested?.Invoke("Достигнут предел лестниц на этой карте", ToastKind.Default);
                return false;
            }

            if (_network != null && _network.IsConnectedClient)
            {
                // Co-op client: the host validates and broadcasts LADDER|ownerId to all players (shared ladders).
                _network.SendLadderRequest(basePosition, outwardNormal);
                return true;
            }

            if (!SpawnLadderObject(basePosition, outwardNormal, ownerId))
            {
                return false;
            }

            ToastRequested?.Invoke("Лестница установлена — идите к ней и нажмите W, чтобы забраться", ToastKind.Default);
            _network?.OnLocalLadderPlaced(basePosition, outwardNormal, ownerId);
            SaveNow(false);
            return true;
        }

        /// <summary>Client: host placed a ladder (or confirmed ours) — spawn it locally with its owner id so everyone can see and climb it.</summary>
        public void ApplyNetworkLadder(Vector3 basePosition, Vector3 outwardNormal, int ownerId = 0)
        {
            if (_network == null || !_network.IsConnectedClient)
            {
                return;
            }

            outwardNormal.y = 0f;
            if (outwardNormal.sqrMagnitude < 0.0001f)
            {
                outwardNormal = Vector3.back;
            }

            outwardNormal.Normalize();
            for (int i = 0; i < _ladders.Count; i++)
            {
                LadderView other = _ladders[i];
                if (other != null && (other.BasePosition - basePosition).sqrMagnitude < 0.04f)
                {
                    return;
                }
            }

            if (SpawnLadderObject(basePosition, outwardNormal, ownerId))
            {
                ToastRequested?.Invoke("Лестница установлена — идите к ней и нажмите W, чтобы забраться", ToastKind.Default);
            }
        }

        /// <summary>Client join: drop any placeables loaded from the local single-player save before the host's list arrives.</summary>
        public void ResetPlaceablesForJoin()
        {
            ClearPlaceables();
        }

        /// <summary>Removes a placed torch (aim + E). Host/single-player removes immediately and broadcasts; a client asks the host.</summary>
        public bool TryRemoveTorch(TorchLight torch)
        {
            if (torch == null)
            {
                return false;
            }

            Vector3 position = torch.transform.position;
            if (_network != null && _network.IsConnectedClient)
            {
                _network.SendTorchRemoveRequest(position);
                return true;
            }

            int index = _torches.IndexOf(torch);
            if (index < 0)
            {
                return false;
            }

            _torches.RemoveAt(index);
            if (index < _torchOwners.Count)
            {
                _torchOwners.RemoveAt(index);
            }

            if (torch != null)
            {
                Destroy(torch.gameObject);
            }

            ToastRequested?.Invoke("Факел убран", ToastKind.Default);
            _network?.OnLocalTorchRemoved(position);
            SaveNow(false);
            return true;
        }

        /// <summary>Host: a client asked to remove the torch at this position.</summary>
        public void NetHostHandleTorchRemove(Vector3 position)
        {
            TorchLight best = null;
            float bestSq = 0.45f * 0.45f;
            for (int i = 0; i < _torches.Count; i++)
            {
                TorchLight torch = _torches[i];
                if (torch == null)
                {
                    continue;
                }

                float sq = (torch.transform.position - position).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = torch;
                }
            }

            if (best != null)
            {
                TryRemoveTorch(best);
            }
        }

        /// <summary>Client: host removed the torch at this position — remove it locally too.</summary>
        public void ApplyNetworkTorchRemoved(Vector3 position)
        {
            if (_network == null || !_network.IsConnectedClient)
            {
                return;
            }

            int bestIndex = -1;
            float bestSq = 0.45f * 0.45f;
            for (int i = 0; i < _torches.Count; i++)
            {
                TorchLight torch = _torches[i];
                if (torch == null)
                {
                    continue;
                }

                float sq = (torch.transform.position - position).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0)
            {
                TorchLight torch = _torches[bestIndex];
                _torches.RemoveAt(bestIndex);
                if (bestIndex < _torchOwners.Count)
                {
                    _torchOwners.RemoveAt(bestIndex);
                }

                if (torch != null)
                {
                    Destroy(torch.gameObject);
                }

                ToastRequested?.Invoke("Факел убран", ToastKind.Default);
            }
        }

        /// <summary>Removes a placed ladder (aim + E). Host/single-player removes immediately and broadcasts; a client asks the host.</summary>
        public bool TryRemoveLadder(LadderView ladder)
        {
            if (ladder == null)
            {
                return false;
            }

            Vector3 position = ladder.BasePosition;
            if (_network != null && _network.IsConnectedClient)
            {
                _network.SendLadderRemoveRequest(position);
                return true;
            }

            int index = _ladders.IndexOf(ladder);
            if (index < 0)
            {
                return false;
            }

            _ladders.RemoveAt(index);
            if (index < _ladderOwners.Count)
            {
                _ladderOwners.RemoveAt(index);
            }

            if (ladder != null)
            {
                Destroy(ladder.gameObject);
            }

            ToastRequested?.Invoke("Лестница убрана", ToastKind.Default);
            _network?.OnLocalLadderRemoved(position);
            SaveNow(false);
            return true;
        }

        /// <summary>Host: a client asked to remove the ladder at this base position.</summary>
        public void NetHostHandleLadderRemove(Vector3 position)
        {
            LadderView best = null;
            float bestSq = 0.6f * 0.6f;
            for (int i = 0; i < _ladders.Count; i++)
            {
                LadderView ladder = _ladders[i];
                if (ladder == null)
                {
                    continue;
                }

                float sq = (ladder.BasePosition - position).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    best = ladder;
                }
            }

            if (best != null)
            {
                TryRemoveLadder(best);
            }
        }

        /// <summary>Client: host removed the ladder at this base position — remove it locally too.</summary>
        public void ApplyNetworkLadderRemoved(Vector3 position)
        {
            if (_network == null || !_network.IsConnectedClient)
            {
                return;
            }

            int bestIndex = -1;
            float bestSq = 0.6f * 0.6f;
            for (int i = 0; i < _ladders.Count; i++)
            {
                LadderView ladder = _ladders[i];
                if (ladder == null)
                {
                    continue;
                }

                float sq = (ladder.BasePosition - position).sqrMagnitude;
                if (sq <= bestSq)
                {
                    bestSq = sq;
                    bestIndex = i;
                }
            }

            if (bestIndex >= 0)
            {
                LadderView ladder = _ladders[bestIndex];
                _ladders.RemoveAt(bestIndex);
                if (bestIndex < _ladderOwners.Count)
                {
                    _ladderOwners.RemoveAt(bestIndex);
                }

                if (ladder != null)
                {
                    Destroy(ladder.gameObject);
                }

                ToastRequested?.Invoke("Лестница убрана", ToastKind.Default);
            }
        }

        private bool SpawnLadderObject(Vector3 basePosition, Vector3 outwardNormal, int ownerId)
        {
            if (_ladderTemplate == null)
            {
                return false;
            }

            outwardNormal.y = 0f;
            if (outwardNormal.sqrMagnitude < 0.0001f)
            {
                outwardNormal = Vector3.back;
            }

            outwardNormal.Normalize();
            GameObject ladderObject = Instantiate(_ladderTemplate, basePosition, Quaternion.LookRotation(outwardNormal, Vector3.up), _dynamicRoot != null ? _dynamicRoot : transform);
            ladderObject.name = "Ladder_" + _ladders.Count;
            ladderObject.SetActive(true);
            LadderView ladder = ladderObject.GetComponent<LadderView>();
            if (ladder == null)
            {
                Destroy(ladderObject);
                return false;
            }

            _ladders.Add(ladder);
            _ladderOwners.Add(ownerId);
            return true;
        }

        private void ClearPlaceables()
        {
            for (int i = 0; i < _torches.Count; i++)
            {
                if (_torches[i] != null)
                {
                    Destroy(_torches[i].gameObject);
                }
            }

            for (int i = 0; i < _ladders.Count; i++)
            {
                if (_ladders[i] != null)
                {
                    Destroy(_ladders[i].gameObject);
                }
            }

            _torches.Clear();
            _torchOwners.Clear();
            _ladders.Clear();
            _ladderOwners.Clear();
        }

        private void RestorePlaceables(SaveData data)
        {
            ClearPlaceables();
            if (data.placedTorches != null)
            {
                for (int i = 0; i + 5 < data.placedTorches.Length && _torches.Count < MaxPlacedTorches; i += 6)
                {
                    SpawnTorchObject(
                        new Vector3(data.placedTorches[i], data.placedTorches[i + 1], data.placedTorches[i + 2]),
                        new Vector3(data.placedTorches[i + 3], data.placedTorches[i + 4], data.placedTorches[i + 5]),
                        0);
                }
            }

            if (data.placedLadders != null)
            {
                for (int i = 0; i + 5 < data.placedLadders.Length && _ladders.Count < MaxPlacedLadders; i += 6)
                {
                    SpawnLadderObject(
                        new Vector3(data.placedLadders[i], data.placedLadders[i + 1], data.placedLadders[i + 2]),
                        new Vector3(data.placedLadders[i + 3], data.placedLadders[i + 4], data.placedLadders[i + 5]),
                        0);
                }
            }
        }

        private float[] EncodeTorches()
        {
            var result = new float[_torches.Count * 6];
            for (int i = 0; i < _torches.Count; i++)
            {
                TorchLight torch = _torches[i];
                if (torch == null)
                {
                    continue;
                }

                Vector3 p = torch.transform.position;
                Vector3 n = torch.transform.up;
                int o = i * 6;
                result[o] = p.x; result[o + 1] = p.y; result[o + 2] = p.z;
                result[o + 3] = n.x; result[o + 4] = n.y; result[o + 5] = n.z;
            }

            return result;
        }

        private float[] EncodeLadders()
        {
            var result = new float[_ladders.Count * 6];
            for (int i = 0; i < _ladders.Count; i++)
            {
                LadderView ladder = _ladders[i];
                if (ladder == null)
                {
                    continue;
                }

                Vector3 p = ladder.BasePosition;
                Vector3 n = ladder.OutwardNormal;
                int o = i * 6;
                result[o] = p.x; result[o + 1] = p.y; result[o + 2] = p.z;
                result[o + 3] = n.x; result[o + 4] = n.y; result[o + 5] = n.z;
            }

            return result;
        }

        // ------------------------------------------------------------------ Tools

        public bool IsToolUnlocked(ToolId tool)
        {
            if (_qaAllTools)
            {
                return true;
            }

            switch (tool)
            {
                case ToolId.Hands:
                case ToolId.Pick:
                case ToolId.Dynamite:
                    // Dynamite is always selectable; each placement consumes a charge bought in the merchant shop.
                    return true;
                case ToolId.Jackhammer:
                case ToolId.Drill:
                case ToolId.Cutter:
                    // v2.31: tools unlock through any of their separate stat cards (first level of power / radius / speed).
                    return _progression != null && _progression.GetToolLevelTotal(tool) >= 1;
                default:
                    return false;
            }
        }

        public void SelectTool(ToolId tool)
        {
            if ((int)tool < 0 || (int)tool >= ToolCatalog.ToolCount)
            {
                throw new ArgumentOutOfRangeException(nameof(tool));
            }

            if (!IsToolUnlocked(tool) || _selectedTool == tool)
            {
                return;
            }

            _selectedTool = tool;
            ApplyBonuses();
            ToolChanged?.Invoke(tool);
        }

        public void CycleTool(int direction)
        {
            int count = ToolOrder.Length;
            int index = Array.IndexOf(ToolOrder, _selectedTool);
            for (int step = 1; step <= count; step++)
            {
                int next = (((index + (direction * step)) % count) + count) % count;
                if (IsToolUnlocked(ToolOrder[next]))
                {
                    SelectTool(ToolOrder[next]);
                    return;
                }
            }
        }

        public float GetToolCycleSeconds(ToolId tool)
        {
            float baseCycle = ToolCatalog.BaseCycleSeconds(tool);
            if (baseCycle <= 0f)
            {
                return 0f;
            }

            int speedBp = _progression.GetToolSpeedBp(tool) + ToolSpeedBonusBp;
            return EconomyRules.CalculateDurationSeconds(baseCycle, Math.Max(0, speedBp));
        }

        public float GetToolPower(ToolId tool)
        {
            return ToolCatalog.BasePower(tool) * (1f + (_progression.GetToolPowerBp(tool) / 10000f));
        }

        public float GetToolRadius(ToolId tool)
        {
            if (tool == ToolId.Dynamite)
            {
                return ToolCatalog.BaseRadius(tool) * (1f + (_progression.DynamiteRadiusBp / 10000f));
            }

            return ToolCatalog.BaseRadius(tool) * (1f + (_progression.GetToolRadiusBp(tool) / 10000f));
        }

        /// <summary>Cooldown after a heavy pickaxe strike: 3.0 s at start, -0.25 s per «Кирка · Скорость» level, -0.1 s per «Крепкий замах» rank.</summary>
        public float GetHeavyCooldownSeconds()
        {
            float seconds = ToolCatalog.HeavyCooldownBaseSeconds
                - (_progression.GetUpgradeLevel(PlayerProgression.PickSpeedUpgradeIndex) * ToolCatalog.HeavyCooldownPerPickLevel)
                - (_progression.GetSkillRank(1) * ToolCatalog.HeavyCooldownPerSwingRank);
            return Mathf.Max(ToolCatalog.HeavyCooldownMinSeconds, seconds);
        }

        public float GetDynamiteCooldownSeconds()
        {
            int bp = _progression.DynamiteCooldownReductionBp + ToolSpeedBonusBp;
            return ToolCatalog.DynamiteBaseCooldownSeconds / (1f + (bp / 10000f));
        }

        public int ToolSpeedBonusBp => _activeSkills != null ? _activeSkills.ToolSpeedBonusBp : 0;

        /// <summary>Returns true once per tool: the first use of a tool awards +30 XP.</summary>
        public bool NotifyToolFirstUse(ToolId tool)
        {
            int index = (int)tool;
            if (index < 0 || index >= _toolUsed.Length || _toolUsed[index])
            {
                return false;
            }

            _toolUsed[index] = true;
            if (_network != null && _network.IsConnectedClient)
            {
                // Co-op client: the shared first-use XP must be granted by the host so every player gets it.
                _network.SendToolFirstUse(index);
                return false;
            }

            GrantXp(_balance.XpFirstToolUse);
            _network?.NotifyLocalStateChanged();
            return true;
        }

        public void Notify(string message)
        {
            if (!string.IsNullOrEmpty(message))
            {
                ToastRequested?.Invoke(message, ToastKind.Default);
            }
        }

        public void Notify(HudState state)
        {
            if (state == null || HudState.HasSamePresentation(_currentHudState, state))
            {
                return;
            }

            _currentHudState = state;
            HudStateChanged?.Invoke(state);
        }

        public void NotifyMenuOpen(bool isOpen)
        {
            IsMenuOpen = isOpen;
        }

        // ------------------------------------------------------------------ Digging / explosions

        /// <summary>
        /// Applies one tool strike (or explosion) to the mountain and processes everything it yields.
        /// diggerId: 0 = the host itself, >0 = co-op client peer id whose DIGREQ is being applied; ore from a client's
        /// strike goes to that client's own backpack (delivered with the broadcast DIG event), not into the host's.
        /// </summary>
        public DigResult Strike(Vector3 center, float radius, float power, ToolId tool = ToolId.Pick, bool heavy = false, bool explosion = false, int diggerId = 0)
        {
            if (_mountain == null || _grid == null)
            {
                return new DigResult();
            }

            // Co-op client: the host is authoritative. Ask it to apply the strike; the world changes when the host's
            // DIG event comes back (and all peers apply the exact same deterministic Dig call in the same order).
            if (_network != null && _network.IsConnectedClient)
            {
                _network.SendDigRequest(center, radius, power, tool, heavy, explosion);
                return new DigResult();
            }

            DigResult result = _mountain.Dig(center, radius, power, tool);
            if (!result.AnyChange)
            {
                return result;
            }

            int material = result.FirstMaterial >= 0 ? result.FirstMaterial : (int)RockMaterial.Soil;
            if (result.VeinVoxels > 0) material = (int)RockMaterial.GoldVein;
            else if (result.CrystalVoxels > 0) material = (int)RockMaterial.Crystal;
            else if (result.HeartVoxels > 0) material = (int)RockMaterial.HeartGold;

            if (_fx != null)
            {
                if (explosion)
                {
                    _fx.PlayExplosion(center);
                }
                else
                {
                    _fx.PlayDig(center, material, heavy ? 1.5f : (radius > 0.5f ? 1.25f : 1f));
                }

                if (RockCatalog.IsOre((RockMaterial)material))
                {
                    _fx.PlayGold(center);
                }
            }

            if (_walker != null && explosion)
            {
                _walker.AddShake(0.16f, 0.45f);
            }

            ProcessDigResult(result, center, material, heavy, explosion, diggerId);
            _network?.OnLocalStrikeApplied(center, radius, power, tool, heavy, explosion, diggerId);
            return result;
        }

        /// <summary>
        /// Co-op client: applies a DIG event broadcast by the host to the local mountain (visuals & world). If the event
        /// belongs to this client (ownerId == LocalPlayerId), the ore it produced goes into this client's own backpack.
        /// </summary>
        public void ApplyNetworkDig(Vector3 center, float radius, float power, ToolId tool, bool heavy, bool explosion, int ownerId = 0)
        {
            if (_mountain == null || _grid == null || (_network != null && _network.IsHost))
            {
                return;
            }

            DigResult result = _mountain.Dig(center, radius, power, tool);
            if (!result.AnyChange)
            {
                return;
            }

            int material = result.FirstMaterial >= 0 ? result.FirstMaterial : (int)RockMaterial.Soil;
            if (result.VeinVoxels > 0) material = (int)RockMaterial.GoldVein;
            else if (result.CrystalVoxels > 0) material = (int)RockMaterial.Crystal;
            else if (result.HeartVoxels > 0) material = (int)RockMaterial.HeartGold;
            if (_fx != null)
            {
                if (explosion)
                {
                    _fx.PlayExplosion(center);
                }
                else
                {
                    _fx.PlayDig(center, material, heavy ? 1.5f : (radius > 0.5f ? 1.25f : 1f));
                }

                if (RockCatalog.IsOre((RockMaterial)material))
                {
                    _fx.PlayGold(center);
                }
            }

            if (_walker != null && explosion)
            {
                _walker.AddShake(0.16f, 0.45f);
            }

            if (result.CollapsedVoxels >= 12)
            {
                _walker?.AddShake(0.12f, 0.35f);
            }

            // Per-player backpacks in co-op: the client that swung receives the ore produced by its own strike.
            if (_network != null && _network.IsConnectedClient && ownerId == _network.LocalPlayerId)
            {
                AddOreToLocalBackpack(result, center);
            }

            FlushBackpackOverflowToast();
        }

        private void FlushBackpackOverflowToast()
        {
            if (!string.IsNullOrEmpty(_pendingBackpackOverflowToast))
            {
                string message = _pendingBackpackOverflowToast;
                _pendingBackpackOverflowToast = null;
                ToastRequested?.Invoke(message, ToastKind.Default);
            }
        }

        /// <summary>
        /// Puts the ore produced by a strike into this player's own backpack (bonuses baked in), never above capacity.
        /// v2.28: whatever does not fit falls to the ground at <paramref name="dropCenter"/> as a pickable ore pile.
        /// </summary>
        private void AddOreToLocalBackpack(DigResult result, Vector3 dropCenter = default)
        {
            bool oreStrike = result.VeinVoxels > 0 || result.CrystalVoxels > 0 || result.HeartVoxels > 0;
            int orePieces = result.RemovedVoxels + result.CollapsedVoxels;
            if (result.GoldDg <= 0L && orePieces <= 0)
            {
                return;
            }

            _pendingBackpackOverflowToast = null;
            int capacity = Mathf.Max(1, BackpackCapacity);
            int freeSpace = Mathf.Max(0, capacity - _backpackCount);
            int acceptedPieces = Mathf.Min(orePieces, freeSpace);
            int bonusBp = _progression.RockGoldBp + (oreStrike ? _progression.VeinGoldBp : 0);
            long oreValue = result.GoldDg > 0L ? EconomyRules.CalculateCreditedDg(result.GoldDg, bonusBp, false) : 0L;
            long acceptedValue = orePieces > 0 && acceptedPieces < orePieces
                ? (long)Math.Round(oreValue * (acceptedPieces / (double)orePieces), MidpointRounding.AwayFromZero)
                : oreValue;
            int rejectedPieces = Mathf.Max(0, orePieces - acceptedPieces);
            long rejectedValue = Math.Max(0L, oreValue - acceptedValue);

            if (acceptedPieces > 0 || acceptedValue > 0L)
            {
                _backpackCount += acceptedPieces;
                _backpackGoldDg += acceptedValue;
                BackpackChanged?.Invoke();
                OreGained?.Invoke(acceptedPieces, acceptedValue);
            }

            if (rejectedPieces > 0)
            {
                // v2.28: dynamite blasts (and huge strikes) can yield far more ore than fits into the backpack — the
                // remainder is not lost: it spills onto the ground as a pickable ore pile at the blast site.
                SpawnDroppedOreAt(dropCenter, rejectedPieces, rejectedValue);
                _pendingBackpackOverflowToast = acceptedPieces > 0
                    ? $"Рюкзак полон — {acceptedPieces} шт. в рюкзак, {rejectedPieces} шт. упало на землю (подберите)"
                    : $"Рюкзак полон — {rejectedPieces} шт. руды упало на землю (подберите)";
            }

            if (result.CollapsedVoxels > 0 && result.CollapsedGoldDg > 0L && acceptedPieces >= result.CollapsedVoxels)
            {
                ToastRequested?.Invoke($"Обвал! +{result.CollapsedVoxels} руды в рюкзак", ToastKind.Default);
            }
        }

        private void ProcessDigResult(DigResult result, Vector3 center, int material, bool heavy, bool explosion, int diggerId = 0)
        {
            bool oreStrike = result.VeinVoxels > 0 || result.CrystalVoxels > 0 || result.HeartVoxels > 0;

            // Ore goes into the digger's backpack (with skill/luck bonuses baked in); coins appear only after crushing.
            // Host's own strikes (diggerId == 0) fill the host's backpack; a client's strike fills that client's own
            // backpack when the client receives the broadcast DIG event (so the host's backpack is untouched).
            if (diggerId == 0)
            {
                AddOreToLocalBackpack(result, center);
                if ((result.VeinVoxels > 0 || result.CrystalVoxels > 0 || result.HeartVoxels > 0) && (result.GoldDg > 0L || result.RemovedVoxels + result.CollapsedVoxels > 0))
                {
                    _fx?.PlayGold(center);
                }
            }
            else if (result.VeinVoxels > 0 || result.CrystalVoxels > 0 || result.HeartVoxels > 0)
            {
                _fx?.PlayGold(center);
            }

            if (result.CrystalVoxels > 0)
            {
                _crystalsFound += result.CrystalVoxels;
                GrantXp(_balance.XpCrystal * result.CrystalVoxels);
                ToastRequested?.Invoke(result.CrystalVoxels > 1 ? $"Кристаллы! +{result.CrystalVoxels} шт." : "Кристалл!", ToastKind.Default);
                CrystalBroken?.Invoke(center);
            }

            if (result.NewlyOpenedCaveMask != 0)
            {
                for (int i = 0; i < _grid.Caves.Length; i++)
                {
                    CaveInfo cave = _grid.Caves[i];
                    if ((result.NewlyOpenedCaveMask & (1 << cave.Index)) != 0)
                    {
                        ToastRequested?.Invoke($"Открыта пещера: «{cave.Name}»", ToastKind.Default);
                    }
                }

                _goals.RegisterCavesOpened(PopCount(_grid.OpenedCaveMask));
            }

            // First-time stratum discovery toast.
            if (result.FirstMaterial >= 1 && result.FirstMaterial <= (int)RockMaterial.Basalt)
            {
                int bit = 1 << result.FirstMaterial;
                if ((_visitedStrataMask & bit) == 0)
                {
                    _visitedStrataMask |= bit;
                    ToastRequested?.Invoke("Новый пласт: " + RockCatalog.NameOf(result.FirstMaterial), ToastKind.Default);
                }
            }

            // Depth records (every whole metre).
            int meter = Mathf.FloorToInt(_grid.DeepestDepthMeters + 0.001f);
            if (meter > _announcedMeter && meter >= 1)
            {
                _announcedMeter = meter;
                ToastRequested?.Invoke($"Глубина {meter} м", ToastKind.Default);
            }

            // Chance of a loose nugget from ordinary rock (boosted by "Богатая порода").
            if (!explosion && result.SoilVoxels + result.RockVoxels > 0 && !oreStrike && result.VeinVoxels == 0 && result.CrystalVoxels == 0)
            {
                float chanceBp = NuggetDropChanceBp + _progression.NuggetChanceBonusBp;
                if (UnityEngine.Random.value * 10000f < chanceBp)
                {
                    long nuggetDg = UnityEngine.Random.Range(RockNuggetMinDg, RockNuggetMaxDg + 1);
                    long credited = EconomyRules.CalculateCreditedDg(nuggetDg, _progression.NuggetCrystalGoldBp, false);
                    CreditGoldInternal(credited);
                    GrantXp(_balance.XpPerNugget);
                    ToastRequested?.Invoke($"Самородок +{HudFormatting.FormatGoldKg(credited)} → +{HudFormatting.FormatMoney(EconomyRules.GoldToMoney(credited))} мон.", ToastKind.Gold);
                }
            }

            _goals.RegisterBlocks(_grid.BlocksBroken);
            if (result.VeinVoxels > 0)
            {
                _goals.RegisterVeinVoxels(_grid.VeinVoxelsBroken);
            }

            if (result.CrystalVoxels > 0)
            {
                _goals.RegisterCrystalVoxels(_grid.CrystalVoxelsBroken);
            }

            _goals.RegisterDepth(_grid.DeepestDepthMeters);

            if (result.CollapsedVoxels > 0)
            {
                Collapsed?.Invoke(result.CollapseCenter, result.CollapsedVoxels);
                if (_walker != null && result.CollapsedVoxels >= 12)
                {
                    _walker.AddShake(0.12f, 0.35f);
                }
            }

            if (result.HeartBroken)
            {
                _goals.RegisterHeartBroken();
            }

            BlockDug?.Invoke(material, center, heavy);
            if (explosion)
            {
                Exploded?.Invoke(center, result.RemovedVoxels);
            }

            // Torches lose their support when the voxel/rock behind them is dug out — remove floating torches.
            ValidateTorchSupport();
            FlushBackpackOverflowToast();
        }

        /// <summary>
        /// Removes torches whose supporting surface disappeared (dug-out rock, collapsed ceiling, etc.): a ray from
        /// just in front of the torch back along -normal must hit the surface within 0.55 m. Host/single-player only
        /// (co-op clients follow the host's TORCHGONE broadcast).
        /// </summary>
        private void ValidateTorchSupport()
        {
            if (_network != null && _network.IsConnectedClient)
            {
                return;
            }

            for (int i = _torches.Count - 1; i >= 0; i--)
            {
                TorchLight torch = _torches[i];
                if (torch == null)
                {
                    _torches.RemoveAt(i);
                    if (i < _torchOwners.Count)
                    {
                        _torchOwners.RemoveAt(i);
                    }

                    continue;
                }

                Vector3 normal = torch.transform.up;
                Vector3 origin = torch.transform.position + (normal * 0.22f);
                if (!Physics.Raycast(origin, -normal, out _, 0.55f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    TryRemoveTorch(torch);
                }
            }
        }

        /// <summary>
        /// v2.30: the player hands the backpack load to the crusher chunk by chunk. The player may walk during the
        /// handoff; if they move too far away from the crusher, the transfer stops and all ore that was not thrown yet
        /// simply stays in the backpack. Only the transferred part goes into the crusher batch.
        /// </summary>
        public bool TryStartPouring()
        {
            if (_crushActive || _pourActive || _backpackCount <= 0)
            {
                return false;
            }

            int pieces = _backpackCount;
            long gold = _backpackGoldDg;
            _pourPieces = pieces;
            _pourGoldDg = gold;
            _pourTransferredPieces = 0;
            _pourTransferredGoldDg = 0L;
            _pourChunksTotal = Mathf.Clamp(pieces, 1, Mathf.Clamp(10 + (pieces / 6), 10, 28));
            _pourChunksEmitted = 0;
            _pourActive = true;
            // Short, readable handoff: 0.8 s for a tiny load up to 2.2 s for a full high-level backpack.
            _pourTotal = Mathf.Clamp(0.65f + (pieces * 0.006f), 0.8f, 2.2f);
            _pourRemaining = _pourTotal;
            _pourEmitTimer = 0f;
            _yard?.PlayPour(_pourTotal, ComputePourOrigin(), pieces);
            BackpackChanged?.Invoke();
            return true;
        }

        /// <summary>Origin for the visible handoff chunks: ~1 m in front of the camera, never right at the near plane.</summary>
        private Vector3 ComputePourOrigin()
        {
            if (_playerCamera != null)
            {
                Transform cam = _playerCamera.transform;
                return cam.position + (cam.forward * 0.95f) + (cam.right * 0.2f) - (cam.up * 0.28f);
            }

            return _walker != null ? _walker.transform.position + (Vector3.up * 1.1f) + (Vector3.forward * 0.6f)
                : _crusherPosition + (Vector3.up * 1.2f) + (Vector3.forward * 0.8f);
        }

        private void UpdatePouring(float dt)
        {
            if (!_pourActive)
            {
                return;
            }

            if (_walker != null)
            {
                Vector3 to = _crusherPosition - _walker.transform.position;
                to.y = 0f;
                if (to.magnitude > CrusherPourMaxRange)
                {
                    EndPouring(false);
                    return;
                }
            }

            if (_pourChunksEmitted >= _pourChunksTotal)
            {
                EndPouring(true);
                return;
            }

            _pourRemaining = Mathf.Max(0f, _pourRemaining - dt);
            _pourEmitTimer -= dt;
            float interval = _pourTotal / Mathf.Max(1, _pourChunksTotal);
            int guard = 0;
            while (_pourEmitTimer <= 0f && _pourChunksEmitted < _pourChunksTotal && guard++ < 2)
            {
                TransferNextPourChunk();
                _pourEmitTimer += Mathf.Max(0.02f, interval);
            }

            if (_pourChunksEmitted >= _pourChunksTotal)
            {
                EndPouring(true);
            }
        }

        private void TransferNextPourChunk()
        {
            int chunksLeft = Mathf.Max(1, _pourChunksTotal - _pourChunksEmitted);
            int plannedLeft = Mathf.Max(1, _pourPieces - _pourTransferredPieces);
            int chunkPieces = Mathf.Clamp(Mathf.CeilToInt(plannedLeft / (float)chunksLeft), 1, Mathf.Max(1, _backpackCount));
            chunkPieces = Mathf.Min(chunkPieces, _backpackCount);
            long goldLeft = Math.Max(0L, _pourGoldDg - _pourTransferredGoldDg);
            long chunkGold;
            if (chunksLeft <= 1)
            {
                chunkGold = Math.Min(_backpackGoldDg, goldLeft);
            }
            else
            {
                double share = chunkPieces / (double)Mathf.Max(1, plannedLeft);
                chunkGold = (long)Math.Round(goldLeft * share, MidpointRounding.AwayFromZero);
                chunkGold = Math.Max(0L, Math.Min(chunkGold, Math.Min(_backpackGoldDg, goldLeft)));
            }

            _backpackCount = Mathf.Max(0, _backpackCount - chunkPieces);
            _backpackGoldDg = Math.Max(0L, _backpackGoldDg - chunkGold);
            if (_backpackCount == 0)
            {
                _backpackGoldDg = 0L;
            }

            _pourTransferredPieces += chunkPieces;
            _pourTransferredGoldDg += chunkGold;
            _pourChunksEmitted++;
            _yard?.EmitPourChunk();
            BackpackChanged?.Invoke();
        }

        /// <summary>Finishes the handoff: starts crushing the transferred part and reports it; unthrown ore stays put.</summary>
        private void EndPouring(bool allTransferred)
        {
            if (!_pourActive)
            {
                return;
            }

            _pourActive = false;
            _pourRemaining = 0f;
            _pourTotal = 0f;
            _pourEmitTimer = 0f;
            _yard?.StopPour();
            int transferredPieces = _pourTransferredPieces;
            long transferredGold = _pourTransferredGoldDg;
            int plannedPieces = _pourPieces;
            _pourPieces = 0;
            _pourGoldDg = 0L;
            _pourChunksTotal = 0;
            _pourChunksEmitted = 0;
            _pourTransferredPieces = 0;
            _pourTransferredGoldDg = 0L;
            _pourEmitTimer = 0f;

            if (!allTransferred)
            {
                ToastRequested?.Invoke("Вы отошли от дробилки — не переданная руда осталась в рюкзаке", ToastKind.Default);
            }

            if (transferredPieces > 0)
            {
                BeginCrushingBatch(transferredPieces, transferredGold);
                OreHandedOff?.Invoke(transferredPieces, transferredGold);
            }
            else if (!allTransferred && plannedPieces > 0)
            {
                BackpackChanged?.Invoke();
            }
        }

        /// <summary>
        /// Processing time depends on the load size (more ore takes longer) and on the «Дробилка» upgrade card speed.
        /// </summary>
        public float CalculateCrusherSeconds(int pieces)
        {
            float baseSeconds = Mathf.Max(1.5f, Mathf.Max(1, pieces) * 0.06f);
            float speed = _progression != null ? Mathf.Max(0.5f, _progression.CrusherSpeedMultiplier) : 1f;
            return baseSeconds / speed;
        }

        /// <summary>Starts crushing the whole backpack load immediately (tests/QA; gameplay pours via TryStartPouring).</summary>
        public bool TryStartCrushing()
        {
            if (_crushActive || _pourActive || _backpackCount <= 0)
            {
                return false;
            }

            int pieces = _backpackCount;
            long gold = _backpackGoldDg;
            // v2.29: ore leaves the backpack at handoff, never at the end of crushing.
            _backpackCount = 0;
            _backpackGoldDg = 0L;
            BeginCrushingBatch(pieces, gold);
            BackpackChanged?.Invoke();
            OreHandedOff?.Invoke(pieces, gold);
            return true;
        }

        private void BeginCrushingBatch(int pieces, long goldDg)
        {
            _crushActive = true;
            _crushPendingCount = Mathf.Max(0, pieces);
            _crushPendingGoldDg = Math.Max(0L, goldDg);
            _crushTotal = CalculateCrusherSeconds(_crushPendingCount);
            _crushRemaining = _crushTotal;
            _yard?.PlayCrush(_crushTotal);
            CrushStarted?.Invoke();
            if (_network != null)
            {
                if (_network.IsConnectedClient)
                {
                    // Client: ask the host to play the crusher animation for everyone else (the host broadcasts CRUSHFX).
                    _network.SendCrushVisualRequest(_crushTotal);
                }
                else
                {
                    _network.OnLocalCrushStarted(_crushTotal);
                }
            }

            BackpackChanged?.Invoke();
        }

        /// <summary>Co-op: another player started crushing ore — play the same crusher animation and sound locally.</summary>
        public void ApplyNetworkCrushFx(float seconds)
        {
            float duration = Mathf.Clamp(seconds, 0.2f, 180f);
            _yard?.PlayCrush(duration);
            CrushFxStarted?.Invoke(duration);
        }

        /// <summary>Co-op: host dispatched the yard truck (gold was crushed by any player) — drive it away locally too.</summary>
        public void ApplyNetworkTruckDispatch()
        {
            _yard?.DispatchTruck(1f);
        }

        /// <summary>Host: sends the truck away and broadcasts TRUCK so every player sees the same departure.</summary>
        private void DispatchTruckGlobally()
        {
            _yard?.DispatchTruck(1f);
            _network?.OnLocalTruckDispatched();
        }

        /// <summary>Completes the current load instantly (used by tests and QA).</summary>
        public void FinishCrushingImmediately()
        {
            if (_crushActive)
            {
                _crushRemaining = 0f;
                CompleteCrushing();
            }
        }

        private void CompleteCrushing()
        {
            if (!_crushActive)
            {
                return;
            }

            _crushActive = false;
            _crushRemaining = 0f;
            _yard?.StopCrush();
            // v2.29: the batch was already removed from the backpack when it was handed to the crusher; the
            // player may even have mined a new load while this one was being processed.
            int crushedPieces = _crushPendingCount;
            long crushedGold = _crushPendingGoldDg;
            _crushPendingCount = 0;
            _crushPendingGoldDg = 0L;
            _crushTotal = 0f;

            if (crushedGold > 0L || crushedPieces > 0)
            {
                bool clientContribution = _network != null && _network.IsConnectedClient;
                if (clientContribution)
                {
                    // Co-op client: own backpack is emptied locally, the shared wallet/shipped gold is credited by the host.
                    _network.SendCrushContribution(crushedPieces, crushedGold);
                    if (crushedGold > 0L)
                    {
                        ToastRequested?.Invoke($"Переработано: +{HudFormatting.FormatGoldKg(crushedGold)} → +{HudFormatting.FormatMoney(EconomyRules.GoldToMoney(crushedGold))} мон.", ToastKind.Gold);
                    }
                }
                else if (crushedGold > 0L)
                {
                    // The crusher sells the gold: the gold total and the trucks' load grow in kilograms, the wallet in coins.
                    CreditGoldInternal(crushedGold);
                    _shippedGoldDg += crushedGold;
                    _goals.RegisterShippedGold(_shippedGoldDg);
                    ToastRequested?.Invoke($"Переработано: +{HudFormatting.FormatGoldKg(crushedGold)} → +{HudFormatting.FormatMoney(EconomyRules.GoldToMoney(crushedGold))} мон.", ToastKind.Gold);
                    _network?.NotifyLocalStateChanged();
                }
            }

            CrushCompleted?.Invoke(crushedPieces, crushedGold);
            // Co-op client: the host receives CRUSH, credits the shared gold and broadcasts TRUCK (single global truck).
            if (!_finaleCutsceneActive && !(_network != null && _network.IsConnectedClient))
            {
                DispatchTruckGlobally();
            }

            BackpackChanged?.Invoke();
        }

        // ------------------------------------------------------------------ Story: God, the finale, the epilogue

        /// <summary>
        /// «Играть ещё» after the epilogue: God restores the mountain a second time (the first restore happened in the
        /// middle of the game when the Heart was first broken) and the player continues in free play.
        /// </summary>
        public void ContinueAfterFinale()
        {
            if (_network != null && _network.IsConnectedClient)
            {
                // Co-op client: the host restores the mountain for everyone and broadcasts MOUNTAINRESTORE.
                _network.SendContinueRestoreRequest();
                return;
            }

            int seed = _grid != null ? _grid.Seed : MountainGrid.DefaultSeed;
            RestoreMountainInternal();
            _godRestored = true;
            _pendingGodRestore = false;
            _yard?.ResetConvoy();
            _village?.EndCinematic();
            ToastRequested?.Invoke("Бог снова собрал гору — копай дальше", ToastKind.Gold);
            _network?.OnLocalMountainRestored(seed, true);
            _network?.NotifyLocalStateChanged();
            SaveNow(false);
        }

        /// <summary>Host request from a client pressing «Играть ещё»: restore the mountain globally.</summary>
        public void NetHostHandleContinueAfterFinale()
        {
            ContinueAfterFinale();
        }

        /// <summary>QA/tests: puts a number of ore pieces (with their gold value) straight into the backpack.</summary>
        public void QaAddOre(int pieces, long goldDg)
        {
            if (pieces <= 0)
            {
                return;
            }

            _backpackCount += pieces;
            _backpackGoldDg += Math.Max(0L, goldDg);
            BackpackChanged?.Invoke();
            OreGained?.Invoke(pieces, Math.Max(0L, goldDg));
        }

        /// <summary>QA/tests: pretends the given amount of crushed gold was loaded onto trucks and shipped.</summary>
        public void QaAddShippedGold(long amountDg)
        {
            if (amountDg <= 0L)
            {
                return;
            }

            _shippedGoldDg += amountDg;
            _goals.RegisterShippedGold(_shippedGoldDg);
            ProgressChanged?.Invoke();
        }

        public void MarkIntroSeen()
        {
            if (_introSeen)
            {
                return;
            }

            _introSeen = true;
            SaveNow(false);
        }

        // ------------------------------------------------------------------ Intro film & coach-mark tips

        /// <summary>
        /// v2.29: called by the main menu's «Играть» / «Продолжить» button. Clears the front-end state and starts the
        /// intro film on a fresh profile; returns true when the intro film was started (MenuView switches to Intro).
        /// </summary>
        public bool StartFromMainMenu()
        {
            FrontEndMenuActive = false;
            if (_introSeen)
            {
                return false;
            }

            return BeginIntroFilm();
        }

        private bool BeginIntroFilm()
        {
            _introSeen = false;
            _tutorialStep = 0;
            if (_village == null || _playerCamera == null)
            {
                _introSeen = true;
                return false;
            }

            _introFilmActive = true;
            _introFilmTime = 0f;
            CancelModes();
            NotifyMenuOpen(true);
            _walker?.UnlockCursor();
            // Live multi-shot camera fly-through of the village film set (dry well, waiting villagers, face close-up).
            _village.BeginIntroShot(_playerCamera);
            IntroFilmStarted?.Invoke();
            return true;
        }

        /// <summary>Called when the intro film ends or is skipped: returns the camera to the player and shows the first tip.</summary>
        public void FinishIntroFilm()
        {
            if (!_introFilmActive && _introSeen)
            {
                return;
            }

            _introFilmActive = false;
            _introFilmTime = 0f;
            _village?.EndCinematic();
            _introSeen = true;
            NotifyMenuOpen(false);
            _walker?.LockCursor();
            IntroFilmFinished?.Invoke();
            TutorialChanged?.Invoke();
            SaveNow(false);
        }

        /// <summary>Dismisses the current small coach-mark tip (ENTER / SPACE / «Понятно»).</summary>
        public void DismissTutorialTip()
        {
            if (_tutorialStep < 0 || _tutorialStep >= 4)
            {
                return;
            }

            _tutorialStep++;
            TutorialChanged?.Invoke();
            SaveNow(false);
        }

        /// <summary>Called by the God screen when the player continues: restores the mountain once in the mid-game.</summary>
        public bool CompleteGodRestore()
        {
            if (_network != null && _network.IsConnectedClient)
            {
                // Co-op client: its God screen only acknowledges the visit; the host performs and broadcasts the restore.
                if (!_pendingGodRestore)
                {
                    return false;
                }

                _pendingGodRestore = false;
                return true;
            }

            if (!_pendingGodRestore || _godRestored)
            {
                return false;
            }

            _pendingGodRestore = false;
            _godRestored = true;
            int seed = _grid != null ? _grid.Seed : MountainGrid.DefaultSeed;
            RestoreMountainInternal();
            ToastRequested?.Invoke("Бог восстановил гору — руда, жилы и Сердце снова на месте", ToastKind.Gold);
            _network?.OnLocalMountainRestored(seed, false);
            _network?.NotifyLocalStateChanged();
            SaveNow(false);
            return true;
        }

        /// <summary>Co-op client: host announced God's mid-game visit — show the God screen here too.</summary>
        public void ApplyNetworkGodVisit()
        {
            if (_godRestored || _pendingGodRestore)
            {
                return;
            }

            _pendingGodRestore = true;
            GodRestoreRequested?.Invoke();
        }

        /// <summary>Co-op client: the host restored the mountain (mid-game God visit or «Играть ещё») — rebuild it here too.</summary>
        public void ApplyNetworkMountainRestore(int seed, bool epilogue)
        {
            if (_network == null || !_network.IsConnectedClient)
            {
                return;
            }

            var grid = new MountainGrid(seed > 0 ? seed : MountainGrid.DefaultSeed);
            _grid = grid;
            _mountain?.RebuildWithGrid(grid);
            _godRestored = true;
            _pendingGodRestore = false;
            ResetMountainWorldAfterRestore();
            if (epilogue)
            {
                _yard?.ResetConvoy();
                _village?.EndCinematic();
                ToastRequested?.Invoke("Бог снова собрал гору — копай дальше", ToastKind.Gold);
            }
            else
            {
                ToastRequested?.Invoke("Бог восстановил гору — руда, жилы и Сердце снова на месте", ToastKind.Gold);
            }
        }

        /// <summary>Replaces the voxel mountain with a fresh one: all strata, veins, geodes, caves, the Heart and nuggets.</summary>
        private void RestoreMountainInternal()
        {
            var grid = new MountainGrid(_grid != null ? _grid.Seed : MountainGrid.DefaultSeed);
            _grid = grid;
            if (_mountain != null)
            {
                _mountain.RebuildWithGrid(grid);
            }

            ResetMountainWorldAfterRestore();
        }

        private void ResetMountainWorldAfterRestore()
        {
            for (int i = 0; i < _nuggets.Length; i++)
            {
                _nuggets[i]?.RestoreCollected(false);
            }

            PositionPickupsForGrid();
            ClearDroppedOres();
            _announcedMeter = 0;
            _crushActive = false;
            _crushRemaining = 0f;
            _crushTotal = 0f;
            _crushPendingCount = 0;
            _crushPendingGoldDg = 0L;
            _pourActive = false;
            _pourRemaining = 0f;
            _pourTotal = 0f;
            _pourPieces = 0;
            _pourGoldDg = 0L;
            _pourChunksTotal = 0;
            _pourChunksEmitted = 0;
            _pourTransferredPieces = 0;
            _pourTransferredGoldDg = 0L;
            _pourEmitTimer = 0f;
            _yard?.StopPour();
            _yard?.StopCrush();
            if (_walker != null)
            {
                // The player may have been standing inside the mountain (Heart chamber): put them back at the camp.
                _walker.RestorePose(_respawnPosition, _respawnYaw, 0f);
            }

            _village?.OnMountainRestored();
            MountainRestored?.Invoke();
            ProgressChanged?.Invoke();
            BackpackChanged?.Invoke();
        }

        /// <summary>QA/tests: triggers God's mid-game visit exactly like breaking the Heart goal.</summary>
        public void QaTriggerGodVisit()
        {
            RequestGodRestore();
        }

        private void RequestGodRestore()
        {
            if (_godRestored || _pendingGodRestore)
            {
                return;
            }

            _pendingGodRestore = true;
            GodRestoreRequested?.Invoke();
            _network?.OnLocalGodVisit();
        }

        private void StartFinaleCutscene()
        {
            if (_finaleSeen || _finaleCutsceneActive)
            {
                return;
            }

            _finaleCutsceneActive = true;
            _finaleCutsceneTotal = FinaleCutsceneSeconds;
            _finaleCutsceneRemaining = _finaleCutsceneTotal;
            _finaleVillagePhaseStarted = false;
            CancelModes();
            NotifyMenuOpen(true);
            _walker?.UnlockCursor();
            _yard?.PlayFinaleConvoy();
            FinaleCutsceneStarted?.Invoke();
        }

        /// <summary>Completes the finale cutscene instantly (QA and tests): the epilogue screen opens right away.</summary>
        public void FinishFinaleCutsceneImmediately()
        {
            if (_finaleCutsceneActive)
            {
                if (!_finaleVillagePhaseStarted)
                {
                    _finaleVillagePhaseStarted = true;
                    _village?.BeginFinaleShot(_playerCamera);
                }

                _village?.SetWaterInstant();
                _finaleCutsceneRemaining = 0f;
                CompleteFinaleCutscene();
            }
        }

        private void CompleteFinaleCutscene()
        {
            if (!_finaleCutsceneActive)
            {
                return;
            }

            _finaleCutsceneActive = false;
            if (_finaleSeen)
            {
                return;
            }

            _finaleSeen = true;
            if (_finaleVillagePhaseStarted)
            {
                _village?.SetWaterInstant();
            }

            FinaleReady?.Invoke();
            SaveNow(false);
        }

        private static int PopCount(int value)
        {
            int count = 0;
            while (value != 0)
            {
                value &= value - 1;
                count++;
            }

            return count;
        }

        /// <summary>Dynamite blast: a large sphere with high power, processed like a strike.</summary>
        public DigResult Explode(Vector3 center, float radius, float power)
        {
            return Strike(center, radius, power, ToolId.Dynamite, false, true);
        }

        // ------------------------------------------------------------------ Pickups

        public bool TryCollectNugget(NuggetView nugget)
        {
            if (nugget == null || nugget.IsCollected)
            {
                return false;
            }

            if (_network != null && _network.IsConnectedClient)
            {
                // Co-op client: hide the nugget locally, show the toast, and ask the host to credit the SHARED gold/coins/XP
                // (the host then broadcasts PICKUP + STATE, so every player gets the money and sees the nugget gone).
                int clientIndex = Array.IndexOf(_nuggets, nugget);
                if (clientIndex < 0 || !nugget.TryCollect())
                {
                    return false;
                }

                long predicted = EconomyRules.CalculateCreditedDg(nugget.GoldDg, _progression.NuggetCrystalGoldBp, false);
                ToastRequested?.Invoke($"Самородок +{HudFormatting.FormatGoldKg(predicted)} → +{HudFormatting.FormatMoney(EconomyRules.GoldToMoney(predicted))} мон.", ToastKind.Gold);
                _fx?.PlayGold(nugget.transform.position);
                _network.SendPickupRequest(0, clientIndex);
                return true;
            }

            int index = Array.IndexOf(_nuggets, nugget);
            if (!nugget.TryCollect())
            {
                return false;
            }

            long credited = EconomyRules.CalculateCreditedDg(nugget.GoldDg, _progression.NuggetCrystalGoldBp, false);
            CreditGoldInternal(credited);
            GrantXp(_balance.XpPerNugget);
            ToastRequested?.Invoke($"Самородок +{HudFormatting.FormatGoldKg(credited)} → +{HudFormatting.FormatMoney(EconomyRules.GoldToMoney(credited))} мон.", ToastKind.Gold);
            _fx?.PlayGold(nugget.transform.position);
            if (index >= 0)
            {
                _network?.OnLocalPickupApplied(0, index);
            }

            _network?.NotifyLocalStateChanged();
            return true;
        }

        public bool TryCollectArtifact(ArtifactView artifact)
        {
            if (artifact == null || artifact.IsCollected)
            {
                return false;
            }

            if (_network != null && _network.IsConnectedClient)
            {
                if (!artifact.TryCollect())
                {
                    return false;
                }

                RefreshArtifactBoost();
                int clientFound = CountArtifactsFound();
                ToastRequested?.Invoke($"Находка {clientFound} из {MountainLayout.ArtifactCount} · {ArtifactCatalog.CollectToast(artifact.Index, _balance.XpArtifact)}", ToastKind.Default);
                ArtifactCollected?.Invoke(artifact.Index);
                _fx?.PlayGold(artifact.transform.position);
                _network.SendPickupRequest(1, artifact.Index);
                return true;
            }

            if (!artifact.TryCollect())
            {
                return false;
            }

            RefreshArtifactBoost();
            int found = CountArtifactsFound();
            _goals.RegisterArtifactsFound(found);
            GrantXp(_balance.XpArtifact);
            ToastRequested?.Invoke($"Находка {found} из {MountainLayout.ArtifactCount} · {ArtifactCatalog.CollectToast(artifact.Index, _balance.XpArtifact)}", ToastKind.Default);
            ArtifactCollected?.Invoke(artifact.Index);
            _fx?.PlayGold(artifact.transform.position);
            SaveNow(true);
            _network?.OnLocalPickupApplied(1, artifact.Index);
            _network?.NotifyLocalStateChanged();
            return true;
        }

        // ------------------------------------------------------------------ Dropped ore piles (v2.28)

        /// <summary>
        /// Spawns an ore pile on the ground at a blast site. A downward raycast finds the real crater/cave floor; if
        /// nothing is hit (e.g. a test calls this in mid-air), the blast centre is used as a safe fallback.
        /// </summary>
        private DroppedOreView SpawnDroppedOreAt(Vector3 blastCenter, int pieces, long goldDg)
        {
            if (pieces <= 0)
            {
                return null;
            }

            Vector3 ground = ResolveDropGroundPosition(blastCenter);
            int variant = _droppedOreVariantCounter++;
            float angle = variant * 2.39996f;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * (0.35f + ((variant % 3) * 0.18f));
            Vector3 position = ground + offset;
            position.y = ground.y + 0.02f;
            return SpawnDroppedOreView(position, pieces, goldDg, variant);
        }

        private Vector3 ResolveDropGroundPosition(Vector3 center)
        {
            // Start above the blast centre and look down for the crater floor / cave floor / ground collider.
            Vector3 origin = center + (Vector3.up * 2.2f);
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 14f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return hit.point;
            }

            // Fallback: if the blast centre was slightly below the floor, scan up a bit.
            if (Physics.Raycast(center + (Vector3.down * 0.2f), Vector3.up, out RaycastHit upHit, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                return upHit.point;
            }

            return center;
        }

        private DroppedOreView SpawnDroppedOreView(Vector3 position, int pieces, long goldDg, int variant)
        {
            Transform parent = _dynamicRoot != null ? _dynamicRoot : transform;
            DroppedOreView view = DroppedOreView.Spawn(parent, position, pieces, goldDg, variant);
            _droppedOres.Add(view);
            return view;
        }

        /// <summary>Bare-hands pickup of a dropped-ore pile: takes what fits into the backpack, leaves the rest.</summary>
        public bool TryCollectDroppedOre(DroppedOreView pile)
        {
            if (pile == null || pile.IsCollected || pile.Pieces <= 0)
            {
                return false;
            }

            int capacity = Mathf.Max(1, BackpackCapacity);
            int free = Mathf.Max(0, capacity - _backpackCount);
            if (free <= 0)
            {
                ToastRequested?.Invoke("Рюкзак полон — отнесите руду к дробилке у лагеря (E)", ToastKind.Default);
                return false;
            }

            int take = Mathf.Min(pile.Pieces, free);
            long takenValue = take >= pile.Pieces
                ? pile.GoldDg
                : (long)Math.Round(pile.GoldDg * (take / (double)pile.Pieces), MidpointRounding.AwayFromZero);
            bool emptied = pile.TryTake(take, takenValue);
            _backpackCount += take;
            _backpackGoldDg += Math.Max(0L, takenValue);
            BackpackChanged?.Invoke();
            OreGained?.Invoke(take, Math.Max(0L, takenValue));
            if (emptied)
            {
                _droppedOres.Remove(pile);
                if (pile != null)
                {
                    Destroy(pile.gameObject);
                }

                ToastRequested?.Invoke($"Подобран остаток руды: +{take} шт. в рюкзак", ToastKind.Default);
            }
            else
            {
                ToastRequested?.Invoke($"Подобран остаток руды: +{take} шт. · на земле ещё {pile.Pieces} шт.", ToastKind.Default);
            }

            SaveNow(false);
            return true;
        }

        public void ClearDroppedOres()
        {
            for (int i = 0; i < _droppedOres.Count; i++)
            {
                DroppedOreView pile = _droppedOres[i];
                if (pile != null)
                {
                    Destroy(pile.gameObject);
                }
            }

            _droppedOres.Clear();
        }

        /// <summary>Serialises the current ground ore piles into the save format.</summary>
        public DroppedOreSaveData[] EncodeDroppedOres()
        {
            var list = new List<DroppedOreSaveData>();
            int count = _droppedOres.Count;
            for (int i = 0; i < count; i++)
            {
                DroppedOreView pile = _droppedOres[i];
                if (pile == null || pile.IsCollected || pile.Pieces <= 0)
                {
                    continue;
                }

                Vector3 p = pile.transform.position;
                list.Add(new DroppedOreSaveData
                {
                    x = p.x,
                    y = p.y,
                    z = p.z,
                    pieces = pile.Pieces,
                    goldDg = pile.GoldDg
                });
            }

            return list.ToArray();
        }

        private void RestoreDroppedOres(DroppedOreSaveData[] saved)
        {
            ClearDroppedOres();
            if (saved == null)
            {
                return;
            }

            for (int i = 0; i < saved.Length; i++)
            {
                DroppedOreSaveData item = saved[i];
                if (item == null || item.pieces <= 0)
                {
                    continue;
                }

                SpawnDroppedOreView(new Vector3(item.x, item.y, item.z), item.pieces, Math.Max(0L, item.goldDg), i);
            }
        }

        /// <summary>Host: a client asked to collect a nugget (kind 0) or finding (kind 1) by index; apply on the shared world.</summary>
        public void NetHostHandlePickup(int kind, int index)
        {
            if (kind == 0 && index >= 0 && index < _nuggets.Length)
            {
                TryCollectNugget(_nuggets[index]);
            }
            else if (kind == 1 && index >= 0 && index < _artifacts.Length)
            {
                TryCollectArtifact(_artifacts[index]);
            }
        }

        /// <summary>Client: the host collected a nugget/finding — hide it locally (money/XP arrive via STATE).</summary>
        public void ApplyNetworkPickup(int kind, int index)
        {
            if (kind == 0 && index >= 0 && index < _nuggets.Length && _nuggets[index] != null && !_nuggets[index].IsCollected)
            {
                _nuggets[index].RestoreCollected(true);
            }
            else if (kind == 1 && index >= 0 && index < _artifacts.Length && _artifacts[index] != null && !_artifacts[index].IsCollected)
            {
                _artifacts[index].RestoreCollected(true);
                RefreshArtifactBoost();
            }
        }

        /// <summary>Shared artifact mask from the world: each collected finding enables its unique permanent boost.</summary>
        public int CollectedArtifactMask
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < _artifacts.Length && i < ArtifactCatalog.Count; i++)
                {
                    if (_artifacts[i] != null && _artifacts[i].IsCollected)
                    {
                        mask |= 1 << i;
                    }
                }

                return mask;
            }
        }

        public int CollectedNuggetMask
        {
            get
            {
                int mask = 0;
                for (int i = 0; i < _nuggets.Length && i < 31; i++)
                {
                    if (_nuggets[i] != null && _nuggets[i].IsCollected)
                    {
                        mask |= 1 << i;
                    }
                }

                return mask;
            }
        }

        private void RefreshArtifactBoost()
        {
            int mask = CollectedArtifactMask;
            if (_progression != null)
            {
                _progression.SetArtifactMask(mask);
            }

            _artifactStand?.Refresh(_artifacts);
        }

        /// <summary>Client join/state: applies the host's shared collected masks and refreshes the stand and boosts.</summary>
        public void ApplyNetworkPickupMasks(int artifactMask, int nuggetMask)
        {
            for (int i = 0; i < _artifacts.Length && i < ArtifactCatalog.Count; i++)
            {
                if (_artifacts[i] != null)
                {
                    _artifacts[i].RestoreCollected((artifactMask & (1 << i)) != 0);
                }
            }

            for (int i = 0; i < _nuggets.Length && i < 31; i++)
            {
                if (_nuggets[i] != null)
                {
                    _nuggets[i].RestoreCollected((nuggetMask & (1 << i)) != 0);
                }
            }

            RefreshArtifactBoost();
        }

        /// <summary>Host: a client used a tool for the first time; grant the shared first-use XP once.</summary>
        public void NetHostHandleToolFirstUse(int toolIndex)
        {
            if (toolIndex < 0 || toolIndex >= _toolUsed.Length || _toolUsed[toolIndex])
            {
                return;
            }

            _toolUsed[toolIndex] = true;
            GrantXp(_balance.XpFirstToolUse);
        }

        public int CountArtifactsFound()
        {
            int count = 0;
            for (int i = 0; i < _artifacts.Length; i++)
            {
                if (_artifacts[i] != null && _artifacts[i].IsCollected)
                {
                    count++;
                }
            }

            return count;
        }

        // ------------------------------------------------------------------ Gold / XP

        /// <summary>Credits gold that is sold on the spot: the gold total grows in kg, the wallet in coins (1 kg = 1 000).</summary>
        public void CreditGold(long goldDg)
        {
            if (goldDg <= 0L)
            {
                return;
            }

            CreditGoldInternal(goldDg);
        }

        /// <summary>Adds money (coins) directly without any gold: used by QA/tests to simulate a purchase budget.</summary>
        public void CreditMoney(long coins)
        {
            if (coins <= 0L || _ledger == null)
            {
                return;
            }

            _ledger.AddMoney(coins);
            GoldChanged?.Invoke(_ledger.TotalGoldDg, _ledger.Coins);
        }

        private void CreditGoldInternal(long goldDg)
        {
            if (goldDg <= 0L || _ledger == null)
            {
                return;
            }

            _ledger.AddGoldSold(goldDg);
            _progression.AddGoldXp(_ledger.TotalGoldDg);
            _goals.RegisterTotalGold(_ledger.TotalGoldDg);
            GoldChanged?.Invoke(_ledger.TotalGoldDg, _ledger.Coins);
            // Co-op host: push the new shared wallet/XP to every client immediately (partner's earnings reach everyone).
            _network?.NotifyLocalStateChanged();
        }

        public void GrantXp(int amount)
        {
            if (amount > 0)
            {
                _progression.AddXp(amount);
                _network?.NotifyLocalStateChanged();
            }
        }

        // ------------------------------------------------------------------ Crown skills (Q / F / R)

        public bool TryActivateCrown(int slot)
        {
            if (_progression == null || _activeSkills == null)
            {
                return false;
            }

            int crownIndex = slot == ActiveSkills.SlotSpeed ? 4 : slot == ActiveSkills.SlotSense ? 9 : 14;
            if (!_progression.IsCrownLearned(crownIndex))
            {
                // Short, accurate hint that fits the toast panel (feedback 17.12.2026: the old line was cut off and
                // mentioned 5 points, though a crown needs 4 branch ranks + 1 point).
                SkillNodeDef crownDef = PlayerProgression.GetSkillDef(crownIndex);
                int crownNeed = PlayerProgression.CrownRequirementForBranch(_balance);
                int branchHave = _progression.BranchPoints(crownDef.Branch);
                string branchName = PlayerProgression.BranchNames[crownDef.Branch];
                string text = branchHave >= crownNeed
                    ? $"«{crownDef.Name}» готов: вложите {PlayerProgression.CrownPointCost} очка в ветку «{branchName}» (K)"
                    : $"«{crownDef.Name}» не открыт · в ветке «{branchName}» рангов: {Mathf.Min(branchHave, crownNeed)} из {crownNeed} (K)";
                ToastRequested?.Invoke(text, ToastKind.Default);
                return false;
            }

            float durationMultiplier = 1f + (_progression.HoldDurationBonusBp / 10000f);
            float duration;
            float cooldown;
            if (slot == ActiveSkills.SlotSpeed)
            {
                duration = _balance.CrownSpeedSeconds * durationMultiplier;
                cooldown = _balance.CrownSpeedCooldownSeconds;
            }
            else if (slot == ActiveSkills.SlotSense)
            {
                duration = _balance.CrownSenseSeconds * durationMultiplier;
                cooldown = _balance.CrownSenseCooldownSeconds;
            }
            else
            {
                duration = _balance.CrownBreathSeconds * durationMultiplier;
                cooldown = _balance.CrownBreathCooldownSeconds;
            }

            if (!_activeSkills.TryActivate(slot, true, duration, cooldown))
            {
                float remaining = _activeSkills.CooldownRemaining(slot);
                ToastRequested?.Invoke(slot == ActiveSkills.SlotSense && _senseRemaining > 0f
                    ? "Золотой глаз уже активен"
                    : $"Навык перезаряжается: {ActiveSkills.CeilSeconds(remaining)} с", ToastKind.Default);
                return false;
            }

            if (slot == ActiveSkills.SlotSense)
            {
                _senseDuration = duration;
                _senseRemaining = duration;
                _senseText = BuildSenseText();
            }

            ApplyBonuses();
            EffectsChanged?.Invoke();
            return true;
        }

        private string BuildSenseText()
        {
            if (_grid == null || _walker == null)
            {
                return "Золотой глаз: тишина";
            }

            float radius = _balance.CrownSenseRadiusMeters * (1f + (_progression.SenseRadiusBp / 10000f));
            Vector3 origin = _walker.transform.position + (Vector3.up * _balance.EyeHeight);
            float radiusSq = radius * radius;
            float veinDist = -1f;
            float crystalDist = -1f;
            for (int y = 0; y < MountainGrid.NY; y++)
            {
                for (int z = 0; z < MountainGrid.NZ; z++)
                {
                    for (int x = 0; x < MountainGrid.NX; x++)
                    {
                        RockMaterial material = _grid.GetMaterial(x, y, z);
                        if (material != RockMaterial.GoldVein && material != RockMaterial.Crystal)
                        {
                            continue;
                        }

                        float distSq = (MountainGrid.VoxelCenter(x, y, z) - origin).sqrMagnitude;
                        if (distSq > radiusSq)
                        {
                            continue;
                        }

                        float dist = Mathf.Sqrt(distSq);
                        if (material == RockMaterial.GoldVein && (veinDist < 0f || dist < veinDist)) veinDist = dist;
                        if (material == RockMaterial.Crystal && (crystalDist < 0f || dist < crystalDist)) crystalDist = dist;
                    }
                }
            }

            float artifactDist = -1f;
            for (int i = 0; i < _artifacts.Length; i++)
            {
                ArtifactView artifact = _artifacts[i];
                if (artifact == null || artifact.IsCollected)
                {
                    continue;
                }

                float dist = Vector3.Distance(artifact.transform.position, origin);
                if (dist <= radius && (artifactDist < 0f || dist < artifactDist))
                {
                    artifactDist = dist;
                }
            }

            var parts = new List<string>(3);
            if (veinDist >= 0f) parts.Add($"жила {Mathf.CeilToInt(veinDist)} м");
            if (crystalDist >= 0f) parts.Add($"кристалл {Mathf.CeilToInt(crystalDist)} м");
            if (artifactDist >= 0f) parts.Add($"находка {Mathf.CeilToInt(artifactDist)} м");
            if (parts.Count == 0)
            {
                return "Золотой глаз: рядом ничего не слышно";
            }

            return "Золотой глаз: " + string.Join(" · ", parts);
        }

        // ------------------------------------------------------------------ Save / load

        public bool SaveNow(bool showIndicator = true)
        {
            // Co-op clients do not own the save: the host keeps the shared world and the progress on its server slot.
            // While leaving a co-op session we also never write host state into the single-player save.
            if (_suppressLocalSave || (_network != null && _network.IsConnectedClient))
            {
                return false;
            }

            if (_saveStore == null || _ledger == null || _grid == null)
            {
                return false;
            }

            bool saved = _saveStore.Save(BuildSaveData());
            if (saved)
            {
                HasExistingSave = true;
            }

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
                goalBlocksBroken = _goals.BlocksBroken,
                goalTotalGoldDg = _goals.TotalGoldDg,
                goalVeinVoxels = _goals.VeinVoxels,
                goalCavesOpened = _goals.CavesOpened,
                goalArtifactsFound = _goals.ArtifactsFound,
                goalDepthMeters = _goals.DepthMeters,
                goalCrystalVoxels = _goals.CrystalVoxels,
                goalHeartBroken = _goals.HeartBroken,
                mountainSeed = _grid.Seed,
                mountainData = _grid.EncodeMaterials(),
                mountainOpenedCaveMask = _grid.OpenedCaveMask,
                mountainHeartBroken = _grid.HeartBroken,
                mountainBlocksBroken = _grid.BlocksBroken,
                mountainVeinVoxels = _grid.VeinVoxelsBroken,
                mountainCrystalVoxels = _grid.CrystalVoxelsBroken,
                mountainDeepestDepth = _grid.DeepestDepthMeters,
                mountainDeepestMaterial = _grid.DeepestMaterial,
                announcedDepthMeters = _announcedMeter,
                visitedStrataMask = _visitedStrataMask,
                crystalsFound = _crystalsFound,
                toolUsed = (bool[])_toolUsed.Clone(),
                backpackCount = _backpackCount,
                backpackGoldDg = _backpackGoldDg,
                dynamiteCharges = _dynamiteCharges,
                dynamiteBought = _dynamiteBought,
                droppedOre = EncodeDroppedOres(),
                shippedGoldDg = _shippedGoldDg,
                godRestored = _godRestored,
                finaleSeen = _finaleSeen || _finaleCutsceneActive,
                introSeen = _introSeen || _introFilmActive,
                tutorialStep = _tutorialStep,
                placedTorches = EncodeTorches(),
                placedLadders = EncodeLadders()
            };

            data.artifactCollected = new bool[_artifacts.Length];
            for (int i = 0; i < _artifacts.Length; i++)
            {
                data.artifactCollected[i] = _artifacts[i] != null && _artifacts[i].IsCollected;
            }

            data.nuggetCollected = new bool[_nuggets.Length];
            for (int i = 0; i < _nuggets.Length; i++)
            {
                data.nuggetCollected[i] = _nuggets[i] != null && _nuggets[i].IsCollected;
            }

            if (_walker != null)
            {
                Vector3 pos = _walker.transform.position;
                data.playerX = pos.x;
                data.playerY = pos.y;
                data.playerZ = pos.z;
                data.playerYaw = _walker.transform.eulerAngles.y;
                data.cameraPitch = _walker.PitchDegrees;
            }

            return data;
        }

        private void LoadSavedGame(SaveLoadResult preloaded = null, MountainGrid freshGrid = null)
        {
            if (_saveStore == null)
            {
                return;
            }

            SaveLoadResult result = preloaded ?? _saveStore.Load();
            if (result.Loaded && result.Data != null)
            {
                ApplySaveData(result.Data, true, freshGrid);
            }
            else if (result.Failed)
            {
                _pendingLoadFailureNotice = true;
            }
        }

        private void ApplySaveData(SaveData data, bool hasSave = true, MountainGrid freshGrid = null)
        {
            _ledger.Restore(data.totalGoldDg, data.coins);
            _progression.RestoreState(data.xp, data.level, data.earnedPoints, data.spentPoints, data.goldXpApplied, data.upgradeLevels, data.skillRanks);
            _goals.RestoreState(
                data.goalActiveIndex,
                data.goalCompleted,
                data.goalBlocksBroken,
                data.goalTotalGoldDg,
                data.goalVeinVoxels,
                data.goalCavesOpened,
                data.goalArtifactsFound,
                data.goalDepthMeters,
                data.goalCrystalVoxels,
                data.goalHeartBroken,
                data.shippedGoldDg);
            _playTimeSeconds = Mathf.Max(0f, data.playTimeSeconds);
            _announcedMeter = Mathf.Max(0, Mathf.FloorToInt(data.announcedDepthMeters));
            _visitedStrataMask = data.visitedStrataMask;
            _crystalsFound = Mathf.Max(0, data.crystalsFound);
            _toolUsed = new bool[ToolCatalog.ToolCount];
            if (data.toolUsed != null)
            {
                for (int i = 0; i < _toolUsed.Length && i < data.toolUsed.Length; i++)
                {
                    _toolUsed[i] = data.toolUsed[i];
                }
            }

            _dynamiteCharges = Mathf.Clamp(data.dynamiteCharges, 0, 999);
            _dynamiteBought = Mathf.Clamp(data.dynamiteBought, 0, 9999);

            // Mountain voxel state (v2.28): a v9 save carries its generation seed; migrated saves (seed == 0) and
            // new profiles roll a fresh random mountain. Old / malformed snapshots are rejected by ApplySnapshot and
            // leave the freshly generated mountain intact.
            int saveSeed = data.mountainSeed > 0 ? data.mountainSeed : (freshGrid != null ? freshGrid.Seed : MountainGrid.RollNewSeed(_grid != null ? _grid.Seed : 0));
            MountainGrid grid = freshGrid != null && freshGrid.Seed == saveSeed ? freshGrid : new MountainGrid(saveSeed);
            bool snapshotApplied = false;
            if (data.mountainData != null && data.mountainData.Length > 0)
            {
                snapshotApplied = grid.ApplySnapshot(
                    data.mountainData,
                    data.mountainOpenedCaveMask,
                    data.mountainHeartBroken,
                    data.mountainBlocksBroken,
                    data.mountainVeinVoxels,
                    data.mountainCrystalVoxels,
                    data.mountainDeepestDepth,
                    data.mountainDeepestMaterial);
            }
            _grid = grid;
            if (_mountain != null)
            {
                bool alreadyShown = ReferenceEquals(_mountain.Grid, grid) && _mountain.IsInitialized && !snapshotApplied;
                if (!alreadyShown)
                {
                    _mountain.RebuildWithGrid(grid);
                }
            }

            PositionPickupsForGrid();
            RestoreDroppedOres(data.droppedOre);

            for (int i = 0; i < _artifacts.Length; i++)
            {
                if (_artifacts[i] != null)
                {
                    _artifacts[i].RestoreCollected(data.artifactCollected != null && i < data.artifactCollected.Length && data.artifactCollected[i]);
                }
            }

            for (int i = 0; i < _nuggets.Length; i++)
            {
                if (_nuggets[i] != null)
                {
                    _nuggets[i].RestoreCollected(data.nuggetCollected != null && i < data.nuggetCollected.Length && data.nuggetCollected[i]);
                }
            }

            if (_walker != null)
            {
                var savedPosition = new Vector3(data.playerX, data.playerY, data.playerZ);
                bool valid = hasSave && IsValidPlayerPosition(savedPosition);
                Vector3 position = valid ? savedPosition : _respawnPosition;
                float yaw = valid ? data.playerYaw : _respawnYaw;
                float pitch = valid ? data.cameraPitch : 0f;
                _walker.RestorePose(position, yaw, pitch);
            }

            RestorePlaceables(data);
            _backpackCount = Mathf.Max(0, data.backpackCount);
            _backpackGoldDg = Math.Max(0L, data.backpackGoldDg);
            if (_backpackCount == 0)
            {
                _backpackGoldDg = 0L;
            }

            _crushActive = false;
            _crushRemaining = 0f;
            _crushTotal = 0f;
            _crushPendingCount = 0;
            _crushPendingGoldDg = 0L;
            _pourActive = false;
            _pourRemaining = 0f;
            _pourTotal = 0f;
            _pourPieces = 0;
            _pourGoldDg = 0L;
            _pourChunksTotal = 0;
            _pourChunksEmitted = 0;
            _pourTransferredPieces = 0;
            _pourTransferredGoldDg = 0L;
            _pourEmitTimer = 0f;
            _pendingBackpackOverflowToast = null;
            _introFilmActive = false;
            _shippedGoldDg = Math.Max(0L, data.shippedGoldDg);
            _godRestored = data.godRestored;
            _finaleSeen = data.finaleSeen;
            _introSeen = data.introSeen;
            _tutorialStep = Mathf.Clamp(data.tutorialStep, 0, 4);
            if (_finaleSeen)
            {
                _tutorialStep = 4;
            }
            _finaleCutsceneActive = false;
            _finaleCutsceneRemaining = 0f;
            _finaleCutsceneTotal = 0f;
            _pendingGodRestore = _goals.IsCompleted(GoalSystem.GoalHeart) && !_godRestored;
            BackpackChanged?.Invoke();

            _activeSkills.ResetTransient();
            _senseRemaining = 0f;
            _senseText = null;
            _selectedTool = ToolId.Hands;
            RefreshArtifactBoost();
            ApplyBonuses();
        }

        // ------------------------------------------------------------------ Co-op (host authoritative world + shared state)

        private static string Inv(long value) => value.ToString(System.Globalization.CultureInfo.InvariantCulture);

        private static string Inv(float value) => value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

        /// <summary>Serialises the shared co-op state (gold in kg, money, backpack, progression, goals) as a compact line.</summary>
        public string ExportCoopState()
        {
            var sb = new System.Text.StringBuilder(256);
            sb.Append(Inv(_ledger.TotalGoldDg)).Append('|').Append(Inv(_ledger.Coins)).Append('|').Append(Inv(_shippedGoldDg)).Append('|');
            sb.Append(Inv(_backpackCount)).Append('|').Append(Inv(_backpackGoldDg)).Append('|');
            sb.Append(Inv(_progression.Xp)).Append('|').Append(Inv(_progression.Level)).Append('|').Append(Inv(_progression.EarnedPoints)).Append('|');
            sb.Append(Inv(_progression.SpentPoints)).Append('|').Append(Inv(_progression.GoldXpApplied)).Append('|');
            sb.Append(Inv(_goals.ActiveIndex)).Append('|');
            int mask = 0;
            for (int i = 0; i < GoalSystem.GoalCount; i++)
            {
                if (_goals.IsCompleted(i)) mask |= 1 << i;
            }

            sb.Append(Inv(mask)).Append('|');
            sb.Append(Inv(_goals.BlocksBroken)).Append('|').Append(Inv(_goals.TotalGoldDg)).Append('|').Append(Inv(_goals.VeinVoxels)).Append('|');
            sb.Append(Inv(_goals.CavesOpened)).Append('|').Append(Inv(_goals.ArtifactsFound)).Append('|').Append(Inv(Mathf.RoundToInt(_goals.DepthMeters * 10f))).Append('|');
            sb.Append(Inv(_goals.CrystalVoxels)).Append('|').Append(_goals.HeartBroken ? '1' : '0').Append('|');
            int[] upgrades = _progression.GetUpgradeLevelsSnapshot();
            for (int i = 0; i < upgrades.Length; i++) sb.Append(Inv(upgrades[i])).Append('|');
            int[] skills = _progression.GetSkillRanksSnapshot();
            for (int i = 0; i < skills.Length; i++) sb.Append(Inv(skills[i])).Append('|');
            sb.Append(_godRestored ? '1' : '0').Append('|').Append(_finaleSeen ? '1' : '0').Append('|').Append(_crushActive ? '1' : '0');
            // v2.23 tail: consumable dynamite stock + shared collected pickup masks (artifacts & nuggets).
            sb.Append('|').Append(Inv(_dynamiteCharges)).Append('|').Append(Inv(CollectedArtifactMask)).Append('|').Append(Inv(CollectedNuggetMask));
            // v2.28 tail: total dynamite purchases (dynamic price) after the pickup masks.
            sb.Append('|').Append(Inv(_dynamiteBought));
            return sb.ToString();
        }

        /// <summary>Client: applies the host's shared state snapshot.</summary>
        public void NetApplyState(string payload)
        {
            if (string.IsNullOrEmpty(payload) || _ledger == null)
            {
                return;
            }

            string[] p = payload.Split('|');
            // Layout: 20 header fields, UpgradeCount upgrade levels, SkillCount skill ranks, then 3 flags.
            int upgradesStart = 20;
            int skillsStart = upgradesStart + PlayerProgression.UpgradeCount;
            int flagsStart = skillsStart + PlayerProgression.SkillCount;
            if (p.Length < flagsStart + 3)
            {
                return;
            }

            var c = System.Globalization.CultureInfo.InvariantCulture;
            long Long(int i) => long.TryParse(p[i], System.Globalization.NumberStyles.Integer, c, out long v) ? v : 0L;
            int Int(int i) => int.TryParse(p[i], System.Globalization.NumberStyles.Integer, c, out int v) ? v : 0;
            long totalGold = Long(0), coins = Long(1), shipped = Long(2);
            int xp = Int(5), level = Math.Max(1, Int(6)), earned = Int(7), spent = Int(8), goldXp = Int(9);
            int active = Int(10), mask = Int(11);
            var completed = new bool[GoalSystem.GoalCount];
            for (int i = 0; i < GoalSystem.GoalCount; i++) completed[i] = (mask & (1 << i)) != 0;
            int blocks = Int(12), vein = Int(14), caves = Int(15), artifacts = Int(16), crystal = Int(18);
            long goalGold = Long(13);
            float depth = Int(17) / 10f;
            bool heart = p[19] == "1";
            var upgrades = new int[PlayerProgression.UpgradeCount];
            for (int i = 0; i < upgrades.Length && upgradesStart + i < p.Length; i++) upgrades[i] = Int(upgradesStart + i);
            var skills = new int[PlayerProgression.SkillCount];
            for (int i = 0; i < skills.Length && skillsStart + i < p.Length; i++) skills[i] = Int(skillsStart + i);

            int[] upgradesBefore = _progression.GetUpgradeLevelsSnapshot();
            _ledger.Restore(totalGold, coins);
            _progression.RestoreState(xp, level, earned, spent, goldXp, upgrades, skills);
            bool upgradesChanged = false;
            for (int i = 0; i < upgradesBefore.Length && i < upgrades.Length; i++)
            {
                if (upgradesBefore[i] != upgrades[i])
                {
                    upgradesChanged = true;
                    break;
                }
            }

            _goals.RestoreState(active, completed, blocks, goalGold, vein, caves, artifacts, depth, crystal, heart, shipped);
            _shippedGoldDg = Math.Max(0L, shipped);
            // Co-op backpacks are per player: the backpack/crush state is local to each client and is NOT overwritten
            // by the host's STATE snapshot (previously every player shared the host's single backpack).
            _godRestored = p[flagsStart] == "1";
            _finaleSeen = p[flagsStart + 1] == "1";
            int tailStart = flagsStart + 3;
            if (p.Length > tailStart)
            {
                _dynamiteCharges = Mathf.Clamp(Int(tailStart), 0, 999);
            }

            if (p.Length > tailStart + 2)
            {
                ApplyNetworkPickupMasks(Int(tailStart + 1), Int(tailStart + 2));
            }

            if (p.Length > tailStart + 3)
            {
                _dynamiteBought = Mathf.Clamp(Int(tailStart + 3), 0, 9999);
            }

            ApplyBonuses();
            GoldChanged?.Invoke(_ledger.TotalGoldDg, _ledger.Coins);
            BackpackChanged?.Invoke();
            ProgressChanged?.Invoke();
            if (upgradesChanged)
            {
                ToolUnlockChanged?.Invoke();
            }

            CoopStateChanged?.Invoke();
        }

        /// <summary>Client: replaces the local mountain with the host's voxel snapshot (base64 compressed RLE) + seed.</summary>
        public bool NetApplyWorld(string base64, int seed = 0)
        {
            if (string.IsNullOrEmpty(base64))
            {
                return false;
            }

            byte[] bytes;
            try
            {
                bytes = Convert.FromBase64String(base64);
            }
            catch (FormatException)
            {
                return false;
            }

            int useSeed = seed > 0 ? seed : (_grid != null ? _grid.Seed : MountainGrid.DefaultSeed);
            var grid = new MountainGrid(useSeed);
            if (!grid.ApplySnapshot(bytes, 0, false, 0, 0, 0, 0f, -1))
            {
                return false;
            }

            _grid = grid;
            _mountain?.RebuildWithGrid(grid);
            PositionPickupsForGrid();
            ClearDroppedOres();
            _crushActive = false;
            _crushRemaining = 0f;
            _crushTotal = 0f;
            _pourActive = false;
            _pourRemaining = 0f;
            _pourTotal = 0f;
            _pourPieces = 0;
            _pourGoldDg = 0L;
            _pourChunksTotal = 0;
            _pourChunksEmitted = 0;
            _pourTransferredPieces = 0;
            _pourTransferredGoldDg = 0L;
            _pourEmitTimer = 0f;
            return true;
        }

        /// <summary>Client: after the world snapshot arrived, stop being a single-player host-like session.</summary>
        public void NetFinishClientJoin()
        {
            _coopClientJoined = true;
            _pendingCoopJoin = false;
            _suppressLocalSave = true;
            _introFilmActive = false;
            // Server sessions are fully isolated from the single-player save: nothing from the local backpack or an
            // unfinished local crush carries into the host's world (the host's STATE + world snapshot are authoritative).
            _backpackCount = 0;
            _backpackGoldDg = 0L;
            _pendingBackpackOverflowToast = null;
            ClearDroppedOres();
            _crushActive = false;
            _crushRemaining = 0f;
            _crushTotal = 0f;
            _crushPendingCount = 0;
            _crushPendingGoldDg = 0L;
            _pourActive = false;
            _pourRemaining = 0f;
            _pourTotal = 0f;
            _pourPieces = 0;
            _pourGoldDg = 0L;
            _pourChunksTotal = 0;
            _pourChunksEmitted = 0;
            _pourTransferredPieces = 0;
            _pourTransferredGoldDg = 0L;
            _pourEmitTimer = 0f;
            BackpackChanged?.Invoke();

            // A joining client spawns next to the host (not inside them): host faces the mountain, clients stand a
            // little ahead-left / ahead-right so nobody stares into another miner's face on connect.
            if (_walker != null)
            {
                int id = _network != null ? Mathf.Max(0, _network.LocalPlayerId) : 0;
                Vector3 offset = id == 1 ? new Vector3(-1.4f, 0f, 3.2f)
                    : id == 2 ? new Vector3(1.6f, 0f, 3.4f)
                    : id == 3 ? new Vector3(0f, 0f, 5.0f)
                    : Vector3.zero;
                _walker.RestorePose(_respawnPosition + offset, _respawnYaw, 0f);
            }

            // Shared co-op world: torches/ladders come from the host, weather/time follows the host.
            ResetPlaceablesForJoin();
            _weather?.SetNetworkFollower(true);
            _village?.EndCinematic();
            _introSeen = true;
            _tutorialStep = 4;
            _pendingGodRestore = false;
            _finaleCutsceneActive = false;
            TutorialChanged?.Invoke();
            ProgressChanged?.Invoke();
            CoopStateChanged?.Invoke();
        }

        // ------------------------------------------------------------------ Co-op profile isolation (v2.23)

        public bool IsCoopHostProfile => _coopHostProfile;
        public bool IsCoopClientJoined => _coopClientJoined;
        public string ActiveSavePath => _saveStore != null ? _saveStore.SavePath : string.Empty;

        private SaveStore CreateSingleStore()
        {
            return new SaveStore();
        }

        private SaveStore CreateCoopHostStore()
        {
            return new SaveStore(null, "save_coop");
        }

        private void LoadProfileFromActiveStore()
        {
            SaveLoadResult result = _saveStore != null ? _saveStore.Load() : null;
            if (result != null && result.Loaded && result.Data != null)
            {
                ApplySaveData(result.Data, true);
                _pendingLoadFailureNotice = false;
            }
            else
            {
                ApplySaveData(new SaveData(), false);
                _pendingLoadFailureNotice = result != null && result.Failed;
            }

            if (_coopHostProfile)
            {
                _introSeen = true;
                _tutorialStep = 4;
                _pendingGodRestore = false;
            }

            NotifyAllStateChanged();
        }

        private void NotifyAllStateChanged()
        {
            GoldChanged?.Invoke(TotalGoldDg, Coins);
            ToolChanged?.Invoke(_selectedTool);
            ToolUnlockChanged?.Invoke();
            BackpackChanged?.Invoke();
            ProgressChanged?.Invoke();
            EffectsChanged?.Invoke();
            TutorialChanged?.Invoke();
            CoopStateChanged?.Invoke();
        }

        /// <summary>
        /// Starts hosting a co-op server on its own save slot (save_coop.json): single-player progress stays untouched
        /// and server progress never leaks into the single-player world.
        /// </summary>
        public bool StartCoopHost(int port = NetworkSession.DefaultPort)
        {
            if (_network == null || _network.IsConnected)
            {
                return false;
            }

            _coopSwitchingRole = true;
            try
            {
                if (!_coopHostProfile)
                {
                    SaveNow(false); // keep the current single-player progress in its own slot
                    _saveStore = CreateCoopHostStore();
                    _coopHostProfile = true;
                    _coopClientJoined = false;
                    _pendingCoopJoin = false;
                    _suppressLocalSave = false;
                    LoadProfileFromActiveStore();
                }

                bool started = _network.StartHost(port);
                if (!started)
                {
                    _coopHostProfile = false;
                    _saveStore = CreateSingleStore();
                    LoadProfileFromActiveStore();
                    return false;
                }

                return true;
            }
            finally
            {
                _coopSwitchingRole = false;
            }
        }

        /// <summary>Joins a friend's server as a client; the local single-player save is never written while in co-op.</summary>
        public bool JoinCoop(string address, int port = NetworkSession.DefaultPort)
        {
            if (_network == null || _network.IsConnected)
            {
                return false;
            }

            _coopSwitchingRole = true;
            try
            {
                if (_coopHostProfile)
                {
                    SaveNow(false);
                    _network.Disconnect();
                    _coopHostProfile = false;
                    _saveStore = CreateSingleStore();
                    LoadProfileFromActiveStore();
                }

                _pendingCoopJoin = true;
                _coopClientJoined = false;
                _suppressLocalSave = true;
                bool ok = _network.Join(address, port);
                if (!ok)
                {
                    _pendingCoopJoin = false;
                    _suppressLocalSave = false;
                }

                return ok;
            }
            finally
            {
                _coopSwitchingRole = false;
            }
        }

        /// <summary>Leaves the co-op session: saves server state (host) and reloads the local single-player world.</summary>
        public void LeaveCoop()
        {
            if (_network == null)
            {
                return;
            }

            _coopSwitchingRole = true;
            try
            {
                bool hostSession = _network.IsHost || _coopHostProfile;
                bool clientSession = _coopClientJoined || _pendingCoopJoin || _network.IsClient;
                if (hostSession && _coopHostProfile)
                {
                    SaveNow(false); // server save slot
                }

                _network.Disconnect();
                if (hostSession || clientSession)
                {
                    ScheduleSinglePlayerReload();
                }
            }
            finally
            {
                _coopSwitchingRole = false;
            }
        }

        private void ScheduleSinglePlayerReload()
        {
            _suppressLocalSave = true;
            _reloadToSinglePlayer = true;
        }

        // ------------------------------------------------------------------ Co-op chat / feed / nicknames

        public void SendChatMessage(string text)
        {
            if (string.IsNullOrWhiteSpace(text) || _network == null || !_network.IsConnected)
            {
                return;
            }

            _network.SendChatMessage(text);
        }

        public void NotifyChatMessage(string sender, string text)
        {
            ChatMessageReceived?.Invoke(sender, text);
        }

        public void NotifyCoopFeed(string text)
        {
            CoopFeedReceived?.Invoke(text);
        }

        /// <summary>Menus call these instead of touching PlayerProgression directly: on a co-op client the request goes to the host.</summary>
        public bool TryBuyUpgradeNet(int upgradeIndex)
        {
            if (_network != null && _network.IsConnectedClient)
            {
                _network.SendBuyRequest(upgradeIndex);
                return false;
            }

            return _progression.TryBuyUpgrade(upgradeIndex);
        }

        public bool TryInvestSkillNet(int skillIndex)
        {
            if (_network != null && _network.IsConnectedClient)
            {
                _network.SendInvestRequest(skillIndex);
                return false;
            }

            return _progression.TryInvestSkill(skillIndex);
        }

        public bool TryResetSkillsNet()
        {
            if (_network != null && _network.IsConnectedClient)
            {
                _network.SendResetSkillsRequest();
                return false;
            }

            return _progression.TryResetSkills();
        }

        // Host handlers for client requests (called by NetworkSession on the main thread).
        public void NetHostHandleBuy(int upgradeIndex) => _progression.TryBuyUpgrade(upgradeIndex);

        /// <summary>Host: a co-op client crushed its own backpack at the crusher; credit the shared gold and wallet.</summary>
        public void NetHostHandleCrush(int pieces, long goldDg)
        {
            if (pieces < 0 || pieces > 2000 || goldDg < 0L || goldDg > 100000000L)
            {
                return;
            }

            if (goldDg > 0L)
            {
                CreditGoldInternal(goldDg);
                _shippedGoldDg += goldDg;
                _goals.RegisterShippedGold(_shippedGoldDg);
                if (!_finaleCutsceneActive)
                {
                    DispatchTruckGlobally();
                }

                ToastRequested?.Invoke($"Напарник переработал руду: +{HudFormatting.FormatGoldKg(goldDg)} → +{HudFormatting.FormatMoney(EconomyRules.GoldToMoney(goldDg))} мон.", ToastKind.Gold);
                SaveNow(false);
            }
        }

        public void NetHostHandleInvest(int skillIndex) => _progression.TryInvestSkill(skillIndex);

        public void NetHostHandleResetSkills() => _progression.TryResetSkills();

        private bool IsValidPlayerPosition(Vector3 position)
        {
            if (position.x < -47f || position.x > 47f || position.z < -37f || position.z > 75f || position.y < -39.5f || position.y > 78f)
            {
                return false;
            }

            return !Physics.CheckSphere(position + (Vector3.up * 0.9f), 0.34f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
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

            string[] startupArgs = Environment.GetCommandLineArgs();
            bool qaCoopHost = Array.IndexOf(startupArgs, "-coopHost") >= 0;
            bool qaCoopJoin = Array.IndexOf(startupArgs, "-coopJoin") >= 0;
            // v2.29: a normal launch opens on the main menu with the game world visible behind it. QA flags that
            // jump straight into a specific mode skip the main menu, just like -skipIntro did before.
            FrontEndMenuActive = ShouldShowMainMenu(startupArgs);
            _saveStore = qaCoopHost ? new SaveStore(null, "save_coop") : new SaveStore();
            _coopHostProfile = qaCoopHost;

            // v2.28: every new game rolls a fresh random mountain seed; a loaded save keeps its own seed. The grid is
            // created once here and reused by ApplySaveData (so loading a save does not generate / mesh it twice).
            SaveLoadResult startupLoad = null;
            int startupSeed = 0;
            if (!qaCoopJoin)
            {
                startupLoad = _saveStore.Load();
                HasExistingSave = startupLoad.Loaded && startupLoad.Data != null;
                if (startupLoad.Loaded && startupLoad.Data != null)
                {
                    startupSeed = startupLoad.Data.mountainSeed;
                }
            }

            if (startupSeed <= 0)
            {
                int qaSeed = ParseQaSeedArg(startupArgs);
                startupSeed = qaSeed > 0 ? qaSeed : MountainGrid.RollNewSeed();
            }

            var startupGrid = new MountainGrid(startupSeed);
            if (_mountain != null)
            {
                _mountain.Initialize(startupGrid);
                _grid = _mountain.Grid;
            }
            else
            {
                _grid = startupGrid;
            }

            _network = GetComponent<NetworkSession>();
            if (_network == null)
            {
                _network = gameObject.AddComponent<NetworkSession>();
            }

            _network.Configure(this);
            _network.Changed += OnNetworkChanged;
            _weather = UnityEngine.Object.FindAnyObjectByType<WeatherView>();
            _progression.Changed += OnProgressionChanged;
            _progression.LevelGained += OnLevelGained;
            _progression.UpgradePurchased += OnUpgradePurchased;
            _progression.SkillChanged += OnSkillChanged;
            _goals.GoalCompleted += OnGoalCompleted;
            _goals.ProgressChanged += OnGoalsProgressChanged;

            for (int i = 0; i < _nuggets.Length; i++)
            {
                _nuggets[i]?.Initialize();
            }

            for (int i = 0; i < _artifacts.Length; i++)
            {
                _artifacts[i]?.Initialize();
            }

            PositionPickupsForGrid();
            ApplyBonuses();

            if (_walker != null)
            {
                _walker.Initialize();
            }

            if (_playerTools != null)
            {
                _playerTools.Initialize(this, _playerCamera, _walker, _balance);
            }

            if (qaCoopJoin)
            {
                _pendingCoopJoin = true;
                _suppressLocalSave = true;
            }
            else
            {
                LoadSavedGame(startupLoad, startupGrid);
            }
        }

        /// <summary>QA / quick-start flags skip the starting main menu so screenshots and tests land straight in the world.</summary>
        private static bool ShouldShowMainMenu(string[] args)
        {
            if (args == null)
            {
                return true;
            }

            string[] skipFlags =
            {
                "-skipIntro", "-finalScreen", "-qaGod", "-qaFilmIntro", "-coopHost", "-coopJoin",
                "-qaVillageFilm", "-qaWater", "-qaGodFigure", "-qaConvoy", "-qaTruck"
            };
            for (int i = 0; i < skipFlags.Length; i++)
            {
                if (Array.IndexOf(args, skipFlags[i]) >= 0)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>Optional QA flag `-qaSeed N`: forces a reproducible mountain seed for screenshots / manual checks.</summary>
        private static int ParseQaSeedArg(string[] args)
        {
            int index = Array.IndexOf(args, "-qaSeed");
            if (index >= 0 && index + 1 < args.Length && int.TryParse(args[index + 1], out int seed) && seed > 0)
            {
                return seed;
            }

            return 0;
        }

        /// <summary>Moves the scene pickup views onto the cave floors of the current (possibly random) grid.</summary>
        private void PositionPickupsForGrid()
        {
            if (_grid == null)
            {
                return;
            }

            Vector3[] artifactPositions = MountainLayout.GetArtifactPositions(_grid);
            for (int i = 0; i < _artifacts.Length && i < artifactPositions.Length; i++)
            {
                ArtifactView artifact = _artifacts[i];
                if (artifact != null)
                {
                    artifact.transform.position = artifactPositions[i] + (Vector3.up * 0.26f);
                }
            }

            Vector3[] nuggetPositions = MountainLayout.GetNuggetPositions(_grid);
            for (int i = 0; i < _nuggets.Length && i < nuggetPositions.Length; i++)
            {
                NuggetView nugget = _nuggets[i];
                if (nugget == null)
                {
                    continue;
                }

                float targetHeight = Mathf.Min(0.42f, 0.16f + ((nugget.GoldDg - 25L) * 0.0016f));
                nugget.transform.position = nuggetPositions[i] + (Vector3.up * ((targetHeight * 0.5f) + 0.005f));
            }
        }

        private void OnNetworkChanged()
        {
            // Network status changes (connecting / failed / connected / players count) refresh the open co-op window live.
            _weather?.SetNetworkFollower(_network != null && _network.IsConnectedClient);
            if (!_coopSwitchingRole && _network != null)
            {
                if (_pendingCoopJoin && !_network.IsClient && !_network.IsConnected)
                {
                    _pendingCoopJoin = false;
                    _suppressLocalSave = false;
                }

                if (_coopClientJoined && !_network.IsConnectedClient && !_reloadToSinglePlayer)
                {
                    // Host closed the server or the connection dropped: return to the untouched single-player world.
                    ScheduleSinglePlayerReload();
                }

                if (_coopHostProfile && !_network.IsHost && !_reloadToSinglePlayer && !_quitting)
                {
                    SaveNow(false);
                    ScheduleSinglePlayerReload();
                }
            }

            CoopStateChanged?.Invoke();
        }

        private void Start()
        {
            TryApplyQaPose();

            // QA / quick co-op launch: -coopHost hosts on the default port, -coopJoin <ip> joins that host.
            string[] coopArgs = Environment.GetCommandLineArgs();
            if (Array.IndexOf(coopArgs, "-coopHost") >= 0)
            {
                _network?.StartHost(NetworkSession.DefaultPort);
            }

            int coopJoinIndex = Array.IndexOf(coopArgs, "-coopJoin");
            if (coopJoinIndex >= 0 && coopJoinIndex + 1 < coopArgs.Length)
            {
                JoinCoop(coopArgs[coopJoinIndex + 1], NetworkSession.DefaultPort);
            }

            if (_playerTools != null)
            {
                _playerTools.Tick(0f);
            }

            string[] args = Environment.GetCommandLineArgs();
            bool qaVillageFilm = Array.IndexOf(args, "-qaVillageFilm") >= 0 || Array.IndexOf(args, "-qaWater") >= 0 || Array.IndexOf(args, "-qaGodFigure") >= 0;
            if (Array.IndexOf(args, "-qaConvoy") >= 0)
            {
                // QA: preview the finale cutscene after a short delay (gives screenshot tooling time to focus the window).
                _qaConvoyCountdown = 5f;
            }
            else if (Array.IndexOf(args, "-qaTruck") >= 0)
            {
                // QA: send the solo delivery truck off down the country road after a short delay.
                _qaTruckCountdown = 2.5f;
            }
            else if (qaVillageFilm)
            {
                _introSeen = true;
                _tutorialStep = 4;
                _village?.PreviewFinaleShot(30f, _playerCamera);
                TutorialChanged?.Invoke();
            }
            else if (Array.IndexOf(args, "-qaFilmIntro") >= 0)
            {
                // QA: force the intro film even when the save already knows it.
                BeginIntroFilm();
            }
            else if (Array.IndexOf(args, "-skipIntro") >= 0 || Array.IndexOf(args, "-finalScreen") >= 0 || Array.IndexOf(args, "-qaGod") >= 0
                || Array.IndexOf(args, "-coopHost") >= 0 || Array.IndexOf(args, "-coopJoin") >= 0)
            {
                _introSeen = true;
                _tutorialStep = 4;
            }
            else if (FrontEndMenuActive)
            {
                // v2.29: the starting main menu is shown first; the intro film (on a new game) starts only after
                // the player presses «Играть» (MenuView -> StartFromMainMenu).
            }
            else if (!_introSeen)
            {
                BeginIntroFilm();
            }

            GoldChanged?.Invoke(TotalGoldDg, Coins);
            ToolChanged?.Invoke(_selectedTool);
            HudStateChanged?.Invoke(_currentHudState);
            ProgressChanged?.Invoke();
            // The HUD may bind before Start resolves -skipIntro/save state; refresh the coach tip so a dismissed
            // tutorial (tutorialStep = 4) never leaves a stale tip on screen after loading.
            TutorialChanged?.Invoke();
            EffectsChanged?.Invoke();

            if (_pendingLoadFailureNotice)
            {
                _pendingLoadFailureNotice = false;
                ToastRequested?.Invoke("Не удалось загрузить сохранение — начинаем заново", ToastKind.Default);
            }

            if (_pendingGodRestore)
            {
                // A migrated save whose Heart was already broken: God still visits once.
                GodRestoreRequested?.Invoke();
            }
        }

        /// <summary>
        /// QA flags for screenshots and manual checks (only read once, after the save is loaded):
        /// -qaPose x y z yaw pitch teleports the player; -qaAllTools unlocks every tool slot.
        /// </summary>
        private void TryApplyQaPose()
        {
            if (_qaApplied)
            {
                return;
            }

            _qaApplied = true;
            string[] args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-qaAllTools") >= 0)
            {
                _qaAllTools = true;
                ToolUnlockChanged?.Invoke();
            }

            // QA / screenshot helper: -qaBackpack N fills the backpack with N ore pieces before the first frame.
            int qaBackpackIndex = Array.IndexOf(args, "-qaBackpack");
            if (qaBackpackIndex >= 0 && qaBackpackIndex + 1 < args.Length
                && int.TryParse(args[qaBackpackIndex + 1], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int qaBackpackPieces)
                && qaBackpackPieces > 0)
            {
                QaAddOre(qaBackpackPieces, qaBackpackPieces * 10L);
                ProgressChanged?.Invoke();
            }

            if (Array.IndexOf(args, "-qaCrowns") >= 0 && _progression != null)
            {
                _progression.QaUnlockCrowns();
                ProgressChanged?.Invoke();
            }

            if (_walker == null)
            {
                return;
            }

            int index = Array.IndexOf(args, "-qaPose");
            if (index < 0 || index + 5 >= args.Length)
            {
                return;
            }

            var culture = System.Globalization.CultureInfo.InvariantCulture;
            if (float.TryParse(args[index + 1], System.Globalization.NumberStyles.Float, culture, out float x)
                && float.TryParse(args[index + 2], System.Globalization.NumberStyles.Float, culture, out float y)
                && float.TryParse(args[index + 3], System.Globalization.NumberStyles.Float, culture, out float z)
                && float.TryParse(args[index + 4], System.Globalization.NumberStyles.Float, culture, out float yaw)
                && float.TryParse(args[index + 5], System.Globalization.NumberStyles.Float, culture, out float pitch))
            {
                _walker.RestorePose(new Vector3(x, y, z), yaw, pitch);
            }
        }

        private void Update()
        {
            if (_reloadToSinglePlayer)
            {
                _reloadToSinglePlayer = false;
                Time.timeScale = 1f;
                NotifyMenuOpen(false);
                _network?.Disconnect();
                _walker?.UnlockCursor();
                SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
                return;
            }

            if (_ledger == null)
            {
                return;
            }

            if (_qaTruckCountdown > 0f && Time.unscaledDeltaTime > 0f)
            {
                _qaTruckCountdown -= Time.unscaledDeltaTime;
                if (_qaTruckCountdown <= 0f)
                {
                    _yard?.DispatchTruck(1f);
                }
            }

            if (_qaConvoyCountdown > 0f && Time.unscaledDeltaTime > 0f)
            {
                _qaConvoyCountdown -= Time.unscaledDeltaTime;
                if (_qaConvoyCountdown <= 0f)
                {
                    // QA: jump straight to the last two full trucks + cutscene.
                    _finaleCutsceneActive = false;
                    _pendingGodRestore = false;
                    _godRestored = true;
                    _shippedGoldDg = GoalSystem.FinaleGoldDg;
                    StartFinaleCutscene();
                }
            }

            if (_merchantPhraseTimer > 0f && Time.unscaledDeltaTime > 0f)
            {
                _merchantPhraseTimer = Mathf.Max(0f, _merchantPhraseTimer - Time.unscaledDeltaTime);
            }

            if (_stylePhraseTimer > 0f && Time.unscaledDeltaTime > 0f)
            {
                _stylePhraseTimer = Mathf.Max(0f, _stylePhraseTimer - Time.unscaledDeltaTime);
            }

            if (_shopHintCooldown > 0f && Time.unscaledDeltaTime > 0f)
            {
                _shopHintCooldown = Mathf.Max(0f, _shopHintCooldown - Time.unscaledDeltaTime);
            }

            if (_shopOpenDelay > 0f && Time.unscaledDeltaTime > 0f)
            {
                _shopOpenDelay -= Time.unscaledDeltaTime;
                if (_shopOpenDelay <= 0f)
                {
                    _shopOpenDelay = 0f;
                    ShopRequested?.Invoke();
                }
            }

            if (_introFilmActive)
            {
                _introFilmTime += Time.unscaledDeltaTime;
                if (_introFilmTime >= IntroFilmSeconds)
                {
                    FinishIntroFilm();
                }
            }

            if (Time.timeScale > 0f)
            {
                float dt = Time.deltaTime;
                _playTimeSeconds += dt;
                if (_finaleCutsceneActive)
                {
                    _finaleCutsceneRemaining -= dt;
                    float elapsed = _finaleCutsceneTotal - _finaleCutsceneRemaining;
                    if (!_finaleVillagePhaseStarted && elapsed >= FinaleVillageSwitchSeconds)
                    {
                        // Phase 2: live multi-shot fly-through of the village film set — wide shot while the well fills,
                        // medium shot of the joyful villagers, then the hero shot with God above the roofs.
                        _finaleVillagePhaseStarted = true;
                        _village?.BeginFinaleShot(_playerCamera);
                        EffectsChanged?.Invoke();
                        ToastRequested?.Invoke("Вода вернулась в деревню", ToastKind.Default);
                    }

                    if (!_finaleVillagePhaseStarted && _walker != null)
                    {
                        // Phase 1: watch the three loaded trucks roll away down the road and vanish behind the hillock.
                        _walker.LookTowards(new Vector3(0.6f, 1.4f, -39f), 70f * dt);
                    }

                    if (_finaleCutsceneRemaining <= 0f)
                    {
                        CompleteFinaleCutscene();
                    }
                }
                else
                {
                    _autosaveTimer += dt;
                    if (_autosaveTimer >= AutosaveIntervalSeconds)
                    {
                        _autosaveTimer = 0f;
                        SaveNow(true);
                    }
                }

                if (_activeSkills != null && _activeSkills.Tick(dt))
                {
                    ApplyBonuses();
                    EffectsChanged?.Invoke();
                }

                if (_senseRemaining > 0f)
                {
                    _senseRemaining = Mathf.Max(0f, _senseRemaining - dt);
                    if (_senseRemaining <= 0f)
                    {
                        _senseText = null;
                        EffectsChanged?.Invoke();
                    }
                }

                if (_pourActive)
                {
                    UpdatePouring(dt);
                }

                if (_crushActive)
                {
                    _crushRemaining -= dt;
                    if (_crushRemaining <= 0f)
                    {
                        CompleteCrushing();
                    }
                }

                // Periodic support check for placed torches (also catches geometry edited by other systems).
                _torchSupportTimer -= dt;
                if (_torchSupportTimer <= 0f)
                {
                    _torchSupportTimer = 0.25f;
                    ValidateTorchSupport();
                }
            }

            if (_playerTools != null)
            {
                _playerTools.Tick(Time.deltaTime);
            }
        }

        private bool _quitting;

        private void OnApplicationQuit()
        {
            _quitting = true;
            SaveNow(false);
        }

        private void OnProgressionChanged()
        {
            ApplyBonuses();
            ProgressChanged?.Invoke();
        }

        private void OnLevelGained(int level)
        {
            LevelGained?.Invoke(level);
        }

        private void OnUpgradePurchased(int index)
        {
            ToolId? unlocked = ToolCatalog.ToolForUpgradeCard(index);
            if (unlocked.HasValue && unlocked.Value != ToolId.Hands && unlocked.Value != ToolId.Pick && unlocked.Value != ToolId.Dynamite
                && _progression.GetToolLevelTotal(unlocked.Value) == 1)
            {
                var tool = unlocked.Value;
                ToastRequested?.Invoke($"Открыто: {ToolCatalog.ToolName(tool)} ({(int)tool + 1})", ToastKind.Default);
                ToolUnlockChanged?.Invoke();
            }

            UpgradePurchased?.Invoke(index);
            SaveNow(true);
        }

        /// <summary>QA/tests: grants consumable dynamite charges without going through the shop.</summary>
        public void QaAddDynamiteCharges(int amount)
        {
            if (amount <= 0)
            {
                return;
            }

            _dynamiteCharges = Mathf.Min(999, _dynamiteCharges + amount);
            ProgressChanged?.Invoke();
        }

        /// <summary>
        /// Buys one single-use dynamite charge for coins (host/single-player; co-op client sends a request).
        /// v2.31: charges are 10x pricier — base 300 + 150 coins per previous purchase (was 30 + 15).
        /// </summary>
        public bool TryBuyDynamiteChargeNet()
        {
            int price = DynamitePriceCoins;
            if (_network != null && _network.IsConnectedClient)
            {
                if (_ledger.Coins >= price)
                {
                    _network.SendBuyDynamiteRequest();
                    ToastRequested?.Invoke("Запрос на покупку динамита отправлен", ToastKind.Default);
                }

                return false;
            }

            if (!TryBuyDynamiteChargeLocal())
            {
                return false;
            }

            _network?.NotifyLocalStateChanged();
            SaveNow(false);
            return true;
        }

        private bool TryBuyDynamiteChargeLocal()
        {
            int price = DynamitePriceCoins;
            if (_dynamiteCharges >= 999 || _ledger == null || !_ledger.TrySpendCoins(price))
            {
                return false;
            }

            _dynamiteCharges++;
            _dynamiteBought = Mathf.Clamp(_dynamiteBought + 1, 0, 9999);
            GoldChanged?.Invoke(_ledger.TotalGoldDg, _ledger.Coins);
            ProgressChanged?.Invoke();
            ToastRequested?.Invoke($"Куплен заряд динамита (+1) · осталось: {_dynamiteCharges} шт. · следующий: {DynamitePriceCoins} монет", ToastKind.Gold);
            return true;
        }

        public void NetHostHandleBuyDynamite()
        {
            if (TryBuyDynamiteChargeLocal())
            {
                _network?.NotifyLocalStateChanged();
                SaveNow(false);
            }
        }

        /// <summary>Consumes one dynamite charge when a charge is placed; a co-op client asks the host to deduct it.</summary>
        public bool ConsumeDynamiteCharge()
        {
            if (_network != null && _network.IsConnectedClient)
            {
                _network.SendDynamiteUseRequest();
                return true;
            }

            if (_dynamiteCharges <= 0)
            {
                return false;
            }

            _dynamiteCharges--;
            ProgressChanged?.Invoke();
            _network?.NotifyLocalStateChanged();
            SaveNow(false);
            return true;
        }

        public void NetHostHandleDynamiteUsed()
        {
            if (_dynamiteCharges > 0)
            {
                _dynamiteCharges--;
            }

            ProgressChanged?.Invoke();
            _network?.NotifyLocalStateChanged();
            SaveNow(false);
        }

        private void OnSkillChanged(int index)
        {
            SkillChanged?.Invoke(index);
            SaveNow(true);
        }

        private void OnGoalCompleted(int index)
        {
            switch (index)
            {
                case GoalSystem.GoalBlocks:
                    GrantXp(_balance.XpFirstToolUse);
                    ToastRequested?.Invoke("Инструменты покупаются в лавке торговца в лагере (E)", ToastKind.Default);
                    break;
                case GoalSystem.GoalFirstGold:
                    GrantMilestone();
                    break;
                case GoalSystem.GoalDepth:
                case GoalSystem.GoalCollector:
                    GrantMilestone();
                    break;
                case GoalSystem.GoalHeart:
                    GrantMilestone();
                    ToastRequested?.Invoke("Сердце горы вскрыто!", ToastKind.Gold);
                    RequestGodRestore();
                    break;
                case GoalSystem.GoalTrucks:
                    StartFinaleCutscene();
                    break;
            }

            GoalCompleted?.Invoke(index);
            SaveNow(true);
        }

        private void GrantMilestone()
        {
            // v2.31: milestones grant XP only; skill points come strictly from levels (19 x 6 = 114) and the whole skill
            // tree now costs exactly 114 points (12 passives x 9 + 3 crowns x 2), so no free points are left unspendable.
            if (_balance != null)
            {
                GrantXp(_balance.XpMilestone);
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

            if (_walker != null)
            {
                int movementBp = _activeSkills != null ? _activeSkills.MovementBonusBp : 0;
                float heavy = _progression.HeavyToolMultiplier(_selectedTool, ToolCatalog.HeavyWalkMultiplier(_selectedTool));
                _walker.SpeedMultiplier = _progression.WalkSpeedMultiplier * (1f + (movementBp / 10000f)) * heavy;
                _walker.JumpHeightMultiplier = _progression.JumpHeightMultiplier;
            }
        }
    }
}
