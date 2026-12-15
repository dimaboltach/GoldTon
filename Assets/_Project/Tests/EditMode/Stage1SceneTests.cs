using GoldTon.Deposits;
using GoldTon.Economy;
using GoldTon.Player;
using GoldTon.UI;
using GoldTon.Washing;
using GoldTon.World;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace GoldTon.Tests.EditMode
{
    /// <summary>
    /// Checks the generated stage 1 scene and assets: grey prototype rig, UI elements and gold stock.
    /// </summary>
    public sealed class Stage1SceneTests
    {
        private const string ScenePath = "Assets/_Project/Scenes/Act01_Verkhovye.unity";
        private const string BalancePath = "Assets/_Project/Settings/BalanceConfig.asset";
        private const long NuggetsTotalDg = 225L;

        [Test]
        public void Scene_ContainsStageOneRig()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Assert.That(scene.isLoaded, Is.True);

            GameSession session = Object.FindAnyObjectByType<GameSession>();
            Assert.That(session, Is.Not.Null, "GameSession is missing.");
            Assert.That(session.Balance, Is.Not.Null, "GameSession.Balance must reference BalanceConfig.asset.");
            Assert.That(session.Walker, Is.Not.Null);
            Assert.That(session.PlayerTools, Is.Not.Null);
            Assert.That(session.Walker.GetComponent<CharacterController>(), Is.Not.Null);
            Assert.That(session.Walker.gameObject.layer, Is.EqualTo(LayerMask.NameToLayer("Ignore Raycast")),
                "The player must be on the Ignore Raycast layer so interaction rays do not hit the player's own capsule.");
            Assert.That(Camera.main, Is.Not.Null);
            Assert.That(Camera.main.transform.IsChildOf(session.Walker.transform), Is.True);
            Assert.That(Camera.main.fieldOfView, Is.InRange(70f, 80f));

            Assert.That(session.Deposits.Length, Is.EqualTo(2));
            Assert.That(session.Deposits[0].Seed, Is.Not.EqualTo(session.Deposits[1].Seed));
            Assert.That(session.Deposits[0].transform.childCount, Is.EqualTo(24));
            Assert.That(session.Deposits[1].transform.childCount, Is.EqualTo(24));
            foreach (DepositView deposit in session.Deposits)
            {
                Assert.That(deposit.Columns, Is.EqualTo(6));
                Assert.That(deposit.Rows, Is.EqualTo(4));
                Assert.That(deposit.GetComponent<Collider>(), Is.Null, "The deposit root must not have a whole-deposit collider: dug-out cells would stay solid.");
                foreach (Transform cell in deposit.transform)
                {
                    Assert.That(cell.GetComponent<BoxCollider>(), Is.Not.Null, "Every deposit cell must carry its own BoxCollider.");
                }
            }

            Assert.That(session.Nuggets.Length, Is.EqualTo(6));
            long nuggetSum = 0L;
            foreach (NuggetView nugget in session.Nuggets)
            {
                Assert.That(nugget.GoldDg, Is.InRange(20L, 50L));
                Assert.That(nugget.GetComponent<Collider>(), Is.Not.Null);
                nuggetSum += nugget.GoldDg;
            }

            Assert.That(nuggetSum, Is.EqualTo(NuggetsTotalDg));

            Assert.That(session.Anchors.Length, Is.EqualTo(3));
            foreach (SluiceAnchorView anchor in session.Anchors)
            {
                Assert.That(anchor.GetComponent<BoxCollider>(), Is.Not.Null);
                Assert.That(anchor.IsOccupied, Is.False);
                Transform highlight = anchor.transform.Find("Highlight");
                Assert.That(highlight, Is.Not.Null);
                Assert.That(highlight.gameObject.activeSelf, Is.False);
            }

            Assert.That(session.SluiceView, Is.Not.Null);
            Assert.That(session.IsSluiceInstalled, Is.False);
            Assert.That(session.IsBuildMode, Is.False);
            Assert.That(session.IsRemoveMode, Is.False);
            Transform installed = session.SluiceView.transform.Find("Installed");
            Transform ghost = session.SluiceView.transform.Find("Ghost");
            Assert.That(installed, Is.Not.Null);
            Assert.That(ghost, Is.Not.Null);
            Assert.That(installed.gameObject.activeSelf, Is.False);
            Assert.That(ghost.gameObject.activeSelf, Is.False);
            Assert.That(installed.GetComponent<Collider>(), Is.Not.Null);
            Assert.That(ghost.GetComponentsInChildren<Collider>(true), Is.Empty);

            WaterZone waterZone = session.WaterZone;
            Assert.That(waterZone, Is.Not.Null);
            Assert.That(waterZone.Area.IsNear(new Vector3(0f, 0f, 2.5f), 0.01f), Is.True);
            Assert.That(waterZone.Area.IsNear(new Vector3(0f, 0f, 11.5f), 0.01f), Is.True);
            Assert.That(waterZone.Area.IsNear(new Vector3(0f, 0f, -0.5f), 3f), Is.True);
        }

        [Test]
        public void Hud_HasDocumentPanelSettingsAndAllElements()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            HudView hud = Object.FindAnyObjectByType<HudView>();
            Assert.That(hud, Is.Not.Null, "HudView is missing.");
            UIDocument document = hud.GetComponent<UIDocument>();
            Assert.That(document, Is.Not.Null);
            Assert.That(document.panelSettings, Is.Not.Null, "PanelSettings must be assigned.");
            Assert.That(document.panelSettings.themeStyleSheet, Is.Not.Null, "Runtime theme must be assigned to PanelSettings.");
            Assert.That(document.visualTreeAsset, Is.Not.Null, "Hud.uxml must be assigned to UIDocument.");

            Assert.That(Object.FindAnyObjectByType<MenuView>(), Is.Not.Null, "MenuView (Tab/K/B/Esc/final overlays) is missing.");

            VisualElement root = document.visualTreeAsset.CloneTree();
            string[] required =
            {
                "goal-block", "goal-eyebrow", "goal-fill", "goal-text",
                "total-block", "total-value", "total-goal", "total-fill", "total-percent",
                "coins-panel", "coins-value", "coins-caption", "level-text", "xp-fill",
                "crosshair", "crosshair-dot", "crosshair-hand", "ring-mount", "wash-label", "hint-card",
                "toasts", "slots", "context-hint", "key-hints", "overlay-root"
            };
            foreach (string name in required)
            {
                Assert.That(root.Q(name), Is.Not.Null, "Hud.uxml has no element named " + name);
            }

            Assert.That(root.Q<Label>("total-eyebrow").text, Is.EqualTo("НАМЫТО"));
            Assert.That(root.Q<Label>("total-goal").text, Is.EqualTo("/ 1 000 г"));
            Assert.That(root.Q<Label>("coins-caption").text, Is.EqualTo("монет"));
            Assert.That(root.Q<Label>("goal-eyebrow").text, Does.StartWith("ЦЕЛЬ 1/7"));
            Assert.That(root.Q<Label>("level-text").text, Does.StartWith("Ур. 1"));

            StyleSheet styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>("Assets/_Project/UI/Hud.uss");
            Assert.That(styleSheet, Is.Not.Null);
            foreach (string icon in new[] { "icon-hand", "icon-pan", "icon-shovel", "icon-coin", "icon-lock", "icon-nugget" })
            {
                Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/UI/Icons/" + icon + ".png");
                Assert.That(texture, Is.Not.Null, "Missing HUD icon " + icon + ".png");
            }

            foreach (string tint in new[] { "ui-gold", "ui-cream", "ui-muted" })
            {
                foreach (string icon in new[] { "gold-nuggets", "empty-wood-bucket", "trench-spade", "gold-mine", "gold-stack" })
                {
                    Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/_Project/UI/Icons/{tint}/{icon}.png");
                    Assert.That(texture, Is.Not.Null, $"Missing menu icon {tint}/{icon}.png");
                }
            }
        }

        [Test]
        public void BalanceConfigAsset_HasStageOneNumbers()
        {
            BalanceConfig balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalancePath);
            Assert.That(balance, Is.Not.Null, "BalanceConfig.asset is missing.");
            Assert.That(balance.GoalGoldDg, Is.EqualTo(10000));
            Assert.That(balance.WalkSpeed, Is.EqualTo(3.2f));
            Assert.That(balance.WaterWalkSpeed, Is.EqualTo(2.4f));
            Assert.That(balance.EyeHeight, Is.EqualTo(1.65f));
            Assert.That(balance.FieldOfView, Is.InRange(70f, 80f));
            Assert.That(balance.PanPortionKg, Is.EqualTo(3f));
            Assert.That(balance.PanWashSeconds, Is.EqualTo(7f));
            Assert.That(balance.ShovelLoadKg, Is.EqualTo(10f));
            Assert.That(balance.ShovelDigSeconds, Is.EqualTo(1.2f));
            Assert.That(balance.ShovelLoadPortions, Is.EqualTo(2));
            Assert.That(balance.ShovelRangeMeters, Is.EqualTo(2.2f));
            Assert.That(balance.DepositColumns, Is.EqualTo(6));
            Assert.That(balance.DepositRows, Is.EqualTo(4));
            Assert.That(balance.CellPortionsMin, Is.EqualTo(3));
            Assert.That(balance.CellPortionsMax, Is.EqualTo(4));
            Assert.That(balance.CellPortionGoldMinDg, Is.EqualTo(18));
            Assert.That(balance.CellPortionGoldMaxDg, Is.EqualTo(25));
            Assert.That(balance.SluiceCapacityLoads, Is.EqualTo(5));
            Assert.That(balance.SluiceWashSeconds, Is.EqualTo(12f));
            Assert.That(balance.InteractionRangeMeters, Is.EqualTo(3f));
            Assert.That(balance.WaterRangeMeters, Is.EqualTo(3f));
            Assert.That(balance.NuggetPickupRadiusMeters, Is.EqualTo(1.8f));
            Assert.That(balance.NuggetPickupSeconds, Is.EqualTo(0.25f));
            Assert.That(balance.XpThresholds, Is.EqualTo(new[] { 50, 150, 350, 700, 1100 }));
            Assert.That(balance.UpgradeBasePrices, Is.EqualTo(new[] { 80, 120, 140, 180, 160 }));
            Assert.That(balance.UpgradePriceGrowth, Is.EqualTo(1.7f));
            Assert.That(balance.UpgradeMaxLevel, Is.EqualTo(5));
            Assert.That(balance.GoalNuggets, Is.EqualTo(5));
            Assert.That(balance.GoalPanGoldDg, Is.EqualTo(500));
            Assert.That(balance.GoalSluiceLoads, Is.EqualTo(3));
            Assert.That(balance.CrownBranchPoints, Is.EqualTo(4));
        }

        [Test]
        public void StageOneGoldStock_IsAboutFourHundredGrams_AndBelowGoal()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BalanceConfig balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalancePath);
            Assert.That(balance, Is.Not.Null);

            GameSession session = Object.FindAnyObjectByType<GameSession>();
            Assert.That(session, Is.Not.Null);

            long depositsDg = 0L;
            foreach (DepositView deposit in session.Deposits)
            {
                DepositGrid grid = DepositGrid.Create(deposit.Columns, deposit.Rows, deposit.Seed, balance);
                depositsDg += grid.RemainingGoldDg;
            }

            long nuggetsDg = 0L;
            foreach (NuggetView nugget in session.Nuggets)
            {
                nuggetsDg += nugget.GoldDg;
            }

            long totalDg = depositsDg + nuggetsDg;
            Debug.Log($"[Stage1Stock] depositsDg={depositsDg} nuggetsDg={nuggetsDg} totalDg={totalDg} totalGrams={(totalDg / 10f).ToString("0.0")}");

            Assert.That(depositsDg, Is.InRange(3300L, 4300L), "Two deposits should hold about 330-430 g.");
            Assert.That(nuggetsDg, Is.EqualTo(NuggetsTotalDg));
            Assert.That(totalDg, Is.InRange(3500L, 4400L), "Stage 1 stock should be about 400 g.");
            Assert.That(totalDg, Is.LessThan(balance.GoalGoldDg), "1 kg must be unreachable in stage 1.");
        }

        [Test]
        public void FirstPersonViewModels_HaveWoodenGoldPanWithSand_AndShovelArm()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            FirstPersonViewTools viewTools = Object.FindAnyObjectByType<FirstPersonViewTools>();
            Assert.That(viewTools, Is.Not.Null, "FirstPersonViewTools is missing.");

            Transform pan = viewTools.transform.Find("PlayerCamera/PanView");
            Assert.That(pan, Is.Not.Null, "PanView must be a child of the player camera.");
            MeshFilter panFilter = pan.GetComponent<MeshFilter>();
            MeshRenderer panRenderer = pan.GetComponent<MeshRenderer>();
            Assert.That(panFilter, Is.Not.Null);
            Assert.That(panFilter.sharedMesh, Is.Not.Null);
            Assert.That(panFilter.sharedMesh.subMeshCount, Is.EqualTo(3), "Gold pan mesh: outer wood, inner wood, rim.");
            Assert.That(panRenderer.sharedMaterials.Length, Is.EqualTo(3));
            Bounds bounds = panFilter.sharedMesh.bounds;
            Assert.That(bounds.size.x, Is.InRange(0.9f, 1.1f), "Pan must be a wide round dish, not a long-handled frying pan.");
            Assert.That(bounds.size.z, Is.InRange(0.9f, 1.1f), "Pan must not have a long handle along Z.");
            Assert.That(bounds.size.y, Is.LessThan(0.3f), "Pan must be shallow.");
            Transform sand = pan.Find("PanSand");
            Assert.That(sand, Is.Not.Null, "Pan must have a sand content object shown while a portion is held.");
            Assert.That(sand.gameObject.activeSelf, Is.False);
            Assert.That(sand.GetComponent<MeshFilter>().sharedMesh, Is.Not.Null);

            Transform pivot = viewTools.transform.Find("PlayerCamera/ShovelPivot");
            Assert.That(pivot, Is.Not.Null, "Shovel must sit on a shoulder pivot shared with the arm.");
            Assert.That(pivot.Find("ShovelView"), Is.Not.Null);
            Transform arm = pivot.Find("ShovelArm");
            Assert.That(arm, Is.Not.Null, "The shovel needs a visible sleeve/hand.");
            Assert.That(arm.Find("Hand"), Is.Not.Null);
            Assert.That(arm.Find("Sleeve"), Is.Not.Null);
            foreach (Collider collider in pivot.GetComponentsInChildren<Collider>(true))
            {
                Assert.That(collider, Is.Null, "View models must not carry colliders.");
            }
        }

        [Test]
        public void SluiceCycle_ConfiguredFromBalance_MatchesStageOneGdd()
        {
            ScriptableObject balanceObject = AssetDatabase.LoadAssetAtPath<ScriptableObject>(BalancePath);
            Assert.That(balanceObject, Is.InstanceOf<BalanceConfig>());
            var balance = (BalanceConfig)balanceObject;
            var cycle = new SluiceCycle(balance.SluiceCapacityLoads, balance.SluiceWashSeconds);
            Assert.That(cycle.Capacity, Is.EqualTo(5));
            Assert.That(cycle.WashSeconds, Is.EqualTo(12f));
            Assert.That(cycle.State, Is.EqualTo(SluiceState.Empty));
        }
    }
}
