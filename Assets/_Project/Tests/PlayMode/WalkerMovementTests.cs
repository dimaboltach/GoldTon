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
    /// <summary>First-person movement: +30 % walk speed (4.16 m/s) and Space jump (~0.75 m apex, lands back).</summary>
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
            _characterController = _walker.GetComponent<CharacterController>();
            _keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.Update();
            yield return null;
            MenuView menuView = Object.FindAnyObjectByType<MenuView>();
            if (menuView != null && menuView.CurrentScreen == MenuScreen.Intro)
            {
                menuView.CloseScreen();
                yield return null;
            }

            _walker.LockCursor();
            // Flat open meadow south of the big mountain, facing east (+X): free path with no colliders around.
            _walker.RestorePose(new Vector3(0.5f, 0.02f, -21.5f), 90f, 0f);
            Physics.SyncTransforms();
            yield return null;
            yield return WaitForGrounded(3f);
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_keyboard != null && _keyboard.added) InputSystem.RemoveDevice(_keyboard);
            InputSystem.Update();
            InputSystem.settings.updateMode = _previousUpdateMode;
            InputSystem.settings.backgroundBehavior = _previousBackgroundBehavior;
            InputSystem.settings.editorInputBehaviorInPlayMode = _previousEditorBehavior;
            _walker?.UnlockCursor();
            PlayModeTestUtils.CleanPersistentState();
            yield return null;
        }

        /// <summary>Waits until the CharacterController reports grounded (or the real-time deadline passes).</summary>
        private IEnumerator WaitForGrounded(float realtimeSeconds)
        {
            float deadline = Time.realtimeSinceStartup + realtimeSeconds;
            int groundedFrames = 0;
            while (groundedFrames < 3 && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
                groundedFrames = _characterController.isGrounded ? groundedFrames + 1 : 0;
            }
        }

        [UnityTest]
        public IEnumerator WalkSpeed_IsThirtyPercentFaster()
        {
            Assert.That(_session.Balance.WalkSpeed, Is.EqualTo(4.16f).Within(0.001f));
            Assert.That(_session.Balance.JumpHeightMeters, Is.EqualTo(0.75f));
            Assert.That(_characterController.isGrounded, Is.True, "The test spot must be solid ground.");

            Vector3 start = _walker.transform.position;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W));
            InputSystem.Update();
            yield return null;
            // Measure in game time (Time.time) so a slow editor frame does not distort the speed.
            float gameStart = Time.time;
            float realDeadline = Time.realtimeSinceStartup + 4f;
            while (Time.time - gameStart < 0.45f && Time.realtimeSinceStartup < realDeadline)
            {
                yield return null;
            }

            float elapsed = Mathf.Max(0.01f, Time.time - gameStart);
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;

            Vector3 end = _walker.transform.position;
            float moved = Vector2.Distance(new Vector2(start.x, start.z), new Vector2(end.x, end.z));
            float measuredSpeed = moved / elapsed;
            Assert.That(elapsed, Is.GreaterThan(0.3f), "The walk sample must cover a meaningful stretch of game time.");
            Assert.That(moved, Is.GreaterThan(1.2f), "Holding W for 0.45 game seconds at 4.16 m/s should move about 1.8 m.");
            Assert.That(measuredSpeed, Is.InRange(3.4f, 5.0f), $"Measured walking speed {measuredSpeed:0.00} m/s.");
        }

        [UnityTest]
        public IEnumerator Jump_KeepsAirMomentum_WhenMoveKeyIsReleasedMidFlight()
        {
            yield return WaitForGrounded(3f);
            Assert.That(_characterController.isGrounded, Is.True, "Start on solid ground.");
            Vector3 start = _walker.transform.position;

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.W, Key.Space));
            InputSystem.Update();
            yield return null;
            // Release everything after a couple of frames in the air.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return null;
            float releaseX = _walker.transform.position.x;
            float releaseZ = _walker.transform.position.z;
            float gameStart = Time.time;
            float realDeadline = Time.realtimeSinceStartup + 4f;
            while (Time.time - gameStart < 0.30f && Time.realtimeSinceStartup < realDeadline)
            {
                yield return null;
            }

            Vector3 now = _walker.transform.position;
            float drift = Vector2.Distance(new Vector2(releaseX, releaseZ), new Vector2(now.x, now.z));
            Assert.That(now.y, Is.GreaterThan(0.25f), "Should still be in the air.");
            Assert.That(drift, Is.GreaterThan(0.35f), $"Releasing W in mid-air must keep horizontal momentum (drifted {drift:0.00} m in 0.3 s).");
            Assert.That(Vector2.Distance(new Vector2(start.x, start.z), new Vector2(now.x, now.z)), Is.GreaterThan(0.4f));

            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            yield return WaitForGrounded(4f);
            // On landing the retained momentum stops as usual.
            yield return null;
            Vector3 landed = _walker.transform.position;
            yield return null;
            Vector3 after = _walker.transform.position;
            Assert.That(Vector2.Distance(new Vector2(landed.x, landed.z), new Vector2(after.x, after.z)), Is.LessThan(0.05f), "No sliding after landing without input.");
        }

        [UnityTest]
        public IEnumerator Crouch_OnCtrl_LowersCameraAndSpeed_ThenStandsUp()
        {
            yield return WaitForGrounded(3f);
            Camera camera = _session.PlayerCamera;
            float standEye = _walker.CurrentEyeHeight;
            float standHeight = _walker.CurrentHeight;
            Assert.That(_walker.IsCrouching, Is.False);

            // On Windows the left Ctrl key is reported as Key.LeftCtrl under the Input System.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.LeftCtrl));
            InputSystem.Update();
            float gameStart = Time.time;
            float realDeadline = Time.realtimeSinceStartup + 4f;
            while (Time.time - gameStart < 0.5f && Time.realtimeSinceStartup < realDeadline)
            {
                yield return null;
            }

            Assert.That(_walker.IsCrouching, Is.True, "Holding Ctrl must crouch.");
            Assert.That(_walker.CurrentEyeHeight, Is.LessThan(standEye - 0.45f), "The target eye height drops when crouching.");
            Assert.That(_walker.CameraLocalHeight, Is.LessThan(standEye - 0.45f), "The actual camera transform drops when crouching (the player really crouches).");
            Assert.That(Mathf.Abs(camera.transform.localPosition.y - _walker.CameraLocalHeight), Is.LessThan(0.001f), "The camera object follows the crouch height every frame.");
            Assert.That(_walker.CurrentHeight, Is.LessThan(standHeight - 0.5f), "The capsule shrinks when crouching.");
            FirstPersonBody shadowBody = Object.FindAnyObjectByType<FirstPersonBody>();
            Assert.That(shadowBody, Is.Not.Null);
            Assert.That(shadowBody.BodyRoot.localScale.y, Is.LessThan(0.82f), "The shadow body crouches together with the camera and hands (its shadow lowers too).");

            // Walking while crouched is slower.
            Vector3 crouchStart = _walker.transform.position;
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.LeftCtrl, Key.W));
            InputSystem.Update();
            gameStart = Time.time;
            while (Time.time - gameStart < 0.45f && Time.realtimeSinceStartup < realDeadline)
            {
                yield return null;
            }

            float elapsed = Mathf.Max(0.01f, Time.time - gameStart);
            Vector3 crouchEnd = _walker.transform.position;
            float crouchSpeed = Vector2.Distance(new Vector2(crouchStart.x, crouchStart.z), new Vector2(crouchEnd.x, crouchEnd.z)) / elapsed;
            Assert.That(crouchSpeed, Is.LessThan(2.8f), $"Crouched walking should be slower than 4,16 m/s (measured {crouchSpeed:0.00}).");

            // Release Ctrl: stand back up.
            InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
            InputSystem.Update();
            gameStart = Time.time;
            while (Time.time - gameStart < 0.5f && Time.realtimeSinceStartup < realDeadline)
            {
                yield return null;
            }

            Assert.That(_walker.IsCrouching, Is.False, "Releasing Ctrl stands the player up.");
            Assert.That(_walker.CurrentEyeHeight, Is.GreaterThan(standEye - 0.05f), "Target eye height returns to full height.");
            Assert.That(_walker.CameraLocalHeight, Is.GreaterThan(standEye - 0.05f), "The camera itself returns to full height.");
            Assert.That(_walker.CurrentHeight, Is.GreaterThan(standHeight - 0.05f));
            Assert.That(shadowBody.BodyRoot.localScale.y, Is.GreaterThan(0.96f), "The shadow body stands back up.");
        }

        [UnityTest]
        public IEnumerator Space_JumpsToAboutApex_AndLandsBack()
        {
            float apex = 0f;
            float groundReference = _walker.transform.position.y;
            for (int attempt = 0; attempt < 3 && apex <= 0.3f; attempt++)
            {
                yield return WaitForGrounded(3f);
                float groundY = _walker.transform.position.y;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState(Key.Space));
                InputSystem.Update();
                yield return null;
                InputSystem.QueueStateEvent(_keyboard, new KeyboardState());
                InputSystem.Update();

                float maxY = groundY;
                float gameStart = Time.time;
                float realDeadline = Time.realtimeSinceStartup + 4f;
                while (Time.time - gameStart < 0.95f && Time.realtimeSinceStartup < realDeadline)
                {
                    maxY = Mathf.Max(maxY, _walker.transform.position.y);
                    yield return null;
                }

                apex = Mathf.Max(apex, maxY - groundY);
                yield return WaitForGrounded(3f);
                float settleDeadline = Time.realtimeSinceStartup + 0.2f;
                while (Time.realtimeSinceStartup < settleDeadline)
                {
                    yield return null;
                }
            }

            float landedY = _walker.transform.position.y;
            Assert.That(apex, Is.GreaterThan(0.3f), "Space must make the character jump (expected apex around 0.75 m).");
            Assert.That(apex, Is.LessThan(1.3f));
            Assert.That(_characterController.isGrounded, Is.True, "The character must land back on the ground.");
            Assert.That(Mathf.Abs(landedY - groundReference), Is.LessThan(0.15f), "The character must land back on the ground.");
        }
    }
}
