using System.Collections;
using GoldTon.Player;
using GoldTon.Progression;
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
        private static int _aimAngleOffset;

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
            _camera = _session.PlayerCamera;
            _keyboard = InputSystem.AddDevice<Keyboard>();
            _mouse = InputSystem.AddDevice<Mouse>();
            InputSystem.Update();
            yield return null;
            MenuView menuView = Object.FindAnyObjectByType<MenuView>();
            yield return PlayModeTestUtils.EnterGameplay(menuView, _session);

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
            // v2.28: snap the CharacterController safely first, then compute the exact look angles from the actual
            // camera position (raw transform assignment got pushed up by the cave floor and made the ray miss).
            _walker.RestorePose(feetPosition, 0f, 0f);
            Physics.SyncTransforms();
            Vector3 cameraPosition = feetPosition + new Vector3(0f, _session.Balance.EyeHeight, 0f);
            Vector3 direction = (target - cameraPosition).normalized;
            float yaw = Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg;
            float pitchDownDegrees = -Mathf.Asin(Mathf.Clamp(direction.y, -1f, 1f)) * Mathf.Rad2Deg;
            _walker.RestorePose(feetPosition, yaw, pitchDownDegrees);
            Physics.SyncTransforms();
        }

        /// <summary>Finds a spot on the lower slope (1.2-3.2 m high) around the big mountain and aims the player at it from 2 m outside.</summary>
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
                    if (surface < 1.2f || surface > 3.0f)
                    {
                        continue;
                    }

                    // Stand 2 m further from the centre on FLAT open ground (outside the rock foot) and verify that
                    // the slope is actually visible/hittable from the player's camera within interaction range.
                    Vector3 feet = new Vector3(center.x + (cos * (radius + 2.2f)), 0.06f, center.z + (sin * (radius + 2.2f)));
                    if (grid.GetSurfaceY(feet.x, feet.z) > 0.2f)
                    {
                        continue;
                    }

                    if (Physics.CheckSphere(feet + (Vector3.up * 0.9f), 0.45f))
                    {
                        continue;
                    }

                    target = new Vector3(x, surface - 0.35f, z);
                    Vector3 cam = feet + (Vector3.up * _session.Balance.EyeHeight);
                    Vector3 dir = (target - cam).normalized;
                    if (!Physics.Raycast(cam, dir, out RaycastHit slopeHit, _session.Balance.InteractionRangeMeters - 0.05f)
                        || slopeHit.collider.GetComponentInParent<MountainView>() != _session.Mountain)
                    {
                        continue;
                    }

                    PlacePlayerLookingAt(feet, target);
                    return true;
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
        public IEnumerator Pick_LMBHold_BreaksRock_UnlocksJackhammer_AndDigitKeysSwitchTools()
        {
            yield return PressKey(Key.Digit2);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick), "Digit 2 selects the pick.");

            yield return PressKey(Key.Digit3);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick), "The locked jackhammer cannot be selected yet.");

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
            long looseGold = _session.TotalGoldDg;
            Assert.That(looseGold, Is.LessThanOrEqualTo(10L), "Ore stays in the backpack until it is crushed; only a rare loose nugget (3–10 dg) can be credited.");
            Assert.That(_session.BackpackCount, Is.GreaterThan(0), "Broken rock fills the backpack with ore.");
            Assert.That(_session.BackpackGoldDg, Is.GreaterThan(0L), "The ore carries gold value.");
            Assert.That(_session.Progression.Xp, Is.GreaterThanOrEqualTo(30), "The first pick use gives +30 XP.");
            Assert.That(_session.Goals.IsCompleted(GoldTon.Goals.GoalSystem.GoalBlocks), Is.True);
            Assert.That(_session.IsToolUnlocked(ToolId.Jackhammer), Is.False, "The jackhammer is bought in the upgrade menu.");
            Assert.That(_session.IsToolUnlocked(ToolId.Dynamite), Is.True, "Dynamite is always selectable; its charges are bought per piece.");

            yield return PressKey(Key.Digit3);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick), "The locked jackhammer cannot be selected yet.");

            // Buy the jackhammer power card (360 coins in v2.31 — separate power / radius / speed cards), then Digit 3 selects it.
            _session.CreditMoney(360L);
            Assert.That(_session.Progression.TryBuyUpgrade(ToolCatalog.UpgradeCardIndex(ToolId.Jackhammer)), Is.True);
            yield return null;
            Assert.That(_session.IsToolUnlocked(ToolId.Jackhammer), Is.True, "Buying the card unlocks the jackhammer.");
            yield return PressKey(Key.Digit3);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Jackhammer), "Digit 3 now selects the jackhammer.");
        }

        [UnityTest]
        public IEnumerator Hands_HoldLMB_PicksUpNugget_AndAwardsGoldAndXp()
        {
            NuggetView nugget = _session.Nuggets[0];
            Vector3 nuggetPosition = nugget.transform.position;
            Assert.That(nuggetPosition.y, Is.GreaterThan(0.8f), "Nuggets now hide inside the caves, not on the meadow.");
            // Nugget 0 lies on the floor of the Heart chamber: stand on the same floor and look down at it.
            PlacePlayerLookingAt(new Vector3(nuggetPosition.x - 1.5f, MountainGrid.ChamberFloorY + 0.06f, nuggetPosition.z), nuggetPosition);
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
        public IEnumerator ToolAimedAtPickup_ShowsTakeHandsHint_AndHighlightsThePickup()
        {
            yield return PressKey(Key.Digit2);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick), "Digit 2 selects the pick.");

            NuggetView nugget = _session.Nuggets[0];
            Vector3 nuggetPosition = nugget.transform.position;
            PlacePlayerLookingAt(new Vector3(nuggetPosition.x - 1.5f, MountainGrid.ChamberFloorY + 0.06f, nuggetPosition.z), nuggetPosition);
            yield return null;
            yield return null;

            HudState aim = _session.CurrentHudState;
            Assert.That(aim.HintRows.Count, Is.GreaterThan(0), "Aiming at a pickup with a tool shows a hint instead of silence.");
            Assert.That(aim.HintRows[0].Segments[0].Key, Is.EqualTo("1"), "The hint points at the hands slot (key 1).");
            Assert.That(aim.HintRows[0].Segments[0].Text, Does.Contain("взять руки"), "The player is told to use bare hands to pick the item up.");
            Assert.That(nugget.IsHighlighted, Is.True, "The aimed pickup itself is highlighted even while a tool is selected.");

            yield return PressKey(Key.Digit1);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Hands));
            yield return null;
            yield return null;
            aim = _session.CurrentHudState;
            Assert.That(aim.IsHandCursorVisible, Is.True);
            Assert.That(aim.HintRows[0].Segments[0].Text, Is.EqualTo("Подобрать самородок"));
            Assert.That(nugget.IsHighlighted, Is.True, "The pickup stays highlighted when switching to bare hands.");
        }

        [UnityTest]
        public IEnumerator Dynamite_ChargeMustBeBought_PlacedOnSurface_Explodes_AndEntersCooldown()
        {
            MountainGrid grid = _session.MtGrid;
            Assert.That(_session.IsToolUnlocked(ToolId.Dynamite), Is.True, "Dynamite slot is always available; charges are consumables bought in the shop.");
            Assert.That(_session.DynamiteCharges, Is.EqualTo(0));
            _session.SelectTool(ToolId.Dynamite);
            Assert.That(AimAtLowSlope(out Vector3 target), Is.True);
            yield return null;
            yield return null;
            Assert.That(_session.CurrentHudState.IsWarning, Is.True, "Without a charge the dynamite hint tells the player to buy one.");
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.Contain("купите заряд"));

            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            QueueMouseRelease();
            yield return null;
            Assert.That(_session.PlayerTools.IsChargePending, Is.False, "No charge can be placed while the stock is zero.");

            // v2.31: buy one charge for 300 coins (10x the old 30) in the merchant shop.
            long coinsBefore = _session.Coins;
            _session.CreditMoney(300L);
            Assert.That(_session.TryBuyDynamiteChargeNet(), Is.True, "One charge costs 300 coins.");
            Assert.That(_session.DynamiteCharges, Is.EqualTo(1));
            Assert.That(_session.DynamiteBought, Is.EqualTo(1));
            Assert.That(_session.Coins, Is.EqualTo(coinsBefore), "The 300 coins are spent on the charge.");
            Assert.That(_session.DynamitePriceCoins, Is.EqualTo(450), "After the first purchase the next dynamite charge costs 450 coins (dynamic price, x10).");
            yield return null;
            yield return null;
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.Contain("заложить заряд динамита"));

            int blocksBefore = grid.BlocksBroken;
            QueueMouseButton(InputMouseButton.Left);
            yield return null;
            Assert.That(_session.PlayerTools.IsChargePending, Is.True, "LMB places a dynamite charge with a burning fuse.");
            Assert.That(_session.DynamiteCharges, Is.EqualTo(0), "Placing consumes one charge.");
            QueueMouseRelease();
            yield return null;

            // The placed bundle lies flat on the surface instead of standing upright.
            Quaternion flatRotation = GameSession.ComputeDynamiteRotation(Vector3.up, Vector3.zero);
            Assert.That(Vector3.Dot(flatRotation * Vector3.up, Vector3.up), Is.EqualTo(0f).Within(0.02f), "On the floor the dynamite bundle lies along the surface tangent.");
            Assert.That(Vector3.Dot(flatRotation * Vector3.forward, Vector3.up), Is.EqualTo(1f).Within(0.02f), "The bundle's thickness faces the surface normal.");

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

            // v2.31 dynamic price: the next charge now costs 450 coins (300 + 150 per previous purchase); buying it
            // raises the following price to 600.
            _session.CreditMoney(450L);
            Assert.That(_session.DynamitePriceCoins, Is.EqualTo(450));
            Assert.That(_session.TryBuyDynamiteChargeNet(), Is.True, "The second charge costs 450 coins.");
            Assert.That(_session.Coins, Is.EqualTo(0L), "Exactly 450 coins were spent on the second charge.");
            Assert.That(_session.DynamiteCharges, Is.EqualTo(1));
            Assert.That(_session.DynamiteBought, Is.EqualTo(2));
            Assert.That(_session.DynamitePriceCoins, Is.EqualTo(600), "Every purchase raises the next dynamite price by 150 coins.");
        }

        [UnityTest]
        public IEnumerator Pick_RMB_RequiresFullCharge_ThenReleasesOneHeavyStrike()
        {
            yield return PressKey(Key.Digit2);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick));
            Assert.That(AimAtLowSlope(out Vector3 target), Is.True, "A low slope spot must exist.");
            yield return null;
            yield return null;
            FirstPersonViewTools viewTools = Object.FindAnyObjectByType<FirstPersonViewTools>();
            MountainGrid grid = _session.MtGrid;

            // Early release (0.25 s < 1.2 s charge): the wind-up is cancelled and nothing breaks.
            QueueMouseButton(InputMouseButton.Right);
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 0.25f)
            {
                yield return null;
            }

            Assert.That(_session.PlayerTools.IsChargingPick, Is.True, "Holding RMB winds the pickaxe up.");
            Assert.That(viewTools.IsCharging, Is.True, "The first-person pickaxe leans back during the wind-up.");
            Assert.That(_session.PlayerTools.PickChargeProgress, Is.LessThan(0.9f));
            QueueMouseRelease();
            yield return null;
            yield return null;
            Assert.That(_session.PlayerTools.IsChargingPick, Is.False);
            Assert.That(viewTools.IsCharging, Is.False);
            Assert.That(grid.BlocksBroken, Is.EqualTo(0), "Releasing RMB too early cancels the swing: no more RMB spam.");

            // Full wind-up (ring full at 1.2 s): release performs one heavy strike with a bigger radius and power.
            QueueMouseButton(InputMouseButton.Right);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (_session.PlayerTools.PickChargeProgress < 0.999f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(_session.PlayerTools.PickChargeProgress, Is.EqualTo(1f).Within(0.001f), "The charge ring fills after ~1.2 s.");
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.Contain("заряд полон"));
            Assert.That(grid.BlocksBroken, Is.EqualTo(0), "No strike happens while RMB is still held.");
            QueueMouseRelease();
            yield return null;
            yield return null;
            yield return null;
            Assert.That(grid.BlocksBroken, Is.GreaterThan(0), "Releasing a full charge lands the heavy strike.");
            Assert.That(_session.BackpackCount, Is.GreaterThan(0), "The heavy strike fills the backpack with ore.");
            Assert.That(_session.PlayerTools.IsChargingPick, Is.False);
            Assert.That(_session.PlayerTools.PickChargeProgress, Is.EqualTo(0f));

            // Heavy swing cooldown (feedback 16.12.2026): 3 s at the start, so two heavy hits cannot be spammed back to back.
            Assert.That(_session.PlayerTools.HeavyCooldownRemaining, Is.GreaterThan(2.5f), "A fresh heavy strike starts a ~3 s cooldown.");
            int blocksAfterFirstHeavy = grid.BlocksBroken;
            // The heavy hit carved a hole where the crosshair used to be: re-aim at a fresh slope spot so the pick
            // still sees a mountain target and can show its cooldown hint.
            Assert.That(AimAtLowSlope(out _), Is.True, "A fresh low slope spot must exist for the cooldown check.");
            yield return null;
            yield return null;
            QueueMouseButton(InputMouseButton.Right);
            yield return null;
            yield return null;
            yield return null;
            Assert.That(_session.PlayerTools.IsChargingPick, Is.False, "RMB does not start a new wind-up during the cooldown.");
            Assert.That(viewTools.IsCharging, Is.False);
            Assert.That(_session.CurrentHudState.HintRows[0].Segments[0].Text, Does.Contain("Тяжёлый замах перезаряжается"));
            QueueMouseRelease();
            yield return null;
            yield return null;
            Assert.That(grid.BlocksBroken, Is.EqualTo(blocksAfterFirstHeavy), "No heavy strike happens during the cooldown.");

            // Cooldown is shortened by the separate «Кирка · Скорость» card: level 1 costs 18 coins and removes 0.25 s.
            _session.CreditMoney(100L);
            Assert.That(_session.Progression.TryBuyUpgrade(PlayerProgression.PickSpeedUpgradeIndex), Is.True);
            Assert.That(_session.GetHeavyCooldownSeconds(), Is.EqualTo(2.75f).Within(0.001f), "«Кирка · Скорость» level 1 shortens the heavy cooldown by 0.25 s.");

            // Fast-forward the remaining cooldown (timeScale 4) and confirm a second heavy swing works.
            Time.timeScale = 4f;
            float cooldownDeadline = Time.realtimeSinceStartup + 3f;
            while (_session.PlayerTools.HeavyCooldownRemaining > 0f && Time.realtimeSinceStartup < cooldownDeadline)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            yield return null;
            Assert.That(_session.PlayerTools.HeavyCooldownRemaining, Is.EqualTo(0f), "The cooldown runs out by itself.");
            QueueMouseButton(InputMouseButton.Right);
            float secondDeadline = Time.realtimeSinceStartup + 3f;
            while (_session.PlayerTools.PickChargeProgress < 0.999f && Time.realtimeSinceStartup < secondDeadline)
            {
                yield return null;
            }

            Assert.That(_session.PlayerTools.IsChargingPick, Is.True, "After the cooldown the pickaxe can be wound up again.");
            QueueMouseRelease();
            yield return null;
            yield return null;
            yield return null;
            Assert.That(grid.BlocksBroken, Is.GreaterThan(blocksAfterFirstHeavy), "The second heavy strike lands after the cooldown.");
        }

        [UnityTest]
        public IEnumerator Pick_RMB_Charge_Works_EvenWhenNotLookingAtMountain()
        {
            yield return PressKey(Key.Digit2);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Pick));
            // Stand in the open camp meadow and look almost straight up at the sky: the crosshair touches no rock/ore.
            Vector3 feet = new Vector3(-10f, 0.06f, -22f);
            PlacePlayerLookingAt(feet, feet + new Vector3(0f, 30f, -2f));
            yield return null;
            yield return null;
            Camera cam = _camera;
            Assert.That(Physics.Raycast(cam.transform.position, cam.transform.forward, out _, 40f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), Is.False, "The test player looks into the empty sky, away from the mountain.");
            FirstPersonViewTools viewTools = Object.FindAnyObjectByType<FirstPersonViewTools>();
            MountainGrid grid = _session.MtGrid;
            int blocksBefore = grid.BlocksBroken;

            // v2.30: holding RMB winds the pickaxe up regardless of whether the crosshair is on ore/rock.
            QueueMouseButton(InputMouseButton.Right);
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 0.3f)
            {
                yield return null;
            }

            Assert.That(_session.PlayerTools.IsChargingPick, Is.True, "v2.30: RMB wind-up starts even when not aiming at the mountain.");
            Assert.That(_session.PlayerTools.PickChargeProgress, Is.GreaterThan(0.1f));
            Assert.That(viewTools.IsCharging, Is.True);
            QueueMouseRelease();
            yield return null;
            yield return null;
            Assert.That(_session.PlayerTools.IsChargingPick, Is.False);
            Assert.That(_session.PlayerTools.HeavyCooldownRemaining, Is.EqualTo(0f), "Early release cancels the wind-up without any cooldown.");

            // Full charge + release in the air: the heavy swing plays and starts its cooldown, but nothing is dug.
            QueueMouseButton(InputMouseButton.Right);
            float deadline = Time.realtimeSinceStartup + 3f;
            while (_session.PlayerTools.PickChargeProgress < 0.999f && Time.realtimeSinceStartup < deadline)
            {
                yield return null;
            }

            Assert.That(_session.PlayerTools.IsChargingPick, Is.True);
            QueueMouseRelease();
            yield return null;
            yield return null;
            Assert.That(_session.PlayerTools.HeavyCooldownRemaining, Is.GreaterThan(2.5f), "Releasing the full charge performs the heavy swing and starts its cooldown even in the air.");
            Assert.That(grid.BlocksBroken, Is.EqualTo(blocksBefore), "No rock is dug when swinging at the sky.");
            Assert.That(_session.BackpackCount, Is.EqualTo(0), "No ore is collected by the air swing.");
        }
    }
}
