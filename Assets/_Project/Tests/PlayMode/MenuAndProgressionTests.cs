using System.Collections;
using GoldTon.Deposits;
using GoldTon.Player;
using GoldTon.Progression;
using GoldTon.World;
using GoldTon.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// Stage 2/3.1 integration: UI Toolkit HUD and full-screen menus (Tab / K / B / Esc / final)
    /// driven through the real Input System with a simulated keyboard, plus progression side effects.
    /// </summary>
    public sealed class MenuAndProgressionTests
    {
        private GameSession _session;
        private FirstPersonWalker _walker;
        private MenuView _menuView;
        private VisualElement _root;
        private Keyboard _keyboard;
        private Mouse _mouse;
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
            _menuView = Object.FindAnyObjectByType<MenuView>();
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.That(_menuView, Is.Not.Null);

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
        public IEnumerator Hud_ShowsGoalCoinsLevelSlotsToastsAndKeyHints()
        {
            yield return null;

            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 1/10 · ПЕРВЫЕ КРУПИНКИ"));
            Assert.That(_root.Q<Label>("goal-text").text, Is.EqualTo("0 / 5 самородков"));
            Assert.That(_root.Q("slots").childCount, Is.EqualTo(7), "The HUD must show 7 tool slots.");
            Assert.That(_root.Q("slot-item-1").ClassListContains("selected"), Is.True);
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.True, "The shovel slot is locked until goal 2.");
            Assert.That(_root.Q("slot-item-4").ClassListContains("locked"), Is.True);
            Assert.That(_root.Q<Label>("level-text").text, Is.EqualTo("Ур. 1 · 0 / 50 XP"));

            // Two-column key hints: TAB Снаряжение / K Навыки / B Строительство and X Убрать / ESC Меню.
            Assert.That(_root.Q("key-hints").childCount, Is.EqualTo(2));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("TAB"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Снаряжение"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Навыки"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Строительство"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Убрать"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("ESC"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Меню"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("SPACE"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Прыжок"));
            Assert.That(_root.Q<Label>("context-hint").text, Is.EqualTo("WASD — идти · ЛКМ — подобрать самородок"));

            // Nugget: +2,5 г, +20 XP, goal progress, a reward toast and an XP toast.
            Assert.That(_session.TryCollectNugget(_session.Nuggets[0]), Is.True);
            yield return null;
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo("2,5"));
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo("25"));
            Assert.That(_root.Q<Label>("goal-text").text, Is.EqualTo("1 / 5 самородков"));
            Assert.That(ToastTexts(), Does.Contain("+2,5 г"));
            Assert.That(ToastTexts(), Does.Contain("Самородок +2,5 г"));
            Assert.That(ToastTexts(), Does.Contain("+20 XP"));
            Assert.That(_session.Progression.Xp, Is.EqualTo(22), "2 XP from 2.5 g of gold + 20 XP per nugget.");
            Assert.That(_root.Q<Label>("level-text").text, Is.EqualTo("Ур. 1 · 22 / 50 XP"));

            // Reaching 50 g in total adds exactly the missing 50 XP (gold XP accrues per full gram): level 2, one point, a level-up toast.
            _session.CreditGold(500);
            yield return null;
            Assert.That(_session.Progression.Level, Is.EqualTo(2));
            Assert.That(_session.Progression.FreePoints, Is.EqualTo(1));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo("52,5"));
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo("525"));
            Assert.That(_root.Q<Label>("level-text").text, Is.EqualTo("Ур. 2 · 72 / 150 XP"));
            Assert.That(ToastTexts(), Does.Contain("Новый уровень!"));
        }

        [UnityTest]
        public IEnumerator Inventory_OpensOnTab_BuysUpgradesWithTabsAndEnter()
        {
            _session.CreditGold(500); // coins 500, 50 XP → level 2
            yield return null;
            PlayerProgression progression = _session.Progression;

            yield return PressKey(Key.Tab);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Inventory));
            Assert.That(_session.IsMenuOpen, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Tab does not pause the world: the river and the sluice keep running.");
            Assert.That(_walker.IsCursorLocked, Is.False);
            Assert.That(_root.Q<Label>(className: "win-title").text, Is.EqualTo("СНАРЯЖЕНИЕ"));

            // First card of the Tools tab: Руки, level 1 costs 80.
            yield return PressKey(Key.Enter);
            Assert.That(progression.GetUpgradeLevel(0), Is.EqualTo(1));
            Assert.That(_session.Coins, Is.EqualTo(420));
            Assert.That(_session.TotalGoldDg, Is.EqualTo(500), "Buying must not reduce the mined gold total.");
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo("420"));

            // Right → Механизация tab: Желоб, level 1 costs 180 and raises the sluice capacity to 6.
            yield return PressKey(Key.RightArrow);
            yield return PressKey(Key.Enter);
            Assert.That(progression.GetUpgradeLevel(3), Is.EqualTo(1));
            Assert.That(_session.Coins, Is.EqualTo(240));
            Assert.That(progression.SluiceCapacity, Is.EqualTo(6));
            Assert.That(_session.SluiceCycle.Capacity, Is.EqualTo(6));

            // Right → Промывка tab: Уловитель, level 1 costs 160.
            yield return PressKey(Key.RightArrow);
            yield return PressKey(Key.Enter);
            Assert.That(progression.GetUpgradeLevel(4), Is.EqualTo(1));
            Assert.That(_session.Coins, Is.EqualTo(80));

            // Second level costs 272, only 80 coins left → purchase is refused.
            yield return PressKey(Key.Enter);
            Assert.That(progression.GetUpgradeLevel(4), Is.EqualTo(1));
            Assert.That(_session.Coins, Is.EqualTo(80));

            yield return PressKey(Key.Tab);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_walker.IsCursorLocked, Is.True);
        }

        [UnityTest]
        public IEnumerator Skills_InvestResetAndBonuses_WithKeyboard()
        {
            _session.CreditGold(1500); // 150 XP → level 3, two skill points
            yield return null;
            PlayerProgression progression = _session.Progression;
            Assert.That(progression.Level, Is.EqualTo(3));
            Assert.That(progression.FreePoints, Is.EqualTo(2));

            yield return PressKey(Key.K);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Skills));
            Assert.That(Time.timeScale, Is.EqualTo(1f), "K does not pause the world.");
            Assert.That(_root.Q<Label>(className: "win-title").text, Is.EqualTo("НАВЫКИ"));

            // With free points every affordable node shows an inline "+" button (clicking it invests a point).
            int addButtonsBefore = _root.Query<Button>(className: "node-add").ToList().Count;
            Assert.That(addButtonsBefore, Is.GreaterThanOrEqualTo(12), "Affordable nodes must show inline '+' buttons.");
            Assert.That(_root.Q("overlay-root").Q(className: "node-add"), Is.Not.Null);

            // Default selected node is index 3: Набитая рука (+10 % to pan/shovel gold per rank).
            yield return PressKey(Key.Enter);
            Assert.That(progression.GetSkillRank(3), Is.EqualTo(1));
            Assert.That(progression.FreePoints, Is.EqualTo(1));
            Assert.That(progression.PanGoldBp, Is.EqualTo(1000));
            Assert.That(progression.CreditedPanGold(20), Is.EqualTo(22));

            yield return PressKey(Key.Enter);
            Assert.That(progression.GetSkillRank(3), Is.EqualTo(2));
            Assert.That(progression.FreePoints, Is.EqualTo(0));
            Assert.That(_root.Query<Button>(className: "node-add").ToList().Count, Is.EqualTo(0), "No free points: no inline '+' buttons.");

            yield return PressKey(Key.Enter);
            Assert.That(progression.GetSkillRank(3), Is.EqualTo(2), "No free points: no further investment.");

            // R resets all skills for free.
            yield return PressKey(Key.R);
            Assert.That(progression.SpentPoints, Is.EqualTo(0));
            Assert.That(progression.FreePoints, Is.EqualTo(2));
            Assert.That(progression.GetSkillRank(3), Is.EqualTo(0));
            Assert.That(progression.PanGoldBp, Is.EqualTo(0));

            // Up → index 2 (Чистюля: +4 % extraction to pan and sluice per rank).
            yield return PressKey(Key.UpArrow);
            yield return PressKey(Key.Enter);
            Assert.That(progression.GetSkillRank(2), Is.EqualTo(1));
            Assert.That(progression.FreePoints, Is.EqualTo(1));
            Assert.That(progression.PanGoldBp, Is.EqualTo(400));

            yield return PressKey(Key.K);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_walker.IsCursorLocked, Is.True);
        }

        [UnityTest]
        public IEnumerator BuildMenu_EscCancel_AndPauseMenuSettings_WithKeyboard()
        {
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            yield return null;

            // B → panel (the world keeps running), Enter → placement mode, Esc → cancels the placement (no pause menu opens).
            yield return PressKey(Key.B);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Build));
            Assert.That(Time.timeScale, Is.EqualTo(1f), "B does not pause the world either.");
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsBuildMode, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_walker.IsCursorLocked, Is.True);

            yield return PressKey(Key.Escape);
            Assert.That(_session.IsBuildMode, Is.False, "Esc cancels placement mode first.");
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsMenuOpen, Is.False);

            // Esc in normal play opens the pause menu and pauses the world.
            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Pause));
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_walker.IsCursorLocked, Is.False);
            Assert.That(_root.Q<Label>(className: "win-title").text, Is.EqualTo("МЕНЮ"));

            // Down ×3 → sensitivity row; Right → +5 % → 0.128 deg/px.
            yield return PressKey(Key.DownArrow);
            yield return PressKey(Key.DownArrow);
            yield return PressKey(Key.DownArrow);
            yield return PressKey(Key.RightArrow);
            Assert.That(_walker.LookSensitivity, Is.EqualTo(0.128f).Within(0.001f));

            // Down → Инвертировать Y; Enter toggles it.
            yield return PressKey(Key.DownArrow);
            yield return PressKey(Key.Enter);
            Assert.That(_walker.InvertY, Is.True);

            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_walker.IsCursorLocked, Is.True);
            Assert.That(_walker.InvertY, Is.True, "Settings survive closing the menu.");

            // Reopen: "Начать заново" asks for confirmation; Enter on the default «Отмена» cancels without restarting.
            yield return PressKey(Key.Escape);
            for (int i = 0; i < 6; i++)
            {
                yield return PressKey(Key.DownArrow);
            }

            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Pause));
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Pause), "Cancel in the confirmation keeps the menu open.");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_session.IsMenuOpen, Is.True);

            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator FinalScreen_ContinueReturnsToWorld()
        {
            _menuView.OpenScreen(MenuScreen.Final);
            yield return null;

            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Final));
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_session.IsMenuOpen, Is.True);
            Assert.That(_walker.IsCursorLocked, Is.False);
            Assert.That(_root.Q<Label>(className: "final-title").text, Is.EqualTo("Порог пройден!"));

            // Enter activates the default button «Играть ещё»: the world resumes in free mode.
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_walker.IsCursorLocked, Is.True);
        }

        [UnityTest]
        public IEnumerator Goal2_UnlocksShovelAndSluice_AndBuildPanelReflectsLockState()
        {
            // Before goal 2 the build panel offers the sluice as locked (no install button).
            yield return PressKey(Key.B);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Build));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("Откроется после цели 2"));
            Assert.That(ButtonTexts(_root.Q("overlay-root")), Does.Not.Contain("Установить"));
            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));

            // Completing goals 1-2 unlocks the shovel slot and the sluice, shows the unlock toast.
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            yield return null;
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.False);
            Assert.That(ToastTexts(), Does.Contain("Открыто: Лопата (3) и Желоб (B)"));

            yield return PressKey(Key.B);
            Assert.That(ButtonTexts(_root.Q("overlay-root")), Does.Contain("Установить"));
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsBuildMode, Is.True);
            yield return PressKey(Key.Escape);
            Assert.That(_session.IsBuildMode, Is.False);
        }

        [UnityTest]
        public IEnumerator Fish_AppearsAfterGoal3_CatchStartsFeverAndAwardsXp()
        {
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            yield return null;
            Assert.That(_session.FishEvent.Stage, Is.EqualTo(FishStage.Locked), "The fish is locked until goal 3 (sluice + 3 washed loads).");

            // Complete goal 3: install the sluice, load 3 loads and let them wash (sped up), then the fish appears.
            Assert.That(_session.TryEnterBuildMode(), Is.True);
            Assert.That(_session.TryInstallSluice(_session.Anchors[0]), Is.True);
            Assert.That(_session.TryAddSluiceLoad(50L), Is.True);
            Assert.That(_session.TryAddSluiceLoad(50L), Is.True);
            Assert.That(_session.TryAddSluiceLoad(50L), Is.True);

            Time.timeScale = 20f;
            float until = Time.realtimeSinceStartup + 6f;
            while (_session.FishEvent.Stage != FishStage.Active && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            yield return null;
            Assert.That(_session.Goals.IsCompleted(2), Is.True, "Three fully washed loads complete goal 3.");
            Assert.That(_session.FishEvent.Stage, Is.EqualTo(FishStage.Active));
            Assert.That(ToastTexts(), Does.Contain("Золотая рыбка! Успейте поймать"));
            Transform fishRoot = GameObject.Find("Dynamic").transform.Find("GoldenFish");
            Assert.That(fishRoot, Is.Not.Null);
            Assert.That(fishRoot.Find("Visual").gameObject.activeSelf, Is.True, "The golden fish becomes visible at the water edge.");
            Assert.That(fishRoot.GetComponent<SphereCollider>().enabled, Is.True);

            int xpBefore = _session.Progression.Xp;
            Assert.That(_session.TryCatchFish(), Is.True);
            yield return null;

            Assert.That(_session.Goals.FishCaught, Is.True);
            Assert.That(_session.FishEvent.Stage, Is.EqualTo(FishStage.Caught));
            Assert.That(_session.IsFeverActive, Is.True, "Catching the fish starts the 20 s fever.");
            Assert.That(_session.Progression.Xp, Is.EqualTo(xpBefore + 40), "Catch XP: +40 (no Рыбак ranks).");
            Assert.That(ToastTexts(), Does.Contain("Золотая рыбка!"));
            Assert.That(_root.Q<Label>("context-hint").text, Does.StartWith("Лихорадка! ×1,5 к золоту"));
            Assert.That(fishRoot.Find("Visual").gameObject.activeSelf, Is.False);
            Assert.That(fishRoot.GetComponent<SphereCollider>().enabled, Is.False);
            Assert.That(_session.TryCatchFish(), Is.False, "The fish is caught once per demo.");
        }

        [UnityTest]
        public IEnumerator Heaps_DumpTakePortions_AndShowHeapView()
        {
            Vector3 dumpPoint = new Vector3(1.5f, 0f, -3.6f);
            int heapIndex = _session.DumpHeap(dumpPoint, 50L, 2, out bool merged);
            Assert.That(heapIndex, Is.EqualTo(0));
            Assert.That(merged, Is.False);
            yield return null;
            Assert.That(_session.Heaps.Count, Is.EqualTo(1));
            Assert.That(_session.HeapViews.Count, Is.EqualTo(1));
            Assert.That(_session.HeapViews[0].gameObject.activeSelf, Is.True);
            Assert.That(_session.HeapViews[0].transform.position, Is.EqualTo(dumpPoint));

            long portion = _session.TakePanPortionFromHeap(0, out Vector3 heapPosition);
            Assert.That(portion, Is.EqualTo(25L));
            Assert.That(heapPosition, Is.EqualTo(dumpPoint));
            Assert.That(_session.Heaps.Count, Is.EqualTo(1));

            // Returning the portion (RMB tails) puts it back into the same heap.
            _session.ReturnPanPortionToHeap(heapPosition, portion);
            Assert.That(_session.Heaps.Count, Is.EqualTo(1));
            Assert.That(_session.Heaps.Heaps[0].TotalGoldDg, Is.EqualTo(50L));

            // A shovel load takes up to two portions and the emptied heap disappears.
            long load = _session.TakeShovelLoadFromHeap(0, out int taken);
            Assert.That(taken, Is.EqualTo(2));
            Assert.That(load, Is.EqualTo(50L));
            Assert.That(_session.Heaps.Count, Is.EqualTo(0));
            yield return null;
            Assert.That(_session.HeapViews.Count, Is.EqualTo(0));
        }

        [UnityTest]
        public IEnumerator MenusKeepWorldRunning_SluiceWashesWhileInventoryIsOpen()
        {
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            yield return null;
            Assert.That(_session.TryEnterBuildMode(), Is.True);
            Assert.That(_session.TryInstallSluice(_session.Anchors[0]), Is.True);
            Assert.That(_session.TryAddSluiceLoad(60L), Is.True);
            Assert.That(_session.SluiceCycle.ConcentrateDg, Is.EqualTo(0L));

            // Open the upgrade menu: the world must keep running (no pause), only player input is blocked.
            yield return PressKey(Key.Tab);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Inventory));
            Assert.That(_session.IsMenuOpen, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            float oldScale = Time.timeScale;
            Time.timeScale = 20f;
            float until = Time.realtimeSinceStartup + 4f;
            while (_session.SluiceCycle.ConcentrateDg < 60L && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Time.timeScale = oldScale;
            Assert.That(_session.SluiceCycle.ConcentrateDg, Is.EqualTo(60L), "The sluice keeps washing while the inventory is open.");
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Inventory));
            yield return PressKey(Key.Tab);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(_walker.IsCursorLocked, Is.True);
        }

        [UnityTest]
        public IEnumerator FullGoalChain_ReachesFinalScreen_AndPlayMoreReturnsToWorld()
        {
            // Goals 1-2: five nuggets + 50 g washed with the pan.
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            yield return null;
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(2));

            // Goal 3: install the sluice and wash 3 loads.
            Assert.That(_session.TryEnterBuildMode(), Is.True);
            Assert.That(_session.TryInstallSluice(_session.Anchors[0]), Is.True);
            Assert.That(_session.TryAddSluiceLoad(50L), Is.True);
            Assert.That(_session.TryAddSluiceLoad(50L), Is.True);
            Assert.That(_session.TryAddSluiceLoad(50L), Is.True);
            Time.timeScale = 20f;
            float until = Time.realtimeSinceStartup + 6f;
            while (!_session.Goals.IsCompleted(2) && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            yield return null;
            Assert.That(_session.Goals.IsCompleted(2), Is.True, "Goal 3 (sluice + 3 fully washed loads) must be completed.");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(3));

            // Goal 4: buy any upgrade. Goal 5: take at least one portion from the rich pocket.
            Assert.That(_session.Progression.TryBuyUpgrade(0), Is.True);
            Assert.That(_session.Goals.IsCompleted(3), Is.True, "Goal 4 completes right after the purchase.");
            yield return null;
            Transform environment = GameObject.Find("Environment").transform;
            Assert.That(environment.Find("RichHint").gameObject.activeSelf, Is.True, "Goal 4 reveals the sparkles at the old roots.");

            Assert.That(_session.TakePanPortionFromCell(3, 0), Is.GreaterThan(0L));
            yield return null;
            Assert.That(_session.Goals.IsCompleted(4), Is.True, "Goal 5 completes when the rich pocket is opened.");
            Assert.That(environment.Find("RichHint").gameObject.activeSelf, Is.False, "Sparkles disappear once the rich nest is opened.");

            // Goal 6: invest the first skill point.
            Assert.That(_session.Progression.TryInvestSkill(3), Is.True);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(5), Is.True, "Goal 6 completes after the first point is invested.");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(6));

            // Goal 7: reach 1 000,0 g of mined gold → the Verkhovye is closed: +100 XP, +1 skill point,
            // the boulder jam is cleared, the Act 2 tools open and the HUD switches to the 20 kg Porog target.
            long remaining = _session.Balance.GoalGoldDg - _session.TotalGoldDg;
            Assert.That(remaining, Is.GreaterThan(0L));
            _session.CreditGold(remaining);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(6), Is.True);
            Assert.That(_session.Goals.AllDone, Is.False, "1 kg no longer ends the full version.");
            Assert.That(_session.Goals.CompletedCount, Is.EqualTo(7));
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(7));
            Assert.That(_session.Progression.Level, Is.EqualTo(6));
            Assert.That(_session.Progression.EarnedPoints, Is.EqualTo(6), "5 level points + 1 point for closing the Verkhovye (GDD 9.1).");
            Assert.That(_session.IsToolUnlocked(ToolId.Ejector), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Hydromonitor), Is.True);
            Assert.That(_root.Q("slot-item-4").ClassListContains("locked"), Is.False, "Goal 7 unlocks the ejector slot.");
            Assert.That(_root.Q("slot-item-5").ClassListContains("locked"), Is.False, "Goal 7 unlocks the hydromonitor slot.");
            Assert.That(_root.Q<Label>("total-goal").text, Is.EqualTo("/ 20 000 г"), "The HUD gold target switches to the 20 kg Porog goal.");
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 8/10 · ТВЁРДЫЙ ПЛАСТ"));
            Assert.That(ToastTexts(), Does.Contain("Завал разобран · открыт «Порог»: Эжектор (4) и Гидромонитор (5)"));
            Transform gate = GameObject.Find("Environment").transform.Find("Act2Gate");
            Assert.That(gate, Is.Not.Null, "Act2Gate is missing.");
            Assert.That(gate.gameObject.activeSelf, Is.False, "The boulder jam disappears once the 1 kg goal is completed.");

            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None), "No final screen at 1 kg in the full version.");

            // Goal 8: soften a hard stratum of the Gold Mountain (centre column, clay slot: layer 2, row 4, col 4).
            DepositGrid mountain = _session.DepositGrids[4];
            int claySlot = mountain.SlotIndex(2, 4, 4);
            Assert.That(mountain.GetCell(claySlot).Material, Is.EqualTo(DepositMaterial.Clay));
            Assert.That(mountain.GetCell(claySlot).IsHard, Is.True);
            Assert.That(_session.SoftenCell(4, claySlot), Is.True);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(7), Is.True);
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(8));
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 9/10 · ДНО ГОРЫ"));
            Assert.That(_root.Q<Label>("goal-text").text, Is.EqualTo("глубина 0,0 / 2,5 м"));

            // Goal 9: dig the centre column all the way down to the gold vein core (5 strata = 2.5 m).
            int centreColumn = (4 * mountain.Columns) + 4;
            int guard = 0;
            while (!_session.Goals.IsCompleted(8) && guard++ < 40)
            {
                int topLayer = mountain.GetTopLayer(centreColumn);
                if (topLayer < 0)
                {
                    break;
                }

                int topSlot = mountain.SlotIndex(topLayer, 4, 4);
                if (mountain.IsHardAt(topSlot))
                {
                    Assert.That(_session.SoftenCell(4, topSlot), Is.True);
                }

                if (_session.TakeShovelLoadFromCell(4, topSlot, out _) <= 0L)
                {
                    break;
                }
            }

            yield return null;
            Assert.That(_session.Goals.IsCompleted(8), Is.True, "Taking rock from the 5th stratum (the vein core) completes «Дно горы».");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(9));
            Assert.That(mountain.DeepestDepthTaken, Is.EqualTo(5));
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 10/10 · ТОННА? ПОКА 20 КГ"));
            Assert.That(ToastTexts(), Does.Contain("Глубина 2,5 м · Золотая жила"));
            Assert.That(ToastTexts(), Does.Contain("Дно горы! Золотая жила вскрыта · +150 XP"));

            // Goal 10: reach 20 kg in total → +200 XP, +1 bonus point and the final screen after the 0.6 s pause.
            long porogRemaining = _session.Balance.GoalAct2GoldDg - _session.TotalGoldDg;
            Assert.That(porogRemaining, Is.GreaterThan(0L));
            int xpBefore = _session.Progression.Xp;
            _session.CreditGold(porogRemaining);
            yield return null;
            Assert.That(_session.Goals.AllDone, Is.True);
            Assert.That(_session.Goals.CompletedCount, Is.EqualTo(10));
            int expectedPoints = (_session.Progression.Level - 1) + 2;
            Assert.That(_session.Progression.EarnedPoints, Is.EqualTo(expectedPoints), "Levels 2..N give N-1 points plus 2 closing bonus points (Verkhovye + Porog).");
            Assert.That(_session.Progression.Xp, Is.EqualTo(xpBefore + (int)(porogRemaining / 10L) + 200), "20 kg of gold XP (1 XP per gram) + 200 XP Porog closing bonus.");

            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Final), "The final screen opens by itself after the 10th goal (20 kg).");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_root.Q<Label>(className: "final-title").text, Is.EqualTo("Порог пройден!"));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("нет"), "The fish stat shows 'нет' when the fish was not caught.");

            // «Играть ещё» returns to the same world in free-play mode.
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(_walker.IsCursorLocked, Is.True);
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 10/10 · ТОННА? ПОКА 20 КГ"));
            Assert.That(_root.Q<Label>("goal-text").text, Is.EqualTo("Порог пройден"));
            Assert.That(_root.Q<Label>("context-hint").text, Does.StartWith("Порог пройден"));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo("20 000,0"));
        }

        [UnityTest]
        public IEnumerator Act2Progress_MountainStrataSlumpDepthAndGate_PersistAcrossReload()
        {
            // Fast-forward the Verkhovye goal chain through the public gameplay signals, including 1 kg closed.
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            _session.Goals.RegisterSluiceInstalled();
            _session.Goals.RegisterWashedLoads(_session.Balance.GoalSluiceLoads);
            _session.Goals.RegisterPurchase();
            Assert.That(_session.TakePanPortionFromCell(3, 0), Is.GreaterThan(0L));
            _session.Goals.RegisterSkillPointsSpent(1);
            long toKilogram = _session.Balance.GoalGoldDg - _session.TotalGoldDg;
            if (toKilogram > 0L)
            {
                _session.CreditGold(toKilogram);
            }

            yield return null;
            Assert.That(_session.Goals.IsCompleted(6), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Ejector), Is.True);
            DepositGrid mountain = _session.DepositGrids[4];
            Assert.That(mountain.MaxLayers, Is.EqualTo(5));

            // Centre column (row 4, col 4) is 5 cells tall: summit sand, gravel, clay, dense gravel, vein core.
            int topSlot = mountain.SlotIndex(4, 4, 4);
            int claySlot = mountain.SlotIndex(2, 4, 4);
            int denseSlot = mountain.SlotIndex(1, 4, 4);
            int coreSlot = mountain.SlotIndex(0, 4, 4);

            // Loose summit sand: pan and ejector are fine; it is the first depth record (0.5 m).
            long sandGold = _session.TakePanPortionFromCell(4, topSlot);
            Assert.That(sandGold, Is.InRange(380L, 480L), "Mountain sand carries 38-48 g per portion (tuning assumption).");
            Assert.That(mountain.DeepestDepthTaken, Is.EqualTo(1));
            yield return null;
            Assert.That(ToastTexts(), Does.Contain("Глубина 0,5 м · Золотоносный песок"));

            // Clay is hard: neither the pan nor the shovel bites before the hydromonitor softens it.
            Assert.That(_session.TakePanPortionFromCell(4, claySlot), Is.EqualTo(0L), "The pan never takes clay.");
            Assert.That(_session.TakeShovelLoadFromCell(4, claySlot, out int blockedTaken), Is.EqualTo(0L));
            Assert.That(blockedTaken, Is.EqualTo(0));
            Assert.That(_session.SoftenCell(4, claySlot), Is.True);
            Assert.That(_session.Goals.IsCompleted(7), Is.True, "First softened cell completes goal 8 («Твёрдый пласт»).");
            long clayGold = _session.TakeShovelLoadFromCell(4, claySlot, out int clayTaken);
            Assert.That(clayTaken, Is.EqualTo(2), "Fresh clay has 4-5 portions, a shovel load takes two.");
            Assert.That(clayGold, Is.InRange(1500L, 1880L), "Clay carries 75-94 g per portion (tuning assumption).");
            Assert.That(mountain.DeepestDepthTaken, Is.EqualTo(3), "Digging the 3rd stratum down reaches 1.5 m.");

            // Dense gravel is hard too; the ejector rejects it until softened and then takes exactly one portion.
            Assert.That(_session.TakeEjectorPortionFromCell(4, denseSlot, out _), Is.EqualTo(0L));
            Assert.That(_session.SoftenCell(4, denseSlot), Is.True);
            long densePortion = _session.TakeEjectorPortionFromCell(4, denseSlot, out bool fromRich);
            Assert.That(densePortion, Is.InRange(1600L, 2050L), "Dense gravel carries 160-205 g per portion (tuning assumption).");
            Assert.That(fromRich, Is.False);
            Assert.That(mountain.DeepestDepthTaken, Is.EqualTo(4), "Digging the 4th stratum reaches 2.0 m.");

            // The RMB burst softens every hard cell around the aimed one; loose sand has nothing to soften.
            Vector3 centre = _session.Deposits[4].GetCellWorldPosition(claySlot);
            int burstSoftened = _session.SoftenCellsInRadius(4, centre, _session.HydromonitorBurstRadiusMeters);
            Assert.That(burstSoftened, Is.GreaterThanOrEqualTo(3), "The burst softens the clay of the neighbouring columns.");
            Assert.That(_session.SoftenCellsInRadius(4, _session.Deposits[4].GetCellWorldPosition(0), 1.0f), Is.EqualTo(0), "Loose sand has nothing to soften.");
            // Column (row 1, col 4) is 3 cells tall, its clay sits in layer 0 (slot 13) 2.5 m from the burst centre: stays hard.
            Assert.That(mountain.GetCell(13).Material, Is.EqualTo(DepositMaterial.Clay));
            Assert.That(mountain.GetCell(13).IsHard, Is.True);
            // Neighbouring column (row 3, col 4) is 4 cells tall: its clay (layer 1, slot 112) was softened by the burst.
            Assert.That(mountain.GetCell(112).Material, Is.EqualTo(DepositMaterial.Clay));
            Assert.That(mountain.GetCell(112).IsHard, Is.False);

            // Reaching the vein core: the burst already softened it (1 m below the aimed clay cell); taking a
            // portion reaches 5 strata (2.5 m) and the "Дно горы" goal completes.
            Assert.That(mountain.GetCell(coreSlot).IsHard, Is.False, "The burst also softens the vein core below the aimed cell.");
            long coreGold = _session.TakeEjectorPortionFromCell(4, coreSlot, out _);
            Assert.That(coreGold, Is.InRange(4700L, 5850L), "The gold vein core carries 470–585 g per portion (tuning assumption).");
            yield return null;
            Assert.That(mountain.DeepestDepthTaken, Is.EqualTo(5));
            Assert.That(_session.Goals.IsCompleted(8), Is.True, "Taking from the 5th stratum completes goal 9 («Дно горы»).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(9));
            Assert.That(ToastTexts(), Does.Contain("Глубина 2,5 м · Золотая жила"));

            // Emptied cells make the rock above slump down: clear the centre core cell and check the column drops.
            int corePortionsLeft = mountain.GetCell(coreSlot).PortionsRemaining;
            for (int i = 0; i < corePortionsLeft; i++)
            {
                Assert.That(_session.TakeEjectorPortionFromCell(4, coreSlot, out _), Is.GreaterThan(0L));
            }

            Assert.That(mountain.GetColumnHeight((4 * mountain.Columns) + 4), Is.EqualTo(4), "The emptied core cell slumps the column by one layer.");
            Assert.That(mountain.GetCell(coreSlot).Material, Is.EqualTo(DepositMaterial.DenseGravel), "Dense gravel above slid into the bottom slot.");

            long totalGold = _session.TotalGoldDg;
            int depthLayers = mountain.DeepestDepthTaken;
            Assert.That(_session.SaveNow(false), Is.True);

            // Reload the scene: open gate, softened flags, slumping and Act 2 goal progress must survive.
            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;
            _session = Object.FindAnyObjectByType<GameSession>();
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            mountain = _session.DepositGrids[4];
            Assert.That(_session.TotalGoldDg, Is.EqualTo(totalGold));
            Assert.That(_session.Goals.IsCompleted(6), Is.True);
            Assert.That(_session.Goals.IsCompleted(7), Is.True);
            Assert.That(_session.Goals.IsCompleted(8), Is.True);
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(9));
            Assert.That(_session.Goals.DeepestDepthLayers, Is.EqualTo(5));
            Assert.That(_session.IsToolUnlocked(ToolId.Ejector), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Hydromonitor), Is.True);
            Assert.That(GameObject.Find("Environment").transform.Find("Act2Gate").gameObject.activeSelf, Is.False, "The cleared jam stays open after reload.");
            Assert.That(mountain.DeepestDepthTaken, Is.EqualTo(depthLayers));
            Assert.That(mountain.GetColumnHeight((4 * mountain.Columns) + 4), Is.EqualTo(4), "The slumped centre column is restored.");
            Assert.That(mountain.GetCell(coreSlot).Material, Is.EqualTo(DepositMaterial.DenseGravel));
            Assert.That(mountain.GetCell(claySlot).IsHard, Is.False, "Softened clay stays soft after reload.");
            Assert.That(mountain.GetCell(112).IsHard, Is.False, "Cells softened by the burst stay soft after reload.");
            Assert.That(mountain.GetCell(13).IsHard, Is.True, "Untouched clay far from the burst stays hard.");
            Assert.That(_root.Q("slot-item-4").ClassListContains("locked"), Is.False);
            Assert.That(_root.Q("slot-item-5").ClassListContains("locked"), Is.False);
            Assert.That(_root.Q<Label>("total-goal").text, Is.EqualTo("/ 20 000 г"));
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 10/10 · ТОННА? ПОКА 20 КГ"));
        }

        [UnityTest]
        public IEnumerator SaveLoad_PersistsProgressAndWorldAcrossReload()
        {
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            yield return null;

            Assert.That(_session.TryEnterBuildMode(), Is.True);
            Assert.That(_session.TryInstallSluice(_session.Anchors[1]), Is.True);
            Assert.That(_session.Progression.TryBuyUpgrade(0), Is.True, "Руки level 1 costs 80 coins.");
            Assert.That(_session.Progression.TryInvestSkill(3), Is.True, "Набитая рука rank 1 from the level-2 point.");
            Assert.That(_session.TakePanPortionFromCell(1, 0), Is.GreaterThan(0L));
            _session.DumpHeap(new Vector3(1.5f, 0f, -3.6f), 50L, 2, out _);

            long totalGold = _session.TotalGoldDg;
            long coins = _session.Coins;
            int level = _session.Progression.Level;
            int xp = _session.Progression.Xp;
            int portionsCell0 = _session.GetCell(1, 0).PortionsRemaining;
            Assert.That(coins, Is.EqualTo(595L));
            Assert.That(_session.SaveNow(false), Is.True, "Explicit save must succeed.");

            // Reload the scene: GameSession must load the save in Awake and show it in the HUD.
            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _session = Object.FindAnyObjectByType<GameSession>();
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.That(_session, Is.Not.Null);
            Assert.That(_session.TotalGoldDg, Is.EqualTo(totalGold));
            Assert.That(_session.Coins, Is.EqualTo(coins));
            Assert.That(_session.Progression.Level, Is.EqualTo(level));
            Assert.That(_session.Progression.Xp, Is.EqualTo(xp));
            Assert.That(_session.Progression.GetUpgradeLevel(0), Is.EqualTo(1));
            Assert.That(_session.Progression.GetSkillRank(3), Is.EqualTo(1));
            Assert.That(_session.IsSluiceUnlocked, Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Shovel), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Ejector), Is.False, "Act 2 tools stay locked before 1 kg.");
            Assert.That(GameObject.Find("Environment").transform.Find("Act2Gate").gameObject.activeSelf, Is.True, "The boulder jam is still closed before 1 kg.");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(2));
            Assert.That(_session.IsSluiceInstalled, Is.True, "The installed sluice is restored.");
            Assert.That(_session.InstalledPad, Is.EqualTo(_session.Anchors[1]));
            Assert.That(_session.GetCell(1, 0).PortionsRemaining, Is.EqualTo(portionsCell0), "Partially dug cells keep their remaining portions.");
            Assert.That(_session.Heaps.Count, Is.EqualTo(1), "Heaps are restored.");
            Assert.That(_session.HeapViews.Count, Is.EqualTo(1));

            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo(HudFormatting.FormatInteger(coins)));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo(HudFormatting.FormatGrams(totalGold)));
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.False, "The unlocked shovel stays unlocked after load.");
        }

        // ------------------------------------------------------------------ Helpers

        private static string[] ButtonTexts(VisualElement root)
        {
            var buttons = root.Query<Button>().ToList();
            var result = new string[buttons.Count];
            for (int i = 0; i < buttons.Count; i++)
            {
                result[i] = buttons[i].text;
            }

            return result;
        }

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

        private string[] ToastTexts()
        {
            VisualElement toasts = _root.Q("toasts");
            var labels = toasts.Query<Label>(className: "toast-text").ToList();
            var result = new string[labels.Count];
            for (int i = 0; i < labels.Count; i++)
            {
                result[i] = labels[i].text;
            }

            return result;
        }

        private static string[] LabelTexts(VisualElement root)
        {
            var labels = root.Query<Label>().ToList();
            var result = new string[labels.Count];
            for (int i = 0; i < labels.Count; i++)
            {
                result[i] = labels[i].text;
            }

            return result;
        }
    }
}
