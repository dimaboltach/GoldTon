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
        private const long SurfaceNuggetsTotalDg = 225L;
        private const long RichNuggetsTotalDg = 200L;
        private const long PorogNuggetsTotalDg = 2300L;
        private const long NuggetsTotalDg = SurfaceNuggetsTotalDg + RichNuggetsTotalDg + PorogNuggetsTotalDg;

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

            Assert.That(session.Deposits.Length, Is.EqualTo(5), "Three Verkhovye mounds, the rich pocket and the Gold Mountain.");
            Assert.That(session.Deposits[0].Seed, Is.Not.EqualTo(session.Deposits[1].Seed));
            for (int d = 0; d < 3; d++)
            {
                DepositView deposit = session.Deposits[d];
                Assert.That(deposit.IsRich, Is.False);
                Assert.That(deposit.IsMountain, Is.False);
                Assert.That(deposit.Columns, Is.EqualTo(5), "Act 1 heaps are 5 x 5 stepped mounds now.");
                Assert.That(deposit.Rows, Is.EqualTo(5));
                Assert.That(deposit.MaxLayers, Is.EqualTo(3));
                Assert.That(deposit.transform.childCount, Is.EqualTo(50), "Each mound still has 50 cells.");
                Assert.That(deposit.DigMaterial, Is.EqualTo(DepositMaterial.Sand), "The top stratum of a mound is loose sand.");
            }

            DepositView rich = session.Deposits[3];
            Assert.That(rich.IsRich, Is.True, "The fourth deposit is the rich pocket.");
            Assert.That(rich.transform.childCount, Is.EqualTo(3));
            Assert.That(rich.transform.position.z, Is.GreaterThan(14f), "The rich pocket sits on the north bank at the old roots.");

            // Act 2 "Porog": one layered Gold Mountain east of the boulder jam (9 x 9 irregular hill, 5 strata, 165 cells).
            DepositView mountain = session.Deposits[4];
            Assert.That(mountain.name, Is.EqualTo("Deposit_GoldMountain"));
            Assert.That(mountain.IsMountain, Is.True);
            Assert.That(mountain.IsRich, Is.False);
            Assert.That(mountain.transform.position.x, Is.EqualTo(34f).Within(0.01f), "The Gold Mountain lies beyond the jam.");
            Assert.That(mountain.Columns, Is.EqualTo(9));
            Assert.That(mountain.Rows, Is.EqualTo(9));
            Assert.That(mountain.MaxLayers, Is.EqualTo(5));
            Assert.That(mountain.LayerHeight, Is.EqualTo(0.5f));
            Assert.That(mountain.transform.childCount, Is.EqualTo(165), "Gold Mountain: 81 + 50 + 24 + 9 + 1 stacked cells.");

            foreach (DepositView deposit in session.Deposits)
            {
                Assert.That(deposit.GetComponent<Collider>(), Is.Null, "The deposit root must not have a whole-deposit collider: dug-out cells would stay solid.");
                foreach (Transform cell in deposit.transform)
                {
                    Assert.That(cell.GetComponent<BoxCollider>(), Is.Not.Null, "Every deposit cell must carry its own BoxCollider.");
                }
            }

            Assert.That(session.Nuggets.Length, Is.EqualTo(20), "Six surface + six rich-pocket + eight Porog nuggets.");
            for (int i = 0; i < 6; i++)
            {
                Assert.That(session.Nuggets[i].transform.position.y, Is.LessThan(0.5f), "First six nuggets are the surface ones (beach and river bed).");
            }

            for (int i = 6; i < 12; i++)
            {
                Assert.That(session.Nuggets[i].transform.position.z, Is.GreaterThan(14f), "Rich-pocket nuggets lie on the north bank.");
                Assert.That(session.Nuggets[i].transform.position.y, Is.GreaterThan(1f));
            }
            long nuggetSum = 0L;
            for (int i = 0; i < session.Nuggets.Length; i++)
            {
                NuggetView nugget = session.Nuggets[i];
                if (i < 12)
                {
                    Assert.That(nugget.GoldDg, Is.InRange(20L, 50L), "Verkhovye nuggets keep their demo values.");
                }
                else
                {
                    Assert.That(nugget.GoldDg, Is.InRange(180L, 400L), "Porog nuggets are richer (18-40 g).");
                    Assert.That(nugget.transform.position.x, Is.GreaterThan(19f));
                }

                Assert.That(nugget.GetComponent<Collider>(), Is.Not.Null);
                nuggetSum += nugget.GoldDg;
            }

            Assert.That(nuggetSum, Is.EqualTo(NuggetsTotalDg));

            Assert.That(session.Anchors.Length, Is.EqualTo(5), "Three Verkhovye pads + two Porog pads.");
            Assert.That(session.Anchors[3].transform.position.x, Is.GreaterThan(19f));
            Assert.That(session.Anchors[4].transform.position.x, Is.GreaterThan(19f));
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
            Assert.That(root.Q<Label>("goal-eyebrow").text, Does.StartWith("ЦЕЛЬ 1/10"), "7 Verkhovye goals + 3 Porog goals.");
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
            Assert.That(balance.WalkSpeed, Is.EqualTo(4.16f));
            Assert.That(balance.WaterWalkSpeed, Is.EqualTo(3.12f));
            Assert.That(balance.JumpHeightMeters, Is.EqualTo(0.75f));
            Assert.That(balance.EyeHeight, Is.EqualTo(1.65f));
            Assert.That(balance.FieldOfView, Is.InRange(70f, 80f));
            Assert.That(balance.PanPortionKg, Is.EqualTo(3f));
            Assert.That(balance.PanWashSeconds, Is.EqualTo(7f));
            Assert.That(balance.ShovelLoadKg, Is.EqualTo(10f));
            Assert.That(balance.ShovelDigSeconds, Is.EqualTo(1.2f));
            Assert.That(balance.ShovelLoadPortions, Is.EqualTo(2));
            Assert.That(balance.ShovelRangeMeters, Is.EqualTo(2.2f));
            Assert.That(balance.DepositColumns, Is.EqualTo(10));
            Assert.That(balance.DepositRows, Is.EqualTo(5));
            Assert.That(balance.CellPortionsMin, Is.EqualTo(3));
            Assert.That(balance.CellPortionsMax, Is.EqualTo(4));
            Assert.That(balance.CellPortionGoldMinDg, Is.EqualTo(20));
            Assert.That(balance.CellPortionGoldMaxDg, Is.EqualTo(26));
            Assert.That(balance.SluiceCapacityLoads, Is.EqualTo(5));
            Assert.That(balance.SluiceWashSeconds, Is.EqualTo(12f));
            Assert.That(balance.InteractionRangeMeters, Is.EqualTo(3f));
            Assert.That(balance.WaterRangeMeters, Is.EqualTo(3f));
            Assert.That(balance.NuggetPickupRadiusMeters, Is.EqualTo(1.8f));
            Assert.That(balance.NuggetPickupSeconds, Is.EqualTo(0.25f));
            Assert.That(balance.XpThresholds, Is.EqualTo(new[]
            {
                50, 150, 350, 700, 1100, 1700, 2600, 3900, 5800, 8500, 12400, 18000, 26000, 37500, 54000, 77000, 109000, 154000, 217000
            }));
            Assert.That(balance.UpgradeBasePrices, Is.EqualTo(new[] { 80, 120, 140, 180, 160 }));
            Assert.That(balance.UpgradePriceGrowth, Is.EqualTo(1.7f));
            Assert.That(balance.UpgradeMaxLevel, Is.EqualTo(5));
            Assert.That(balance.GoalNuggets, Is.EqualTo(5));
            Assert.That(balance.GoalPanGoldDg, Is.EqualTo(500));
            Assert.That(balance.GoalSluiceLoads, Is.EqualTo(3));
            Assert.That(balance.CrownBranchPoints, Is.EqualTo(4));

            // Full version Act 2 "Porog": 20 kg goal, Gold Mountain strata, hydromonitor / ejector tuning.
            Assert.That(balance.GoalAct2GoldDg, Is.EqualTo(200000L));
            Assert.That(balance.XpMountainBottom, Is.EqualTo(150));
            Assert.That(balance.XpClosePorog, Is.EqualTo(200));
            Assert.That(balance.MountainDepthLayers, Is.EqualTo(5));
            Assert.That(balance.MountainLayerHeightMeters, Is.EqualTo(0.5f));
            Assert.That(balance.MountainPortionsMin, Is.EqualTo(new[] { 3, 3, 4, 4, 5 }));
            Assert.That(balance.MountainPortionsMax, Is.EqualTo(new[] { 4, 4, 5, 5, 6 }));
            Assert.That(balance.MountainGoldMinDg, Is.EqualTo(new[] { 380, 560, 750, 1600, 4700 }));
            Assert.That(balance.MountainGoldMaxDg, Is.EqualTo(new[] { 480, 700, 940, 2050, 5850 }));
            Assert.That(balance.HydromonitorRangeMeters, Is.EqualTo(5.5f));
            Assert.That(balance.HydromonitorSoftenSeconds, Is.EqualTo(1.6f));
            Assert.That(balance.HydromonitorBurstRadiusMeters, Is.EqualTo(2.2f));
            Assert.That(balance.HydromonitorBurstCooldownSeconds, Is.EqualTo(6f));
            Assert.That(balance.EjectorRangeMeters, Is.EqualTo(3f));
            Assert.That(balance.EjectorSuckSeconds, Is.EqualTo(0.9f));
            Assert.That(balance.EjectorBlowSeconds, Is.EqualTo(1.2f));
        }

        [Test]
        public void StageOneGoldStock_IsAboutFourHundredGrams_AndBelowGoal()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            BalanceConfig balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalancePath);
            Assert.That(balance, Is.Not.Null);

            GameSession session = Object.FindAnyObjectByType<GameSession>();
            Assert.That(session, Is.Not.Null);

            long regularDg = 0L;
            long richDg = 0L;
            long porogDg = 0L;
            for (int d = 0; d < session.Deposits.Length; d++)
            {
                DepositView deposit = session.Deposits[d];
                DepositGrid grid = deposit.CreateGrid(balance);
                if (deposit.IsRich)
                {
                    richDg += grid.RemainingGoldDg;
                }
                else if (d >= 4)
                {
                    porogDg += grid.RemainingGoldDg;
                }
                else
                {
                    regularDg += grid.RemainingGoldDg;
                }
            }

            long richNuggetsDg = 0L;
            long surfaceNuggetsDg = 0L;
            long porogNuggetsDg = 0L;
            for (int i = 0; i < session.Nuggets.Length; i++)
            {
                if (i < 6)
                {
                    surfaceNuggetsDg += session.Nuggets[i].GoldDg;
                }
                else if (i < 12)
                {
                    richNuggetsDg += session.Nuggets[i].GoldDg;
                }
                else
                {
                    porogNuggetsDg += session.Nuggets[i].GoldDg;
                }
            }

            long totalDg = regularDg + richDg + surfaceNuggetsDg + richNuggetsDg;
            long porogTotalDg = porogDg + porogNuggetsDg;
            Debug.Log($"[Stage32Stock] regularDg={regularDg} richDg={richDg} surfaceNuggetsDg={surfaceNuggetsDg} richNuggetsDg={richNuggetsDg} totalDg={totalDg} totalGrams={(totalDg / 10f).ToString("0.0")} mountainDg={porogDg} porogNuggetsDg={porogNuggetsDg} porogTotalGrams={(porogTotalDg / 10f).ToString("0.0")}");

            Assert.That(regularDg, Is.InRange(11000L, 13000L), "Three mounds hold about 1.1-1.3 kg.");
            Assert.That(richDg, Is.InRange(400L, 720L), "Rich pocket holds 40-72 g of fine gold.");
            Assert.That(surfaceNuggetsDg, Is.EqualTo(SurfaceNuggetsTotalDg));
            Assert.That(richNuggetsDg, Is.EqualTo(RichNuggetsTotalDg));
            Assert.That(porogNuggetsDg, Is.EqualTo(PorogNuggetsTotalDg));
            Assert.That(totalDg, Is.InRange(12200L, 13600L), "Verkhovye stock should be about 1.3 kg (GDD 13.1).");
            Assert.That(totalDg, Is.GreaterThan((long)(balance.GoalGoldDg * 1.15)), "The world must hold ~30 % more gold than the 1 kg goal.");

            // Full version Act 2 stock: the Gold Mountain must comfortably cover the remaining ~19 kg up to 20 kg.
            long remainingToAct2GoalDg = balance.GoalAct2GoldDg - totalDg;
            Assert.That(porogTotalDg, Is.GreaterThan((long)(remainingToAct2GoalDg * 1.8)), "The Gold Mountain holds roughly twice the gold still needed for 20 kg (tuning assumption).");
            Assert.That(porogTotalDg, Is.LessThan((long)(remainingToAct2GoalDg * 3.2)), "The Gold Mountain is not flooded with gold either (tuning assumption).");
        }

        [Test]
        public void Stage32World_HasNorthBankRamp_RichHint_HeapFishAndMiniTemplates()
        {
            Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameSession session = Object.FindAnyObjectByType<GameSession>();

            // North bank top is walkable and the ramp reaches it at the east end.
            GameObject northTop = GameObject.Find("NorthBankTop");
            Assert.That(northTop, Is.Not.Null);
            BoxCollider northTopCollider = northTop.GetComponent<BoxCollider>();
            Assert.That(northTopCollider, Is.Not.Null, "North bank top needs a collider so the player can walk to the rich pocket.");
            Assert.That(northTopCollider.bounds.max.y, Is.EqualTo(1.04f).Within(0.02f));
            Assert.That(northTopCollider.bounds.max.z, Is.GreaterThan(16f));
            GameObject ramp = GameObject.Find("NorthRamp");
            Assert.That(ramp, Is.Not.Null, "The ramp up to the north bank is missing.");
            BoxCollider rampCollider = ramp.GetComponent<BoxCollider>();
            Assert.That(rampCollider, Is.Not.Null);
            Assert.That(ramp.transform.localEulerAngles.x, Is.EqualTo(326.5f).Within(0.5f).Or.EqualTo(-33.5f).Within(0.5f));

            // Runtime content templates wired through ConfigureExtras.
            Transform dynamicRoot = GameObject.Find("Dynamic").transform;
            Assert.That(dynamicRoot, Is.Not.Null);
            Transform heapTemplate = dynamicRoot.Find("HeapTemplate");
            Assert.That(heapTemplate, Is.Not.Null);
            Assert.That(heapTemplate.GetComponent<HeapView>(), Is.Not.Null);
            Assert.That(heapTemplate.gameObject.activeSelf, Is.False, "Heap template must stay inactive until a dump happens.");
            Transform miniTemplate = dynamicRoot.Find("MiniNuggetTemplate");
            Assert.That(miniTemplate, Is.Not.Null);
            Assert.That(miniTemplate.GetComponent<NuggetView>(), Is.Not.Null);
            Assert.That(miniTemplate.gameObject.activeSelf, Is.False);

            Transform fish = dynamicRoot.Find("GoldenFish");
            Assert.That(fish, Is.Not.Null, "Golden fish view is missing.");
            FishView fishView = fish.GetComponent<FishView>();
            Assert.That(fishView, Is.Not.Null);
            Assert.That(fish.GetComponent<SphereCollider>().enabled, Is.False, "Fish collider is enabled only during the active catch window.");

            Transform environment = GameObject.Find("Environment").transform;
            Transform richHint = environment.Find("RichHint");
            Assert.That(richHint, Is.Not.Null, "Rich pocket sparkle hint is missing.");
            Assert.That(richHint.gameObject.activeSelf, Is.False, "Rich sparkles appear only after goal 4.");

            // Anchors moved behind the deposits.
            foreach (SluiceAnchorView anchor in session.Anchors)
            {
                Assert.That(anchor.transform.position.z, Is.LessThan(-1.4f));
            }

            // Stage 3.4 polish wiring: river animation, post-processing profile, water ripple texture.
            WaterFlow waterFlow = GameObject.Find("Environment").GetComponent<WaterFlow>();
            Assert.That(waterFlow, Is.Not.Null, "WaterFlow (river animation) is missing.");
            Assert.That(GameObject.Find("PostVolume"), Is.Not.Null, "Global post-processing volume is missing.");
            ScriptableObject postProfile = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/_Project/Settings/StagePostProfile.asset");
            Assert.That(postProfile, Is.Not.Null, "Post-processing profile asset is missing.");
            Texture2D ripples = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Art/Generated/WaterRipples.png");
            Assert.That(ripples, Is.Not.Null, "Water ripple texture is missing.");
            Material water = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Stage1/Water.mat");
            Assert.That(water, Is.Not.Null);
            Assert.That(water.GetTexture("_BaseMap"), Is.Not.Null, "Water material must use the ripple texture for flow animation.");
        }

        [Test]
        public void Stage33PorogWorld_HasAct2Gate_Deposits_EastRamp_AndToolsLockedUntilOneKilogram()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            GameSession session = Object.FindAnyObjectByType<GameSession>();
            BalanceConfig balance = AssetDatabase.LoadAssetAtPath<BalanceConfig>(BalancePath);

            // The boulder jam blocks the valley at x ~ 18.75 until the 1 kg goal is closed.
            GameObject gate = GameObject.Find("Act2Gate");
            Assert.That(gate, Is.Not.Null, "Act2Gate (boulder jam) is missing.");
            Assert.That(gate.activeSelf, Is.True, "The gate starts closed.");
            Transform blockerTransform = gate.transform.Find("GateBlocker");
            Assert.That(blockerTransform, Is.Not.Null, "The jam needs an invisible blocker.");
            BoxCollider blocker = blockerTransform.GetComponent<BoxCollider>();
            Assert.That(blocker, Is.Not.Null);
            Assert.That(blocker.bounds.center.x, Is.InRange(18f, 19.5f), "The jam sits between the Verkhovye and the Porog.");
            Assert.That(blocker.bounds.size.z, Is.GreaterThan(22f), "The jam spans the whole valley (south bank, river, north bank).");
            Assert.That(gate.transform.childCount, Is.GreaterThanOrEqualTo(11), "Invisible blocker + boulders.");

            // Gold Mountain strata from the generated grid: the centre column (row 4, col 4) is 5 cells tall.
            DepositGrid mountain = session.Deposits[4].CreateGrid(balance);
            Assert.That(mountain.MaxLayers, Is.EqualTo(5));
            Assert.That(mountain.CellCount, Is.EqualTo(405));
            int centerTop = mountain.SlotIndex(4, 4, 4);
            int centerClay = mountain.SlotIndex(2, 4, 4);
            int centerDense = mountain.SlotIndex(1, 4, 4);
            int centerCore = mountain.SlotIndex(0, 4, 4);
            Assert.That(mountain.GetCell(centerTop).Material, Is.EqualTo(DepositMaterial.Sand), "Summit is loose gold-bearing sand.");
            Assert.That(mountain.GetCell(centerTop).IsHard, Is.False);
            Assert.That(mountain.CanPanTake(centerTop), Is.True);
            Assert.That(mountain.CanShovelTake(centerTop), Is.True);
            Assert.That(mountain.GetCell(mountain.SlotIndex(3, 4, 4)).Material, Is.EqualTo(DepositMaterial.Gravel));
            Assert.That(mountain.GetCell(centerClay).Material, Is.EqualTo(DepositMaterial.Clay));
            Assert.That(mountain.GetCell(centerClay).IsHard, Is.True);
            Assert.That(mountain.CanPanTake(centerClay), Is.False, "The pan never takes clay.");
            Assert.That(mountain.CanShovelTake(centerClay), Is.False);
            Assert.That(mountain.GetCell(centerDense).Material, Is.EqualTo(DepositMaterial.DenseGravel));
            Assert.That(mountain.CanEjectorTake(centerDense), Is.False, "Hard dense gravel rejects the ejector.");
            Assert.That(mountain.GetCell(centerCore).Material, Is.EqualTo(DepositMaterial.GoldVein), "The bottom of the centre column is the gold vein core.");
            Assert.That(mountain.GetCell(centerCore).IsHard, Is.True);
            Assert.That(mountain.GetCell(centerCore).DepthFromTop, Is.EqualTo(4), "The core lies 5 strata below the original surface (2.5 m).");
            // Outer rim columns are one cell tall (loose sand at ground level).
            Assert.That(mountain.GetColumnHeight(0), Is.EqualTo(1));
            Assert.That(mountain.GetCell(mountain.SlotIndex(0, 0, 0)).Material, Is.EqualTo(DepositMaterial.Sand));
            Assert.That(mountain.GetCell(mountain.SlotIndex(1, 0, 0)).IsEmpty, Is.True, "Slots above a column's height are empty.");

            // The river and the water zone now run through the Porog, and the east ramp leads to its north bank.
            Assert.That(session.WaterZone.Area.IsNear(new Vector3(40f, 0f, 7f), 0.01f), Is.True, "The river extends through the Porog.");
            Assert.That(session.WaterZone.Area.IsNear(new Vector3(19f, 0f, 2.5f), 0.01f), Is.True);
            GameObject eastRamp = GameObject.Find("NorthRampEast");
            Assert.That(eastRamp, Is.Not.Null, "The Porog needs a ramp up to the north bank.");
            Assert.That(eastRamp.GetComponent<BoxCollider>(), Is.Not.Null);
            Assert.That(eastRamp.transform.position.x, Is.GreaterThan(40f));

            // Act 2 tools stay locked until the Verkhovye is closed (goal 7 = 1 kg).
            Assert.That(session.IsToolUnlocked(ToolId.Ejector), Is.False);
            Assert.That(session.IsToolUnlocked(ToolId.Hydromonitor), Is.False);
            Assert.That(session.DisplayGoalGoldDg, Is.EqualTo(balance.GoalGoldDg), "The HUD starts with the 1 kg Verkhovye target.");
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
