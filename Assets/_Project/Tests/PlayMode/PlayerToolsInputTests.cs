using System.Collections;
using GoldTon.Deposits;
using GoldTon.Player;
using GoldTon.UI;
using GoldTon.Washing;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using InputMouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// Drives the real Input System actions of PlayerTools with simulated keyboard and mouse:
    /// build mode, sluice placement, pan washing, shovel digging/loading, collecting and removing.
    /// </summary>
    public sealed class PlayerToolsInputTests
    {
        private static readonly Vector2 MouseCenter = new Vector2(800f, 450f);

        // Standing spots and aim targets for the layered Act 1 mounds (5 x 5 footprint, layers 0.5 m; deposits at
        // x = -6.0, 2.9, 11.8, z = 0.63; pads at z = -2.2). Slot 0 (layer 0, row 0, col 0) of the mid and east mounds is
        // a one-cell loose sand block: its top sits at y = 0.49, centres at (1.4, -0.87) and (10.3, -0.87).
        private static readonly Vector3 GapWestFeet = new Vector3(0.0f, 0.02f, 0.3f);
        private static readonly Vector3 MidCell0Top = new Vector3(1.4f, 0.49f, -0.87f);
        // Top cell of the west mound column (row 0, col 1): two cells tall, top at y = 0.99, slot 26.
        private const int WestTallColumnTopSlot = 26;
        private static readonly Vector3 WestFarFeet = new Vector3(-6.75f, 0.02f, -2.4f);
        private static readonly Vector3 WestTallColumnTop = new Vector3(-6.75f, 0.99f, -0.87f);
        private static readonly Vector3 Pad1LookFrom = new Vector3(-1.2f, 0.02f, -4.1f);
        private static readonly Vector3 Pad1Target = new Vector3(-1.2f, 0.15f, -2.2f);
        private static readonly Vector3 SluiceOnPad1Target = new Vector3(-1.2f, 0.45f, -2.2f);

        private GameSession _session;
        private FirstPersonWalker _walker;
        private Camera _camera;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private VisualElement _root;
        private MenuView _menuView;
        private InputSettings.BackgroundBehavior _previousBackgroundBehavior;
        private InputSettings.UpdateMode _previousUpdateMode;
        private InputSettings.EditorInputBehaviorInPlayMode _previousEditorBehavior;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PlayModeTestUtils.CleanPersistentState();
            _previousBackgroundBehavior = InputSystem.settings.backgroundBehavior;
            _previousUpdateMode = InputSystem.settings.updateMode;
            _previousEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _session = Object.FindAnyObjectByType<GameSession>();
            _walker = _session.Walker;
            _camera = Object.FindAnyObjectByType<Camera>();
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            _menuView = Object.FindAnyObjectByType<MenuView>();
            Assert.That(_menuView, Is.Not.Null, "MenuView must exist in Act01_Verkhovye.");

            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.Update();
            yield return null;

            _walker.LockCursor();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_keyboard != null && _keyboard.added)
            {
                InputSystem.RemoveDevice(_keyboard);
            }

            if (_mouse != null && _mouse.added)
            {
                InputSystem.RemoveDevice(_mouse);
            }

            InputSystem.Update();
            InputSystem.settings.updateMode = _previousUpdateMode;
            InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorBehavior;
            _walker?.UnlockCursor();
            PlayModeTestUtils.CleanPersistentState();
            yield return null;
        }

        [UnityTest]
        public IEnumerator BuildMode_InstallsSluiceOnAimedPad_WithPreviewAndHints()
        {
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            yield return null;
            yield return null;

            PlacePlayerLookingAt(Pad1LookFrom, Pad1Target);
            yield return null;
            yield return null;

            // B opens the build panel (world paused); "Установить" (Enter) closes it and starts placement mode.
            yield return PressKey(Key.B);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Build), "B must open the build panel.");
            Assert.That(_session.IsMenuOpen, Is.True);
            Assert.That(_session.IsBuildMode, Is.False, "Placement mode starts only after choosing the sluice in the panel.");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "The build panel does not pause the world.");

            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(_session.IsBuildMode, Is.True, "Choosing the sluice in the B panel enters placement mode.");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_session.Walker.IsCursorLocked, Is.True);
            yield return null;
            yield return null;

            HudState buildState = _session.CurrentHudState;
            Assert.That(buildState.HintKind, Is.EqualTo(HudHintKind.Simple));
            Assert.That(buildState.HintStatus, Is.EqualTo("Режим строительства"));
            Assert.That(buildState.HintRows.Count, Is.EqualTo(1));
            Assert.That(buildState.HintRows[0].Segments[0].Key, Is.EqualTo("ЛКМ"));
            Assert.That(buildState.HintRows[0].Segments[0].Text, Is.EqualTo("поставить"));
            Assert.That(buildState.HintRows[0].Segments[2].Key, Is.EqualTo("ПКМ"));
            Assert.That(buildState.HintRows[0].Segments[2].Text, Is.EqualTo("Отмена"));
            Assert.That(_session.Anchors[0].transform.Find("Highlight").gameObject.activeSelf, Is.True);
            Assert.That(_session.SluiceView.transform.Find("Ghost").gameObject.activeSelf, Is.True, "Ghost must be shown on the aimed pad.");
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo(HudFormatting.FormatInteger(_session.Coins)));

            // Move the preview away: the ghost hides when no pad is aimed.
            PlacePlayerLookingAt(Pad1LookFrom, Pad1LookFrom + new Vector3(0f, _session.Balance.EyeHeight, 0f) + (Vector3.back * 3f));
            yield return null;
            yield return null;
            Assert.That(_session.SluiceView.transform.Find("Ghost").gameObject.activeSelf, Is.False, "Ghost must hide when no pad is aimed.");

            // Aim back and place with LMB.
            PlacePlayerLookingAt(Pad1LookFrom, Pad1Target);
            yield return null;
            yield return null;
            Assert.That(_session.SluiceView.transform.Find("Ghost").gameObject.activeSelf, Is.True);

            yield return PressMouseButton(InputMouseButton.Left);

            Assert.That(_session.IsSluiceInstalled, Is.True, "LMB on the aimed pad must install the sluice.");
            Assert.That(_session.InstalledPad, Is.EqualTo(_session.Anchors[0]));
            Assert.That(_session.IsBuildMode, Is.False);
            Assert.That(_session.SluiceView.transform.Find("Installed").gameObject.activeSelf, Is.True);
            Assert.That(_session.SluiceView.transform.Find("Ghost").gameObject.activeSelf, Is.False);
            Assert.That(_session.Anchors[0].transform.Find("Highlight").gameObject.activeSelf, Is.False);
            Assert.That(_session.Anchors[1].transform.Find("Highlight").gameObject.activeSelf, Is.False);

            // B again: the build panel shows the sluice as already installed (one status chip, no duplicate "Установить" button);
            // Enter cannot start placement again.
            yield return PressKey(Key.B);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Build));
            Assert.That(_session.IsBuildMode, Is.False);
            var overlay = _root.Q("overlay-root");
            var chips = overlay.Query<Label>(className: "chip").ToList();
            Assert.That(chips[0].text, Is.EqualTo("Установлен"), "The sluice row chip shows the installed state.");
            int installedLabelCount = 0;
            var overlayLabels = overlay.Query<Label>().ToList();
            for (int i = 0; i < overlayLabels.Count; i++)
            {
                if (overlayLabels[i].text == "Установлен")
                {
                    installedLabelCount++;
                }
            }

            Assert.That(installedLabelCount, Is.EqualTo(1), "The installed state must not be shown twice.");
            var buildButtons = overlay.Query<Button>().ToList();
            for (int i = 0; i < buildButtons.Count; i++)
            {
                Assert.That(buildButtons[i].text, Is.Not.EqualTo("Установлен").And.Not.EqualTo("Установить"), "No duplicate install button when the sluice is already placed.");
            }
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Build), "The installed sluice cannot be placed twice.");
            Assert.That(_session.IsBuildMode, Is.False);
            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(0));

            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_session.Walker.IsCursorLocked, Is.True);

            // Aim at the installed sluice: the "empty sluice" card appears.
            PlacePlayerLookingAt(Pad1LookFrom, SluiceOnPad1Target);
            yield return null;
            yield return null;

            HudState state = _session.CurrentHudState;
            Assert.That(state.HintKind, Is.EqualTo(HudHintKind.Sluice));
            Assert.That(state.HintTitleMain, Is.EqualTo("ЖЕЛОБ"));
            Assert.That(state.HintTitleRest, Is.EqualTo("· пусто"));
            Assert.That(state.HintRows[0].Segments[0].Prefix, Is.EqualTo("Лопата:"));
            Assert.That(state.HintRows[0].Segments[0].Key, Is.EqualTo("ЛКМ"));
            Assert.That(state.HintRows[0].Segments[0].Text, Is.EqualTo("загрузить породу"));
        }

        [UnityTest]
        public IEnumerator Pan_HoldToWash_PausesOnRelease_AndCreditsGold()
        {
            _session.SelectTool(ToolId.Pan);

            // Stand in the gap between the west and mid deposits near the water, aim at cell 0 of the mid deposit.
            PlacePlayerLookingAt(GapWestFeet, MidCell0Top);
            yield return null;
            yield return null;

            DepositCell before = _session.GetCell(1, 0);
            Assert.That(before.PortionsRemaining, Is.GreaterThan(0));
            long expectedDg = before.PortionGoldDg;

            HudState aimState = _session.CurrentHudState;
            Assert.That(aimState.HintKind, Is.EqualTo(HudHintKind.Simple));
            Assert.That(aimState.HintRows[0].Segments[0].Key, Is.EqualTo("ЛКМ"));
            Assert.That(aimState.HintRows[0].Segments[0].Text, Is.EqualTo("зачерпнуть"));

            // Press and hold LMB: the portion is taken and washing starts.
            Time.timeScale = 4f;
            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            yield return null;

            Assert.That(_session.PlayerTools.HasPanPortion, Is.True, "Holding LMB on a deposit cell must take a portion.");
            Assert.That(_session.GetCell(1, 0).PortionsRemaining, Is.EqualTo(before.PortionsRemaining - 1));

            // Hold for ~2.4 game seconds (0.6 real seconds at x4), then release.
            float realUntil = Time.realtimeSinceStartup + 0.6f;
            while (Time.realtimeSinceStartup < realUntil)
            {
                yield return null;
            }

            QueueMouseRelease();
            yield return null;
            yield return null;

            Assert.That(_session.PlayerTools.HasPanPortion, Is.True, "Released LMB keeps the unfinished portion.");
            HudState paused = _session.CurrentHudState;
            Assert.That(paused.IsRingVisible, Is.True);
            Assert.That(paused.IsWashLabelVisible, Is.False, "The wash label is shown only while holding LMB.");
            Assert.That(paused.RingProgress, Is.GreaterThan(0.1f));
            Assert.That(paused.RingProgress, Is.LessThan(0.95f));
            Assert.That(paused.HintRows[0].Segments[0].Text, Is.EqualTo("Удерживайте ЛКМ, чтобы промыть породу"));
            Assert.That(paused.HintRows[1].Segments[0].Key, Is.EqualTo("ПКМ"));
            Assert.That(paused.HintRows[1].Segments[0].Text, Is.EqualTo("слить хвосты"));
            Assert.That(_session.TotalGoldDg, Is.EqualTo(0L));

            // Paused: progress must not move while LMB is released.
            float pausedProgress = paused.RingProgress;
            realUntil = Time.realtimeSinceStartup + 0.35f;
            while (Time.realtimeSinceStartup < realUntil)
            {
                yield return null;
            }

            Assert.That(_session.CurrentHudState.RingProgress, Is.EqualTo(pausedProgress).Within(0.002f), "Progress must freeze while LMB is released.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(0L));

            // Hold again until the portion completes.
            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            realUntil = Time.realtimeSinceStartup + 2.2f;
            while (_session.TotalGoldDg == 0L && Time.realtimeSinceStartup < realUntil)
            {
                yield return null;
            }

            QueueMouseRelease();
            yield return null;
            yield return null;
            Time.timeScale = 1f;

            Assert.That(_session.TotalGoldDg, Is.EqualTo(expectedDg), "Completed pan portion must credit its gold.");
            Assert.That(_session.Coins, Is.EqualTo(expectedDg));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo(HudFormatting.FormatGrams(expectedDg)));
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo(HudFormatting.FormatInteger(expectedDg)));

            // LMB stayed held through completion: the next portion of the same cell was taken automatically
            // and is now paused until the player holds LMB again or discards it with RMB.
            Assert.That(_session.GetCell(1, 0).PortionsRemaining, Is.EqualTo(before.PortionsRemaining - 2));
            Assert.That(_session.PlayerTools.HasPanPortion, Is.True);
            int remainingAfterRelease = _session.GetCell(1, 0).PortionsRemaining;
            float pausedAfterBuy = _session.CurrentHudState.RingProgress;
            yield return new WaitForSecondsRealtime(0.2f);
            Assert.That(_session.GetCell(1, 0).PortionsRemaining, Is.EqualTo(remainingAfterRelease), "No more portions are taken while LMB is released.");
            Assert.That(_session.CurrentHudState.RingProgress, Is.EqualTo(pausedAfterBuy).Within(0.002f), "The auto-started portion must not progress while LMB is released.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(expectedDg));
        }

        [UnityTest]
        public IEnumerator Pan_RightClickDiscardsPortion_AndFarFromWaterShowsWarning()
        {
            _session.SelectTool(ToolId.Pan);

            // Far from the water (> 3 m from the river edge, z = 2.5): only the warning is shown, no portion is taken.
            PlacePlayerLookingAt(WestFarFeet, WestTallColumnTop);
            yield return null;
            yield return null;

            HudState farState = _session.CurrentHudState;
            Assert.That(farState.HintKind, Is.EqualTo(HudHintKind.Warning));
            Assert.That(farState.HintRows[0].Segments[0].Text, Is.EqualTo("Нужна вода"));

            int portionsBeforeFar = _session.GetCell(0, WestTallColumnTopSlot).PortionsRemaining;
            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            yield return null;
            QueueMouseRelease();
            yield return null;
            yield return null;

            Assert.That(_session.PlayerTools.HasPanPortion, Is.False, "Pan must not take a portion farther than 3 m from water.");
            Assert.That(_session.GetCell(0, WestTallColumnTopSlot).PortionsRemaining, Is.EqualTo(portionsBeforeFar));
            long goldAtStart = _session.TotalGoldDg;

            // Near the water: take a portion, then discard it with RMB (the portion returns to the cell).
            PlacePlayerLookingAt(GapWestFeet, MidCell0Top);
            yield return null;
            yield return null;
            int portionsBefore = _session.GetCell(1, 0).PortionsRemaining;

            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            yield return null;
            Assert.That(_session.PlayerTools.HasPanPortion, Is.True);
            Assert.That(_session.CurrentHudState.IsWashLabelVisible, Is.True);
            QueueMouseRelease();
            yield return null;

            yield return PressMouseButton(InputMouseButton.Right);

            Assert.That(_session.PlayerTools.HasPanPortion, Is.False, "RMB must discard the unfinished portion.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(goldAtStart));
            Assert.That(_session.GetCell(1, 0).PortionsRemaining, Is.EqualTo(portionsBefore), "The unwashed portion must return to the cell: the finite gold stock is not lost.");
            HudState afterDiscard = _session.CurrentHudState;
            Assert.That(afterDiscard.IsRingVisible, Is.False);
            Assert.That(afterDiscard.HintRows[0].Segments[0].Text, Is.EqualTo("зачерпнуть"));
        }

        [UnityTest]
        public IEnumerator ShovelDigsOneLoad_RefusesSecondDig_AndLoadsSluiceWithCard()
        {
            InstallSluiceOnFirstPad();
            yield return null;

            _session.SelectTool(ToolId.Shovel);
            // Stand in the gap between the mid and east mounds and aim at the loose sand cell 0 of the east mound.
            Vector3 eastGapFeet = new Vector3(8.85f, 0.02f, -0.87f);
            Vector3 eastCell0Top = new Vector3(10.3f, 0.49f, -0.87f);
            PlacePlayerLookingAt(eastGapFeet, eastCell0Top);
            yield return null;
            yield return null;

            DepositCell cellBefore = _session.GetCell(2, 0);
            HudState aimState = _session.CurrentHudState;
            Assert.That(aimState.HintKind, Is.EqualTo(HudHintKind.Simple));
            Assert.That(aimState.HintRows[0].Segments[0].Key, Is.EqualTo("ЛКМ"));
            Assert.That(aimState.HintRows[0].Segments[0].Text, Is.EqualTo("копнуть"));

            // Hold LMB for more than one dig duration (1.2 s): exactly one load is collected.
            FirstPersonViewTools viewTools = Object.FindAnyObjectByType<FirstPersonViewTools>();
            Assert.That(viewTools, Is.Not.Null, "FirstPersonViewTools must exist for the view-model animation.");
            Time.timeScale = 4f;
            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            yield return null;

            // A few frames into the dig the shovel is pushed into the ground (procedural dig animation).
            float digProbeUntil = Time.realtimeSinceStartup + 0.12f;
            while (viewTools.DigPose < 0.12f && !_session.PlayerTools.HasShovelLoad && Time.realtimeSinceStartup < digProbeUntil)
            {
                yield return null;
            }

            Assert.That(_session.PlayerTools.HasShovelLoad, Is.False, "Still digging: the load is not filled yet.");
            Assert.That(viewTools.DigPose, Is.GreaterThan(0.08f), "Holding LMB must engage the shovel dig animation.");
            Assert.That(viewTools.ShovelPivotLocalPosition.y, Is.LessThan(-0.001f), "The dig animation lowers the shovel pivot.");

            float realUntil = Time.realtimeSinceStartup + 0.65f;
            while (Time.realtimeSinceStartup < realUntil)
            {
                yield return null;
            }

            Assert.That(_session.PlayerTools.HasShovelLoad, Is.True, "Holding LMB for 1.2 s must fill the shovel.");
            Assert.That(_session.PlayerTools.ShovelLoadGoldDg, Is.GreaterThan(0L));
            long loadDg = _session.PlayerTools.ShovelLoadGoldDg;
            DepositCell cellAfter = _session.GetCell(2, 0);
            int takenPortions = cellBefore.PortionsRemaining - cellAfter.PortionsRemaining;
            Assert.That(takenPortions, Is.InRange(1, 2));
            Assert.That(loadDg, Is.EqualTo(cellBefore.PortionGoldDg * takenPortions));

            // Still holding LMB on the deposit: the loaded shovel cannot dig again.
            realUntil = Time.realtimeSinceStartup + 0.45f;
            while (Time.realtimeSinceStartup < realUntil)
            {
                yield return null;
            }

            QueueMouseRelease();
            yield return null;
            yield return null;
            Time.timeScale = 1f;

            Assert.That(_session.GetCell(2, 0).PortionsRemaining, Is.EqualTo(cellAfter.PortionsRemaining), "A loaded shovel must not dig a second load.");
            Assert.That(_session.PlayerTools.ShovelLoadGoldDg, Is.EqualTo(loadDg));
            HudState fullShovel = _session.CurrentHudState;
            Assert.That(fullShovel.HintKind, Is.EqualTo(HudHintKind.Warning));
            Assert.That(fullShovel.HintRows[0].Segments[0].Text, Is.EqualTo("Лопата полна — загрузите в желоб"));
            Assert.That(fullShovel.HintRows[1].Segments[0].Text, Is.EqualTo("высыпать в кучу"));
            Assert.That(fullShovel.IsRingVisible, Is.False);

            // Aim at the installed sluice and press LMB: the load goes into the sluice.
            PlacePlayerLookingAt(Pad1LookFrom, SluiceOnPad1Target);
            yield return null;
            yield return null;

            HudState sluiceEmptyCard = _session.CurrentHudState;
            Assert.That(sluiceEmptyCard.HintKind, Is.EqualTo(HudHintKind.Sluice));
            Assert.That(sluiceEmptyCard.HintTitleRest, Is.EqualTo("· пусто"));

            yield return PressMouseButton(InputMouseButton.Left);

            Assert.That(_session.PlayerTools.HasShovelLoad, Is.False, "LMB at the sluice unloads the shovel.");
            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(1));
            Assert.That(_session.SluiceCycle.CanAcceptLoad, Is.True);
            Assert.That(_session.SluiceCycle.State, Is.EqualTo(SluiceState.Washing));
            Assert.That(_session.SluiceCycle.ActiveLoadGoldDg, Is.EqualTo(loadDg));

            HudState washingCard = _session.CurrentHudState;
            Assert.That(washingCard.HintKind, Is.EqualTo(HudHintKind.Sluice));
            Assert.That(washingCard.HintTitleMain, Is.EqualTo("ЖЕЛОБ"));
            Assert.That(washingCard.HintTitleRest, Is.EqualTo("· загрузки 1/5"));
            Assert.That(washingCard.HintStatus, Does.StartWith("Промывается " + HudFormatting.FormatGrams(loadDg) + " г · осталось 12 с").Or.StartWith("Промывается " + HudFormatting.FormatGrams(loadDg) + " г · осталось 11 с"));
            Assert.That(washingCard.HasHintProgress, Is.True);
            Assert.That(washingCard.HintProgress, Is.GreaterThanOrEqualTo(0f));
            Assert.That(washingCard.HintRows.Count, Is.EqualTo(1));
            Assert.That(washingCard.HintRows[0].Segments[0].Text, Is.EqualTo("Готово 0,0 г из " + HudFormatting.FormatGrams(loadDg) + " г · загрузок промыто: 0/1"));

            // UI Toolkit shows the same card.
            VisualElement card = _root.Q("hint-card");
            Assert.That(card.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(card.ClassListContains("is-sluice"), Is.True);
            Assert.That(card.Q<Label>(className: "hint-title-main").text, Is.EqualTo("ЖЕЛОБ"));
            Assert.That(card.Q<Label>(className: "hint-title-rest").text, Is.EqualTo("· загрузки 1/5"));
            Assert.That(card.Q<Label>(className: "hint-status").text, Does.StartWith("Промывается "));
            Assert.That(card.Q(className: "hint-progress-fill"), Is.Not.Null);
        }

        [UnityTest]
        public IEnumerator Sluice_WashesE_CollectsXRemoves_WithCardsAndGold()
        {
            InstallSluiceOnFirstPad();
            long goldBefore = _session.TotalGoldDg;
            long coinsBefore = _session.Coins;
            _session.SelectTool(ToolId.Shovel);
            long loadDg = _session.TakeShovelLoadFromCell(0, 0, out _);
            Assert.That(loadDg, Is.GreaterThan(0L));
            Assert.That(_session.TryAddSluiceLoad(loadDg), Is.True);

            PlacePlayerLookingAt(Pad1LookFrom, SluiceOnPad1Target);
            yield return null;
            yield return null;

            // Speed the wash up; wait for the single load to be washed.
            Time.timeScale = 20f;
            float realUntil = Time.realtimeSinceStartup + 3f;
            while (_session.SluiceCycle.ConcentrateDg < loadDg && Time.realtimeSinceStartup < realUntil)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            yield return null;
            yield return null;
            Assert.That(_session.SluiceCycle.ConcentrateDg, Is.EqualTo(loadDg));
            Assert.That(_session.SluiceCycle.State, Is.EqualTo(SluiceState.Ready));

            HudState readyCard = _session.CurrentHudState;
            Assert.That(readyCard.HintKind, Is.EqualTo(HudHintKind.Sluice));
            Assert.That(readyCard.HintTitleRest, Is.EqualTo("· загрузки 1/5"));
            Assert.That(readyCard.HintStatus, Is.Null, "No washing status when nothing is being washed.");
            Assert.That(readyCard.HintRows.Count, Is.EqualTo(2));
            Assert.That(readyCard.HintRows[0].Segments[0].Text, Is.EqualTo("Готово " + HudFormatting.FormatGrams(loadDg) + " г из " + HudFormatting.FormatGrams(loadDg) + " г · загрузок промыто: 1/1"));
            Assert.That(readyCard.HintRows[1].Segments[0].Key, Is.EqualTo("E"));
            Assert.That(readyCard.HintRows[1].Segments[0].Text, Is.EqualTo("Забрать концентрат · " + HudFormatting.FormatGrams(loadDg) + " г"));

            // E collects the concentrate.
            yield return PressKey(Key.E);

            Assert.That(_session.TotalGoldDg, Is.EqualTo(goldBefore + loadDg));
            Assert.That(_session.Coins, Is.EqualTo(coinsBefore + loadDg));
            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(0));
            Assert.That(_session.SluiceCycle.State, Is.EqualTo(SluiceState.Empty));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo(HudFormatting.FormatGrams(_session.TotalGoldDg)));
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo(HudFormatting.FormatInteger(_session.Coins)));

            HudState emptyCard = _session.CurrentHudState;
            Assert.That(emptyCard.HintKind, Is.EqualTo(HudHintKind.Sluice));
            Assert.That(emptyCard.HintTitleMain, Is.EqualTo("ЖЕЛОБ"));
            Assert.That(emptyCard.HintTitleRest, Is.EqualTo("· пусто"));
            Assert.That(emptyCard.HintRows[0].Segments[0].Prefix, Is.EqualTo("Лопата:"));

            // X enters remove mode: aiming at the sluice highlights it and shows the remove hints.
            yield return PressKey(Key.X);

            Assert.That(_session.IsRemoveMode, Is.True);
            Assert.That(_session.SluiceView.IsRemovalHighlighted, Is.True);
            HudState removeState = _session.CurrentHudState;
            Assert.That(removeState.HintKind, Is.EqualTo(HudHintKind.Simple));
            Assert.That(removeState.HintStatus, Is.EqualTo("Убрать желоб"));
            Assert.That(removeState.HintRows[0].Segments[0].Key, Is.EqualTo("ЛКМ"));
            Assert.That(removeState.HintRows[0].Segments[0].Text, Is.EqualTo("Убрать"));
            Assert.That(removeState.HintRows[0].Segments[2].Key, Is.EqualTo("ПКМ"));
            Assert.That(removeState.HintRows[0].Segments[2].Text, Is.EqualTo("Отмена"));

            // Look away: the hint explains that equipment must be aimed at.
            PlacePlayerLookingAt(Pad1LookFrom, Pad1LookFrom + new Vector3(0f, _session.Balance.EyeHeight, 0f) + (Vector3.back * 3f));
            yield return null;
            yield return null;
            Assert.That(_session.SluiceView.IsRemovalHighlighted, Is.False);
            HudState awayState = _session.CurrentHudState;
            Assert.That(awayState.HintRows.Count, Is.EqualTo(2));
            Assert.That(awayState.HintRows[0].Segments[0].Text, Is.EqualTo("Наведитесь на своё оборудование"));
            Assert.That(awayState.HintRows[1].Segments[0].Key, Is.EqualTo("ПКМ"));
            Assert.That(awayState.HintRows[1].Segments[0].Text, Is.EqualTo("Отмена"));

            // X again cancels remove mode.
            yield return PressKey(Key.X);
            Assert.That(_session.IsRemoveMode, Is.False);

            // X again, aim at the sluice and remove with LMB.
            yield return PressKey(Key.X);
            Assert.That(_session.IsRemoveMode, Is.True);
            PlacePlayerLookingAt(Pad1LookFrom, SluiceOnPad1Target);
            yield return null;
            yield return null;
            Assert.That(_session.CurrentHudState.HintStatus, Is.EqualTo("Убрать желоб"));
            Assert.That(_session.SluiceView.IsRemovalHighlighted, Is.True);

            yield return PressMouseButton(InputMouseButton.Left);

            Assert.That(_session.IsSluiceInstalled, Is.False, "LMB on the aimed sluice must remove it.");
            Assert.That(_session.IsRemoveMode, Is.False);
            Assert.That(_session.Anchors[0].IsOccupied, Is.False);
            Assert.That(_session.SluiceView.transform.Find("Installed").gameObject.activeSelf, Is.False);
            Assert.That(_session.SluiceView.IsRemovalHighlighted, Is.False);
            Assert.That(_session.CurrentHudState.HasHint, Is.False);

            // X then Esc cancels remove mode before unlocking the cursor.
            yield return PressKey(Key.X);
            Assert.That(_session.IsRemoveMode, Is.True);
            yield return PressKey(Key.Escape);
            Assert.That(_session.IsRemoveMode, Is.False, "Esc cancels remove mode before unlocking the cursor.");
            Assert.That(_walker.IsCursorLocked, Is.True);
        }

        // ------------------------------------------------------------------ Helpers

        private void InstallSluiceOnFirstPad()
        {
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            Assert.That(_session.TryEnterBuildMode(), Is.True);
            Assert.That(_session.TryInstallSluice(_session.Anchors[0]), Is.True);
            Assert.That(_session.IsSluiceInstalled, Is.True);
        }

        private void PlacePlayer(Vector3 feetPosition, float yawDegrees, float pitchDownDegrees)
        {
            _walker.transform.position = feetPosition;
            _walker.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);
            // CharacterController keeps its own physics position until synced; do it before the next Update moves it.
            Physics.SyncTransforms();
            // Negative X rotation looks up in Unity, so a positive "pitch down" maps to positive Euler X.
            _camera.transform.localRotation = Quaternion.Euler(-pitchDownDegrees, 0f, 0f);
        }

        /// <summary>Places the player at the feet position and aims the camera exactly at a world point.</summary>
        private void PlacePlayerLookingAt(Vector3 feetPosition, Vector3 target)
        {
            _walker.transform.position = feetPosition;
            Vector3 cameraPosition = feetPosition + new Vector3(0f, _session.Balance.EyeHeight, 0f);
            Vector3 direction = (target - cameraPosition).normalized;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            _walker.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Physics.SyncTransforms();
            float pitchUpDegrees = Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            _camera.transform.localRotation = Quaternion.Euler(-pitchUpDegrees, 0f, 0f);
        }

        // Manual input updates: a press stays "this frame" until the next InputSystem.Update(), so a key/button
        // is released right after the first game tick that saw the press.
        private IEnumerator PressKey(Key key)
        {
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(key));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            yield return null;
        }

        private IEnumerator PressMouseButton(InputMouseButton button)
        {
            QueueMouseButton(button);
            yield return null;
            QueueMouseRelease();
            yield return null;
            yield return null;
        }

        private void QueueMouseButton(InputMouseButton button)
        {
            MouseState state = new MouseState { position = MouseCenter }.WithButton(button);
            InputSystem.QueueStateEvent(_mouse, state);
            InputSystem.Update();
        }

        private void QueueMouseRelease()
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = MouseCenter });
            InputSystem.Update();
        }
    }
}
