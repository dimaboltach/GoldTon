using System.Collections;
using GoldTon.Player;
using GoldTon.UI;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using InputMouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// Drives the real Input System actions of PlayerTools: tool keys, pickaxe swings on the mountain,
    /// hand pickups and dynamite charges with fuse and cooldown.
    /// </summary>
    public sealed class MiningInputTests
    {
        private static readonly Vector2 MouseCenter = new Vector2(800f, 450f);

        private GameSession _session;
        private FirstPersonWalker _walker;
        private Camera _camera;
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
            _camera = Object.FindAnyObjectByType<Camera>();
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
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            if (_mouse != null && _mouse.added) InputSystem.RemoveDevice(_mouse);
            InputSystem.Update();
            InputSystem.settings.updateMode = _previousUpdateMode;
            InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorBehavior;
            _walker?.UnlockCursor();
            PlayModeTestUtils.CleanPersistentState();
            yield return null;
        }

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

        /// <summary>Finds a spot on the lower slope (1.2-3.2 m high) and aims the player at it from 2 m away.</summary>
        private bool AimAtLowSlope(out Vector3 target)
        {
            MountainGrid grid = _session.MtGrid;
            for (float x = 4f; x <= 11f; x += 0.5f)
            {
                for (float z = 0f; z <= 6f; z += 0.5f)
                {
                    float surface = grid.GetSurfaceY(x, z);
                    if (surface >= 1.2f && surface <= 3.2f)
                    {
                        Vector3 feet = new Vector3(x, 0.06f, z - 2.0f);
                        if (Physics.CheckSphere(feet + (Vector3.up * 0.9f), 0.4f))
                        {
                            continue;
                        }

                        target = new Vector3(x, surface - 0.35f, z);
                        PlacePlayerLookingAt(feet, target);
                        return true;
                    }
                }
            }

            target = Vector3.zero;
            return false;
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

        private void QueueMouseButton(InputMouseButton button)
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = MouseCenter }.WithButton(button));
            InputSystem.Update();
        }

        private void QueueMouseRelease()
        {
            InputSystem.QueueStateEvent(_mouse, new MouseState { position = MouseCenter });
            InputSystem.Update();
        }

        [UnityTest]
        public IEnumerator Pick_LMBHold_BreaksRock_UnlocksShovel_AndDigitKeysSwitchTools()
        {
            yield return PressKey(Key.Digit2);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick), "Digit 2 selects the pick.");

            yield return PressKey(Key.Digit3);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick), "The locked shovel cannot be selected yet.");

            Assert.That(AimAtLowSlope(out Vector3 target), Is.True, "A low slope spot must exist.");
            yield return null;
            yield return null;
            HudState aim = _session.CurrentHudState;
            Assert.That(aim.HintKind, Is.EqualTo(HudHintKind.Simple));
            Assert.That(aim.HintRows.Count, Is.GreaterThan(0));
            Assert.That(aim.HintRows[0].Segments[0].Key, Is.EqualTo("ЛКМ"));
            Assert.That(aim.HintRows[0].Segments[0].Text, Is.EqualTo("удар"));

            Time.timeScale = 4f;
            QueueMouseButton(InputMouseButton.Left);
            float until = Time.realtimeSinceStartup + 1.2f;
            while (_session.MtGrid.BlocksBroken == 0 && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            QueueMouseRelease();
            Time.timeScale = 1f;
            yield return null;
            yield return null;

            Assert.That(_session.MtGrid.BlocksBroken, Is.GreaterThan(0), "Holding LMB with the pick must break rock.");
            Assert.That(_session.TotalGoldDg, Is.GreaterThan(0L), "Broken rock yields gold.");
            Assert.That(_session.Progression.Xp, Is.GreaterThanOrEqualTo(30), "The first pick use gives +30 XP.");
            Assert.That(_session.Goals.IsCompleted(GoldTon.Goals.GoalSystem.GoalBlocks), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Shovel), Is.True, "The first strike unlocks the shovel.");

            yield return PressKey(Key.Digit3);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Shovel), "Digit 3 now selects the shovel.");
        }

        [UnityTest]
        public IEnumerator Hands_HoldLMB_PicksUpNugget_AndAwardsGoldAndXp()
        {
            NuggetView nugget = _session.Nuggets[0];
            Vector3 nuggetPosition = nugget.transform.position;
            PlacePlayerLookingAt(new Vector3(nuggetPosition.x, 0.06f, nuggetPosition.z - 1.7f), nuggetPosition);
            yield return null;
            yield return null;

            HudState aim = _session.CurrentHudState;
            Assert.That(aim.IsHandCursorVisible, Is.True, "Aiming at a nugget shows the open-hand crosshair.");
            Assert.That(aim.HintRows[0].Segments[0].Text, Is.EqualTo("Подобрать самородок"));

            QueueMouseButton(InputMouseButton.Left);
            float until = Time.realtimeSinceStartup + 1.5f;
            while (nugget.IsCollected == false && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            QueueMouseRelease();
            yield return null;
            Assert.That(nugget.IsCollected, Is.True, "Holding LMB picks the nugget up.");
            Assert.That(_session.TotalGoldDg, Is.EqualTo(nugget.GoldDg));
            Assert.That(_session.Progression.Xp, Is.EqualTo(20 + (int)(nugget.GoldDg / 10L)));
            Assert.That(nugget.gameObject.activeSelf, Is.False);
        }

        [UnityTest]
        public IEnumerator Dynamite_PlacesCharge_Explodes_AndEntersCooldown()
        {
            // Fast-forward the goal chain up to the cave goal: dynamite opens after it.
            MountainGrid grid = _session.MtGrid;
            float s = grid.GetSurfaceY(3.0f, 2.0f);
            _session.Strike(new Vector3(3.0f, s - 0.25f, 2.0f), 0.5f, 4f);
            _session.CreditGold(320L);
            bool found = false;
            int vx = 0, vy = 0, vz = 0;
            for (int y = 0; y < MountainGrid.NY && !found; y++)
            {
                for (int z = 0; z < MountainGrid.NZ && !found; z++)
                {
                    for (int x = 0; x < MountainGrid.NX && !found; x++)
                    {
                        if (grid.GetMaterial(x, y, z) == RockMaterial.GoldVein)
                        {
                            vx = x; vy = y; vz = z; found = true;
                        }
                    }
                }
            }

            Assert.That(found, Is.True);
            _session.Strike(MountainGrid.VoxelCenter(vx, vy, vz), 0.55f, 40f);
            CaveInfo cave = grid.Caves[0];
            _session.Strike(cave.Center + (Vector3.up * (cave.Radius + 0.25f)), 0.5f, 30f);
            yield return null;
            Assert.That(_session.IsToolUnlocked(ToolId.Dynamite), Is.True, "Dynamite unlocks after the first cave.");

            _session.SelectTool(ToolId.Dynamite);
            Assert.That(AimAtLowSlope(out Vector3 target), Is.True);
            yield return null;
            yield return null;
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Is.EqualTo("заложить заряд динамита"));

            int blocksBefore = grid.BlocksBroken;
            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            QueueMouseRelease();
            yield return null;
            Assert.That(_session.PlayerTools.IsChargePending, Is.True, "LMB places a dynamite charge with a burning fuse.");

            Time.timeScale = 4f;
            float until = Time.realtimeSinceStartup + 2.5f;
            while (_session.PlayerTools.IsChargePending && Time.realtimeSinceStartup < until)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            yield return null;
            yield return null;
            Assert.That(_session.PlayerTools.IsChargePending, Is.False);
            Assert.That(grid.BlocksBroken, Is.GreaterThan(blocksBefore + 8), "The explosion carves a large sphere out of the mountain.");
            Assert.That(_session.PlayerTools.DynamiteCooldownRemaining, Is.GreaterThan(0f), "Explosion starts the dynamite cooldown.");
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.StartWith("Динамит перезаряжается"));

            // During the cooldown another click does not place a second charge.
            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            QueueMouseRelease();
            yield return null;
            Assert.That(_session.PlayerTools.IsChargePending, Is.False, "Dynamite cannot be placed during cooldown.");
        }
    }
}
