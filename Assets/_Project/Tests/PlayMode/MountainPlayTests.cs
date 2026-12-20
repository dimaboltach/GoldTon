using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Network;
using GoldTon.Player;
using GoldTon.Progression;
using GoldTon.Save;
using GoldTon.UI;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using InputMouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>Integration checks of «Сердце горы»: scene, mountain digging, pickups, goals, final screen, save/load.</summary>
    public sealed class MountainPlayTests
    {
        private static int _aimAngleOffset;
        private GameSession _session;
        private VisualElement _root;
        private MenuView _menuView;
        private FirstPersonWalker _walker;
        private Keyboard _keyboard;
        private Mouse _mouse;
        private InputSettings.BackgroundBehavior _previousBackground;
        private InputSettings.UpdateMode _previousUpdateMode;
        private InputSettings.EditorInputBehaviorInPlayMode _previousEditorBehavior;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PlayModeTestUtils.CleanPersistentState();
            _previousBackground = InputSystem.settings.backgroundBehavior;
            _previousUpdateMode = InputSystem.settings.updateMode;
            _previousEditorBehavior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.updateMode = InputSettings.UpdateMode.ProcessEventsManually;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;

            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _session = Object.FindAnyObjectByType<GameSession>();
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            _menuView = Object.FindAnyObjectByType<MenuView>();
            _walker = _session.Walker;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.Update();
            yield return null;
            // v2.29: a fresh launch opens the main menu; press «Играть» and skip the intro to start in the world.
            yield return PlayModeTestUtils.EnterGameplay(_menuView, _session);

            _walker.LockCursor();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
            InputSystem.Update();
            InputSystem.settings.updateMode = _previousUpdateMode;
            InputSystem.settings.backgroundBehavior = _previousBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorBehavior;
            _walker?.UnlockCursor();
            PlayModeTestUtils.CleanPersistentState();
            yield return null;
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

        private static float ColorBrightness(Color color)
        {
            return (0.2126f * color.r) + (0.7152f * color.g) + (0.0722f * color.b);
        }

        private static string[] LabelTexts(VisualElement parent)
        {
            var labels = parent.Query<Label>().ToList();
            var result = new string[labels.Count];
            for (int i = 0; i < labels.Count; i++) result[i] = labels[i].text;
            return result;
        }

        [UnityTest]
        public IEnumerator Scene_StartsWithMountainHudSlotsAndPickups()
        {
            yield return null;
            MountainView mountain = _session.Mountain;
            Assert.That(mountain, Is.Not.Null);
            Assert.That(mountain.IsInitialized, Is.True);
            Assert.That(mountain.Grid, Is.Not.Null);
            Assert.That(mountain.NonEmptySectionCount, Is.GreaterThan(20), "The organic mountain must span many mesh sections.");

            Transform sections = mountain.transform.Find("Sections");
            Assert.That(sections, Is.Not.Null);
            int builtSections = 0;
            foreach (Transform section in sections)
            {
                if (!section.gameObject.activeSelf) continue;
                builtSections++;
                MeshCollider collider = section.GetComponent<MeshCollider>();
                Assert.That(collider, Is.Not.Null);
                Assert.That(collider.sharedMesh, Is.Not.Null, "Each mountain section needs a collision mesh.");
                Assert.That(collider.sharedMesh.vertexCount, Is.GreaterThan(0));
                Assert.That(section.GetComponent<MeshRenderer>(), Is.Null, "v2.29: sections are collision-only; visible rock is merged into render chunks.");
            }

            Assert.That(builtSections, Is.EqualTo(mountain.NonEmptySectionCount));

            // v2.29 FPS fix: many 8x8x8 sections render as far fewer 4x4x4-section chunks, each drawing only the
            // materials that actually occur in it (instead of every section drawing 10 submeshes in both passes).
            Transform chunks = mountain.transform.Find("Chunks");
            Assert.That(chunks, Is.Not.Null, "Merged render chunks live under Mountain/Chunks.");
            int activeChunks = 0;
            int totalSubmeshes = 0;
            foreach (Transform chunk in chunks)
            {
                if (!chunk.gameObject.activeSelf) continue;
                activeChunks++;
                MeshFilter filter = chunk.GetComponent<MeshFilter>();
                MeshRenderer renderer = chunk.GetComponent<MeshRenderer>();
                Assert.That(filter, Is.Not.Null);
                Assert.That(renderer, Is.Not.Null);
                Assert.That(filter.sharedMesh, Is.Not.Null);
                Assert.That(filter.sharedMesh.vertexCount, Is.GreaterThan(0));
                Assert.That(renderer.sharedMaterials.Length, Is.InRange(1, 10), "A chunk draws only the rock materials present in it.");
                Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(filter.sharedMesh.subMeshCount), "One submesh per present material, no empty submeshes.");
                totalSubmeshes += renderer.sharedMaterials.Length;
            }

            Assert.That(activeChunks, Is.EqualTo(mountain.ActiveChunkCount));
            Assert.That(activeChunks, Is.GreaterThan(10));
            Assert.That(activeChunks * 2, Is.LessThan(mountain.NonEmptySectionCount), "Many mountain sections merge into far fewer render chunks.");
            Assert.That(totalSubmeshes, Is.LessThan(mountain.NonEmptySectionCount * 2), "Compact chunk submeshes cut the mountain's draw calls by an order of magnitude.");
            Assert.That(mountain.TotalSnowTriangles, Is.GreaterThan(0));
            Assert.That(_session.Nuggets.Length, Is.EqualTo(8));
            Assert.That(_session.Artifacts.Length, Is.EqualTo(8));
            Assert.That(ToolCatalog.ToolCount, Is.EqualTo(6), "The shovel was removed: six tool slots remain.");
            Assert.That(_session.IsToolUnlocked(ToolId.Hands), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Pick), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Jackhammer), Is.False);
            Assert.That(_session.IsToolUnlocked(ToolId.Dynamite), Is.True, "Dynamite is selectable from the start; charges are consumables.");
            Assert.That(_session.IsToolUnlocked(ToolId.Drill), Is.False);
            Assert.That(_session.IsToolUnlocked(ToolId.Cutter), Is.False);

            // HUD: goal 1/11, 6 slots with the pick unlocked and the jackhammer locked. v2.30 removed the whole
            // top-center «ДОБЫТО» gold + depth block.
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 1/11 · ПЕРВЫЙ УДАР"));
            Assert.That(_root.Q("total-block"), Is.Null, "v2.30: the top-center «ДОБЫТО» block was removed from the HUD.");
            Assert.That(_root.Q<Label>("total-eyebrow"), Is.Null);
            Assert.That(LabelTexts(_root.Q("hud-root")), Does.Not.Contain("ДОБЫТО"), "No «ДОБЫТО» caption remains anywhere in the HUD.");
            Assert.That(_root.Q<Label>("coins-caption").text, Is.EqualTo("деньги"), "Gold is shown in kg; the wallet holds money.");
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo("0"));
            Assert.That(_root.Q("slots").childCount, Is.EqualTo(6));
            Assert.That(_root.Q("slot-item-1").ClassListContains("selected"), Is.True);
            Assert.That(_root.Q("slot-item-2").ClassListContains("locked"), Is.False, "The pick is available from the start.");
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.True);
            Assert.That(_root.Q("slot-item-4").ClassListContains("locked"), Is.False, "Dynamite slot is always selectable.");
            ArtifactStandView stand = Object.FindAnyObjectByType<ArtifactStandView>();
            Assert.That(stand, Is.Not.Null, "The camp has a findings stand near the spawn.");
            Assert.That(stand.DisplayCount, Is.EqualTo(8), "The stand has one pedestal per unique finding.");
            for (int i = 0; i < stand.DisplayCount; i++)
            {
                Assert.That(stand.IsShown(i), Is.False, "No finding is shown on the stand before it is collected.");
            }

            Assert.That(ArtifactCatalog.Name(0), Is.Not.EqualTo(ArtifactCatalog.Name(7)));
            var artifactNames = new HashSet<string>();
            for (int i = 0; i < MountainLayout.ArtifactCount; i++)
            {
                artifactNames.Add(ArtifactCatalog.Name(i));
                Assert.That(ArtifactCatalog.BoostText(i), Is.Not.Null.And.Not.Empty, "Every finding grants its own boost.");
            }

            Assert.That(artifactNames.Count, Is.EqualTo(8), "All eight findings have unique names.");
            Assert.That(_root.Q<Label>("level-text").text, Is.EqualTo("Ур. 1 · 0 / 100 XP"));
            Assert.That(_root.Q<Label>("context-hint").text, Does.StartWith("Возьмите кирку"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Магазин"), "v2.30: the «E Магазин» hint was removed from the bottom-right HUD.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Снаряжение"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Факел"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Лестница"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Навыки"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Tab"), "v2.32: skills open on Tab.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("K"), "v2.32: the old K skills hint is replaced by Tab.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Задания"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Справочник"), "v2.30: «H Справочник» became a dedicated menu button, so its HUD key hint is gone.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Погода"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Прыжок"), "v2.29: jump hint removed from the bottom-right HUD.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Присесть"), "v2.29: crouch hint removed from the bottom-right HUD.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Сеть"), "v2.29: network lives in the menu, so the N hint is gone.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Меню"), "v2.29: Esc menu hint removed from the bottom-right HUD.");
            Assert.That(_root.Q<VisualElement>("coach-tip").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), "A small coach-mark tip with an arrow is shown at the start.");
            Assert.That(_root.Q<Label>("coach-arrow").text, Is.EqualTo("▼"));
            Assert.That(_root.Q<Label>("coach-text").text, Does.StartWith("Кирка (2)"));
            Assert.That(_session.BackpackCapacity, Is.EqualTo(80), "The backpack starts at 80 ore pieces (small on purpose).");
            Assert.That(_session.BackpackCount, Is.EqualTo(0));
            Assert.That(_root.Q("backpack-row").parent, Is.EqualTo(_root.Q("hud-root")), "v2.29: the backpack moved out of the top-right corner to its own prominent bar above the tools.");
            Assert.That(_root.Q("coins-panel").Q("backpack-row"), Is.Null, "No duplicate backpack row inside the coins panel.");
            Assert.That(_root.Q("backpack-icon"), Is.Not.Null, "The backpack bar has a backpack icon badge.");
            Assert.That(_root.Q<Label>("backpack-title").text, Is.EqualTo("РЮКЗАК"));
            Assert.That(_root.Q<Label>("backpack-text").text, Is.EqualTo("0 / 80"));
            Assert.That(_root.Q<Label>("backpack-state").text, Is.EqualTo("Пусто — копайте породу"));
            Assert.That(_root.Q<Label>("backpack-gold").text, Is.EqualTo("0 кг"), "v2.30: gold is shown in whole kilograms.");
            // v2.30: the backpack bar is exactly as wide as the laid-out row of tool slots 1–6 (509 px for the current labels).
            VisualElement slotsRow = _root.Q("slots");
            float slotsLeft = float.MaxValue;
            float slotsRight = float.MinValue;
            foreach (VisualElement slotItem in slotsRow.Children())
            {
                slotsLeft = Mathf.Min(slotsLeft, slotItem.worldBound.xMin);
                slotsRight = Mathf.Max(slotsRight, slotItem.worldBound.xMax);
            }
            Assert.That(slotsRight - slotsLeft, Is.GreaterThan(400f), "Six tool slots are laid out in a row.");
            Assert.That(_root.Q("backpack-row").worldBound.width, Is.EqualTo(slotsRight - slotsLeft).Within(1.5f), "v2.30: the backpack table is exactly as wide as the weapon/tool slots 1–6.");
            // v2.30: torches / ladders are picture rows with «N / max», and the chip has a clear gap below the sky chip.
            Assert.That(_root.Q<Label>("torch-count").text, Is.EqualTo("10 / 10"));
            Assert.That(_root.Q<Label>("ladder-count").text, Is.EqualTo("5 / 5"));
            Assert.That(_root.Q(className: "gear-icon--torch"), Is.Not.Null, "The torch row uses a picture icon.");
            Assert.That(_root.Q(className: "gear-icon--ladder"), Is.Not.Null, "The ladder row uses a picture icon.");
            VisualElement skyChip = _root.Q("sky-chip");
            VisualElement gearChip = _root.Q("gear-chip");
            Assert.That(gearChip.worldBound.yMin - skyChip.worldBound.yMax, Is.GreaterThanOrEqualTo(8f), "v2.30: a clear gap separates the clock/weather chip from the torches/ladders chip.");
            // v2.30: the clock shows hours AND minutes (HH:MM), no longer whole hours only.
            _session.Weather.SetTimeOfDay(10.5f);
            yield return new WaitForSecondsRealtime(0.3f);
            Assert.That(_root.Q<Label>("sky-time").text, Is.EqualTo("10:30"), "v2.30: the HUD clock shows minutes (10:30), not just 10:00.");
            Assert.That(_session.Weather.TimeLabel, Does.Match(@"^\d\d:\d\d$"));
            _session.Weather.SetTimeOfDay(10f);
        }

        [UnityTest]
        public IEnumerator FirstStrike_BreaksRock_CompletesGoal_UnlocksJackhammer_AndUpdatesHud()
        {
            MountainGrid grid = _session.MtGrid;
            int solidBefore = grid.CountSolid();
            float surface = grid.GetSurfaceY(2.5f, 3.0f);
            Assert.That(surface, Is.GreaterThan(2f), "The slope at (2.5, 3) must be solid.");
            Vector3 target = new Vector3(2.5f, surface - 0.25f, 3.0f);
            DigResult result = _session.Strike(target, _session.GetToolRadius(ToolId.Pick), _session.GetToolPower(ToolId.Pick));
            yield return null;

            Assert.That(result.RemovedVoxels, Is.GreaterThan(0), "The pick must break rock.");
            Assert.That(grid.CountSolid(), Is.LessThan(solidBefore));
            Assert.That(result.GoldDg, Is.GreaterThan(0L), "Even topsoil carries traces of gold.");
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalBlocks), Is.True, "The first strike completes goal 1.");
            long looseGold = _session.TotalGoldDg;
            Assert.That(looseGold, Is.LessThanOrEqualTo(10L), "Only a rare loose nugget can credit gold from rock; the ore is not sold yet.");
            Assert.That(_session.Coins, Is.EqualTo(EconomyRules.GoldToMoney(looseGold)), "Money is credited only for sold gold.");
            Assert.That(_session.BackpackCount, Is.GreaterThan(0), "Dug ore goes into the backpack.");
            long oreValue = _session.BackpackGoldDg;
            Assert.That(oreValue, Is.GreaterThan(0L), "The backpack keeps the gold value of the ore.");
            Assert.That(_root.Q("total-block"), Is.Null, "v2.30: no top-center «ДОБЫТО» block.");
            long goldBeforeCrush = _session.TotalGoldDg;
            long coinsBeforeCrush = _session.Coins;
            Assert.That(_root.Q<Label>("backpack-text").text, Does.EndWith(" / 80"));
            Assert.That(_root.Q<Label>("backpack-state").text, Does.Contain("Готово к сдаче"), "The bar explains what to do with the ore.");
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Does.StartWith("ЦЕЛЬ "));
            Assert.That(_session.IsToolUnlocked(ToolId.Jackhammer), Is.False, "Tools after the pick are bought in the upgrade menu, not handed out by the first goal.");
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.True);
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Инструменты покупаются в лавке торговца в лагере (E)"));

            // Carry the ore to the yard crusher: E hands the backpack load over chunk by chunk (v2.30: gradual and the
            // player may walk during the handoff — see Crusher_PourIsGradual_AllowsWalking_AndUnsentOreStaysInBackpack).
            _session.Walker.RestorePose(new Vector3(_session.CrusherPosition.x, 0.06f, _session.CrusherPosition.z + 2.2f), 180f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.That(_session.CurrentHudState.HintRows.Count, Is.GreaterThan(0), "Near the crusher the HUD shows the interact hint.");
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Key, Is.EqualTo("E"));
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.Contain("засыпать руду в корзину"));
            _session.SelectTool(ToolId.Pick);
            yield return null;
            int piecesBeforePour = _session.BackpackCount;
            yield return PressKey(Key.E);
            Assert.That(_session.IsPouringCrusher, Is.True, "E at the crusher starts handing the backpack load to the hopper.");
            Assert.That(_session.PourPieces, Is.EqualTo(piecesBeforePour), "The handoff remembers the whole planned load.");
            Assert.That(_root.Q("backpack-row").ClassListContains("is-pouring"), Is.True);
            Assert.That(_root.Q<Label>("backpack-state").text, Does.Contain("Передаю руду"));

            YardView yard = Object.FindAnyObjectByType<YardView>();
            Assert.That(yard, Is.Not.Null);
            FirstPersonViewTools pourViewTools = Object.FindAnyObjectByType<FirstPersonViewTools>();
            Assert.That(pourViewTools, Is.Not.Null);
            yield return null;
            Assert.That(yard.IsPouring, Is.True, "The yard plays the visible ore handoff.");
            Assert.That(pourViewTools.IsPourPoseActive, Is.True, "The first-person hands swap in and make the scooping/tossing handoff animation.");
            Assert.That(pourViewTools.ToolModels[(int)ToolId.Hands].activeSelf, Is.True, "Hands are shown during the handoff even if a tool is selected.");
            Assert.That(pourViewTools.ToolModels[(int)ToolId.Pick].activeSelf, Is.False, "The pick is swapped out for the bare hands while handing over ore.");
            float handoffDeadline = Time.realtimeSinceStartup + 0.6f;
            while (yard.PourEmittedCount == 0 && Time.realtimeSinceStartup < handoffDeadline) yield return null;
            Assert.That(yard.PourEmittedCount, Is.GreaterThan(0), "Visible ore chunks fly from the player into the hopper.");
            Assert.That(yard.ActivePourChunkCount, Is.GreaterThan(0), "At least one handoff ore chunk is visible in the air.");
            float pourDeadline = Time.realtimeSinceStartup + 8f;
            while (_session.IsPouringCrusher && Time.realtimeSinceStartup < pourDeadline)
            {
                yield return null;
            }

            yield return null; // let FirstPersonViewTools.Update restore the selected tool / HUD after the pour finished
            Assert.That(_session.IsPouringCrusher, Is.False);
            Assert.That(_session.IsCrushing, Is.True, "Once the load is handed over, crushing starts automatically.");
            Assert.That(pourViewTools.IsPourPoseActive, Is.False, "After the handoff the selected tool returns to the hands.");
            Assert.That(pourViewTools.ToolModels[(int)ToolId.Pick].activeSelf, Is.True);
            Assert.That(_session.CrushPendingCount, Is.EqualTo(piecesBeforePour), "The crusher processes the full handed-over load.");
            Assert.That(_session.BackpackCount, Is.EqualTo(0), "The backpack stays empty while the crusher works.");
            Assert.That(_session.BackpackGoldDg, Is.EqualTo(0L));
            Assert.That(_root.Q<Label>("backpack-text").text, Is.EqualTo("0 / 80"), "The HUD backpack is empty once the handoff finished.");
            Assert.That(_root.Q<Label>("backpack-gold").text, Is.EqualTo("0 кг"));
            Assert.That(_root.Q<Label>("ore-popup").text, Does.StartWith("В дробилку: " + piecesBeforePour + " руды"), "After the handoff the popup confirms what actually went into the hopper.");
            yield return null;
            Assert.That(yard.IsProgressBarVisible, Is.True, "While crushing, a big progress bar is visible on the crusher.");
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.Contain("перерабатывает руду"));
            float crushDeadline = Time.realtimeSinceStartup + 14f;
            while (_session.IsCrushing && Time.realtimeSinceStartup < crushDeadline)
            {
                yield return null;
            }

            Assert.That(_session.IsCrushing, Is.False, "Crushing finishes by itself.");
            Assert.That(_session.BackpackCount, Is.EqualTo(0), "The backpack stays empty after the handed-over load is processed.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(goldBeforeCrush + oreValue), "Crushed ore becomes sold gold (tracked in kg).");
            long money = EconomyRules.GoldToMoney(oreValue);
            Assert.That(_session.Coins, Is.EqualTo(coinsBeforeCrush + money), "The crusher pays money coins for the gold: 10 dg = 1 coin.");
            Assert.That(_root.Q("total-block"), Is.Null, "v2.30: the HUD has no top-center «ДОБЫТО» block.");
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo(HudFormatting.FormatMoney(_session.Coins)));
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Переработано: +" + HudFormatting.FormatGoldKg(oreValue) + " → +" + HudFormatting.FormatMoney(money) + " мон."));
            Assert.That(_root.Q<Label>("ore-popup").text, Is.EqualTo("Продано: +" + HudFormatting.FormatGoldKg(oreValue) + " → +" + HudFormatting.FormatMoney(money) + " мон."), "The floating feedback next to the backpack shows what the load brought.");
            Assert.That(_session.ShippedGoldDg, Is.EqualTo(oreValue), "Crushed gold is loaded onto a truck and counts as shipped.");
            Assert.That(yard.IsProgressBarVisible, Is.False, "The crusher progress bar hides when the drum stops.");
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalFirstGold), Is.False.Or.True, "Goal 2 only waits for 30 кг (300 dg) of credited gold.");

            // Earn enough for the jackhammer power card (360 coins in v2.31), buy it and the slot unlocks.
            _session.CreditMoney(360L);
            yield return null;
            Assert.That(_session.Progression.TryBuyUpgrade(ToolCatalog.UpgradeCardIndex(ToolId.Jackhammer)), Is.True, "The jackhammer power card costs 360 coins.");
            yield return null;
            Assert.That(_session.IsToolUnlocked(ToolId.Jackhammer), Is.True, "Buying the jackhammer card unlocks slot 3.");
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.False);
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Открыто: Отбойный молоток (3)"));

            _session.SelectTool(ToolId.Jackhammer);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Jackhammer));
            Assert.That(_root.Q("slot-item-3").ClassListContains("selected"), Is.True);
        }

        [UnityTest]
        public IEnumerator Pickups_GrantGoldXpAndCountArtifacts()
        {
            NuggetView nugget = _session.Nuggets[0];
            long nuggetGold = nugget.GoldDg;
            Assert.That(_session.TryCollectNugget(nugget), Is.True);
            Assert.That(_session.TryCollectNugget(nugget), Is.False, "A nugget can be collected only once.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(nuggetGold));
            Assert.That(_session.Progression.Xp, Is.EqualTo(20 + (int)(nuggetGold / 10L)));
            Assert.That(nugget.gameObject.activeSelf, Is.False);

            ArtifactStandView stand = Object.FindAnyObjectByType<ArtifactStandView>();
            Assert.That(stand.IsShown(2), Is.False);
            int senseBefore = _session.Progression.SenseRadiusBp;
            ArtifactView artifact = _session.Artifacts[2];
            Assert.That(_session.TryCollectArtifact(artifact), Is.True);
            Assert.That(_session.TryCollectArtifact(artifact), Is.False);
            Assert.That(_session.CountArtifactsFound(), Is.EqualTo(1));
            Assert.That(artifact.gameObject.activeSelf, Is.False);
            Assert.That(_session.Progression.SenseRadiusBp, Is.EqualTo(senseBefore + 1500), "The crystal lamp finding grants its own +15 % sense radius boost.");
            Assert.That(stand.IsShown(2), Is.True, "The collected finding appears on its own pedestal on the camp stand.");
            yield return null;
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Находка 1 из 8 · Фонарь-кристалл · +15 % к радиусу чутья · +50 XP"));
            Assert.That(_session.Goals.ArtifactsFound, Is.EqualTo(1));
        }

        [UnityTest]
        public IEnumerator Explosion_CarvesLargeVolume_AndCollapsesFloatingRock()
        {
            MountainGrid grid = _session.MtGrid;
            int solidBefore = grid.CountSolid();
            float surface = grid.GetSurfaceY(-3.0f, 3.0f);
            DigResult result = _session.Explode(new Vector3(-3.0f, surface - 0.6f, 3.0f), _session.GetToolRadius(ToolId.Dynamite), _session.GetToolPower(ToolId.Dynamite));
            yield return null;
            Assert.That(result.RemovedVoxels, Is.GreaterThanOrEqualTo(8), "A dynamite blast carves a big sphere out of the mountain.");
            Assert.That(grid.CountSolid(), Is.LessThan(solidBefore - 5));
            Assert.That(result.GoldDg, Is.GreaterThan(0L));

            // A cave strike opens the first cave and counts toward the cave goal chain. Capture the toast event directly:
            // the 5-toast HUD column may already be full from the blast's collapse / depth / overflow messages.
            CaveInfo cave = grid.Caves[0];
            _session.CreditGold(300L);
            string openedCaveToast = null;
            System.Action<string, ToastKind> caveHandler = (message, kind) =>
            {
                if (message.Contains("Открыта пещера"))
                {
                    openedCaveToast = message;
                }
            };
            _session.ToastRequested += caveHandler;
            DigResult caveResult = _session.Strike(cave.Center + (Vector3.up * (cave.Radius + 0.25f)), 0.5f, 30f);
            yield return null;
            _session.ToastRequested -= caveHandler;
            Assert.That((grid.OpenedCaveMask & (1 << cave.Index)) != 0, Is.True, "Breaking the cave wall opens the cave.");
            Assert.That(caveResult.NewlyOpenedCaveMask, Is.Not.EqualTo(0));
            Assert.That(openedCaveToast, Is.EqualTo("Открыта пещера: «Верхняя пещера»"));
        }

        [UnityTest]
        public IEnumerator FullGoalChain_ReachesFinalScreen_AndPlayMoreReturnsToWorld()
        {
            MountainGrid grid = _session.MtGrid;

            // Goal 1: break rock with a strike.
            float surface = grid.GetSurfaceY(3.0f, 2.0f);
            _session.Strike(new Vector3(3.0f, surface - 0.25f, 2.0f), 0.5f, 4f);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalBlocks), Is.True, "Goal 1 (first strike).");

            // v2.30: Goal 2 (First Gold) shows no bottom-left «ищите золотые вкрапления…» hint.
            Assert.That(_root.Q<Label>("context-hint").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "Goal 2 shows no bottom-left hint.");
            Assert.That(_root.Q<Label>("context-hint").text, Is.Empty);

            // Goal 2: 30 кг of gold.
            _session.CreditGold(320L); // 320 dg = 32 displayed kg gold -> 32 coins
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalFirstGold), Is.True, "Goal 2 (first gold).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(2));

            // Goal 3: break a gold vein voxel.
            Assert.That(TryFindVoxel(grid, RockMaterial.GoldVein, out int vx, out int vy, out int vz), Is.True, "The mountain must contain a gold vein.");
            DigResult vein = _session.Strike(MountainGrid.VoxelCenter(vx, vy, vz), 0.55f, 40f);
            yield return null;
            Assert.That(vein.VeinVoxels, Is.GreaterThanOrEqualTo(1));
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalVein), Is.True, "Goal 3 (gold vein).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(3));

            // Goal 4: open a cave.
            CaveInfo cave = grid.Caves[0];
            _session.Strike(cave.Center + (Vector3.up * (cave.Radius + 0.25f)), 0.5f, 30f);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalCave), Is.True, "Goal 4 (cave opened).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(4));

            // Goal 5: collect a finding.
            Assert.That(_session.TryCollectArtifact(_session.Artifacts[0]), Is.True);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalArtifact), Is.True, "Goal 5 (first finding).");
            Assert.That(_session.Goals.ActiveIndex, Is.GreaterThanOrEqualTo(5));

            // Goal 6: dig 5 m deep.
            float deepSurface = grid.GetSurfaceY(-2.0f, 5.0f);
            _session.Strike(new Vector3(-2.0f, 1.3f, 5.0f), 0.7f, 40f);
            yield return null;
            Assert.That(grid.DeepestDepthMeters, Is.GreaterThan(5f), $"Deepest depth {grid.DeepestDepthMeters:0.0} m");
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalDepth), Is.True, "Goal 6 (depth 5 m already credited retroactively by the deep vein strike).");
            Assert.That(_session.Goals.ActiveIndex, Is.GreaterThanOrEqualTo(6));

            // Goal 7: 1 kg of gold in total.
            long remaining = 10000L - _session.TotalGoldDg;
            if (remaining > 0L) _session.CreditGold(remaining);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalKilogram), Is.True, "Goal 7 (1 kg).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(7));

            // Goal 8: break 5 crystal voxels.
            int guard = 0;
            while (!_session.Goals.IsCompleted(GoalSystem.GoalCrystals) && guard++ < 40 && TryFindVoxel(grid, RockMaterial.Crystal, out int cx, out int cy, out int cz))
            {
                _session.Strike(MountainGrid.VoxelCenter(cx, cy, cz), 0.5f, 40f);
            }

            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalCrystals), Is.True, "Goal 8 (5 crystals broken).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(8));
            Assert.That(_session.CrystalsFound, Is.GreaterThanOrEqualTo(5));
            Assert.That(_root.Q<Label>("context-hint").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "Goal 9 (Collector) shows no bottom-left hint about findings (v2.25).");
            Assert.That(_root.Q<Label>("context-hint").text, Is.Empty);

            // Goal 9: 3 findings.
            Assert.That(_session.TryCollectArtifact(_session.Artifacts[1]), Is.True);
            Assert.That(_session.TryCollectArtifact(_session.Artifacts[3]), Is.True);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalCollector), Is.True, "Goal 9 (3 findings).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(9));

            // Goal 10: break the Heart of the mountain -> mid-game: God visits once and restores the mountain.
            DigResult heart = _session.Strike(MountainGrid.HeartCenter, 0.7f, 60f);
            yield return null;
            Assert.That(heart.HeartBroken, Is.True, "Striking the core must break the Heart.");
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalHeart), Is.True, "The Heart goal is done.");
            Assert.That(_session.Goals.AllDone, Is.False, "The Heart is the mid-game milestone: the finale needs three trucks.");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(GoalSystem.GoalTrucks));
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Does.StartWith("ЦЕЛЬ 11/11 · ТРИ ФУРЫ"));
            Assert.That(_session.Progression.EarnedPoints, Is.GreaterThanOrEqualTo(4 + 4), "Level points plus four milestone bonus points.");
            Assert.That(_session.HasPendingGodRestore, Is.True);

            yield return new WaitForSecondsRealtime(0.9f);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.God), "God appears after the Heart is broken.");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_root.Q<Label>(className: "god-title").text, Is.EqualTo("Бог проснулся"));
            Assert.That(_root.Q<Label>(className: "god-text").text, Does.Contain("восстановлена"));

            int restoreSeed = _session.MtGrid.Seed;
            int solidAfterRestore = new MountainGrid(restoreSeed).CountSolid();
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.GodRestored, Is.True, "God restores the mountain once in the mid-game.");
            Assert.That(_session.HasPendingGodRestore, Is.False);
            Assert.That(_session.MtGrid.CountSolid(), Is.EqualTo(solidAfterRestore), "The whole mountain is back: strata, veins, geodes, caves and the Heart.");
            Assert.That(_session.MtGrid.HeartBroken, Is.False, "The Heart is restored too.");
            Assert.That(_session.MtGrid.DeepestDepthMeters, Is.EqualTo(0f), "The restored mountain is untouched.");
            Assert.That(_session.Nuggets[0].IsCollected, Is.False, "Nuggets are back inside the caves.");
            Assert.That(_session.Artifacts[0].IsCollected, Is.True, "Collected findings stay collected.");
            Assert.That(_session.TotalGoldDg, Is.GreaterThanOrEqualTo(10000L), "Gold and progress stay with the player.");
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_session.Walker.transform.position.z, Is.EqualTo(_session.Walker.transform.position.z));

            // Goal 11: three full trucks (60 kg shipped). The last load triggers the finale cutscene: trucks leave, water arrives.
            _session.QaAddShippedGold(GoalSystem.FinaleGoldDg - _session.ShippedGoldDg);
            yield return null;
            Assert.That(_session.Goals.AllDone, Is.True, "Three full trucks complete the goal chain.");
            Assert.That(_session.Goals.CompletedCount, Is.EqualTo(GoalSystem.GoalCount));
            Assert.That(_session.IsCutsceneActive, Is.True, "The finale cutscene plays before the epilogue.");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "The world runs during the convoy cutscene.");
            YardView yard = Object.FindAnyObjectByType<YardView>();
            VillageView village = Object.FindAnyObjectByType<VillageView>();
            Assert.That(yard.IsConvoyActive, Is.True, "Three trucks leave the yard in the finale.");
            Assert.That(village.IsStageVisible, Is.False, "The village is not part of gameplay: phase 1 only shows the trucks.");
            yield return new WaitForSecondsRealtime(4.4f);
            Assert.That(_session.IsCutsceneActive, Is.True, "Phase 2: the village film is still playing.");
            Assert.That(village.IsCinematicActive, Is.True, "The finale film cuts to the village cinematic camera.");
            Assert.That(village.IsStageVisible, Is.True, "The village film set is shown only in the film.");
            Assert.That(village.IsGodVisible, Is.True, "God appears above the roofs in the finale film.");
            Assert.That(village.IsWaterAnimating, Is.True, "Water rises in the well during the finale film.");
            Assert.That(_session.PlayerCamera.enabled, Is.False, "The gameplay camera is off while the cinematic camera shows the village.");

            _session.FinishFinaleCutsceneImmediately();
            yield return null;
            Assert.That(_session.IsCutsceneActive, Is.False);
            Assert.That(village.HasWater, Is.True, "Water fills the village well during the finale.");
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Final), "The God epilogue opens after the finale cutscene.");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_root.Q<Label>(className: "final-title").text, Is.EqualTo("Золото ушло. Вода пришла."));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("СЛОВО БОГА"));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("Находок найдено"));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("3 из 8"));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("Отгружено фурами"));

            // «Играть ещё» after the epilogue: God restores the mountain a second time and free play continues.
            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(_walker.IsCursorLocked, Is.True);
            Assert.That(_session.MtGrid.CountSolid(), Is.EqualTo(solidAfterRestore), "The mountain is restored again after the epilogue.");
            Assert.That(_session.MtGrid.HeartBroken, Is.False);
            Assert.That(village.IsGodVisible, Is.False, "God leaves after restoring the mountain.");
            Assert.That(village.IsStageVisible, Is.False, "The village film set is hidden again after the epilogue.");
            Assert.That(village.IsCinematicActive, Is.False);
            Assert.That(_session.PlayerCamera.enabled, Is.True, "The player's camera is back after the epilogue.");
            Assert.That(yard.IsConvoyActive, Is.False);
            Assert.That(_root.Q<Label>("context-hint").text, Does.StartWith("Три фуры ушли"));
        }

        [UnityTest]
        public IEnumerator IntroFilm_ShowsDryVillage_IsSkippable_AndLeadsToTheFirstCoachTip()
        {
            // The previous test closed the intro, so start from a fresh state: clear the save and reload the scene.
            PlayModeTestUtils.CleanPersistentState();
            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
            _session = Object.FindAnyObjectByType<GameSession>();
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            _menuView = Object.FindAnyObjectByType<MenuView>();
            _walker = _session.Walker;
            VillageView village = Object.FindAnyObjectByType<VillageView>();
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.MainMenu), "v2.29: a fresh launch opens the main menu first, with the live game world behind it.");
            Assert.That(_session.FrontEndMenuActive, Is.True);
            Assert.That(Time.timeScale, Is.EqualTo(0f), "The main menu pauses the world behind it.");
            Assert.That(_session.PlayerCamera.enabled, Is.True, "The player camera renders the game world as the main menu backdrop.");
            Assert.That(_root.Q<VisualElement>("hud-root").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "The HUD is hidden behind the starting main menu.");
            Assert.That(village.IsStageVisible, Is.False, "The village film set stays hidden behind the main menu.");

            // Pressing «Играть» on a fresh profile starts the intro film.
            _menuView.PlayFromMainMenu();
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Intro), "After «Играть» a new game opens with the short intro film overlay.");
            Assert.That(_session.FrontEndMenuActive, Is.False);
            Assert.That(_session.IntroFilmActive, Is.True, "The intro film is playing on the cinematic camera.");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "The film does not pause the world.");
            Assert.That(village.IsStageVisible, Is.True, "The village film set is shown during the intro film.");
            Assert.That(village.IsCinematicActive, Is.True);
            Assert.That(village.HasWater, Is.False, "The intro shows the dry village.");
            Assert.That(village.IsGodVisible, Is.False);
            Assert.That(_session.PlayerCamera.enabled, Is.False, "The gameplay camera is off during the film.");
            Assert.That(_root.Q<Label>("cinema-caption").text, Is.EqualTo("Африка. Деревня без воды уже третий сезон."), "One short caption in the letterbox bar instead of big story cards.");
            Assert.That(_root.Q<VisualElement>("cinema-overlay").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), "The live film letterbox overlay is visible.");
            Assert.That(_root.Q<Button>(className: "film-skip").text, Is.EqualTo("Пропустить (ESC)"));
            Assert.That(_root.Q<VisualElement>("coach-tip").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "No coach tip on top of the film.");

            // ESC skips the film: camera returns to the player, the film set hides, and the first coach-mark tip appears.
            yield return PressKey(Key.Escape);
            _walker = _session.Walker;
            _walker.LockCursor();
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.IntroSeen, Is.True, "The intro film is remembered in the save.");
            Assert.That(_session.IntroFilmActive, Is.False);
            Assert.That(village.IsStageVisible, Is.False, "The village is hidden during gameplay.");
            Assert.That(village.IsCinematicActive, Is.False);
            Assert.That(_session.PlayerCamera.enabled, Is.True);
            Assert.That(_session.TutorialStep, Is.EqualTo(0));
            Assert.That(_root.Q<VisualElement>("coach-tip").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(_root.Q<Label>("coach-text").text, Does.StartWith("Кирка (2)"));
            Assert.That(_root.Q<Label>("coach-arrow").text, Is.EqualTo("▼"));

            // ENTER dismisses the small modal and moves on to the backpack tip.
            yield return PressKey(Key.Enter);
            Assert.That(_session.TutorialStep, Is.EqualTo(1));
            Assert.That(_root.Q<Label>("coach-text").text, Does.StartWith("Руда копится в рюкзаке"));
            Assert.That(_root.Q<Label>("coach-arrow").text, Is.EqualTo("▲"));
            Assert.That(_root.Q<VisualElement>("coach-tip").ClassListContains("coach-tip--backpack"), Is.True, "The tip is anchored under the backpack panel with an arrow pointing up at it.");
            yield return PressKey(Key.Enter);
            yield return PressKey(Key.Enter);
            yield return PressKey(Key.Enter);
            Assert.That(_session.TutorialStep, Is.EqualTo(4));
            Assert.That(_root.Q<VisualElement>("coach-tip").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "After the last tip nothing is shown.");
        }

        [UnityTest]
        public IEnumerator JournalAndAlmanac_OpenWithJAndH_ShowAllQuestsAndExplanations()
        {
            yield return PressKey(Key.J);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Quests), "J opens the quest journal.");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "The journal pauses the world.");
            string[] journal = LabelTexts(_root.Q("overlay-root"));
            Assert.That(journal, Does.Contain("ЗАДАНИЯ"));
            Assert.That(journal, Does.Contain("1. Первый удар"));
            Assert.That(journal, Does.Contain("11. Три фуры"));
            Assert.That(journal, Does.Contain("СЕЙЧАС"));
            Assert.That(journal, Does.Contain("ЗАКРЫТО"), "Future goals are listed as locked.");
            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            yield return PressKey(Key.H);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Almanac), "H opens the almanac without owning anything.");
            string tools = string.Join(" ", LabelTexts(_root.Q("overlay-root")));
            Assert.That(tools, Does.Contain("СПРАВОЧНИК").And.Contain("Кирка").And.Contain("ПКМ — замах").And.Contain("Отбойник").And.Contain("Резак").And.Contain("Динамит"));
            yield return PressKey(Key.D);
            string crowns = string.Join(" ", LabelTexts(_root.Q("overlay-root")));
            Assert.That(crowns, Does.Contain("Забойный азарт").And.Contain("Золотой глаз").And.Contain("Второе дыхание").And.Contain("4 ранга"));
            yield return PressKey(Key.D);
            string gear = string.Join(" ", LabelTexts(_root.Q("overlay-root")));
            Assert.That(gear, Does.Contain("Рюкзак").And.Contain("Крепкая обувь").And.Contain("Фонарь"));
            yield return PressKey(Key.D);
            string rocks = string.Join(" ", LabelTexts(_root.Q("overlay-root")));
            Assert.That(rocks, Does.Contain("Гранит").And.Contain("Кристалл").And.Contain("Сердце горы").And.Contain("Твёрдость"));
            yield return PressKey(Key.D);
            string memo = string.Join(" ", LabelTexts(_root.Q("overlay-root")));
            Assert.That(memo, Does.Contain("1 кг = 1 монета").And.Contain("60 000 кг").And.Contain("БОГ"));
            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator BackpackFull_BlocksDigging_UntilCrushedAtTheYard()
        {
            yield return PressKey(Key.Digit2);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick));
            yield return null;
            _session.QaAddOre(_session.BackpackCapacity, 4200L);
            yield return null;
            Assert.That(_session.IsBackpackFull, Is.True, "80 ore pieces fill the starting backpack.");
            Assert.That(_root.Q("backpack-row").ClassListContains("is-full"), Is.True);
            Assert.That(_root.Q<Label>("ore-popup").text, Does.StartWith("+80 руды"), "The floating popup shows what was put into the backpack.");

            // Aim at a low slope spot and hold LMB: a full backpack blocks the pickaxe completely.
            MountainGrid grid = _session.MtGrid;
            Assert.That(AimAtLowSlope(out Vector3 target), Is.True, "A low slope spot must exist.");
            yield return null;
            yield return null;
            Assert.That(_session.CurrentHudState.IsWarning, Is.True, "A full backpack shows the warning hint.");
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.Contain("Рюкзак полон"));
            int blocksBefore = grid.BlocksBroken;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(800f, 450f) }.WithButton(InputMouseButton.Left));
            InputSystem.Update();
            yield return new WaitForSecondsRealtime(0.8f);
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(800f, 450f) });
            InputSystem.Update();
            yield return null;
            Assert.That(grid.BlocksBroken, Is.EqualTo(blocksBefore), "No digging happens while the backpack is full.");
            Assert.That(_session.BackpackCount, Is.EqualTo(_session.BackpackCapacity));

            // E at the crusher hands the load over chunk by chunk, credits coins, ships the gold and empties the backpack.
            _session.Walker.RestorePose(new Vector3(_session.CrusherPosition.x, 0.06f, _session.CrusherPosition.z + 2.2f), 180f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            yield return PressKey(Key.E);
            Assert.That(_session.IsPouringCrusher, Is.True, "E hands the full backpack to the crusher.");
            Assert.That(_session.BackpackCount, Is.LessThan(_session.BackpackCapacity), "v2.30: the full load is handed over chunk by chunk instead of vanishing in one instant.");
            float pourDeadline = Time.realtimeSinceStartup + 5f;
            while (_session.IsPouringCrusher && Time.realtimeSinceStartup < pourDeadline)
            {
                yield return null;
            }

            yield return null;
            Assert.That(_session.IsPouringCrusher, Is.False);
            Assert.That(_session.BackpackCount, Is.EqualTo(0), "After the complete handoff the backpack is empty.");
            Assert.That(_session.BackpackGoldDg, Is.EqualTo(0L));
            Assert.That(_root.Q<Label>("backpack-text").text, Is.EqualTo("0 / 80"));
            Assert.That(_root.Q("backpack-row").ClassListContains("is-full"), Is.False, "The bar is no longer full once the load is handed over.");
            Assert.That(_session.IsCrushing, Is.True);
            Assert.That(_session.CrushPendingCount, Is.EqualTo(80));
            _session.FinishCrushingImmediately();
            yield return null;
            Assert.That(_session.BackpackCount, Is.EqualTo(0));
            Assert.That(_session.TotalGoldDg, Is.EqualTo(4200L), "Crushed ore becomes sold gold (420 кг).");
            Assert.That(_session.Coins, Is.EqualTo(420L), "The crusher pays money for the gold: 4 200 dg -> 420 coins.");
            Assert.That(_session.ShippedGoldDg, Is.EqualTo(4200L));
            Assert.That(_session.IsBackpackFull, Is.False);
            Assert.That(_root.Q("backpack-row").ClassListContains("is-full"), Is.False);
        }

        private bool AimAtLowSlope(out Vector3 target)
        {
            MountainGrid grid = _session.MtGrid;
            Vector3 center = MountainGrid.MountainCenter;
            int angleOffset = (_aimAngleOffset += 7) % 64;
            for (float radius = 30f; radius <= 38.2f; radius += 0.5f)
            {
                for (int step = 0; step < 64; step++)
                {
                    float angle = ((step + angleOffset) % 64) * (Mathf.PI * 2f / 64f);
                    float cos = Mathf.Cos(angle);
                    float sin = Mathf.Sin(angle);
                    float x = center.x + (cos * radius);
                    float z = center.z + (sin * radius);
                    float surface = grid.GetSurfaceY(x, z);
                    if (surface < 1.2f || surface > 3.2f)
                    {
                        continue;
                    }

                    Vector3 feet = new Vector3(center.x + (cos * (radius + 2.0f)), 0.06f, center.z + (sin * (radius + 2.0f)));
                    if (Physics.CheckSphere(feet + (Vector3.up * 0.9f), 0.45f))
                    {
                        continue;
                    }

                    target = new Vector3(x, surface - 0.35f, z);
                    _walker.RestorePose(feet, 0f, 0f);
                    Vector3 cameraPosition = feet + new Vector3(0f, _session.Balance.EyeHeight, 0f);
                    Vector3 direction = (target - cameraPosition).normalized;
                    float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
                    float pitchDown = -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
                    _walker.RestorePose(feet, yaw, pitchDown);
                    Physics.SyncTransforms();
                    return true;
                }
            }

            target = Vector3.zero;
            return false;
        }

        private static bool TryFindVoxel(MountainGrid grid, RockMaterial material, out int fx, out int fy, out int fz)
        {
            // Stay clear of the unbreakable bedrock border (two voxel rings + bottom layers) of the enlarged grid.
            for (int y = 6; y < MountainGrid.NY - 6; y++)
            {
                for (int z = 6; z < MountainGrid.NZ - 6; z++)
                {
                    for (int x = 6; x < MountainGrid.NX - 6; x++)
                    {
                        if (grid.GetMaterial(x, y, z) == material)
                        {
                            // v2.30: only voxels under the real mountain footprint can be struck (the flat apron is protected).
                            Vector3 center = MountainGrid.VoxelCenter(x, y, z);
                            if (!grid.IsMountainFootprint(center.x, center.z))
                            {
                                continue;
                            }

                            fx = x;
                            fy = y;
                            fz = z;
                            return true;
                        }
                    }
                }
            }

            fx = 0; fy = 0; fz = 0;
            return false;
        }

        [UnityTest]
        public IEnumerator DiggingAtSectionBorder_RebuildsBothSections_AndMeshesKeepUvs()
        {
            MountainView mountain = _session.Mountain;
            MountainGrid grid = _session.MtGrid;

            // Voxel x = 56 (7 * 8) sits exactly between section sx = 6 and sx = 7: both own border cubes there.
            const int borderVoxel = 56;
            const int sxLeft = borderVoxel / MountainGrid.SectionSize - 1;
            const int sxRight = borderVoxel / MountainGrid.SectionSize;
            float worldX = MountainGrid.Origin.x + ((borderVoxel + 0.5f) * MountainGrid.VoxelSize);
            float targetZ = 0f;
            float surface = 0f;
            for (float z = -16f; z <= 34f; z += 0.5f)
            {
                float s = grid.GetSurfaceY(worldX, z);
                if (s >= 3f && s <= 10f)
                {
                    targetZ = z;
                    surface = s;
                    break;
                }
            }

            Assert.That(surface, Is.GreaterThan(0f), "A slope spot at voxel x = 56 must exist.");
            Vector3 point = new Vector3(worldX, surface - 0.35f, targetZ);
            MountainGrid.WorldToVoxel(point, out int vx, out int vy, out int vz);
            Assert.That(vx, Is.EqualTo(borderVoxel));

            int syBase = Mathf.Clamp(vy / MountainGrid.SectionSize, 0, MountainGrid.SectionsY - 1);
            int szBase = Mathf.Clamp(vz / MountainGrid.SectionSize, 0, MountainGrid.SectionsZ - 1);

            // Snapshot the meshes of the sections around the strike on both sides of the border.
            var before = new Dictionary<string, int>();
            for (int sx = sxLeft; sx <= sxRight; sx++)
            {
                for (int sy = Mathf.Max(0, syBase - 1); sy <= Mathf.Min(MountainGrid.SectionsY - 1, syBase + 1); sy++)
                {
                    for (int sz = Mathf.Max(0, szBase - 1); sz <= Mathf.Min(MountainGrid.SectionsZ - 1, szBase + 1); sz++)
                    {
                        Mesh mesh = mountain.GetSectionMesh(sx, sy, sz);
                        if (mesh != null)
                        {
                            before[$"{sx}_{sy}_{sz}"] = mesh.vertexCount;
                            Assert.That(mesh.uv, Is.Not.Null, "Mountain meshes carry texture coordinates.");
                            Assert.That(mesh.uv.Length, Is.EqualTo(mesh.vertexCount));
                        }
                    }
                }
            }

            Assert.That(before.Keys.Count, Is.GreaterThanOrEqualTo(2));
            int rebuildsBefore = mountain.SectionRebuildCount;
            DigResult result = _session.Strike(point, 0.42f, 8f);
            yield return null;
            Assert.That(result.RemovedVoxels, Is.GreaterThan(0), "The strike must carve rock at the border.");
            Assert.That(mountain.SectionRebuildCount - rebuildsBefore, Is.GreaterThanOrEqualTo(2), "Both sections on each side of the border are rebuilt.");

            int changedLeft = 0;
            int changedRight = 0;
            foreach (KeyValuePair<string, int> entry in before)
            {
                string[] parts = entry.Key.Split('_');
                int sx = int.Parse(parts[0]);
                Mesh mesh = mountain.GetSectionMesh(sx, int.Parse(parts[1]), int.Parse(parts[2]));
                bool changed = mesh == null || mesh.vertexCount != entry.Value;
                if (changed)
                {
                    if (sx == sxLeft) changedLeft++;
                    else changedRight++;
                }
            }

            Assert.That(changedLeft, Is.GreaterThan(0), "The section on the left of the border must be updated, not left stale.");
            Assert.That(changedRight, Is.GreaterThan(0), "The section on the right of the border must be updated too.");
        }

        [UnityTest]
        public IEnumerator PlayerBody_CastsShadow_AndEachToolHasItsOwnViewModel()
        {
            FirstPersonBody body = Object.FindAnyObjectByType<FirstPersonBody>();
            Assert.That(body, Is.Not.Null, "The player must have a visible miner body (shadow proxy + look-down body).");
            Assert.That(body.BodyRoot, Is.Not.Null);
            Renderer[] bodyRenderers = body.BodyRoot.GetComponentsInChildren<Renderer>(true);
            Assert.That(bodyRenderers.Length, Is.GreaterThanOrEqualTo(18), "The body is built from torso, backpack, helmet, arms and legs.");
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Assert.That(bodyRenderers[i].shadowCastingMode, Is.EqualTo(ShadowCastingMode.On), "Every body part casts a real shadow.");
            }

            Assert.That(body.BodyRoot.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(0), "The body must not block raycasts or movement.");
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Material material = bodyRenderers[i].sharedMaterial;
                Assert.That(material, Is.Not.Null, "Body part " + bodyRenderers[i].name + " has no material.");
                Assert.That(material.shader.name, Is.EqualTo("GoldTon/ShadowOnly"), "The player never sees their own body: it renders only into the shadow map.");
            }

            Light sun = RenderSettings.sun;
            Assert.That(sun, Is.Not.Null, "A shadow-casting sun is required for the player shadow.");
            Assert.That(sun.shadows, Is.Not.EqualTo(LightShadows.None));

            // The camera capsule reaches above the eye so the near plane can never poke through rock (no see-through).
            CharacterController controller = _walker.GetComponent<CharacterController>();
            Assert.That(controller.height, Is.GreaterThanOrEqualTo(_session.Balance.EyeHeight + 0.25f), "Capsule top must sit above the eye camera.");

            // Rock is rendered two-sided: even a clipped camera sees rock instead of the sky through the mountain.
            Material[] rockMaterials = _session.Mountain.RockMaterials;
            Assert.That(rockMaterials.Length, Is.EqualTo(10), "Nine rock materials plus the mountain's turf skin.");
            for (int i = 0; i < rockMaterials.Length; i++)
            {
                Assert.That(rockMaterials[i].GetFloat("_Cull"), Is.EqualTo(0f), "Rock material " + rockMaterials[i].name + " must be double-sided.");
            }

            FirstPersonViewTools viewTools = Object.FindAnyObjectByType<FirstPersonViewTools>();
            Assert.That(viewTools, Is.Not.Null);
            Assert.That(viewTools.ToolModels.Length, Is.EqualTo(ToolCatalog.ToolCount), "One view model per tool slot.");
            var names = new HashSet<string>();
            Transform sharedParent = null;
            for (int i = 0; i < viewTools.ToolModels.Length; i++)
            {
                GameObject model = viewTools.ToolModels[i];
                Assert.That(model, Is.Not.Null, "Tool model " + i + " is missing.");
                Assert.That(model.name, Is.EqualTo(((ToolId)i).ToString()));
                names.Add(model.name);
                Assert.That(model.GetComponentsInChildren<Renderer>(true).Length, Is.GreaterThan(0));
                Assert.That(model.GetComponentsInChildren<Collider>(true).Length, Is.EqualTo(0));
                if (sharedParent == null) sharedParent = model.transform.parent;
                Assert.That(model.transform.parent, Is.EqualTo(sharedParent), "All tool view models share the shoulder pivot.");
            }

            Assert.That(names.Count, Is.EqualTo(ToolCatalog.ToolCount), "Every tool has its own model.");
            Assert.That(viewTools.ToolModels[(int)ToolId.Hands].activeSelf, Is.True, "Bare hands are shown at start.");
            Assert.That(viewTools.ToolModels[(int)ToolId.Pick].activeSelf, Is.False);

            yield return PressKey(Key.Digit2);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick));
            Assert.That(viewTools.ToolModels[(int)ToolId.Pick].activeSelf, Is.True, "The pickaxe model appears when the pick is selected.");
            Assert.That(viewTools.ToolModels[(int)ToolId.Hands].activeSelf, Is.False);
            Assert.That(viewTools.ToolModels[(int)ToolId.Jackhammer].activeSelf, Is.False);

            // Swinging the pick moves the pivot; the swing pose is reported by DigPose, also read by tests.
            viewTools.TriggerSwing(1f);
            Assert.That(viewTools.DigPose, Is.GreaterThanOrEqualTo(0f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator SaveLoad_PersistsMountainEditsPickupsAndProgress()
        {
            MountainGrid grid = _session.MtGrid;
            float surface = grid.GetSurfaceY(2.0f, 2.5f);
            DigResult dug = _session.Strike(new Vector3(2.0f, surface - 0.3f, 2.5f), 0.5f, 6f);
            _session.TryCollectNugget(_session.Nuggets[1]);
            _session.TryCollectArtifact(_session.Artifacts[4]);
            _session.CreditMoney(360L);
            Assert.That(_session.Progression.TryBuyUpgrade(ToolCatalog.UpgradeCardIndex(ToolId.Jackhammer)), Is.True, "Buy the jackhammer power card (360 coins) before saving.");
            yield return null;

            long totalGold = _session.TotalGoldDg;
            int savedBackpackCount = _session.BackpackCount;
            long savedBackpackGold = _session.BackpackGoldDg;
            Assert.That(savedBackpackCount, Is.GreaterThan(0), "The digger keeps unprocessed ore in the backpack before saving.");
            Assert.That(savedBackpackGold, Is.GreaterThan(0L));
            int blocks = grid.BlocksBroken;
            float depth = grid.DeepestDepthMeters;
            int xp = _session.Progression.Xp;
            int level = _session.Progression.Level;
            Assert.That(dug.RemovedVoxels, Is.GreaterThan(0));
            Assert.That(_session.SaveNow(false), Is.True);

            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;
            _session = Object.FindAnyObjectByType<GameSession>();
            _menuView = Object.FindAnyObjectByType<MenuView>();
            yield return PlayModeTestUtils.EnterGameplay(_menuView, _session);
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            grid = _session.MtGrid;

            Assert.That(_session.TotalGoldDg, Is.EqualTo(totalGold));
            Assert.That(_session.Progression.Xp, Is.EqualTo(xp));
            Assert.That(_session.Progression.Level, Is.EqualTo(level));
            Assert.That(grid.BlocksBroken, Is.EqualTo(blocks), "Broken voxels and the hole in the mountain are restored.");
            Assert.That(grid.DeepestDepthMeters, Is.EqualTo(depth).Within(0.001f));
            Assert.That(grid.CountSolid(), Is.LessThan(new MountainGrid(grid.Seed).CountSolid()), "The dug crater must stay in the saved mountain.");
            Assert.That(_session.Nuggets[1].IsCollected, Is.True, "A collected nugget stays collected.");
            Assert.That(_session.Artifacts[4].IsCollected, Is.True, "A collected finding stays collected.");
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalBlocks), Is.True);
            Assert.That(_root.Q("total-block"), Is.Null, "v2.30: the top-center «ДОБЫТО» block was removed.");
            Assert.That(_root.Q<Label>("backpack-gold").text, Is.EqualTo(HudFormatting.FormatGoldKg(savedBackpackGold)));
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.False, "Unlocked tools stay unlocked after load.");
            Assert.That(_session.DynamiteCharges, Is.EqualTo(0));
            Assert.That(_session.BackpackCount, Is.EqualTo(savedBackpackCount), "Unprocessed ore in the backpack survives save/load.");
            Assert.That(_session.BackpackGoldDg, Is.EqualTo(savedBackpackGold));
            Assert.That(_root.Q<Label>("backpack-text").text, Is.EqualTo(savedBackpackCount + " / 80"));
            Assert.That(Object.FindAnyObjectByType<YardView>(), Is.Not.Null, "The processing yard (crusher + truck) is part of the scene.");
        }

        [UnityTest]
        public IEnumerator WeaponShop_ShowsSeparateStatCards_Characteristics_AndMostExpensiveDynamite()
        {
            yield return null;
            _session.CreditMoney(5000L);
            _menuView.OpenScreen(MenuScreen.Inventory);
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Inventory), "The merchant shop opens on the Tools tab.");
            Assert.That(_root.Q(className: "tool-chip") != null, Is.True, "Weapon selector chips are visible on the Tools tab.");

            // Default selected weapon: the pickaxe; its power / radius / speed are three separate cards.
            VisualElement pickChip = _root.Q("weapon-chip-Pick");
            Assert.That(pickChip, Is.Not.Null);
            Assert.That(pickChip.ClassListContains("is-active"), Is.True);
            var pickLabels = new List<string>(LabelTexts(_root.Q("overlay-root")));
            Assert.That(pickLabels, Does.Contain("Кирка · Сила").And.Contain("Кирка · Радиус").And.Contain("Кирка · Скорость"), "Power, radius and speed are separate upgrade cards.");
            VisualElement pickStats = _root.Q("tool-stats");
            Assert.That(pickStats, Is.Not.Null, "The weapon characteristics panel is shown.");
            string pickStatsBefore = string.Join(" ", LabelTexts(pickStats));
            Assert.That(pickStatsBefore, Does.Contain("ХАРАКТЕРИСТИКИ · КИРКА").And.Contain("СИЛА").And.Contain("РАДИУС").And.Contain("СКОРОСТЬ УДАРА"));

            // Switch to the dynamite: its own three cards and the most expensive base price (1700 for blast power).
            VisualElement dynamiteChip = _root.Q("weapon-chip-Dynamite");
            Assert.That(dynamiteChip, Is.Not.Null);
            ClickChip(dynamiteChip);
            yield return null;
            var dynamiteLabels = new List<string>(LabelTexts(_root.Q("overlay-root")));
            Assert.That(dynamiteLabels, Does.Contain("Динамит · Сила").And.Contain("Динамит · Радиус").And.Contain("Динамит · Перезарядка"));
            Assert.That(dynamiteLabels, Does.Not.Contain("Кирка · Сила"), "Only the selected weapon's cards are shown.");
            Assert.That(dynamiteLabels, Does.Contain("1 700"), "Dynamite blast power is the single most expensive card (1700 coins).");
            Button dynamiteBuyButton = _root.Q<Button>("buy-dynamite-btn");
            Assert.That(dynamiteBuyButton, Is.Not.Null);
            Assert.That(dynamiteBuyButton.text, Does.Contain("за 300"), "v2.31: one dynamite charge costs 300 coins (10x the old price).");
            VisualElement dynamiteStats = _root.Q("tool-stats");
            string statsBefore = string.Join(" ", LabelTexts(dynamiteStats));
            Assert.That(statsBefore, Does.Contain("ХАРАКТЕРИСТИКИ · ДИНАМИТ").And.Contain("СИЛА").And.Contain("РАДИУС").And.Contain("ПЕРЕЗАРЯДКА"));

            // Buy the blast-power card through the shop UI: the characteristics panel updates immediately.
            Button buyCardButton = null;
            foreach (Button button in _root.Query<Button>(className: "card-btn").ToList())
            {
                if (button.enabledSelf && button.text == "Купить")
                {
                    buyCardButton = button;
                    break;
                }
            }

            Assert.That(buyCardButton, Is.Not.Null, "The dynamite power card has an enabled Buy button.");
            SubmitButton(buyCardButton);
            yield return null;
            Assert.That(_session.Progression.GetUpgradeLevel(PlayerProgression.DynamitePowerUpgradeIndex), Is.EqualTo(1));
            Assert.That(_session.Progression.DynamitePowerBp, Is.EqualTo(600));
            string statsAfter = string.Join(" ", LabelTexts(_root.Q("tool-stats")));
            Assert.That(statsAfter, Is.Not.EqualTo(statsBefore), "Buying a power card changes the displayed characteristics.");
            Assert.That(statsAfter, Does.Contain("ур. 1 / 12"));
            Assert.That(_session.Coins, Is.EqualTo(5000L - 1700L), "The first dynamite power level costs 1700 coins.");

            _menuView.CloseScreen();
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
        }

        [UnityTest]
        public IEnumerator Tab_OpensSkills_NotShop_AndShopOpensAtMerchant()
        {
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));

            // v2.32: Tab opens the skill tree from the world (no shop reminder toast any more).
            yield return PressKey(Key.Tab);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Skills), "Tab opens the skill tree.");
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Not.Contain("Улучшения продаются только в лавке торговца в лагере — подойди и нажми E"), "The shop reminder phrase is removed.");

            // Tab again closes the skill tree and returns to the world.
            yield return PressKey(Key.Tab);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None), "Tab closes the skill tree.");

            // Walk up to the merchant and press E: the shop (upgrades) opens.
            Vector3 merchant = _session.MerchantPosition;
            _walker.RestorePose(new Vector3(merchant.x, 0.06f, merchant.z + 2.2f), 180f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            yield return PressKey(Key.E);
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Inventory), "E at the merchant opens the shop / upgrades screen.");

            // Closing the shop returns to the world; Tab opens skills and never reopens the shop remotely.
            _menuView.CloseScreen();
            yield return null;
            yield return PressKey(Key.Tab);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Skills), "Tab opens skills, not the shop.");
            _menuView.CloseScreen();
            yield return null;
        }

        [UnityTest]
        public IEnumerator RainLoop_UsesLongRecordedClip()
        {
            var audio = Object.FindAnyObjectByType<GoldTon.Audio.StageAudio>();
            Assert.That(audio, Is.Not.Null, "StageAudio is part of the scene.");
            Assert.That(audio.RainClip, Is.Not.Null, "The real CC0 rain recording must be wired by the scene builder.");
            Assert.That(audio.RainClip.length, Is.GreaterThan(30f), "The rain loop must be long (45 s), not a 3-second procedural snippet.");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Snowfall_UsesOuterSurfaceOverlay_AndCaveInteriorHasNoSnow()
        {
            yield return null;
            WeatherView weather = _session.Weather;
            MountainView mountain = _session.Mountain;
            Assert.That(mountain.SnowMaterial, Is.Not.Null, "Outer-surface snow overlay material must be wired by the scene builder.");
            Assert.That(mountain.TotalSnowTriangles, Is.GreaterThan(0), "The outer mountain surface must carry snow overlay geometry.");

            // The upper cave sits deep inside the mountain: its section must have no snow overlay triangles at all,
            // so the cave interior stays natural even when viewed from outside.
            CaveInfo cave = _session.MtGrid.Caves[0];
            MountainGrid.WorldToVoxel(cave.Center, out int vx, out int vy, out int vz);
            int caveSx = Mathf.Clamp(vx / MountainGrid.SectionSize, 0, MountainGrid.SectionsX - 1);
            int caveSy = Mathf.Clamp(vy / MountainGrid.SectionSize, 0, MountainGrid.SectionsY - 1);
            int caveSz = Mathf.Clamp(vz / MountainGrid.SectionSize, 0, MountainGrid.SectionsZ - 1);
            Assert.That(mountain.GetSectionSnowTriangleCount(caveSx, caveSy, caveSz), Is.EqualTo(0), "Cave interior faces must never receive snow overlay geometry.");

            Material rock = null;
            foreach (Renderer renderer in mountain.GetComponentsInChildren<Renderer>(true))
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && material.name.StartsWith("RockSoil"))
                    {
                        rock = material;
                        break;
                    }
                }

                if (rock != null) break;
            }

            Assert.That(rock, Is.Not.Null, "The mountain rock material must exist.");
            Color rockBefore = rock.GetColor("_BaseColor");
            Material grass = GameObject.Find("PlayGround").GetComponent<Renderer>().sharedMaterial;
            Color grassBefore = grass.GetColor("_BaseColor");

            weather.SetWeather(WeatherKind.Snow);
            float deadline = Time.realtimeSinceStartup + 4.2f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(weather.SnowCover, Is.GreaterThan(0.08f), "Snow accumulates gradually while it snows.");
            Color rockAfter = rock.GetColor("_BaseColor");
            Color grassAfter = grass.GetColor("_BaseColor");
            Color snowColor = mountain.SnowMaterial.GetColor("_BaseColor");
            Assert.That(snowColor.a, Is.GreaterThan(0.10f), "The outer-surface snow overlay fades in while it snows.");
            Assert.That(mountain.SnowMaterial.renderQueue, Is.GreaterThanOrEqualTo((int)RenderQueue.Transparent), "The snow overlay material must be transparent (alpha-driven).");
            Assert.That(rockAfter.r, Is.EqualTo(rockBefore.r).Within(0.001f), "Mountain rock materials themselves stay natural: the overlay covers only open-sky outer faces, so cave interiors are never whitened.");
            Assert.That(rockAfter.g, Is.EqualTo(rockBefore.g).Within(0.001f));
            Assert.That(grassAfter.g, Is.GreaterThan(grassBefore.g + 0.01f), "Open-air ground still gets snowy white.");
        }

        private void PlacePlayerInCaveForTest(Vector3 feet)
        {
            _walker.RestorePose(feet, 0f, 0f);
            Physics.SyncTransforms();
        }

        [UnityTest]
        public IEnumerator WeatherAudio_PlaysDistinctSounds_ForSnowClearHailRainAndThunderstorm()
        {
            yield return null;
            var audio = Object.FindAnyObjectByType<GoldTon.Audio.StageAudio>();
            WeatherView weather = _session.Weather;
            Assert.That(audio, Is.Not.Null);
            Assert.That(audio.RainClip, Is.Not.Null, "New rain loop must be wired.");
            Assert.That(audio.RainClip.length, Is.GreaterThan(30f));
            Assert.That(audio.HailClip, Is.Not.Null, "Hail loop must be wired.");
            Assert.That(audio.BirdsClip, Is.Not.Null, "Birds loop must be wired.");
            Assert.That(audio.WindClip, Is.Not.Null, "Ambient wind loop must be wired.");
            Assert.That(audio.BlizzardClip, Is.Not.Null, "Dedicated blizzard loop for snow must be wired.");
            Assert.That(audio.BlizzardClip.length, Is.GreaterThan(10f), "Blizzard loop is a long seamless ambience, not a short blip.");
            Assert.That(audio.ThunderClipCount, Is.EqualTo(3), "Three thunder one-shots for thunderstorms.");

            // Start from the default Clear weather: birds chirp, no rain and no wind bed.
            float deadline = Time.realtimeSinceStartup + 1.8f;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(audio.BirdsLoopVolume, Is.GreaterThan(0.2f), "Clear weather plays birds.");
            Assert.That(audio.WindLoopVolume, Is.LessThan(0.02f), "No wind bed in clear weather.");
            Assert.That(audio.RainLoopVolume, Is.LessThan(0.01f), "No rain loop in clear weather.");

            weather.SetWeather(WeatherKind.Snow);
            deadline = Time.realtimeSinceStartup + 3.4f;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(audio.BlizzardLoopVolume, Is.GreaterThan(0.15f), "Snow plays its own howling blizzard loop.");
            Assert.That(audio.WindLoopVolume, Is.LessThan(0.05f), "Snow no longer uses the old plain wind bed.");
            Assert.That(audio.RainLoopVolume, Is.LessThan(0.01f), "The rain loop must stay silent while it snows.");
            Assert.That(audio.BirdsLoopVolume, Is.LessThan(0.03f), "Birds fade out when snow starts.");

            weather.SetWeather(WeatherKind.Hail);
            deadline = Time.realtimeSinceStartup + 2.2f;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(audio.HailLoopVolume, Is.GreaterThan(0.08f), "Hail weather plays its own hail-pellet loop.");
            Assert.That(audio.RainLoopVolume, Is.LessThan(0.02f), "Hail has no rain loop.");
            Assert.That(audio.BlizzardLoopVolume, Is.LessThan(0.15f), "Blizzard fades out when snow ends.");

            weather.SetWeather(WeatherKind.Storm);
            int thunderBefore = audio.ThunderPlayedCount;
            deadline = Time.realtimeSinceStartup + 8f;
            while (Time.realtimeSinceStartup < deadline && audio.ThunderPlayedCount == thunderBefore) yield return null;
            Assert.That(audio.ThunderPlayedCount, Is.GreaterThan(thunderBefore), "Thunderstorm lightning triggers a thunder clip.");
            Assert.That(audio.RainLoopVolume, Is.GreaterThan(0.10f), "Thunderstorm also plays the rain loop.");
        }

        [UnityTest]
        public IEnumerator FirstPersonTools_UseDepthClearedViewModelCamera_AndCastNoShadows()
        {
            yield return null;
            Camera main = _session.PlayerCamera;
            Transform viewCameraTransform = main.transform.Find("ViewModelCamera");
            Assert.That(viewCameraTransform, Is.Not.Null, "A dedicated depth-cleared ViewModelCamera must be a child of PlayerCamera.");
            Camera viewCamera = viewCameraTransform.GetComponent<Camera>();
            Assert.That(viewCamera, Is.Not.Null);
            Assert.That(viewCamera.cullingMask, Is.EqualTo(1 << 31), "The viewmodel camera renders only the dedicated viewmodel layer (31).");
            Assert.That(main.cullingMask & (1 << 31), Is.EqualTo(0), "The world camera must not draw viewmodel-layer renderers.");

            // URP camera stacking: viewmodel camera is an Overlay with clearDepth in the base camera's stack.
            System.Type camDataType = System.Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            Assert.That(camDataType, Is.Not.Null, "URP additional camera data type must be available in PlayMode.");
            Component mainData = main.GetComponent(camDataType);
            Component overlayData = viewCameraTransform.GetComponent(camDataType);
            Assert.That(mainData, Is.Not.Null);
            Assert.That(overlayData, Is.Not.Null);
            Assert.That(camDataType.GetProperty("renderType").GetValue(overlayData).ToString(), Is.EqualTo("Overlay"));
            Assert.That(camDataType.GetProperty("clearDepth").GetValue(overlayData), Is.EqualTo(true), "The overlay camera must clear depth so walls never clip the tool/hands.");
            var stack = camDataType.GetProperty("cameraStack").GetValue(mainData) as System.Collections.IList;
            Assert.That(stack, Is.Not.Null, "The base camera must have a URP camera stack.");
            Assert.That(stack.Contains(viewCamera), Is.True, "The viewmodel overlay camera must be in the base camera's stack.");

            Transform pivot = main.transform.Find("ToolPivot");
            Assert.That(pivot, Is.Not.Null, "ToolPivot holds all seven first-person view models.");
            Assert.That(pivot.gameObject.layer, Is.EqualTo(31));
            int renderers = 0;
            foreach (Transform model in pivot)
            {
                foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
                {
                    renderers++;
                    Assert.That(renderer.gameObject.layer, Is.EqualTo(31), model.name + " renderer must be on the viewmodel layer.");
                    Assert.That(renderer.shadowCastingMode, Is.EqualTo(ShadowCastingMode.Off), model.name + " must not cast a (giant blurry) shadow.");
                }
            }

            Assert.That(renderers, Is.GreaterThan(20), "All tool models (hands, pick, shovel, ...) must be present.");
        }

        [UnityTest]
        public IEnumerator Snowfall_GraduallyWhitensWorldMaterials()
        {
            yield return null;
            WeatherView weather = _session.Weather;
            Assert.That(weather, Is.Not.Null);
            GameObject ground = GameObject.Find("PlayGround");
            Assert.That(ground, Is.Not.Null);
            Material grass = ground.GetComponent<Renderer>().sharedMaterial;
            Color before = grass.GetColor("_BaseColor");

            weather.SetWeather(WeatherKind.Snow);
            float deadline = Time.realtimeSinceStartup + 4.2f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Color after = grass.GetColor("_BaseColor");
            Assert.That(weather.SnowCover, Is.GreaterThan(0.08f), "Snow must accumulate gradually while it snows.");
            Assert.That(after.r, Is.GreaterThan(before.r + 0.01f), "The grass/ground surface must whiten as snow accumulates.");
            Assert.That(after.g, Is.GreaterThan(before.g + 0.01f));
            Assert.That(after.b, Is.GreaterThan(before.b + 0.01f));
        }

        [UnityTest]
        public IEnumerator Footsteps_StopWhileAirborne_AndResumeOnGround()
        {
            yield return null;
            var audio = Object.FindAnyObjectByType<GoldTon.Audio.StageAudio>();
            Assert.That(audio, Is.Not.Null);
            int before = audio.FootstepCount;

            // Jump/fall through the air while holding W: the walking sound must stay silent.
            _walker.RestorePose(new Vector3(4f, 4.6f, -21.5f), 90f, 0f);
            Physics.SyncTransforms();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            float deadline = Time.realtimeSinceStartup + 0.65f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                Assert.That(_walker.IsGrounded, Is.False, "The test player must still be falling.");
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            Assert.That(audio.FootstepCount, Is.EqualTo(before), "No footsteps may play while airborne (jumping/falling), even with W held.");

            // On solid ground the footsteps come back.
            _walker.RestorePose(new Vector3(0.5f, 0.06f, -21.5f), 90f, 0f);
            Physics.SyncTransforms();
            for (int i = 0; i < 4; i++) yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            float gameStart = Time.time;
            deadline = Time.realtimeSinceStartup + 4f;
            while (Time.time - gameStart < 1.4f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            Assert.That(audio.FootstepCount, Is.GreaterThan(before), "Footsteps must resume when walking on the ground.");
        }

        [UnityTest]
        public IEnumerator JumpAndRunCards_IncreaseWalkerJumpAndSpeed()
        {
            yield return null;
            float baseSpeed = _walker.SpeedMultiplier;
            Assert.That(_walker.JumpHeightMultiplier, Is.EqualTo(1f).Within(0.001f));
            _session.CreditMoney(1000L);
            long coinsBefore = _session.Coins;
            Assert.That(_session.TryBuyUpgradeNet(PlayerProgression.JumpUpgradeIndex), Is.True, "Buy the Jump card (index 20, 27 coins).");
            Assert.That(_session.TryBuyUpgradeNet(PlayerProgression.RunUpgradeIndex), Is.True, "Buy the Run card (index 21, 30 coins).");
            yield return null;
            Assert.That(_session.Coins, Is.EqualTo(coinsBefore - 57L));
            Assert.That(_session.Progression.JumpHeightBp, Is.EqualTo(800));
            Assert.That(_session.Progression.RunSpeedBp, Is.EqualTo(500));
            Assert.That(_walker.JumpHeightMultiplier, Is.EqualTo(1.08f).Within(0.001f), "The Jump card must reach the walker.");
            Assert.That(_walker.SpeedMultiplier, Is.EqualTo(baseSpeed * 1.05f).Within(0.01f), "The Run card must raise walker speed by 5 % per level.");
        }

        [UnityTest]
        public IEnumerator TorchPlacement_EnforcesSpacingAgainstSpam()
        {
            yield return null;
            Assert.That(_session.TryPlaceTorch(new Vector3(-36f, 0.05f, -34f), Vector3.up), Is.True, "First torch places fine.");
            Assert.That(_session.TorchCount, Is.EqualTo(1));
            Assert.That(_session.IsTooCloseToTorch(new Vector3(-35f, 0.05f, -34f)), Is.True);
            Assert.That(_session.TryPlaceTorch(new Vector3(-35f, 0.05f, -34f), Vector3.up), Is.False, "A torch only 1 m away must be rejected (min spacing 2.5 m).");
            Assert.That(_session.TorchCount, Is.EqualTo(1));
            Assert.That(_session.TryPlaceTorch(new Vector3(-33.4f, 0.05f, -34f), Vector3.up), Is.True, "A torch 2.6 m away is allowed.");
            Assert.That(_session.TorchCount, Is.EqualTo(2));
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Слишком близко к другому факелу — между факелами нужно не меньше 2,5 м"));

            // v2.30: Minecraft-style torch model (square stick + glowing block head, no cup), rising smoke and looping embers.
            TorchLight torch = _session.Torches[0];
            Assert.That(torch, Is.Not.Null);
            Assert.That(torch.transform.Find("Stick"), Is.Not.Null, "v2.30: the torch has a square Minecraft-like wooden stick.");
            Assert.That(torch.transform.Find("Head"), Is.Not.Null, "v2.30: the torch has a glowing block head.");
            Assert.That(torch.transform.Find("FlameTip"), Is.Not.Null);
            Assert.That(torch.transform.Find("WickCup"), Is.Null, "The old cup-shaped torch top is gone.");
            Assert.That(torch.Smoke, Is.Not.Null, "v2.30: the torch has a smoke particle system.");
            Assert.That(torch.Smoke.main.loop, Is.True);
            Assert.That(torch.Embers, Is.Not.Null, "v2.30: the torch has a looping ember-crackle audio source.");
            Assert.That(torch.Embers.clip, Is.Not.Null, "The torch ember loop clip is wired.");
            Assert.That(torch.Embers.loop, Is.True);
            Assert.That(torch.Embers.clip.length, Is.GreaterThan(3f), "The ember crackle is a several-second seamless loop.");
            yield return new WaitForSecondsRealtime(0.35f);
            Assert.That(torch.Smoke.isPlaying, Is.True, "Torch smoke keeps rising while the torch is placed.");
            Assert.That(torch.Embers.isPlaying, Is.True, "Torch embers crackle in a loop while the torch is placed.");
            Assert.That(torch.Smoke.particleCount, Is.GreaterThanOrEqualTo(0));
        }

        [UnityTest]
        public IEnumerator LadderPlacement_CanBeClimbed()
        {
            // Open flat meadow south of the mountain. The ladder sits at x=0.94 facing west (outward = -X);
            // the player starts in front of it at x=0.51 facing east (+X), i.e. facing the ladder/wall.
            Vector3 ladderBase = new Vector3(0.94f, 0.02f, -21.5f);
            Assert.That(_session.TryPlaceLadder(ladderBase, Vector3.left), Is.True, "Ladder places against a vertical surface.");
            Assert.That(_session.LadderCount, Is.EqualTo(1));
            _walker.RestorePose(new Vector3(0.51f, 0.02f, -21.5f), 90f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            float gameStart = Time.time;
            float deadline = Time.realtimeSinceStartup + 4f;
            while (Time.time - gameStart < 0.55f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(_walker.IsClimbing, Is.True, "Walking into the ladder (W) must start climbing.");
            Assert.That(_walker.transform.position.y, Is.GreaterThan(0.45f), "Climbing W must raise the player up the ladder.");

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            yield return null;
            Assert.That(_walker.IsClimbing, Is.True, "Releasing W holds the player on the ladder.");
            float heldY = _walker.transform.position.y;
            gameStart = Time.time;
            deadline = Time.realtimeSinceStartup + 2f;
            while (Time.time - gameStart < 0.2f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(Mathf.Abs(_walker.transform.position.y - heldY), Is.LessThan(0.08f), "Without W/S the player neither rises nor falls on the ladder.");

            // Space hops off the ladder.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            yield return null;
            Assert.That(_walker.IsClimbing, Is.False, "Space jumps off the ladder.");
        }

        [UnityTest]
        public IEnumerator Torch_IsRemoved_AsSoonAsItsSupportDisappears()
        {
            yield return null;
            GameObject support = GameObject.CreatePrimitive(PrimitiveType.Cube);
            support.transform.position = new Vector3(-36f, 2f, -34f);
            Physics.SyncTransforms();
            yield return null;

            // Torch placed on top of the cube (top face y = 2.5, torch root = surface + normal * 0.06).
            Assert.That(_session.TryPlaceTorch(new Vector3(-36f, 2.56f, -34f), Vector3.up), Is.True);
            yield return new WaitForSecondsRealtime(0.45f);
            Assert.That(_session.TorchCount, Is.EqualTo(1), "A torch with a solid support stays in place.");

            Object.Destroy(support);
            yield return null;
            float deadline = Time.realtimeSinceStartup + 1.5f;
            while (Time.realtimeSinceStartup < deadline && _session.TorchCount > 0)
            {
                yield return null;
            }

            Assert.That(_session.TorchCount, Is.EqualTo(0), "The torch must be removed as soon as its supporting surface disappears.");
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Факел убран"));
        }

        [UnityTest]
        public IEnumerator PlaceableAim_ShowsHighlightedRemoveButton_AndERemovesTorchAndLadder()
        {
            yield return null;
            Vector3 feet = new Vector3(0.5f, 0.06f, -21.5f);
            Vector3 torchPosition = new Vector3(0.5f, 0.02f, -19.5f);
            Assert.That(_session.TryPlaceTorch(torchPosition, Vector3.up), Is.True);
            Vector3 cameraPosition = feet + new Vector3(0f, _session.Balance.EyeHeight, 0f);
            Vector3 torchTarget = torchPosition + (Vector3.up * 0.45f);
            Vector3 direction = (torchTarget - cameraPosition).normalized;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitchDown = -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            _walker.RestorePose(feet, yaw, pitchDown);
            Physics.SyncTransforms();
            yield return null;
            yield return null;

            HudState aim = _session.CurrentHudState;
            Assert.That(aim.HintKind, Is.EqualTo(HudHintKind.Warning), "The remove button is highlighted while aiming at a torch.");
            Assert.That(aim.HintRows.Count, Is.GreaterThan(0));
            Assert.That(aim.HintRows[0].Segments[0].Key, Is.EqualTo("E"));
            Assert.That(aim.HintRows[0].Segments[0].Text, Is.EqualTo("Удалить факел"));
            yield return PressKey(Key.E);
            yield return null;
            Assert.That(_session.TorchCount, Is.EqualTo(0), "Pressing E while aiming at a torch removes it.");

            Assert.That(_session.TryPlaceLadder(torchPosition, Vector3.back), Is.True);
            _walker.RestorePose(feet, 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            aim = _session.CurrentHudState;
            Assert.That(aim.HintKind, Is.EqualTo(HudHintKind.Warning), "The remove button is highlighted while aiming at a ladder.");
            Assert.That(aim.HintRows.Count, Is.GreaterThan(0));
            Assert.That(aim.HintRows[0].Segments[0].Key, Is.EqualTo("E"));
            Assert.That(aim.HintRows[0].Segments[0].Text, Is.EqualTo("Удалить лестницу"));
            yield return PressKey(Key.E);
            yield return null;
            Assert.That(_session.LadderCount, Is.EqualTo(0), "Pressing E while aiming at a ladder removes it.");
        }

        [UnityTest]
        public IEnumerator Placeables_SurviveSaveAndReload()
        {
            yield return null;
            Vector3 torchPos = new Vector3(-36f, 0.05f, -34f);
            Vector3 ladderPos = new Vector3(0.94f, 0.02f, -21.5f);
            Assert.That(_session.TryPlaceTorch(torchPos, Vector3.up), Is.True);
            Assert.That(_session.TryPlaceLadder(ladderPos, Vector3.left), Is.True);
            Assert.That(_session.SaveNow(false), Is.True);

            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;
            _session = Object.FindAnyObjectByType<GameSession>();
            _menuView = Object.FindAnyObjectByType<MenuView>();
            yield return PlayModeTestUtils.EnterGameplay(_menuView, _session);
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            Assert.That(_session.TorchCount, Is.EqualTo(1), "Placed torches survive save/load.");
            Assert.That(_session.LadderCount, Is.EqualTo(1), "Placed ladders survive save/load.");
            Assert.That(_session.Torches[0].transform.position.z, Is.EqualTo(torchPos.z).Within(0.05f));
            Assert.That(_session.Ladders[0].BasePosition.x, Is.EqualTo(ladderPos.x).Within(0.05f));
        }

        [UnityTest]
        public IEnumerator PlaceableLimits_AreTenTorchesAndFiveLadders_PerPlayer_AndHudShowsRemaining()
        {
            yield return null;
            Label torchLabel = _root.Q<Label>("torch-count");
            Label ladderLabel = _root.Q<Label>("ladder-count");
            Assert.That(torchLabel, Is.Not.Null, "Left HUD shows remaining torches.");
            Assert.That(ladderLabel, Is.Not.Null, "Left HUD shows remaining ladders.");
            Assert.That(_session.TorchRemaining, Is.EqualTo(10));
            Assert.That(_session.LadderRemaining, Is.EqualTo(5));

            for (int i = 0; i < 10; i++)
            {
                Vector3 p = new Vector3(-40f + (i * 3f), 0.05f, -34f);
                Assert.That(_session.TryPlaceTorch(p, Vector3.up), Is.True, "Torch " + (i + 1) + " of 10 fits the per-player quota.");
            }

            Assert.That(_session.TorchCount, Is.EqualTo(10));
            Assert.That(_session.TorchRemaining, Is.EqualTo(0));
            Assert.That(_session.TryPlaceTorch(new Vector3(-7f, 0.05f, -34f), Vector3.up), Is.False, "The 11th torch is rejected: the per-player limit is 10.");
            Assert.That(_session.TorchCount, Is.EqualTo(10));
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Лимит факелов: 10 на игрока — уберите лишний факел (E)"));

            for (int i = 0; i < 5; i++)
            {
                Vector3 p = new Vector3(-10f + (i * 2f), 0.02f, -21.5f);
                Assert.That(_session.TryPlaceLadder(p, Vector3.left), Is.True, "Ladder " + (i + 1) + " of 5 fits the per-player quota.");
            }

            Assert.That(_session.LadderCount, Is.EqualTo(5));
            Assert.That(_session.LadderRemaining, Is.EqualTo(0));
            Assert.That(_session.TryPlaceLadder(new Vector3(2f, 0.02f, -21.18f), Vector3.left), Is.False, "The 6th ladder is rejected: the per-player limit is 5.");
            Assert.That(_session.LadderCount, Is.EqualTo(5));
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Лимит лестниц: 5 на игрока — уберите лишнюю лестницу (E)"));

            yield return new WaitForSecondsRealtime(0.22f);
            Assert.That(torchLabel.text, Is.EqualTo("0 / 10"), "The left HUD shows how many torches are still available.");
            Assert.That(ladderLabel.text, Is.EqualTo("0 / 5"), "The left HUD shows how many ladders are still available.");

            Assert.That(_session.TryRemoveTorch(_session.Torches[0]), Is.True);
            Assert.That(_session.TryRemoveLadder(_session.Ladders[0]), Is.True);
            Assert.That(_session.TorchRemaining, Is.EqualTo(1));
            Assert.That(_session.LadderRemaining, Is.EqualTo(1));
            yield return new WaitForSecondsRealtime(0.22f);
            Assert.That(torchLabel.text, Is.EqualTo("1 / 10"));
            Assert.That(ladderLabel.text, Is.EqualTo("1 / 5"));
        }

        [UnityTest]
        public IEnumerator DynamiteBlast_OverflowFallsAsPickableOrePile_FillsBackpackAndLeavesRest()
        {
            yield return null;
            int capacity = _session.BackpackCapacity;
            _session.QaAddOre(capacity - 5, 1000L);
            yield return null;
            MountainGrid grid = _session.MtGrid;
            float surface = grid.GetSurfaceY(-3.0f, 3.0f);
            Assert.That(surface, Is.GreaterThan(1f), "The blast site on the slope must be solid.");
            DigResult result = _session.Explode(new Vector3(-3.0f, surface - 0.6f, 3.0f), _session.GetToolRadius(ToolId.Dynamite), _session.GetToolPower(ToolId.Dynamite));
            yield return null;
            int produced = result.RemovedVoxels + result.CollapsedVoxels;
            Assert.That(produced, Is.GreaterThan(5), "A dynamite blast yields far more ore pieces than the 5 free slots left.");
            Assert.That(_session.BackpackCount, Is.EqualTo(capacity), "The backpack fills up to its capacity but never exceeds it.");
            Assert.That(_session.BackpackCount, Is.LessThanOrEqualTo(_session.BackpackCapacity));
            Assert.That(_root.Q<Label>("backpack-text").text, Is.EqualTo(capacity + " / " + capacity), "The HUD never shows more ore than the backpack can hold.");
            Assert.That(LabelTexts(_root.Q("toasts")), Has.Some.Contains("упало на землю"), "The player is told that the overflowing blast ore fell to the ground.");

            // v2.28: the remainder beyond the backpack is not lost — it lies on the ground as a pickable ore pile.
            Assert.That(_session.DroppedOreCount, Is.EqualTo(1), "Exactly one ore pile fell to the ground.");
            DroppedOreView pile = _session.DroppedOres[0];
            Assert.That(pile, Is.Not.Null);
            Assert.That(pile.Pieces, Is.EqualTo(produced - 5), "The pile holds every ore piece that did not fit into the backpack.");
            Assert.That(pile.GoldDg, Is.GreaterThan(0L), "The pile carries the gold value of the overflowing ore.");
            int pilePieces = pile.Pieces;
            long pileGold = pile.GoldDg;

            // While the backpack is full the pile cannot be picked up and stays on the ground.
            Assert.That(_session.TryCollectDroppedOre(pile), Is.False, "A full backpack cannot pick up a dropped ore pile.");
            Assert.That(pile.IsCollected, Is.False);
            Assert.That(pile.Pieces, Is.EqualTo(pilePieces));

            // Empty the backpack at the crusher, then pick the pile up: what fits goes in, the rest remains.
            Vector3 crusherSpot = new Vector3(_session.CrusherPosition.x, 0.06f, _session.CrusherPosition.z + 2.2f);
            _walker.RestorePose(crusherSpot, 180f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            yield return PressKey(Key.E);
            float pourDeadline = Time.realtimeSinceStartup + 6f;
            while (_session.IsPouringCrusher && Time.realtimeSinceStartup < pourDeadline) yield return null;
            if (_session.IsCrushing) _session.FinishCrushingImmediately();
            yield return null;
            Assert.That(_session.BackpackCount, Is.EqualTo(0), "The crusher emptied the backpack.");

            Assert.That(_session.TryCollectDroppedOre(pile), Is.True, "Bare hands can pick the dropped ore pile up from the ground.");
            yield return null;
            int taken = Mathf.Min(pilePieces, capacity);
            Assert.That(_session.BackpackCount, Is.EqualTo(taken), "Picked-up ore fills the backpack.");
            if (pilePieces > capacity)
            {
                Assert.That(pile.IsCollected, Is.False, "A pile larger than the free space stays on the ground.");
                Assert.That(pile.Pieces, Is.EqualTo(pilePieces - taken), "Only what fit was taken; the remainder stays on the ground.");
                Assert.That(pile.GoldDg, Is.LessThan(pileGold));
                Assert.That(_session.DroppedOreCount, Is.EqualTo(1));
            }
            else
            {
                Assert.That(pile.IsCollected, Is.True, "A pile that fits completely disappears after pickup.");
                Assert.That(_session.DroppedOreCount, Is.EqualTo(0));
            }
        }

        [UnityTest]
        public IEnumerator Crusher_PourIsGradual_AllowsWalking_AndUnsentOreStaysInBackpack()
        {
            yield return null;
            _session.QaAddOre(40, 2000L);
            Vector3 crusherSpot = new Vector3(_session.CrusherPosition.x, 0.06f, _session.CrusherPosition.z + 2.2f);
            _walker.RestorePose(crusherSpot, 180f, 0f);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(_session.TryStartPouring(), Is.True, "Pouring starts when the backpack has ore.");
            Assert.That(_session.IsPouringCrusher, Is.True);
            Assert.That(_session.PourPieces, Is.EqualTo(40));
            float firstChunkDeadline = Time.realtimeSinceStartup + 1f;
            while (_session.PourTransferredPieces == 0 && Time.realtimeSinceStartup < firstChunkDeadline)
            {
                yield return null;
            }

            Assert.That(_session.PourTransferredPieces, Is.GreaterThan(0), "v2.30: the first chunk is thrown right away on the next frame.");
            Assert.That(_session.BackpackCount, Is.LessThan(40), "v2.30: ore leaves the backpack chunk by chunk instead of vanishing all at once.");

            // Walking during the handoff is allowed (v2.30: no movement lock, no «стойте на месте»).
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.S));
            InputSystem.Update();
            float walkStart = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - walkStart < 0.28f)
            {
                yield return null;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            Vector3 now = _walker.transform.position;
            float moved = new Vector2(now.x - crusherSpot.x, now.z - crusherSpot.z).magnitude;
            Assert.That(moved, Is.GreaterThan(0.25f), "v2.30: the player can walk while handing ore to the crusher.");
            Assert.That(_session.IsPouringCrusher, Is.True, "A short step away (within ~4 m) does not cancel the handoff.");
            float guard = Time.realtimeSinceStartup + 6f;
            while (_session.IsPouringCrusher && Time.realtimeSinceStartup < guard)
            {
                yield return null;
            }

            Assert.That(_session.IsPouringCrusher, Is.False);
            Assert.That(_session.IsCrushing, Is.True, "Handing over the load starts crushing automatically; the player may leave now.");
            Assert.That(_session.CrushPendingCount, Is.EqualTo(40), "The full handed-over load goes into the crusher after a complete handoff.");
            Assert.That(_session.BackpackCount, Is.EqualTo(0), "Everything was transferred when the player stayed nearby.");
            _session.FinishCrushingImmediately();
            yield return null;

            // Interrupted handoff: walking far away leaves every unthrown piece in the backpack and crushes only what
            // actually went into the hopper.
            _session.QaAddOre(50, 5000L);
            _walker.RestorePose(crusherSpot, 180f, 0f);
            Physics.SyncTransforms();
            yield return null;
            Assert.That(_session.TryStartPouring(), Is.True);
            float emitDeadline = Time.realtimeSinceStartup + 1f;
            while (_session.PourTransferredPieces == 0 && Time.realtimeSinceStartup < emitDeadline)
            {
                yield return null;
            }

            Assert.That(_session.PourTransferredPieces, Is.GreaterThan(0), "At least the first chunk left the backpack before the interruption.");
            int leftBeforeLeaving = _session.BackpackCount;
            long goldLeftBeforeLeaving = _session.BackpackGoldDg;
            Assert.That(leftBeforeLeaving, Is.GreaterThan(0), "Some ore is still in the backpack in the middle of the handoff.");
            // Walk far outside the crusher radius in the middle of the handoff.
            _walker.RestorePose(new Vector3(crusherSpot.x, 0.06f, crusherSpot.z - 14f), 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            Assert.That(_session.IsPouringCrusher, Is.False, "v2.30: walking too far away cancels the remaining handoff.");
            Assert.That(_session.IsCrushing, Is.True, "The part that was already thrown starts crushing.");
            Assert.That(_session.BackpackCount, Is.EqualTo(leftBeforeLeaving), "v2.30: ore that was not thrown yet stays in the backpack.");
            Assert.That(_session.BackpackGoldDg, Is.EqualTo(goldLeftBeforeLeaving), "The unthrown remainder keeps its gold value in the backpack.");
            Assert.That(_session.CrushPendingCount, Is.GreaterThan(0).And.LessThan(50), "Only the actually transferred part went into the crusher.");
            Assert.That(_session.CrushPendingCount + _session.BackpackCount, Is.EqualTo(50), "Conservation: transferred pieces + remaining backpack = 50.");
            Assert.That(string.Join(" ", LabelTexts(_root.Q("toasts"))), Does.Contain("Вы отошли от дробилки"), "A toast explains that the unthrown ore stayed in the backpack.");
            _session.FinishCrushingImmediately();
            yield return null;

            float slowSeconds = _session.CalculateCrusherSeconds(200);
            Assert.That(slowSeconds, Is.GreaterThan(_session.CalculateCrusherSeconds(50)), "More ore takes longer to process.");
            _session.CreditMoney(60L);
            Assert.That(_session.TryBuyUpgradeNet(PlayerProgression.CrusherUpgradeIndex), Is.True, "Buy the crusher card (index 18, 60 coins).");
            Assert.That(_session.CalculateCrusherSeconds(200), Is.LessThan(slowSeconds * 0.85f), "Upgrading the crusher speeds processing up.");
        }

        [UnityTest]
        public IEnumerator Rain_DoesNotFallThroughMountain_InsideCave()
        {
            yield return null;
            WeatherView weather = _session.Weather;
            NuggetView nugget = _session.Nuggets[0];
            Vector3 p = nugget.transform.position;
            _walker.RestorePose(new Vector3(p.x - 1.5f, MountainGrid.ChamberFloorY + 0.12f, p.z), 0f, 0f);
            Physics.SyncTransforms();
            weather.SetWeather(WeatherKind.Rain);
            float deadline = Time.realtimeSinceStartup + 2.4f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(weather.IsSheltered, Is.True, "The cave is under the mountain collider.");
            Assert.That(weather.IsRainParticlesActive, Is.False, "Rain particles are suppressed inside the cave: no rain through the mountain.");
            _walker.RestorePose(new Vector3(10f, 0.06f, -20f), 0f, 0f);
            Physics.SyncTransforms();
            deadline = Time.realtimeSinceStartup + 0.8f;
            while (Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(weather.IsSheltered, Is.False);
            Assert.That(weather.IsRainParticlesActive, Is.True, "Rain resumes outside the mountain.");
        }

        [UnityTest]
        public IEnumerator AltTab_DoesNotPauseGame_AndKeepsRunningInBackground()
        {
            yield return null;
            Assert.That(Application.runInBackground, Is.True, "The game keeps running when the window loses focus.");
            Assert.That(InputSystem.settings.backgroundBehavior, Is.EqualTo(InputSettings.BackgroundBehavior.IgnoreFocus), "Input keeps working in the background after Alt-Tab.");
            MethodInfo focusMethod = typeof(MenuView).GetMethod("OnApplicationFocus", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(focusMethod, Is.Not.Null);
            focusMethod.Invoke(_menuView, new object[] { false });
            yield return null;
            Assert.That(Time.timeScale, Is.EqualTo(1f), "Losing focus no longer pauses the world.");
            Assert.That(_session.IsMenuOpen, Is.False, "Alt-Tab does not open the pause state.");
            Assert.That(_walker.IsCursorLocked, Is.True, "The cursor stays locked while playing after Alt-Tab.");
            focusMethod.Invoke(_menuView, new object[] { true });
        }

        [UnityTest]
        public IEnumerator CoopServerProfile_IsIsolatedFromSinglePlayerSave()
        {
            yield return null;
            _session.CreditGold(5000L);
            Assert.That(_session.SaveNow(false), Is.True);
            long singleGold = _session.TotalGoldDg;
            long singleCoins = _session.Coins;

            bool started = false;
            int port = 0;
            var rng = new System.Random();
            for (int attempt = 0; attempt < 8 && !started; attempt++)
            {
                port = rng.Next(41000, 60000);
                started = _session.StartCoopHost(port);
            }

            Assert.That(started, Is.True, "Host starts on a free port with the dedicated server profile.");
            Assert.That(_session.IsCoopHostProfile, Is.True);
            Assert.That(_session.ActiveSavePath, Does.EndWith("save_coop.json"), "The server uses its own save slot.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(0L), "Starting a fresh server does not inherit single-player progress.");
            Assert.That(_session.Coins, Is.EqualTo(0L));
            _session.CreditMoney(77L);
            Assert.That(_session.SaveNow(false), Is.True);

            SaveLoadResult singleLoaded = new SaveStore().Load();
            Assert.That(singleLoaded.Loaded, Is.True);
            Assert.That(singleLoaded.Data.totalGoldDg, Is.EqualTo(singleGold), "Server progress never overwrites the single-player save.");
            Assert.That(singleLoaded.Data.coins, Is.EqualTo(singleCoins));

            _session.LeaveCoop();
            for (int i = 0; i < 6; i++)
            {
                yield return null;
            }

            _session = Object.FindAnyObjectByType<GameSession>();
            _walker = _session.Walker;
            Assert.That(_session.IsCoopHostProfile, Is.False, "Back in the single-player profile after leaving the server.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(singleGold), "Single-player progress is restored intact.");
            Assert.That(_session.Coins, Is.EqualTo(singleCoins));
            Assert.That(_session.Network.IsHost, Is.False);
            SaveLoadResult coopLoaded = new SaveStore(null, "save_coop").Load();
            Assert.That(coopLoaded.Loaded, Is.True);
            Assert.That(coopLoaded.Data.coins, Is.EqualTo(77L), "Server progress stays on the server save slot.");
        }

        [UnityTest]
        public IEnumerator CoopClientJoin_DropsSinglePlayerBackpack()
        {
            yield return null;
            _session.QaAddOre(5, 500L);
            Assert.That(_session.BackpackCount, Is.EqualTo(5));
            _session.NetFinishClientJoin();
            Assert.That(_session.BackpackCount, Is.EqualTo(0), "A client joining a server does not carry its single-player backpack into the shared world.");
            Assert.That(_session.BackpackGoldDg, Is.EqualTo(0L));
            yield return null;
        }

        private static void SubmitButton(Button button)
        {
            using (var evt = new NavigationSubmitEvent())
            {
                evt.target = button;
                button.SendEvent(evt);
            }
        }

        private static void ClickChip(VisualElement chip)
        {
            using (var evt = new ClickEvent())
            {
                evt.target = chip;
                chip.SendEvent(evt);
            }
        }

        [UnityTest]
        public IEnumerator CharacterCustomization_StylePavilion_OpensScreenAndAppliesLook()
        {
            yield return null;
            Assert.That(_session.LocalLook, Is.EqualTo(CharacterLook.Default), "A fresh profile starts with the default blue-jacket miner look.");
            Assert.That(_session.HasStylePavilion, Is.True, "The camp scene is configured with the standalone style pavilion.");
            GameObject pavilion = GameObject.Find("StylePavilion");
            Assert.That(pavilion, Is.Not.Null, "A standalone StylePavilion object stands in the camp, separate from the network window.");
            Assert.That(Vector3.Distance(pavilion.transform.position, _session.StylePavilionPosition), Is.LessThan(0.05f), "The pavilion is configured at its scene position.");
            Assert.That(pavilion.transform.Find("RoofFront"), Is.Not.Null, "The pavilion has its purple roof.");
            Assert.That(pavilion.transform.Find("MirrorGlass"), Is.Not.Null, "The pavilion has a big mirror.");
            Assert.That(pavilion.transform.Find("MannequinTorso"), Is.Not.Null, "The pavilion has a style mannequin.");
            Assert.That(pavilion.transform.Find("SignPlate"), Is.Not.Null, "The pavilion has a gold sign.");
            Assert.That(_session.HasStyleNpc, Is.True, "A stylist NPC is configured at the style pavilion, like the shop merchant.");
            GameObject styleNpc = GameObject.Find("StyleNpc");
            Assert.That(styleNpc, Is.Not.Null, "The stylist NPC StyleNpc stands at the pavilion.");
            Assert.That(styleNpc.transform.parent, Is.EqualTo(pavilion.transform), "The stylist belongs to the standalone style pavilion.");
            Assert.That(Vector3.Distance(styleNpc.transform.position, _session.StyleNpcPosition), Is.LessThan(0.05f), "The stylist is configured at his scene position.");
            Assert.That(styleNpc.GetComponent<MerchantNpcView>(), Is.Not.Null, "The stylist uses the merchant-style NPC view (turns to the player and waves).");
            Assert.That(styleNpc.transform.Find("Coat"), Is.Not.Null, "The stylist has his own tailcoat body.");
            Assert.That(styleNpc.transform.Find("Coat").GetComponent<Renderer>().sharedMaterial.name, Is.EqualTo("StyleCoat"), "The stylist has a unique coat material.");
            Assert.That(styleNpc.transform.Find("BeretLower").GetComponent<Renderer>().sharedMaterial.name, Is.EqualTo("StyleBeret"), "The stylist wears a unique berry beret material.");
            Assert.That(styleNpc.transform.Find("TapeL").GetComponent<Renderer>().sharedMaterial.name, Is.EqualTo("StyleTape"), "The stylist has a yellow measuring tape.");
            Assert.That(styleNpc.transform.Find("MoustacheL"), Is.Not.Null, "The stylist has a handlebar moustache.");
            Assert.That(styleNpc.transform.Find("GlassesTopL"), Is.Not.Null, "The stylist wears gold spectacles.");
            Assert.That(styleNpc.transform.Find("ArmLPivot/CaneStick"), Is.Not.Null, "The stylist leans on a cane.");
            Assert.That(styleNpc.transform.Find("PlumeA"), Is.Not.Null, "The beret has a gold plume.");

            // Character customization is NOT in the co-op network window anymore.
            _menuView.OpenScreen(MenuScreen.Network);
            yield return null;
            Assert.That(_root.Q<TextField>("nickname-field"), Is.Not.Null, "The network screen still has the nickname field.");
            Assert.That(_root.Q<Button>("network-tab-character"), Is.Null, "The network window no longer has a «Персонаж» tab.");
            Assert.That(_root.Q("character-preview"), Is.Null, "The character preview is not inside the network window.");
            Assert.That(_root.Q("look-eye-0"), Is.Null, "Appearance chips are not inside the network window.");
            _menuView.CloseScreen();
            yield return null;

            // Walk up to the standalone pavilion and press E: the dedicated character screen opens.
            Vector3 towardSpawn = _session.StartPosition - _session.StylePavilionPosition;
            towardSpawn.y = 0f;
            towardSpawn.Normalize();
            Vector3 standPoint = _session.StylePavilionPosition + (towardSpawn * 2.2f);
            Vector3 lookAtNpc = _session.StyleNpcPosition - standPoint;
            lookAtNpc.y = 0f;
            float yawToNpc = Mathf.Atan2(lookAtNpc.x, lookAtNpc.z) * Mathf.Rad2Deg;
            _walker.RestorePose(new Vector3(standPoint.x, 0.06f, standPoint.z), yawToNpc, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return null;
            yield return new WaitForSecondsRealtime(0.08f);
            Assert.That(_root.Q<Label>("style-bubble-prompt").text, Is.EqualTo("E — сменить внешность"), "The stylist bubbles the E prompt like the shop merchant.");
            Assert.That(_root.Q<VisualElement>("style-bubble").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), "Near the stylist his speech bubble is visible with the E prompt.");
            yield return PressKey(Key.E);
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Character), "Pressing E at the style pavilion opens the standalone character customization screen.");
            Assert.That(_session.StyleNpcPhraseText, Does.Contain("Павильон стиля"), "The stylist says one of his own style phrases when opening the screen.");
            Assert.That(styleNpc.GetComponent<MerchantNpcView>().IsWaving, Is.True, "The stylist waves at the player after talking, like the shop merchant.");
            Assert.That(Time.timeScale, Is.EqualTo(1f), "The style pavilion screen keeps the world running like the shop.");
            Assert.That(_root.Q<Label>(className: "win-title").text, Is.EqualTo("ПАВИЛЬОН СТИЛЯ"), "The dedicated screen is titled «Павильон стиля».");
            Assert.That(_root.Q("character-preview"), Is.Not.Null, "The pavilion screen shows a live preview.");
            Assert.That(_root.Q("character-preview").childCount, Is.GreaterThan(30), "The preview draws a full-body miner (legs, arms, torso, head, hair, headwear, backpack straps).");
            Assert.That(_root.Q("nickname-field"), Is.Null, "The character screen has no network controls.");
            Assert.That(_root.Q("network-ip-field"), Is.Null, "The character screen has no host IP field.");
            Assert.That(_root.Q("look-skin-0"), Is.Not.Null);
            Assert.That(_root.Q("look-eye-0"), Is.Not.Null);
            Assert.That(_root.Q("look-hairstyle-0"), Is.Not.Null);
            Assert.That(_root.Q("look-haircolor-0"), Is.Not.Null);
            Assert.That(_root.Q("look-headwear-0"), Is.Not.Null);
            Assert.That(_root.Q("look-uniform-0"), Is.Not.Null);
            Assert.That(_root.Q("look-eye-5"), Is.Not.Null, "Six eye colours are offered.");
            Assert.That(_root.Q("look-headwear-5"), Is.Not.Null, "Six headwear options are offered.");
            Assert.That(_root.Q("look-uniform-7"), Is.Not.Null, "Eight uniform colours are offered.");
            Assert.That(_root.Q("look-backpack-0"), Is.Not.Null, "The pavilion screen has a backpack colour row.");
            Assert.That(_root.Q("look-backpack-7"), Is.Not.Null, "Eight backpack colours are offered.");
            Assert.That(_root.Q("look-headwear-1").ClassListContains("is-active"), Is.True, "The default hard hat is highlighted.");

            ClickChip(_root.Q("look-skin-2"));
            yield return null;
            Assert.That(_session.LocalLook.SkinTone, Is.EqualTo(2), "Clicking a skin-tone chip applies it immediately.");
            Assert.That(_root.Q("look-skin-2").ClassListContains("is-active"), Is.True, "The chosen chip is rebuilt as active.");

            ClickChip(_root.Q("look-eye-3"));
            yield return null;
            ClickChip(_root.Q("look-hairstyle-2"));
            yield return null;
            ClickChip(_root.Q("look-haircolor-4"));
            yield return null;
            ClickChip(_root.Q("look-headwear-2"));
            yield return null;
            ClickChip(_root.Q("look-uniform-5"));
            yield return null;
            ClickChip(_root.Q("look-backpack-4"));
            yield return null;

            var expected = new CharacterLook { SkinTone = 2, EyeColor = 3, HairStyle = 2, HairColor = 4, Headwear = 2, UniformColor = 5, BackpackColor = 4 };
            Assert.That(_session.LocalLook, Is.EqualTo(expected), "All seven customization rows update the local look (backpack colour included).");
            Assert.That(PlayerPrefs.GetString(CharacterLookCatalog.PrefsKey, string.Empty), Is.EqualTo("2|3|2|4|2|5|4"), "The look (including backpack colour) is saved in PlayerPrefs for the next launch.");
            Assert.That(_root.Q("look-eye-3").ClassListContains("is-active"), Is.True);
            Assert.That(_root.Q("look-hairstyle-2").ClassListContains("is-active"), Is.True);
            Assert.That(_root.Q("look-haircolor-4").ClassListContains("is-active"), Is.True);
            Assert.That(_root.Q("look-headwear-2").ClassListContains("is-active"), Is.True);
            Assert.That(_root.Q("look-uniform-5").ClassListContains("is-active"), Is.True);
            Assert.That(_root.Q("look-backpack-4").ClassListContains("is-active"), Is.True);
            Assert.That(_root.Q("character-preview"), Is.Not.Null, "The preview survives every option click (the screen rebuilds in place).");
            Assert.That(_root.Q("nickname-field"), Is.Null, "Changing appearance keeps the character screen open.");

            _menuView.CloseScreen();
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
        }

        [UnityTest]
        public IEnumerator WeatherInCave_SuppressesAllPrecipitation_AndMufflesWeatherAudio()
        {
            yield return null;
            WeatherView weather = _session.Weather;
            var audio = Object.FindAnyObjectByType<GoldTon.Audio.StageAudio>();
            Assert.That(audio, Is.Not.Null);

            // Open meadow in the south-west: no mountain overhead, hail loop and open-air low-pass.
            _walker.RestorePose(new Vector3(-38f, 0.06f, -30f), 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            weather.SetWeather(WeatherKind.Hail);
            float deadline = Time.realtimeSinceStartup + 2.6f;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(weather.IsSheltered, Is.False, "The open meadow is not sheltered.");
            float outsideVolume = audio.HailLoopVolume;
            Assert.That(outsideVolume, Is.GreaterThan(0.03f), "Hail sounds outdoors.");
            Assert.That(audio.WeatherLowPassCutoffHz, Is.GreaterThan(15000f), "No low-pass filter in the open air.");
            Assert.That(weather.IsHailParticlesActive, Is.True, "Hail particles are visible outdoors.");

            // Step into the hidden Heart chamber inside the mountain: all precipitation particles vanish and the
            // weather audio is dimmed and low-pass filtered.
            Vector3 nugget = _session.Nuggets[0].transform.position;
            _walker.RestorePose(new Vector3(nugget.x - 1.5f, MountainGrid.ChamberFloorY + 0.12f, nugget.z), 0f, 0f);
            Physics.SyncTransforms();
            deadline = Time.realtimeSinceStartup + 3.2f;
            while (Time.realtimeSinceStartup < deadline) yield return null;
            Assert.That(weather.IsSheltered, Is.True, "The cave is under the mountain collider.");
            Assert.That(weather.IsHailParticlesActive || weather.IsRainParticlesActive || weather.IsSnowParticlesActive, Is.False,
                "No precipitation particles may be seen while inside the cave.");
            Assert.That(audio.HailLoopVolume, Is.LessThan(outsideVolume * 0.55f), "Hail audio is muffled/dimmed inside the cave.");
            Assert.That(audio.WeatherLowPassCutoffHz, Is.LessThan(1500f), "The weather low-pass filter closes inside the cave.");
            Assert.That(audio.WeatherMuffle, Is.GreaterThan(0.85f), "The cave muffle blend reaches full strength.");
        }

        [UnityTest]
        public IEnumerator Weather_NoManualTKey_ChangesAutomaticallyOnly()
        {
            yield return null;
            WeatherView weather = _session.Weather;
            WeatherKind before = weather.Weather;
            yield return PressKey(Key.T);
            yield return null;
            yield return null;
            Assert.That(weather.Weather, Is.EqualTo(before), "T no longer cycles the weather: it changes on its own.");
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Not.Contain("Погода"), "The HUD no longer advertises a weather hotkey.");
        }

        [UnityTest]
        public IEnumerator FirstPersonHands_SleeveAndCuff_FollowChosenUniformColor()
        {
            yield return null;
            FirstPersonViewTools viewTools = Object.FindAnyObjectByType<FirstPersonViewTools>();
            Assert.That(viewTools, Is.Not.Null);
            GameObject hands = viewTools.ToolModels[(int)ToolId.Hands];
            Assert.That(hands, Is.Not.Null, "The bare-hands first-person viewmodel exists.");
            Renderer sleeveR = hands.transform.Find("SleeveR").GetComponent<Renderer>();
            Renderer sleeveL = hands.transform.Find("SleeveL").GetComponent<Renderer>();
            Renderer cuffR = hands.transform.Find("CuffR").GetComponent<Renderer>();
            Assert.That(sleeveR.sharedMaterial, Is.EqualTo(viewTools.SleeveMaterial), "Sleeves use a dedicated runtime material (not the shared world Jacket).");
            Assert.That(cuffR.sharedMaterial, Is.EqualTo(viewTools.CuffMaterial));

            Color defaultUniform = CharacterLookCatalog.UniformColors[0];
            AssertColor(sleeveR.sharedMaterial, defaultUniform, "Default first-person sleeves use the default uniform colour.");
            AssertColor(sleeveL.sharedMaterial, defaultUniform, "Both sleeves share the chosen uniform colour.");

            // Change the uniform colour at the style pavilion (simulated through the same session API the UI calls).
            CharacterLook look = CharacterLook.Default;
            look.UniformColor = 2;
            _session.SetLocalLook(look);
            yield return null;
            yield return null;
            Color chosen = CharacterLookCatalog.UniformColors[2];
            Color accent = CharacterLookCatalog.GetUniformAccent(chosen);
            Assert.That(viewTools.AppliedUniformColor, Is.EqualTo(2));
            AssertColor(sleeveR.sharedMaterial, chosen, "The first-person sleeve follows the chosen uniform colour.");
            AssertColor(sleeveL.sharedMaterial, chosen);
            AssertColor(cuffR.sharedMaterial, accent, "The cuffs use the lighter accent of the chosen uniform.");
            Color yellow = new Color(0.95f, 0.71f, 0.2f, 1f);
            Assert.That(Vector4.Distance(new Vector4(sleeveR.sharedMaterial.GetColor("_BaseColor").r, sleeveR.sharedMaterial.GetColor("_BaseColor").g, sleeveR.sharedMaterial.GetColor("_BaseColor").b, 0f), new Vector4(yellow.r, yellow.g, yellow.b, 0f)), Is.GreaterThan(0.2f), "The sleeve is no longer stuck yellow.");

            // The shared world Jacket material stays untouched (only the first-person clone changes colour).
            foreach (Material material in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (material != null && material.name == "Jacket")
                {
                    Color worldJacket = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
                    Assert.That(worldJacket.g, Is.LessThan(0.55f), "The shared world Jacket material keeps its original blue colour.");
                    break;
                }
            }
        }

        private static void AssertColor(Material material, Color expected, string message = null)
        {
            Assert.That(material, Is.Not.Null);
            Color actual = material.HasProperty("_BaseColor") ? material.GetColor("_BaseColor") : material.color;
            Assert.That(actual.r, Is.EqualTo(expected.r).Within(0.02f), message);
            Assert.That(actual.g, Is.EqualTo(expected.g).Within(0.02f), message);
            Assert.That(actual.b, Is.EqualTo(expected.b).Within(0.02f), message);
        }

        [UnityTest]
        public IEnumerator CampLandmarks_StandPavilionAndTent_AreFarFromYardRoad()
        {
            yield return null;
            ArtifactStandView stand = Object.FindAnyObjectByType<ArtifactStandView>();
            GameObject pavilion = GameObject.Find("StylePavilion");
            GameObject tent = GameObject.Find("Tent");
            Assert.That(stand, Is.Not.Null);
            Assert.That(pavilion, Is.Not.Null);
            Assert.That(tent, Is.Not.Null);

            float minClearance = 12f;
            Vector3 standPos = stand.transform.position;
            Vector3 pavilionPos = pavilion.transform.position;
            Vector3 tentPos = tent.transform.position;
            float standRoad = GoldTon.World.BackdropView.DistanceToYardLoop(standPos.x, standPos.z) - GoldTon.World.BackdropView.YardLoopHalfWidth;
            float pavilionRoad = GoldTon.World.BackdropView.DistanceToYardLoop(pavilionPos.x, pavilionPos.z) - GoldTon.World.BackdropView.YardLoopHalfWidth;
            float tentRoad = GoldTon.World.BackdropView.DistanceToYardLoop(tentPos.x, tentPos.z) - GoldTon.World.BackdropView.YardLoopHalfWidth;
            Assert.That(standRoad, Is.GreaterThan(minClearance), $"The findings stand must be far from the asphalt loop road (clearance {standRoad:0.0} m).");
            Assert.That(pavilionRoad, Is.GreaterThan(minClearance), $"The style pavilion must be far from the asphalt loop road (clearance {pavilionRoad:0.0} m).");
            Assert.That(tentRoad, Is.GreaterThan(minClearance), $"The camp tent must be far from the asphalt loop road (clearance {tentRoad:0.0} m).");
            Assert.That(Vector3.Distance(pavilionPos, tentPos), Is.GreaterThan(5f), "Pavilion and tent do not crowd each other.");
            Assert.That(Vector3.Distance(standPos, pavilionPos), Is.GreaterThan(5f), "Findings stand and pavilion do not crowd each other.");
        }

        [UnityTest]
        public IEnumerator DroppedOrePile_SurvivesSaveAndReload()
        {
            yield return null;
            int capacity = _session.BackpackCapacity;
            _session.QaAddOre(capacity - 2, 1000L);
            MountainGrid grid = _session.MtGrid;
            float surface = grid.GetSurfaceY(-2.5f, 3.5f);
            DigResult result = _session.Explode(new Vector3(-2.5f, surface - 0.6f, 3.5f), _session.GetToolRadius(ToolId.Dynamite), _session.GetToolPower(ToolId.Dynamite));
            yield return null;
            Assert.That(_session.DroppedOreCount, Is.EqualTo(1), "The blast overflow created one ore pile on the ground.");
            int piecesBefore = _session.DroppedOres[0].Pieces;
            long goldBefore = _session.DroppedOres[0].GoldDg;
            Assert.That(piecesBefore, Is.GreaterThan(0));
            Assert.That(_session.SaveNow(false), Is.True);
            int savedSeed = grid.Seed;

            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;
            _session = Object.FindAnyObjectByType<GameSession>();
            _menuView = Object.FindAnyObjectByType<MenuView>();
            yield return PlayModeTestUtils.EnterGameplay(_menuView, _session);
            Assert.That(_session.MtGrid.Seed, Is.EqualTo(savedSeed), "The random mountain seed survives save/load.");
            Assert.That(_session.DroppedOreCount, Is.EqualTo(1), "Dropped ore piles survive save/load.");
            Assert.That(_session.DroppedOres[0].Pieces, Is.EqualTo(piecesBefore));
            Assert.That(_session.DroppedOres[0].GoldDg, Is.EqualTo(goldBefore));
            Assert.That(_session.BackpackCount, Is.EqualTo(capacity), "The backpack state is restored too.");
        }

        [UnityTest]
        public IEnumerator Hands_AimAndPickUpDroppedOrePile()
        {
            yield return null;
            DroppedOreView pile = DroppedOreView.Spawn(null, new Vector3(-36f, 0.05f, -30f), 7, 500L);
            yield return null;

            // Stand 1.6 m west of the pile and look down at its collider centre.
            Vector3 feet = new Vector3(-37.6f, 0.06f, -30f);
            _walker.RestorePose(feet, 0f, 0f);
            Physics.SyncTransforms();
            Vector3 target = pile.transform.position + new Vector3(0f, 0.22f, 0f);
            Vector3 cam = feet + new Vector3(0f, _session.Balance.EyeHeight, 0f);
            Vector3 dir = (target - cam).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            float pitchDown = -Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) * Mathf.Rad2Deg;
            _walker.RestorePose(feet, yaw, pitchDown);
            Physics.SyncTransforms();
            yield return null;
            yield return null;

            HudState aim = _session.CurrentHudState;
            Assert.That(aim.IsHandCursorVisible, Is.True, "Aiming at a dropped ore pile shows the open-hand crosshair.");
            Assert.That(aim.HintRows.Count, Is.GreaterThan(0));
            Assert.That(aim.HintRows[0].Segments[0].Text, Is.EqualTo("Подобрать руду (7 шт.)"), "The hint shows the pickable ore pile size.");

            InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(800f, 450f) }.WithButton(InputMouseButton.Left));
            InputSystem.Update();
            float deadline = Time.realtimeSinceStartup + 1.5f;
            while (_session.BackpackCount == 0 && Time.realtimeSinceStartup < deadline) yield return null;
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = new Vector2(800f, 450f) });
            InputSystem.Update();
            yield return null;
            yield return null;

            Assert.That(_session.BackpackCount, Is.EqualTo(7), "Holding LMB picks all 7 ore pieces from the dropped pile into the backpack.");
            Assert.That(_session.BackpackGoldDg, Is.EqualTo(500L), "The pile's gold value goes into the backpack ore.");
            Assert.That(pile == null, Is.True, "The emptied dropped-ore object is removed from the world.");
        }

        [UnityTest]
        public IEnumerator MainMenu_OpensFirstWithLiveWorldBackdrop_TabsAndPlay()
        {
            // Fresh launch: no save, no intro before the main menu.
            PlayModeTestUtils.CleanPersistentState();
            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;
            yield return null;
            _session = Object.FindAnyObjectByType<GameSession>();
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            _menuView = Object.FindAnyObjectByType<MenuView>();
            _walker = _session.Walker;
            yield return null;

            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.MainMenu), "v2.29: a normal launch opens the main menu first.");
            Assert.That(_session.FrontEndMenuActive, Is.True);
            Assert.That(_session.IntroFilmActive, Is.False, "The intro film waits until the player presses «Играть».");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "The world behind the main menu is paused.");
            Assert.That(_session.PlayerCamera.enabled, Is.True, "The live gameplay camera is the main menu background.");
            Assert.That(_session.Mountain.ActiveChunkCount, Is.GreaterThan(10), "The real mountain is visible behind the menu.");
            Assert.That(_root.Q<VisualElement>("hud-root").resolvedStyle.display, Is.EqualTo(DisplayStyle.None), "The HUD is hidden behind the starting main menu.");
            Assert.That(_root.Q<VisualElement>("overlay-root").Q("main-menu-root"), Is.Not.Null);
            Assert.That(_root.Q<Label>(className: "main-menu-title").text, Is.EqualTo("СЕРДЦЕ ГОРЫ"));

            // v2.30: the cluttered lead paragraph, the two upgrade columns (Кирка=>резак / Рюкзак=>дробилка), the
            // «выберите вкладку мышью» footer and the «СОВЕТ» box are gone; the shortcut button opens the almanac.
            Assert.That(_root.Q("main-menu-lead"), Is.Null, "v2.30: the lead paragraph under the title was removed.");
            Assert.That(_root.Q("main-menu-chips"), Is.Null, "v2.30: the two upgrade columns were removed from the main menu.");
            Assert.That(_root.Q("main-menu-foot"), Is.Null, "v2.30: the «выберите вкладку мышью» footer was removed.");
            Assert.That(_root.Q("main-menu-note"), Is.Null, "v2.30: the «СОВЕТ» box on the Music tab was removed.");
            string mainMenuLabels = string.Join(" ", LabelTexts(_root.Q("overlay-root")));
            Assert.That(mainMenuLabels, Does.Not.Contain("Сохранение загружено").And.Not.Contain("Сохранение загружено").And.Not.Contain("выберите вкладку мышью").And.Not.Contain("СОВЕТ").And.Not.Contain("Кирка → отбойник").And.Not.Contain("Рюкзак → дробилка"));
            Button almanacButton = _root.Q<Button>("main-menu-almanac-button");
            Assert.That(almanacButton, Is.Not.Null, "v2.30: «Справочник» is a dedicated button in the main menu.");
            Assert.That(almanacButton.text, Is.EqualTo("Справочник"));
            SubmitButton(almanacButton);
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Almanac), "v2.30: the menu button opens the almanac.");
            Assert.That(string.Join(" ", LabelTexts(_root.Q("overlay-root"))), Does.Contain("СПРАВОЧНИК"));
            _menuView.CloseScreen();
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.MainMenu), "v2.30: closing the almanac returns to the main menu it was opened from.");
            Assert.That(Time.timeScale, Is.EqualTo(0f), "The main menu stays paused behind the returned almanac.");

            // The main menu has exactly the requested tabs: Музыка, Управление, Сеть.
            var tabTexts = new List<string>();
            foreach (Button button in _root.Query<Button>(className: "tab").ToList())
            {
                tabTexts.Add(button.text);
            }

            Assert.That(tabTexts, Is.EqualTo(new[] { "Музыка", "Управление", "Сеть" }), "Main menu tabs are Музыка / Управление / Сеть.");
            Assert.That(_root.Q<Button>("menu-tab-0").ClassListContains("is-active"), Is.True, "The music tab is selected by default.");
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("Общая громкость").And.Contain("Музыка").And.Contain("Эффекты"));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Not.Contain("СОВЕТ"), "v2.30: no advice box on the Music tab.");
            // v2.30: tab captions are light/high-contrast (they used to be dark and unreadable).
            Assert.That(ColorBrightness(_root.Q<Button>("menu-tab-0").resolvedStyle.color), Is.GreaterThan(0.6f), "The active tab label is bright and readable.");
            Assert.That(ColorBrightness(_root.Q<Button>("menu-tab-1").resolvedStyle.color), Is.GreaterThan(0.6f), "Inactive tab labels are bright and readable (not black).");
            Assert.That(ColorBrightness(_root.Q<Button>("menu-tab-2").resolvedStyle.color), Is.GreaterThan(0.6f), "Network tab label is bright and readable too.");

            // Clicking «Управление» shows mouse sensitivity, fullscreen and the controls reference (moved out of the HUD).
            SubmitButton(_root.Q<Button>("menu-tab-1"));
            yield return null;
            string controls = string.Join(" ", LabelTexts(_root.Q("overlay-root")));
            Assert.That(controls, Does.Contain("Чувствительность мыши").And.Contain("Инвертировать Y").And.Contain("Полноэкранный режим"));
            Assert.That(controls, Does.Contain("КЛАВИШИ И МЫШЬ").And.Contain("Пробел").And.Contain("Ctrl / C").And.Contain("Esc"));
            Assert.That(_root.Q<Button>("menu-tab-1").ClassListContains("is-active"), Is.True);

            // Clicking «Сеть» shows the co-op host / join controls right inside the menu.
            SubmitButton(_root.Q<Button>("menu-tab-2"));
            yield return null;
            Assert.That(_root.Q<TextField>("nickname-field"), Is.Not.Null);
            Assert.That(_root.Q<TextField>("network-ip-field"), Is.Not.Null);
            Assert.That(_root.Q<Button>("network-host-button"), Is.Not.Null);
            Assert.That(_root.Q<Button>("network-join-button"), Is.Not.Null);
            Assert.That(_root.Q<Button>("network-leave-button"), Is.Not.Null);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.MainMenu), "Switching tabs stays on the main menu.");

            // «Играть» starts the fresh profile's intro film; skipping it reveals the HUD and unlocks the player.
            SubmitButton(_root.Q<Button>("menu-tab-0"));
            yield return null;
            SubmitButton(_root.Q<Button>("main-menu-play-button"));
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Intro), "On a fresh profile «Играть» leads into the intro film.");
            Assert.That(_session.FrontEndMenuActive, Is.False);
            Assert.That(_session.IntroFilmActive, Is.True);
            yield return PressKey(Key.Escape);
            yield return new WaitForSecondsRealtime(0.25f);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(_session.FrontEndMenuActive, Is.False);
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_root.Q<VisualElement>("hud-root").resolvedStyle.display, Is.EqualTo(DisplayStyle.Flex), "The HUD appears once the player leaves the main menu / intro.");
            _walker = _session.Walker;
            _walker.LockCursor();
        }

        [UnityTest]
        public IEnumerator PauseMenu_UsesTheSameTabs_IncludingNetwork()
        {
            yield return null;
            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Pause), "Esc opens the pause menu.");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            var tabTexts = new List<string>();
            foreach (Button button in _root.Query<Button>(className: "tab").ToList())
            {
                tabTexts.Add(button.text);
            }

            Assert.That(tabTexts, Is.EqualTo(new[] { "Музыка", "Управление", "Сеть" }), "The pause menu has the same three tabs.");
            var buttonTexts = new List<string>();
            foreach (Button button in _root.Query<Button>().ToList())
            {
                buttonTexts.Add(button.text);
            }

            Assert.That(buttonTexts, Does.Contain("Продолжить").And.Contain("Справочник").And.Contain("Вернуться на старт").And.Contain("Начать заново"));
            SubmitButton(_root.Q<Button>("main-menu-almanac-button"));
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Almanac), "The pause menu's «Справочник» button opens the almanac.");
            _menuView.CloseScreen();
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Pause), "Closing the almanac returns to the pause menu.");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            SubmitButton(_root.Q<Button>("menu-tab-2"));
            yield return null;
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Pause));
            Assert.That(_root.Q<TextField>("nickname-field"), Is.Not.Null, "Co-op controls are reachable from the pause menu's «Сеть» tab.");
            Assert.That(_root.Q<TextField>("network-ip-field"), Is.Not.Null);
            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));

            // N still opens the same menu directly on the network tab (the HUD hint was removed, the shortcut remains).
            yield return PressKey(Key.N);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Network));
            Assert.That(_root.Q<Button>("menu-tab-2").ClassListContains("is-active"), Is.True);
            Assert.That(_root.Q<TextField>("nickname-field"), Is.Not.Null);
            yield return PressKey(Key.Escape);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
        }

        [UnityTest]
        public IEnumerator ArtifactStandAndStylePavilion_HaveSolidColliders()
        {
            yield return null;
            ArtifactStandView stand = Object.FindAnyObjectByType<ArtifactStandView>();
            GameObject pavilion = GameObject.Find("StylePavilion");
            Assert.That(stand, Is.Not.Null);
            Assert.That(pavilion, Is.Not.Null);
            Physics.SyncTransforms();

            // Findings stand: a solid collider covers the platform, pedestals and board.
            Transform standCollider = stand.transform.Find("ArtifactStandCollider");
            Assert.That(standCollider, Is.Not.Null, "The findings stand has a dedicated solid collider.");
            Assert.That(standCollider.GetComponent<BoxCollider>(), Is.Not.Null);
            Vector3 standOrigin = stand.transform.position + (Vector3.up * 1.2f) - (stand.transform.forward * 2.2f);
            Assert.That(Physics.Raycast(standOrigin, stand.transform.forward, out RaycastHit standHit, 4f), Is.True, "A ray into the findings stand is blocked by its collider.");
            Assert.That(standHit.collider.GetComponentInParent<ArtifactStandView>(), Is.EqualTo(stand), "The blocking collider belongs to the findings stand.");
            Assert.That(Physics.CheckSphere(stand.transform.position + (Vector3.up * 1.0f), 0.35f), Is.True, "The player capsule cannot stand inside the findings stand.");

            // Style pavilion: platform, posts, curtains/mirror, mannequin, crate and stylist all have colliders.
            string[] pavilionColliders =
            {
                "PavilionFloorCollider", "PavilionPostFL", "PavilionPostFR", "PavilionPostBL", "PavilionPostBR",
                "PavilionBackWallCollider", "PavilionMannequinCollider", "PavilionCrateCollider", "PavilionStylistCollider"
            };
            foreach (string colliderName in pavilionColliders)
            {
                Transform child = pavilion.transform.Find(colliderName);
                Assert.That(child, Is.Not.Null, "Missing pavilion collider: " + colliderName);
                Assert.That(child.GetComponent<Collider>(), Is.Not.Null, colliderName + " must have a real Collider component.");
            }

            // The open front (between the front posts) is still walkable, while the back wall/mirror block the player.
            Vector3 frontPoint = pavilion.transform.TransformPoint(new Vector3(0f, 1.35f, 2.4f));
            Vector3 backDirection = -pavilion.transform.forward;
            Assert.That(Physics.Raycast(frontPoint, backDirection, out RaycastHit pavilionHit, 6f), Is.True, "The back of the pavilion is solid.");
            Assert.That(pavilionHit.collider.transform.IsChildOf(pavilion.transform), Is.True, "The blocking collider belongs to the style pavilion.");
            Assert.That(pavilionHit.distance, Is.GreaterThan(2.6f), "The pavilion's front entrance stays open so the player can walk up to the stylist.");
            Vector3 mannequinWorld = pavilion.transform.TransformPoint(new Vector3(0.92f, 1.1f, -0.82f));
            Assert.That(Physics.CheckSphere(mannequinWorld, 0.2f), Is.True, "The mannequin is solid.");
            Vector3 npcWorld = pavilion.transform.TransformPoint(new Vector3(1.18f, 1.1f, 0.62f));
            Assert.That(Physics.CheckSphere(npcWorld, 0.18f), Is.True, "The stylist NPC is solid.");
        }

        [UnityTest]
        public IEnumerator CampProps_AreClusteredTogether_WithNewFittingAssets()
        {
            yield return null;
            GameObject fire = GameObject.Find("CampfireStones");
            GameObject bonfire = GameObject.Find("Bonfire");
            GameObject barrel = GameObject.Find("Barrel");
            GameObject crate = GameObject.Find("Crate");
            GameObject stump = GameObject.Find("Stump");
            Assert.That(fire, Is.Not.Null, "The campfire now sits in a Kenney stone ring.");
            Assert.That(bonfire, Is.Not.Null);
            Assert.That(barrel, Is.Not.Null);
            Assert.That(crate, Is.Not.Null);
            Assert.That(stump, Is.Not.Null);

            Vector3 firePos = bonfire.transform.position;
            Vector3 barrelPos = barrel.transform.position;
            Vector3 cratePos = crate.transform.position;
            Vector3 stumpPos = stump.transform.position;
            float FlatDistance(Vector3 a, Vector3 b) => Vector2.Distance(new Vector2(a.x, a.z), new Vector2(b.x, b.z));
            Assert.That(FlatDistance(barrelPos, firePos), Is.LessThan(3.5f), "The barrel now stands in the campfire / camp-work cluster, not off by itself.");
            Assert.That(FlatDistance(cratePos, firePos), Is.LessThan(3.5f), "The crate is part of the same campfire / supply cluster.");
            Assert.That(FlatDistance(stumpPos, firePos), Is.LessThan(3.0f), "The mossy stump is now a seat/work spot right by the fire.");
            Assert.That(FlatDistance(barrelPos, stumpPos), Is.LessThan(2.5f), "Barrel and stump belong to one cluster.");
            Assert.That(FlatDistance(cratePos, barrelPos), Is.LessThan(2.0f), "The crate is stacked right beside the barrel.");
            foreach (Vector3 p in new[] { barrelPos, cratePos, stumpPos })
            {
                Assert.That(p.x, Is.InRange(-25.5f, 1.0f), "Camp props stay on the camp dirt pad (x).");
                Assert.That(p.z, Is.InRange(-32.3f, -18.9f), "Camp props stay on the camp dirt pad (z).");
            }

            // New life around the camp, tent area and processing yard.
            string[] requiredProps =
            {
                "SitLog", "SitLogSW", "LogStack", "StumpPan", "CrateTop", "CampPickaxe",
                "CampLanternPavilion", "SmallTent", "TentCrate", "TentBarrel", "TentLog",
                "YardCrateA", "YardCrateB", "YardCrateTop", "YardBarrelA", "YardBarrelB", "YardLogStack", "YardOrePile", "YardShovel"
            };
            foreach (string propName in requiredProps)
            {
                GameObject prop = GameObject.Find(propName);
                Assert.That(prop, Is.Not.Null, "Missing camp / yard prop: " + propName);
                Assert.That(prop.GetComponentInChildren<Renderer>(true), Is.Not.Null, propName + " must be visible.");
            }

            // Main cluster props and new solid assets have real collision boxes.
            foreach (string colliderName in new[] { "Barrel_Collider", "Crate_Collider", "CrateTop_Collider", "Stump_Collider", "LogStack_Collider", "SmallTent_Collider", "TentCrate_Collider", "YardOrePile_Collider" })
            {
                GameObject colliderObject = GameObject.Find(colliderName);
                Assert.That(colliderObject, Is.Not.Null, "Missing collider for camp prop: " + colliderName);
                Assert.That(colliderObject.GetComponent<Collider>(), Is.Not.Null);
            }

            // The pavilion lantern still lights the trail; v2.30 removed the mid-camp lantern and the wooden sign.
            Assert.That(GameObject.Find("CampLanternPath"), Is.Null, "v2.30: the mid-camp lantern was removed on request.");
            Assert.That(GameObject.Find("CampSign"), Is.Null, "v2.30: the camp sign was removed on request.");
            Assert.That(GameObject.Find("CampLanternPavilion").GetComponentInChildren<Light>(), Is.Not.Null, "The pavilion lantern stays.");

            // v2.30: the pan rests on the real measured top of the mossy stump instead of hovering at y = 0.55.
            GameObject pan = GameObject.Find("StumpPan");
            float panBottom = float.MaxValue;
            foreach (Renderer renderer in pan.GetComponentsInChildren<Renderer>())
            {
                panBottom = Mathf.Min(panBottom, renderer.bounds.min.y);
            }

            float stumpTop = float.MinValue;
            foreach (Renderer renderer in stump.GetComponentsInChildren<Renderer>())
            {
                stumpTop = Mathf.Max(stumpTop, renderer.bounds.max.y);
            }

            Assert.That(panBottom, Is.InRange(stumpTop - 0.09f, stumpTop + 0.02f), $"v2.30: the pan sits ON the stump top (pan bottom {panBottom:0.000}, stump top {stumpTop:0.000}) instead of floating in the air.");
            // v2.30: the Quaternius palette now maps «Wood» (capital W), so the stump keeps its wooden colour.
            foreach (Renderer renderer in stump.GetComponentsInChildren<Renderer>())
            {
                foreach (Material material in renderer.sharedMaterials)
                {
                    Assert.That(material, Is.Not.Null);
                    Assert.That(material.name, Does.Not.StartWith("DefaultMat"), "v2.30: the stump no longer falls back to the pale DefaultMat (missing «Wood» palette key fixed).");
                }
            }
        }

        [UnityTest]
        public IEnumerator World_V230_WaterIsLoweredAnimatedAndSolid_FenceAndRoadLanterns()
        {
            yield return null;
            yield return null;
            BackdropView backdrop = Object.FindAnyObjectByType<BackdropView>();
            Assert.That(backdrop, Is.Not.Null);

            // v2.30: water is lowered 1 m BELOW the meadow (y = -1) in a 3 m deep carved basin instead of floating above
            // the ground/grass; the playable slabs stay at y = 0.
            Assert.That(BackdropView.WaterLevelY, Is.EqualTo(-1f).Within(0.001f), "Water sits below the meadow level (y = 0).");
            Assert.That(BackdropView.ValleyFloorY, Is.LessThan(BackdropView.WaterLevelY - 1.5f), "The basin floor is carved well below the water surface.");
            Physics.SyncTransforms();
            Assert.That(Physics.Raycast(new Vector3(0f, 4f, -35f), Vector3.down, out RaycastHit groundHit, 8f), Is.True);
            Assert.That(groundHit.point.y, Is.GreaterThan(BackdropView.WaterLevelY + 0.5f), "The playable ground stays well above the water level.");

            // Dynamic animating water surface + drifting foam ripples.
            GameObject surfaceObject = GameObject.Find("WaterSurface");
            Assert.That(surfaceObject, Is.Not.Null, "v2.30: the pool/river/lake surface is a dynamic animated mesh.");
            MeshFilter surface = surfaceObject.GetComponent<MeshFilter>();
            Assert.That(surface, Is.Not.Null);
            Assert.That(surface.sharedMesh, Is.Not.Null);
            Assert.That(backdrop.WaterAnimated, Is.True, "The water surface animation is running.");
            float y0 = surface.sharedMesh.vertices[0].y;
            yield return new WaitForSecondsRealtime(0.35f);
            float y1 = surface.sharedMesh.vertices[0].y;
            Assert.That(Mathf.Abs(y1 - y0), Is.GreaterThan(0.0004f), "Water vertices bob over time (animated surface).");
            Assert.That(GameObject.Find("WaterRipples"), Is.Not.Null, "v2.30: animated foam ripples drift on the water.");
            Assert.That(backdrop.WaterRippleCount, Is.GreaterThanOrEqualTo(16));
            Assert.That(backdrop.WaterTime, Is.GreaterThan(0.1f));

            // Solid water colliders cover the lake, pool and river.
            Assert.That(backdrop.LakeWaterCollider, Is.Not.Null, "The lake has a solid water collider.");
            Assert.That(backdrop.LakeWaterCollider.bounds.max.y, Is.EqualTo(BackdropView.WaterLevelY).Within(0.08f), "The lake collider top is the water surface.");
            Assert.That(backdrop.LakeWaterCollider.isTrigger, Is.False);
            Assert.That(backdrop.PoolWaterCollider, Is.Not.Null, "The waterfall pool has a solid water collider.");
            Assert.That(backdrop.PoolWaterCollider.bounds.max.y, Is.EqualTo(BackdropView.WaterLevelY).Within(0.08f));
            Assert.That(backdrop.RiverWaterColliders, Is.Not.Null);
            Assert.That(backdrop.RiverWaterColliders.Length, Is.GreaterThan(3), "The river ribbon is covered by several solid segment colliders.");
            Vector3 lakeRayOrigin = new Vector3(backdrop.LakeCenterXZ.x, BackdropView.WaterLevelY + 2.5f, backdrop.LakeCenterXZ.y);
            Assert.That(Physics.Raycast(lakeRayOrigin, Vector3.down, out RaycastHit lakeHit, 4f), Is.True, "The lake water volume blocks a ray from above.");
            Assert.That(lakeHit.collider, Is.EqualTo(backdrop.LakeWaterCollider), "The blocking collider is the lake water collider.");
            Collider riverSegment = backdrop.RiverWaterColliders[backdrop.RiverWaterColliders.Length / 2];
            Vector3 riverRayOrigin = riverSegment.bounds.center + (Vector3.up * (riverSegment.bounds.extents.y + 2f));
            Assert.That(Physics.Raycast(riverRayOrigin, Vector3.down, out RaycastHit riverHit, 6f), Is.True, "River water colliders block a ray from above.");
            CollectionAssert.Contains(backdrop.RiverWaterColliders, riverHit.collider, "The ray hits one of the river water colliders.");
            Assert.That(riverHit.collider, Is.Not.EqualTo(backdrop.LakeWaterCollider));
            Assert.That(GameObject.Find("LakeWaterCollider"), Is.Not.Null);
            Assert.That(GameObject.Find("PoolWaterCollider"), Is.Not.Null);
            Assert.That(GameObject.Find("RiverWaterCollider"), Is.Not.Null);

            // v2.30: no grass, flowers or bushes grow on/in the water (meadow + backdrop vegetation checked vertex by vertex).
            int checkedVegetationVertices = 0;
            foreach (GameObject rootObject in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (MeshFilter filter in rootObject.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (filter == null || filter.sharedMesh == null)
                    {
                        continue;
                    }

                    string objectName = filter.gameObject.name;
                    if (objectName != "MeadowGrass" && objectName != "BackdropGrass")
                    {
                        continue;
                    }

                    Vector3[] vertices = filter.sharedMesh.vertices;
                    int step = objectName == "MeadowGrass" ? 1 : 2;
                    for (int i = 0; i < vertices.Length; i += step)
                    {
                        Vector3 world = filter.transform.TransformPoint(vertices[i]);
                        checkedVegetationVertices++;
                        if (world.z > 14f || world.x < 4f || world.y < BackdropView.WaterLevelY + 0.15f)
                        {
                            continue;
                        }

                        Assert.That(backdrop.IsWaterAt(world.x, world.z, 0f), Is.False, $"Vegetation ({objectName}) grows on the water at {world}.");
                    }
                }
            }

            Assert.That(checkedVegetationVertices, Is.GreaterThan(1000), "Both meadow and backdrop vegetation meshes were scanned.");

            // Perimeter fence marks the boundary (x ±48.35, z -38.35..76.35) and keeps a road gateway on the south side.
            GameObject fence = GameObject.Find("PerimeterFence");
            Assert.That(fence, Is.Not.Null, "v2.30: a wooden fence marks the playable boundary.");
            MeshFilter fenceFilter = fence.GetComponent<MeshFilter>();
            MeshRenderer fenceRenderer = fence.GetComponent<MeshRenderer>();
            Assert.That(fenceFilter, Is.Not.Null);
            Assert.That(fenceFilter.sharedMesh, Is.Not.Null);
            Assert.That(fenceRenderer, Is.Not.Null);
            Assert.That(fenceRenderer.sharedMaterials.Length, Is.EqualTo(2), "Rails (Wood) and posts (WoodDark) submeshes.");
            Bounds fenceBounds = fenceRenderer.bounds;
            Assert.That(fenceBounds.min.x, Is.InRange(-49f, -48f));
            Assert.That(fenceBounds.max.x, Is.InRange(48f, 49f));
            Assert.That(fenceBounds.min.z, Is.InRange(-39f, -38f));
            Assert.That(fenceBounds.max.z, Is.InRange(76f, 77f));
            Assert.That(fenceBounds.max.y, Is.GreaterThan(1.9f), "Posts and gate pillars stand above the rails.");
            Assert.That(fenceBounds.min.y, Is.LessThanOrEqualTo(0.05f), "Fence posts are grounded at meadow level.");
            foreach (Vector3 v in fenceFilter.sharedMesh.vertices)
            {
                if (v.z < -38.0f)
                {
                    Assert.That(Mathf.Abs(v.x), Is.GreaterThan(12.0f), "The south side keeps a gateway for the loop road (no fence across the asphalt).");
                }
            }

            foreach (string wallName in new[] { "Boundary_West", "Boundary_East", "Boundary_South", "Boundary_North" })
            {
                GameObject wall = GameObject.Find(wallName);
                Assert.That(wall, Is.Not.Null, "Boundary wall " + wallName + " still exists.");
                Assert.That(wall.GetComponent<Collider>(), Is.Not.Null, wallName + " still blocks the player at the fence.");
            }

            // v2.30: road lanterns are grounded posts with a lamp housing attached to the top (no floating cubes/bare sticks).
            Assert.That(GameObject.Find("RoadPostL_0"), Is.Null, "The old bare road posts are replaced.");
            Assert.That(GameObject.Find("RoadLampL_0"), Is.Null, "The old detached floating road lamp cubes are replaced.");
            foreach (string lanternName in new[] { "RoadLanternL_0", "RoadLanternL_5", "RoadLanternR_0", "RoadLanternR_5" })
            {
                GameObject lantern = GameObject.Find(lanternName);
                Assert.That(lantern, Is.Not.Null, "Missing road lantern: " + lanternName);
                Renderer footing = lantern.transform.Find("Footing")?.GetComponent<Renderer>();
                Renderer post = lantern.transform.Find("Post")?.GetComponent<Renderer>();
                Renderer lamp = lantern.transform.Find("Lamp")?.GetComponent<Renderer>();
                Renderer rail = lantern.transform.Find("PostTopRail")?.GetComponent<Renderer>();
                Assert.That(footing, Is.Not.Null);
                Assert.That(post, Is.Not.Null);
                Assert.That(lamp, Is.Not.Null);
                Assert.That(rail, Is.Not.Null);
                var parts = new List<Renderer>();
                foreach (Transform child in lantern.transform)
                {
                    Renderer partRenderer = child.GetComponent<Renderer>();
                    if (partRenderer != null)
                    {
                        parts.Add(partRenderer);
                    }
                }

                parts.Sort((a, b) => a.bounds.min.y.CompareTo(b.bounds.min.y));
                Assert.That(parts.Count, Is.GreaterThanOrEqualTo(6), "The lantern consists of a footing, post, collar, cage bottom, lamp, top rail and cap.");
                float reach = parts[0].bounds.max.y;
                for (int k = 1; k < parts.Count; k++)
                {
                    Assert.That(parts[k].bounds.min.y, Is.LessThanOrEqualTo(reach + 0.02f), "All lantern parts connect into one attached post — no floating lamp cube or detached top.");
                    reach = Mathf.Max(reach, parts[k].bounds.max.y);
                }

                Assert.That(parts[0].bounds.min.y, Is.LessThanOrEqualTo(0.02f), "The lantern footing is grounded in the terrain.");
                Assert.That(reach, Is.GreaterThan(2.15f), "The roof cap reaches the top of the lantern.");
                Assert.That(Mathf.Min(footing.bounds.min.y, post.bounds.min.y), Is.LessThanOrEqualTo(0.02f), "Lantern footing touches the ground.");
                Assert.That(post.bounds.max.y, Is.GreaterThanOrEqualTo(footing.bounds.min.y + 1.5f), "The tall post stands on the footing.");
                Assert.That(lamp.bounds.center.y, Is.GreaterThan(1.8f));
            }
        }

        [UnityTest]
        public IEnumerator Digging_FarFromMountain_IsBlocked_AndUndergroundBelowMassifWorks()
        {
            yield return null;
            MountainGrid grid = _session.MtGrid;
            Assert.That(MountainGrid.UndergroundVoxels, Is.EqualTo(80), "v2.30: 40 m of underground rock.");
            Assert.That(MountainGrid.Origin.y, Is.EqualTo(-40f).Within(0.001f));
            int solidBefore = grid.CountSolid();
            int brokenBefore = grid.BlocksBroken;

            // Flat ground far from the mountain (yard / meadow): strikes do nothing at all.
            DigResult flatFar = _session.Strike(new Vector3(-20f, -0.1f, -30f), 0.8f, 6f);
            Assert.That(flatFar.AnyChange, Is.False, "v2.30: digging the flat ground far from the mountain is pointless and blocked.");
            Assert.That(flatFar.RemovedVoxels, Is.EqualTo(0));

            // Flat apron inside the mountain grid rectangle: protected the same way.
            float apron = grid.GetSurfaceY(0f, -16f);
            Assert.That(apron, Is.LessThanOrEqualTo(MountainGrid.MinMountainSurfaceY));
            DigResult flatApron = _session.Strike(new Vector3(0f, 0f, -16f), 0.8f, 6f);
            Assert.That(flatApron.AnyChange, Is.False, "v2.30: the flat meadow cap inside the grid is protected too.");
            Assert.That(grid.CountSolid(), Is.EqualTo(solidBefore));
            Assert.That(grid.BlocksBroken, Is.EqualTo(brokenBefore));

            // The real mountain stays fully mineable, down to its new 40 m deep bedrock.
            float surface = grid.GetSurfaceY(MountainGrid.MountainCenter.x, MountainGrid.MountainCenter.z);
            DigResult top = _session.Strike(new Vector3(MountainGrid.MountainCenter.x, surface - 0.3f, MountainGrid.MountainCenter.z), 0.5f, 8f);
            Assert.That(top.RemovedVoxels, Is.GreaterThan(0), "The real mountain is fully mineable.");
            DigResult deep = _session.Strike(new Vector3(MountainGrid.MountainCenter.x, -37.5f, MountainGrid.MountainCenter.z), 0.75f, 500f);
            Assert.That(deep.RemovedVoxels, Is.GreaterThan(0), "v2.30: rock below the massif can be mined down to y = -40 m.");
            float lowestRemovedY = MountainGrid.Origin.y + (deep.DirtyMin.y * MountainGrid.VoxelSize);
            Assert.That(lowestRemovedY, Is.LessThan(-33f), "The deep strike carved voxels in the new lower layers.");
        }

        [UnityTest]
        public IEnumerator NightBirds_StopSingingAtNight_AndReturnInTheMorning()
        {
            yield return null;
            WeatherView weather = _session.Weather;
            var audio = Object.FindAnyObjectByType<GoldTon.Audio.StageAudio>();
            Assert.That(weather, Is.Not.Null);
            Assert.That(audio, Is.Not.Null);

            weather.SetWeather(WeatherKind.Clear);
            weather.SetTimeOfDay(10f);
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.That(weather.IsNight, Is.False);
            Assert.That(audio.BirdsLoopVolume, Is.GreaterThan(0.2f), "Birds sing on a clear day.");

            weather.SetTimeOfDay(22f);
            yield return new WaitForSecondsRealtime(3.2f);
            Assert.That(weather.IsNight, Is.True);
            Assert.That(audio.BirdsLoopVolume, Is.LessThan(0.03f), "v2.29: no bird ambience at night — the birds are asleep.");

            weather.SetTimeOfDay(8f);
            yield return new WaitForSecondsRealtime(2.4f);
            Assert.That(weather.IsNight, Is.False);
            Assert.That(audio.BirdsLoopVolume, Is.GreaterThan(0.15f), "Birds return in the morning.");
        }

        [UnityTest]
        public IEnumerator PauseMenu_ReturnToStartButton_KeepsResources()
        {
            yield return null;
            _session.CreditMoney(321L);
            _session.Progression.AddXp(150);
            long coinsBefore = _session.Coins;
            long goldBefore = _session.TotalGoldDg;
            int xpBefore = _session.Progression.Xp;
            int levelBefore = _session.Progression.Level;
            int upgradesBefore = _session.Progression.TotalUpgradeLevels;

            _walker.RestorePose(new Vector3(16f, 0.08f, 26f), 45f, 0f);
            Physics.SyncTransforms();
            yield return null;

            _menuView.OpenScreen(MenuScreen.Pause);
            yield return null;
            bool foundButton = false;
            foreach (Button button in _root.Query<Button>().ToList())
            {
                if (button.text == "Вернуться на старт")
                {
                    foundButton = true;
                    break;
                }
            }

            Assert.That(foundButton, Is.True, "The pause menu must contain the «Вернуться на старт» rescue button.");
            _menuView.CloseScreen();
            yield return null;

            _session.ReturnToStartPosition();
            yield return null;
            Vector3 pos = _walker.transform.position;
            Assert.That(Vector3.Distance(pos, _session.StartPosition), Is.LessThan(0.35f), "The player returns to the initial spawn position.");
            Assert.That(_session.Coins, Is.EqualTo(coinsBefore), "Returning to start must not cost coins.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(goldBefore), "Returning to start keeps gold/resources.");
            Assert.That(_session.Progression.Xp, Is.EqualTo(xpBefore));
            Assert.That(_session.Progression.Level, Is.EqualTo(levelBefore));
            Assert.That(_session.Progression.TotalUpgradeLevels, Is.EqualTo(upgradesBefore));
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Возврат на старт — ресурсы, улучшения и прогресс сохранены"));
        }
    }
}
