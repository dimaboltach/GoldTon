using System.Collections;
using System.Collections.Generic;
using GoldTon.Goals;
using GoldTon.Player;
using GoldTon.UI;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>Integration checks of «Сердце горы»: scene, mountain digging, pickups, goals, final screen, save/load.</summary>
    public sealed class MountainPlayTests
    {
        private GameSession _session;
        private VisualElement _root;
        private MenuView _menuView;
        private FirstPersonWalker _walker;
        private Keyboard _keyboard;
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
            InputSystem.Update();
            yield return null;
            _walker.LockCursor();
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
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
                MeshRenderer renderer = section.GetComponent<MeshRenderer>();
                Assert.That(renderer.sharedMaterials.Length, Is.EqualTo(9), "Nine rock materials (strata, ore vein, crystal, heart).");
            }

            Assert.That(builtSections, Is.EqualTo(mountain.NonEmptySectionCount));
            Assert.That(_session.Nuggets.Length, Is.EqualTo(8));
            Assert.That(_session.Artifacts.Length, Is.EqualTo(8));
            Assert.That(_session.IsToolUnlocked(ToolId.Hands), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Pick), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Shovel), Is.False);
            Assert.That(_session.IsToolUnlocked(ToolId.Jackhammer), Is.False);
            Assert.That(_session.IsToolUnlocked(ToolId.Dynamite), Is.False);
            Assert.That(_session.IsToolUnlocked(ToolId.Drill), Is.False);
            Assert.That(_session.IsToolUnlocked(ToolId.Cutter), Is.False);

            // HUD: goal 1/10, "ДОБЫТО" gold + depth bar, 7 slots with the pick unlocked and the shovel locked.
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Is.EqualTo("ЦЕЛЬ 1/10 · ПЕРВЫЙ УДАР"));
            Assert.That(_root.Q<Label>("total-eyebrow").text, Is.EqualTo("ДОБЫТО"));
            Assert.That(_root.Q<Label>("total-goal").text, Is.EqualTo("г · глубина 0,0 м"));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo("0,0"));
            Assert.That(_root.Q("slots").childCount, Is.EqualTo(7));
            Assert.That(_root.Q("slot-item-1").ClassListContains("selected"), Is.True);
            Assert.That(_root.Q("slot-item-2").ClassListContains("locked"), Is.False, "The pick is available from the start.");
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.True);
            Assert.That(_root.Q<Label>("level-text").text, Is.EqualTo("Ур. 1 · 0 / 50 XP"));
            Assert.That(_root.Q<Label>("context-hint").text, Does.StartWith("Возьмите кирку"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Снаряжение"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Навыки"));
            Assert.That(LabelTexts(_root.Q("key-hints")), Does.Contain("Прыжок"));
        }

        [UnityTest]
        public IEnumerator FirstStrike_BreaksRock_CompletesGoal_UnlocksShovel_AndUpdatesHud()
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
            Assert.That(_session.IsToolUnlocked(ToolId.Shovel), Is.True, "Goal 1 unlocks the shovel.");
            Assert.That(_session.TotalGoldDg, Is.GreaterThan(0L));
            Assert.That(_session.Coins, Is.EqualTo(_session.TotalGoldDg));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo(HudFormatting.FormatGrams(_session.TotalGoldDg)));
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.False);
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Открыто: Лопата (3)"));
            Assert.That(_root.Q<Label>("goal-eyebrow").text, Does.StartWith("ЦЕЛЬ "));

            _session.SelectTool(ToolId.Shovel);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Shovel));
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

            ArtifactView artifact = _session.Artifacts[2];
            Assert.That(_session.TryCollectArtifact(artifact), Is.True);
            Assert.That(_session.TryCollectArtifact(artifact), Is.False);
            Assert.That(_session.CountArtifactsFound(), Is.EqualTo(1));
            Assert.That(artifact.gameObject.activeSelf, Is.False);
            yield return null;
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Находка 1 из 8 · старательский жетон +50 XP"));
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

            // A cave strike opens the first cave and counts toward the cave goal chain.
            CaveInfo cave = grid.Caves[0];
            _session.CreditGold(300L);
            DigResult caveResult = _session.Strike(cave.Center + (Vector3.up * (cave.Radius + 0.25f)), 0.5f, 30f);
            yield return null;
            Assert.That((grid.OpenedCaveMask & (1 << cave.Index)) != 0, Is.True, "Breaking the cave wall opens the cave.");
            Assert.That(caveResult.NewlyOpenedCaveMask, Is.Not.EqualTo(0));
            Assert.That(LabelTexts(_root.Q("toasts")), Does.Contain("Открыта пещера: «Верхняя пещера»"));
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

            // Goal 2: 30 g of gold.
            _session.CreditGold(320L);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalFirstGold), Is.True, "Goal 2 (first gold).");
            Assert.That(_session.IsToolUnlocked(ToolId.Jackhammer), Is.True, "Goal 2 unlocks the jackhammer.");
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
            Assert.That(_session.IsToolUnlocked(ToolId.Dynamite), Is.True, "Goal 4 unlocks dynamite.");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(4));

            // Goal 5: collect a finding.
            Assert.That(_session.TryCollectArtifact(_session.Artifacts[0]), Is.True);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalArtifact), Is.True, "Goal 5 (first finding).");
            Assert.That(_session.IsToolUnlocked(ToolId.Drill), Is.True, "Goal 5 unlocks the drill.");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(5));

            // Goal 6: dig 5 m deep.
            float deepSurface = grid.GetSurfaceY(-2.0f, 5.0f);
            _session.Strike(new Vector3(-2.0f, 1.3f, 5.0f), 0.7f, 40f);
            yield return null;
            Assert.That(grid.DeepestDepthMeters, Is.GreaterThan(5f), $"Deepest depth {grid.DeepestDepthMeters:0.0} m");
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalDepth), Is.True, "Goal 6 (depth 5 m).");
            Assert.That(_session.IsToolUnlocked(ToolId.Cutter), Is.True, "Goal 6 unlocks the cutter.");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(6));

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

            // Goal 9: 3 findings.
            Assert.That(_session.TryCollectArtifact(_session.Artifacts[1]), Is.True);
            Assert.That(_session.TryCollectArtifact(_session.Artifacts[3]), Is.True);
            yield return null;
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalCollector), Is.True, "Goal 9 (3 findings).");
            Assert.That(_session.Goals.ActiveIndex, Is.EqualTo(9));

            // Goal 10: break the Heart of the mountain.
            DigResult heart = _session.Strike(MountainGrid.HeartCenter, 0.7f, 60f);
            yield return null;
            Assert.That(heart.HeartBroken, Is.True, "Striking the core must break the Heart.");
            Assert.That(_session.Goals.AllDone, Is.True, "The Heart goal completes the chain.");
            Assert.That(_session.Goals.CompletedCount, Is.EqualTo(10));
            Assert.That(_root.Q<Label>("goal-text").text, Is.EqualTo("Сердце горы вскрыто"));
            Assert.That(_session.Progression.EarnedPoints, Is.GreaterThanOrEqualTo(4 + 4), "Level points plus four milestone bonus points.");

            yield return new WaitForSecondsRealtime(1.0f);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.Final), "The final screen opens by itself after the Heart goal.");
            Assert.That(Time.timeScale, Is.EqualTo(0f));
            Assert.That(_root.Q<Label>(className: "final-title").text, Is.EqualTo("Сердце горы!"));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("Находок найдено"));
            Assert.That(LabelTexts(_root.Q("overlay-root")), Does.Contain("3 из 8"));

            yield return PressKey(Key.Enter);
            Assert.That(_menuView.CurrentScreen, Is.EqualTo(MenuScreen.None));
            Assert.That(Time.timeScale, Is.EqualTo(1f));
            Assert.That(_session.IsMenuOpen, Is.False);
            Assert.That(_walker.IsCursorLocked, Is.True);
            Assert.That(_root.Q<Label>("context-hint").text, Does.StartWith("Сердце горы вскрыто"));
        }

        private static bool TryFindVoxel(MountainGrid grid, RockMaterial material, out int fx, out int fy, out int fz)
        {
            for (int y = 0; y < MountainGrid.NY; y++)
            {
                for (int z = 0; z < MountainGrid.NZ; z++)
                {
                    for (int x = 0; x < MountainGrid.NX; x++)
                    {
                        if (grid.GetMaterial(x, y, z) == material)
                        {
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
        public IEnumerator SaveLoad_PersistsMountainEditsPickupsAndProgress()
        {
            MountainGrid grid = _session.MtGrid;
            float surface = grid.GetSurfaceY(2.0f, 2.5f);
            DigResult dug = _session.Strike(new Vector3(2.0f, surface - 0.3f, 2.5f), 0.5f, 6f);
            _session.TryCollectNugget(_session.Nuggets[1]);
            _session.TryCollectArtifact(_session.Artifacts[4]);
            yield return null;

            long totalGold = _session.TotalGoldDg;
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
            _root = Object.FindAnyObjectByType<UIDocument>().rootVisualElement;
            grid = _session.MtGrid;

            Assert.That(_session.TotalGoldDg, Is.EqualTo(totalGold));
            Assert.That(_session.Progression.Xp, Is.EqualTo(xp));
            Assert.That(_session.Progression.Level, Is.EqualTo(level));
            Assert.That(grid.BlocksBroken, Is.EqualTo(blocks), "Broken voxels and the hole in the mountain are restored.");
            Assert.That(grid.DeepestDepthMeters, Is.EqualTo(depth).Within(0.001f));
            Assert.That(grid.CountSolid(), Is.LessThan(new MountainGrid().CountSolid()), "The dug crater must stay in the saved mountain.");
            Assert.That(_session.Nuggets[1].IsCollected, Is.True, "A collected nugget stays collected.");
            Assert.That(_session.Artifacts[4].IsCollected, Is.True, "A collected finding stays collected.");
            Assert.That(_session.Goals.IsCompleted(GoalSystem.GoalBlocks), Is.True);
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo(HudFormatting.FormatGrams(totalGold)));
            Assert.That(_root.Q<Label>("total-goal").text, Does.StartWith("г · глубина "));
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.False, "Unlocked tools stay unlocked after load.");
        }
    }
}
