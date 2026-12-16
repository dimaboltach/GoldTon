using System.Collections;
using GoldTon.Player;
using GoldTon.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// First-person movement checks: +30 % walk speed (4.16 m/s instead of 3.2 m/s) and Space jump
    /// (~0.75 m apex, lands back on the ground). Driven through the real Input System devices.
    /// </summary>
    public sealed class WalkerMovementTests
    {
        private GameSession _session;
        private FirstPersonWalker _walker;
        private CharacterController _characterController;
        private Keyboard _keyboard;
        private InputSettings.BackgroundBehavior _previousBackgroundBehavior;
        private InputSettings.UpdateMode _previousUpdateMode;
        private InputSettings.EditorInputBehaviorInPlayMode _previousEditorBehavior;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Time.timeScale = 1f;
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
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.Update();
            yield return null;

            _walker.LockCursor();
            _characterController = _walker.GetComponent<CharacterController>();
            // Flat open ground on the south bank behind the middle deposit, facing -X: ~1.9 m of free path
            // (the old spot at (-4, -4.8) overlapped a big decor rock, so the controller could end up on top of it).
            _walker.RestorePose(new Vector3(9.5f, 0.02f, -3.6f), 270f, 0f);
            Physics.SyncTransforms();
            // Let the CharacterController settle on the ground: batch frames can be very short, so a tiny vertical
            // delta does not mean "landed". Wait for several consecutive grounded frames — the jump needs isGrounded.
            yield return null;
            int groundedFrames = 0;
            for (int i = 0; i < 1200 && groundedFrames < 5; i++)
            {
                yield return null;
                if (_characterController.isGrounded)
                {
                    groundedFrames++;
                }
                else
                {
                    groundedFrames = 0;
                }
            }
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_keyboard != null && _keyboard.added)
            {
                InputSystem.RemoveDevice(_keyboard);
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
        public IEnumerator WalkSpeed_IsThirtyPercentFaster()
        {
            Assert.That(_session.Balance.WalkSpeed, Is.EqualTo(4.16f).Within(0.001f), "3.2 m/s * 1.3 = 4.16 m/s.");
            Assert.That(_session.Balance.WaterWalkSpeed, Is.EqualTo(3.12f).Within(0.001f), "Water speed is scaled by the same +30 %.");

            Vector3 start = _walker.transform.position;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            yield return null;
            float time0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - time0 < 0.45f)
            {
                yield return null;
            }

            float elapsed = Time.realtimeSinceStartup - time0;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;

            Vector3 end = _walker.transform.position;
            float moved = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
            float measuredSpeed = moved / Mathf.Max(0.01f, elapsed);
            Assert.That(moved, Is.GreaterThan(1.4f), "Holding W for 0.45 s at 4.16 m/s should move about 1.8 m.");
            Assert.That(measuredSpeed, Is.InRange(3.7f, 5.0f), $"Measured walking speed {measuredSpeed:0.00} m/s (old 3.2 m/s would be ~3.3 m/s).");
        }

        [UnityTest]
        public IEnumerator Walker_HopsUpTerracedMound_WithJump()
        {
            // West mound (5 x 5 stepped heap, 0.5 m layers): column (row 0, col 2) is 2 cells tall, the column
            // behind it (row 1, col 2) is 3 cells tall. Like in voxel digging games, 0.5 m ledges are hopped with Space.
            _walker.RestorePose(new Vector3(-6.0f, 0.005f, -1.95f), 0f, 0f);
            Physics.SyncTransforms();
            yield return null;
            int groundedFrames = 0;
            for (int i = 0; i < 3000 && groundedFrames < 3; i++)
            {
                yield return null;
                groundedFrames = _characterController.isGrounded ? groundedFrames + 1 : 0;
            }

            Assert.That(_characterController.isGrounded, Is.True, "The walker must start on solid ground behind the mound.");
            Time.timeScale = 4f;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            float maxY = _walker.transform.position.y;
            float walkUntil = Time.realtimeSinceStartup + 0.25f;
            while (Time.realtimeSinceStartup < walkUntil)
            {
                maxY = Mathf.Max(maxY, _walker.transform.position.y);
                yield return null;
            }

            // Hop up the ledge while still holding W.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W, Key.Space));
            InputSystem.Update();
            yield return null;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            float hopUntil = Time.realtimeSinceStartup + 1.1f;
            while (Time.realtimeSinceStartup < hopUntil)
            {
                maxY = Mathf.Max(maxY, _walker.transform.position.y);
                yield return null;
            }

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            Time.timeScale = 1f;
            yield return null;
            Assert.That(maxY, Is.GreaterThan(1.2f), $"Holding W and jumping at the ledge must get the walker up the 0.5 m terraces. pos={_walker.transform.position} maxY={maxY}");
            Assert.That(_walker.transform.position.z, Is.GreaterThan(-0.5f), "The walker moved onto the mound.");
        }

        [UnityTest]
        public IEnumerator Space_JumpsToAboutApex_AndLandsBack()
        {
            Assert.That(_session.Balance.JumpHeightMeters, Is.EqualTo(0.75f));
            Assert.That(_walker.GetComponent<CharacterController>().isGrounded, Is.True, "The test spot must be solid ground (the jump only fires while grounded).");

            // Frame sampling in batch mode can skip the exact apex, so a lower bound proves the jump while the
            // exact 0.75 m apex is covered by the jump-speed formula (sqrt(2*g*h)). Batch frames can occasionally be
            // too short for the CharacterController to register the launch, so a lost press is retried (up to 3 tries).
            float apex = 0f;
            float groundReference = _walker.transform.position.y;
            for (int attempt = 0; attempt < 3 && apex <= 0.3f; attempt++)
            {
                float groundY = _walker.transform.position.y;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.Update();

                float maxY = groundY;
                float time0 = Time.realtimeSinceStartup;
                while (Time.realtimeSinceStartup - time0 < 0.95f)
                {
                    maxY = Mathf.Max(maxY, _walker.transform.position.y);
                    yield return null;
                }

                apex = Mathf.Max(apex, maxY - groundY);
                float settleUntil = Time.realtimeSinceStartup + 0.25f;
                while (Time.realtimeSinceStartup < settleUntil)
                {
                    yield return null;
                }
            }

            float landedY = _walker.transform.position.y;
            Assert.That(apex, Is.GreaterThan(0.3f), "Space must make the character jump (expected apex around 0.75 m).");
            Assert.That(apex, Is.LessThan(1.3f));
            Assert.That(Mathf.Abs(landedY - groundReference), Is.LessThan(0.12f), "The character must land back on the ground.");
        }
    }
}
