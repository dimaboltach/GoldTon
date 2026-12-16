using System.Collections;
using GoldTon.Deposits;
using GoldTon.UI;
using GoldTon.Washing;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// Integration checks for the Act01 scene: rig wiring, sluice economy flow and HUD events.
    /// </summary>
    public sealed class Stage1IntegrationTests
    {
        private GameSession _session;
        private UIDocument _document;
        private VisualElement _root;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            PlayModeTestUtils.CleanPersistentState();
            SceneManager.LoadScene("Act01_Verkhovye", LoadSceneMode.Single);
            yield return null;
            yield return null;

            _session = Object.FindAnyObjectByType<GameSession>();
            Assert.That(_session, Is.Not.Null, "GameSession must exist in Act01_Verkhovye.");

            HudView hudView = Object.FindAnyObjectByType<HudView>();
            Assert.That(hudView, Is.Not.Null, "HudView must exist in Act01_Verkhovye.");
            _document = hudView.GetComponent<UIDocument>();
            Assert.That(_document, Is.Not.Null);
            _root = _document.rootVisualElement;
            Assert.That(_root, Is.Not.Null);

            if (_session.Walker != null)
            {
                _session.Walker.UnlockCursor();
            }

            yield return null;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_session != null && _session.Walker != null)
            {
                _session.Walker.UnlockCursor();
            }

            PlayModeTestUtils.CleanPersistentState();
            yield return null;
        }

        [UnityTest]
        public IEnumerator Act01Scene_StartsWithInitialHudAndSessionState()
        {
            yield return null;

            Assert.That(_session.TotalGoldDg, Is.EqualTo(0L));
            Assert.That(_session.Coins, Is.EqualTo(0L));
            Assert.That(_session.SelectedTool, Is.EqualTo(GoldTon.ToolId.Hands));
            Assert.That(_session.Deposits.Length, Is.EqualTo(7), "Three Verkhovye deposits, the rich pocket and three Act 2 deposits.");
            Assert.That(_session.DepositGrids.Length, Is.EqualTo(7));
            Assert.That(_session.DepositGrids[0].CellCount, Is.EqualTo(50));
            Assert.That(_session.DepositGrids[1].CellCount, Is.EqualTo(50));
            Assert.That(_session.DepositGrids[2].CellCount, Is.EqualTo(50));
            Assert.That(_session.DepositGrids[3].CellCount, Is.EqualTo(3));
            Assert.That(_session.DepositGrids[4].CellCount, Is.EqualTo(50));
            Assert.That(_session.DepositGrids[5].CellCount, Is.EqualTo(50));
            Assert.That(_session.DepositGrids[6].CellCount, Is.EqualTo(50));
            Assert.That(_session.DepositGrids[4].Material, Is.EqualTo(GoldTon.Deposits.DepositMaterial.Clay));
            Assert.That(_session.DepositGrids[5].Material, Is.EqualTo(GoldTon.Deposits.DepositMaterial.DenseGravel));
            Assert.That(_session.DepositGrids[6].Material, Is.EqualTo(GoldTon.Deposits.DepositMaterial.Pebbles));
            Assert.That(_session.Nuggets.Length, Is.EqualTo(20));
            Assert.That(_session.Anchors.Length, Is.EqualTo(5));
            Assert.That(_session.IsSluiceInstalled, Is.False);
            Assert.That(_session.SluiceCycle, Is.Not.Null);
            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(0));

            // Start state (GDD 11.2): hands + pan are open, the shovel (slot 3) and the sluice are closed until goal 2.
            Assert.That(_session.IsToolUnlocked(GoldTon.ToolId.Hands), Is.True);
            Assert.That(_session.IsToolUnlocked(GoldTon.ToolId.Pan), Is.True);
            Assert.That(_session.IsToolUnlocked(GoldTon.ToolId.Shovel), Is.False);
            Assert.That(_session.IsToolUnlocked(GoldTon.ToolId.Ejector), Is.False, "The ejector opens only after 1 kg.");
            Assert.That(_session.IsToolUnlocked(GoldTon.ToolId.Hydromonitor), Is.False, "The hydromonitor opens only after 1 kg.");
            Assert.That(_session.IsSluiceUnlocked, Is.False);

            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo("0,0"));
            Assert.That(_root.Q<Label>("total-goal").text, Is.EqualTo("/ 1 000 г"));
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo("0"));
            Assert.That(_root.Q("slot-item-1").ClassListContains("selected"), Is.True);
            Assert.That(_root.Q("slot-item-2").ClassListContains("selected"), Is.False);
            Assert.That(_root.Q("slot-item-3").ClassListContains("selected"), Is.False);
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.True, "The shovel slot starts locked.");
            Assert.That(_root.Q("slot-item-4").ClassListContains("locked"), Is.True);
            Assert.That(_root.Q("hint-card").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(_root.Q("crosshair-hand").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(_root.Q("ring-mount").style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(_root.Q("wash-label").style.display.value, Is.EqualTo(DisplayStyle.None));
        }

        [UnityTest]
        public IEnumerator NuggetPickup_CreditsGoldAndUpdatesHud()
        {
            NuggetView first = _session.Nuggets[0];
            long goldDg = first.GoldDg;
            Assert.That(goldDg, Is.EqualTo(25L));

            Assert.That(_session.TryCollectNugget(first), Is.True);
            Assert.That(_session.TryCollectNugget(first), Is.False, "A nugget can be collected only once.");

            Assert.That(_session.TotalGoldDg, Is.EqualTo(goldDg));
            Assert.That(_session.Coins, Is.EqualTo(goldDg));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo("2,5"));
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo("25"));
            Assert.That(first.gameObject.activeSelf, Is.False);

            yield return null;

            Length fillWidth = _root.Q("total-fill").style.width.value;
            Assert.That(fillWidth.unit, Is.EqualTo(LengthUnit.Percent));
            Assert.That(fillWidth.value, Is.EqualTo(0.25f).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator DepletedCell_RemovesItsCollider_AndNeighboursStaySolid()
        {
            DepositView deposit = _session.Deposits[0];
            yield return null;

            Assert.That(deposit.IsCellSolid(0), Is.True, "A fresh cell must be solid.");
            Assert.That(deposit.IsCellSolid(1), Is.True);

            int guard = 0;
            while (!_session.GetCell(0, 0).IsEmpty && guard++ < 12)
            {
                Assert.That(_session.TakePanPortionFromCell(0, 0), Is.GreaterThan(0L));
                yield return null;
            }

            Assert.That(_session.GetCell(0, 0).IsEmpty, Is.True, "The cell must be dug out completely.");
            Assert.That(deposit.IsCellSolid(0), Is.False, "A dug-out cell must not keep a collider (no invisible floor).");
            Assert.That(deposit.IsCellSolid(1), Is.True, "Neighbouring cells with ore must stay solid.");

            Physics.SyncTransforms();
            Vector3 cellCenter = deposit.GetCellWorldPosition(0);
            RaycastHit[] hits = Physics.RaycastAll(new Ray(cellCenter + (Vector3.up * 2f), Vector3.down), 6f);
            bool hitsDeposit = false;
            for (int i = 0; i < hits.Length; i++)
            {
                DepositView hitDeposit = hits[i].collider.GetComponentInParent<DepositView>();
                if (hitDeposit == deposit)
                {
                    hitsDeposit = true;
                }
            }

            Assert.That(hitsDeposit, Is.False, "A downward ray over a dug-out cell must not hit the deposit.");

            // The next cell is still hit by a ray and maps to its own index.
            Vector3 neighbour = deposit.GetCellWorldPosition(1);
            RaycastHit[] neighbourHits = Physics.RaycastAll(new Ray(neighbour + (Vector3.up * 2f), Vector3.down), 6f);
            bool hitNeighbourIndex = false;
            for (int i = 0; i < neighbourHits.Length; i++)
            {
                if (neighbourHits[i].collider.GetComponentInParent<DepositView>() == deposit
                    && deposit.TryGetCellIndex(neighbourHits[i].point, out int cellIndex) && cellIndex == 1)
                {
                    hitNeighbourIndex = true;
                }
            }

            Assert.That(hitNeighbourIndex, Is.True, "A ray over a remaining cell must hit the deposit and resolve to that cell.");
        }

        [UnityTest]
        public IEnumerator ToolSelection_UpdatesSlotHighlight_AndSkipsLockedShovel()
        {
            _session.SelectTool(GoldTon.ToolId.Pan);
            Assert.That(_root.Q("slot-item-2").ClassListContains("selected"), Is.True);
            Assert.That(_root.Q("slot-item-1").ClassListContains("selected"), Is.False);

            // The shovel is locked until goal 2: cycling from the pan goes back to hands, selecting the shovel is ignored.
            _session.CycleTool(1);
            Assert.That(_session.SelectedTool, Is.EqualTo(GoldTon.ToolId.Hands), "A locked shovel is skipped by cycling.");
            Assert.That(_root.Q("slot-item-1").ClassListContains("selected"), Is.True);

            _session.SelectTool(GoldTon.ToolId.Shovel);
            Assert.That(_session.SelectedTool, Is.EqualTo(GoldTon.ToolId.Hands), "Selecting a locked tool does nothing.");
            Assert.That(_root.Q("slot-item-3").ClassListContains("selected"), Is.False);

            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            Assert.That(_session.IsToolUnlocked(GoldTon.ToolId.Shovel), Is.True);
            Assert.That(_root.Q("slot-item-3").ClassListContains("locked"), Is.False, "Goal 2 unlocks the shovel slot.");
            Assert.That(_root.Q("slot-item-4").ClassListContains("locked"), Is.True);

            _session.SelectTool(GoldTon.ToolId.Shovel);
            Assert.That(_root.Q("slot-item-3").ClassListContains("selected"), Is.True);
            _session.CycleTool(1);
            Assert.That(_session.SelectedTool, Is.EqualTo(GoldTon.ToolId.Hands));
            Assert.That(_root.Q("slot-item-1").ClassListContains("selected"), Is.True);
            _session.CycleTool(-1);
            Assert.That(_session.SelectedTool, Is.EqualTo(GoldTon.ToolId.Shovel));
            Assert.That(_root.Q("slot-item-3").ClassListContains("selected"), Is.True);
            yield return null;
        }

        [UnityTest]
        public IEnumerator Act2Tools_UnlockAtOneKilogram_AndRespectMaterialRules()
        {
            // Close the Verkhovye goal chain (goals 3-7) through the public gameplay signals.
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            _session.Goals.RegisterSluiceInstalled();
            _session.Goals.RegisterWashedLoads(_session.Balance.GoalSluiceLoads);
            _session.Goals.RegisterPurchase();
            Assert.That(_session.TakePanPortionFromCell(3, 0), Is.GreaterThan(0L));
            _session.Goals.RegisterSkillPointsSpent(1);
            long remaining = _session.Balance.GoalGoldDg - _session.TotalGoldDg;
            if (remaining > 0L)
            {
                _session.CreditGold(remaining);
            }

            yield return null;
            Assert.That(_session.Goals.IsCompleted(6), Is.True);
            Assert.That(_root.Q("slot-item-4").ClassListContains("locked"), Is.False, "Goal 7 unlocks the ejector slot.");
            Assert.That(_root.Q("slot-item-5").ClassListContains("locked"), Is.False, "Goal 7 unlocks the hydromonitor slot.");
            Assert.That(_root.Q("slot-item-6").ClassListContains("locked"), Is.True, "Act 3/4 slots stay locked.");

            _session.SelectTool(ToolId.Ejector);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Ejector));
            Assert.That(_root.Q("slot-item-4").ClassListContains("selected"), Is.True);
            _session.CycleTool(1);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Hydromonitor));
            _session.CycleTool(1);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Hands));
            _session.CycleTool(-1);
            Assert.That(_session.SelectedTool, Is.EqualTo(ToolId.Hydromonitor));

            // Clay: the pan refuses, the shovel refuses until softened; outright nothing takes hard clay.
            Assert.That(_session.TakePanPortionFromCell(4, 0), Is.EqualTo(0L));
            Assert.That(_session.TakeShovelLoadFromCell(4, 0, out int taken), Is.EqualTo(0L));
            Assert.That(taken, Is.EqualTo(0));
            Assert.That(_session.TakeEjectorPortionFromCell(4, 0, out _), Is.EqualTo(0L));

            // Loose pebbles: the pan works and the ejector takes exactly one portion.
            Assert.That(_session.TakePanPortionFromCell(6, 0), Is.GreaterThan(0L), "Loose pebbles can still be panned.");
            int pebblesBefore = _session.GetCell(6, 1).PortionsRemaining;
            Assert.That(_session.TakeEjectorPortionFromCell(6, 1, out bool fromRich), Is.GreaterThan(0L));
            Assert.That(fromRich, Is.False);
            Assert.That(_session.GetCell(6, 1).PortionsRemaining, Is.EqualTo(pebblesBefore - 1));

            // The hydromonitor burst softens several clay cells at once; the shovel then bites (up to 2 portions).
            int softened = _session.SoftenCellsInRadius(4, _session.Deposits[4].GetCellWorldPosition(0), _session.Balance.HydromonitorBurstRadiusMeters);
            Assert.That(softened, Is.GreaterThanOrEqualTo(2));
            Assert.That(_session.Goals.IsCompleted(7), Is.True, "Goal 8 completes on the first softened cell.");
            long load = _session.TakeShovelLoadFromCell(4, 0, out taken);
            Assert.That(load, Is.GreaterThan(0L));
            Assert.That(taken, Is.InRange(1, 2));
            Assert.That(_session.TakePanPortionFromCell(4, 0), Is.EqualTo(0L), "The pan still refuses softened clay.");
            Assert.That(_root.Q<Label>("context-hint").text, Does.StartWith("Эжектор (4) у воды"));

            // Durations come from BalanceConfig (no tool-speed bonus invested in this run).
            Assert.That(_session.HydromonitorSoftenSeconds, Is.EqualTo(_session.Balance.HydromonitorSoftenSeconds).Within(0.001f));
            Assert.That(_session.EjectorSuckSeconds, Is.EqualTo(_session.Balance.EjectorSuckSeconds).Within(0.001f));
            Assert.That(_session.EjectorBlowSeconds, Is.EqualTo(_session.Balance.EjectorBlowSeconds).Within(0.001f));
        }

        [UnityTest]
        public IEnumerator SluiceFlow_InstallDigWashCollectAndRemove()
        {
            PlayModeTestUtils.UnlockShovelAndSluice(_session);
            long goldBefore = _session.TotalGoldDg;
            long coinsBefore = _session.Coins;

            // Build mode: install on the second pad.
            Assert.That(_session.TryEnterBuildMode(), Is.True);
            Assert.That(_session.IsBuildMode, Is.True);
            Assert.That(_session.Anchors[1].transform.Find("Highlight").gameObject.activeSelf, Is.True);

            _session.SetBuildPreview(_session.Anchors[1]);
            Assert.That(_session.TryInstallSluice(_session.Anchors[1]), Is.True);
            Assert.That(_session.IsSluiceInstalled, Is.True);
            Assert.That(_session.IsBuildMode, Is.False);
            Assert.That(_session.InstalledPad, Is.EqualTo(_session.Anchors[1]));
            Assert.That(_session.Anchors[1].IsOccupied, Is.True);
            Assert.That(_session.SluiceView.transform.Find("Installed").gameObject.activeSelf, Is.True);
            Assert.That(_session.SluiceView.transform.Find("Ghost").gameObject.activeSelf, Is.False);
            Assert.That(_session.Anchors[1].transform.Find("Highlight").gameObject.activeSelf, Is.False);
            Assert.That(_session.TryEnterBuildMode(), Is.False, "Build mode must be refused when the sluice is already installed.");

            // Dig five shovel loads from the west deposit.
            long firstLoadDg = 0L;
            long expectedDugDg = 0L;
            int cellIndex = 0;
            for (int i = 0; i < 5; i++)
            {
                while (cellIndex < 50 && _session.GetCell(0, cellIndex).IsEmpty)
                {
                    cellIndex++;
                }

                Assert.That(cellIndex, Is.LessThan(50));
                DepositCell before = _session.GetCell(0, cellIndex);
                long loadDg = _session.TakeShovelLoadFromCell(0, cellIndex, out int portionsTaken);
                Assert.That(loadDg, Is.GreaterThan(0L));
                Assert.That(portionsTaken, Is.InRange(1, 2));
                Assert.That(_session.GetCell(0, cellIndex).PortionsRemaining, Is.EqualTo(before.PortionsRemaining - portionsTaken));
                if (i == 0)
                {
                    firstLoadDg = loadDg;
                }

                expectedDugDg += loadDg;
                Assert.That(_session.TryAddSluiceLoad(loadDg), Is.True);
            }

            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(5));
            Assert.That(_session.SluiceCycle.IsFull, Is.True);
            Assert.That(_session.TryAddSluiceLoad(100L), Is.False, "A full sluice must reject a sixth load.");
            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(5));
            Assert.That(_session.SluiceCycle.State, Is.EqualTo(SluiceState.Washing));
            Assert.That(_session.SluiceCycle.ActiveLoadGoldDg, Is.EqualTo(firstLoadDg));

            // Speed up washing: first load becomes ready after 12 game seconds.
            Time.timeScale = 20f;
            float timeoutAt = Time.realtimeSinceStartup + 15f;
            while (_session.SluiceCycle.ConcentrateDg < firstLoadDg && Time.realtimeSinceStartup < timeoutAt)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.That(_session.SluiceCycle.ConcentrateDg, Is.EqualTo(firstLoadDg));
            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(5));
            Assert.That(_session.CanRemoveSluiceNow(), Is.False, "The sluice cannot be removed while loads remain.");

            // Remove mode refuses non-empty sluice.
            _session.EnterRemoveMode();
            Assert.That(_session.IsRemoveMode, Is.True);
            Assert.That(_session.TryRemoveInstalledSluice(), Is.False);
            Assert.That(_session.IsSluiceInstalled, Is.True);
            _session.CancelModes();
            Assert.That(_session.IsRemoveMode, Is.False);

            // Collect the first washed load.
            long collectedDg = _session.CollectSluiceConcentrate();
            Assert.That(collectedDg, Is.EqualTo(firstLoadDg));
            Assert.That(_session.TotalGoldDg, Is.EqualTo(goldBefore + firstLoadDg));
            Assert.That(_session.Coins, Is.EqualTo(coinsBefore + firstLoadDg));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo(HudFormatting.FormatGrams(_session.TotalGoldDg)));
            Assert.That(_root.Q<Label>("coins-value").text, Is.EqualTo(HudFormatting.FormatInteger(_session.Coins)));
            Assert.That(_session.SluiceCycle.LoadCount, Is.EqualTo(4));
            Assert.That(_session.SluiceCycle.IsFull, Is.False);
            Assert.That(_session.SluiceCycle.CanAcceptLoad, Is.True);

            // The second load is already washing; finish all remaining loads.
            yield return null;
            Time.timeScale = 40f;
            timeoutAt = Time.realtimeSinceStartup + 20f;
            while (_session.SluiceCycle.ConcentrateDg < (expectedDugDg - firstLoadDg) && Time.realtimeSinceStartup < timeoutAt)
            {
                yield return null;
            }

            Time.timeScale = 1f;
            Assert.That(_session.SluiceCycle.ConcentrateDg, Is.EqualTo(expectedDugDg - firstLoadDg));
            Assert.That(_session.SluiceCycle.State, Is.EqualTo(SluiceState.Ready));

            long restDg = _session.CollectSluiceConcentrate();
            Assert.That(restDg, Is.EqualTo(expectedDugDg - firstLoadDg));
            Assert.That(_session.TotalGoldDg, Is.EqualTo(goldBefore + expectedDugDg));
            Assert.That(_session.Coins, Is.EqualTo(coinsBefore + expectedDugDg));
            Assert.That(_session.SluiceCycle.IsEmpty, Is.True);
            Assert.That(_session.SluiceCycle.State, Is.EqualTo(SluiceState.Empty));
            Assert.That(_session.CollectSluiceConcentrate(), Is.EqualTo(0L));
            Assert.That(_root.Q<Label>("total-value").text, Is.EqualTo(HudFormatting.FormatGrams(_session.TotalGoldDg)));
            Assert.That(_session.Goals.IsCompleted(2), Is.True, "5 washed loads complete goal 3.");

            // Now the empty sluice can be removed; the pad becomes free.
            Assert.That(_session.CanRemoveSluiceNow(), Is.True);
            _session.EnterRemoveMode();
            Assert.That(_session.IsRemoveMode, Is.True);
            Assert.That(_session.TryRemoveInstalledSluice(), Is.True);
            Assert.That(_session.IsSluiceInstalled, Is.False);
            Assert.That(_session.IsRemoveMode, Is.False);
            Assert.That(_session.Anchors[1].IsOccupied, Is.False);
            Assert.That(_session.SluiceView.transform.Find("Installed").gameObject.activeSelf, Is.False);

            // And it can be placed on another pad again.
            Assert.That(_session.TryEnterBuildMode(), Is.True);
            Assert.That(_session.Anchors[0].transform.Find("Highlight").gameObject.activeSelf, Is.True);
            Assert.That(_session.TryInstallSluice(_session.Anchors[0]), Is.True);
            Assert.That(_session.InstalledPad, Is.EqualTo(_session.Anchors[0]));
            Assert.That(_session.IsSluiceInstalled, Is.True);

            yield return null;
        }

        [UnityTest]
        public IEnumerator HudEvents_RenderAndClearHintCards()
        {
            // Pause gameplay ticking so the external HUD snapshots are not replaced by PlayerTools each frame.
            _session.enabled = false;

            var buildState = new HudState(
                hintKind: HudHintKind.Simple,
                hintStatus: "Режим строительства",
                hintRows: new[]
                {
                    new HudHintRow(
                        HudHintSegment.KeyText("ЛКМ", "поставить"),
                        HudHintSegment.Separator("·"),
                        HudHintSegment.KeyText("ПКМ", "отмена"))
                });
            _session.ReportHudState(buildState);
            yield return null;

            VisualElement card = _root.Q("hint-card");
            Assert.That(card.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(card.ClassListContains("is-simple"), Is.True);
            Assert.That(card.ClassListContains("has-status"), Is.True);
            Assert.That(CollectLabelTexts(card), Does.Contain("Режим строительства"));
            Assert.That(CollectLabelTexts(card), Does.Contain("ЛКМ"));
            Assert.That(CollectLabelTexts(card), Does.Contain("поставить"));
            Assert.That(CollectLabelTexts(card), Does.Contain("ПКМ"));
            Assert.That(CollectLabelTexts(card), Does.Contain("отмена"));

            var sluiceState = new HudState(
                isRingVisible: true,
                ringProgress: 0.5f,
                hintKind: HudHintKind.Sluice,
                hintTitleMain: "ЖЕЛОБ",
                hintTitleRest: "· загрузки 3/5",
                hintStatus: "Промывается 2,4 г · осталось 6 с",
                hintProgress: 0.52f,
                hintRows: new[]
                {
                    new HudHintRow(HudHintSegment.KeyText("E", "Забрать концентрат · 11,8 г"))
                });
            _session.ReportHudState(sluiceState);
            yield return null;

            card = _root.Q("hint-card");
            Assert.That(card.style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(card.ClassListContains("is-sluice"), Is.True);
            Assert.That(CollectLabelTexts(card), Does.Contain("ЖЕЛОБ"));
            Assert.That(CollectLabelTexts(card), Does.Contain("· загрузки 3/5"));
            Assert.That(CollectLabelTexts(card), Does.Contain("Промывается 2,4 г · осталось 6 с"));
            Assert.That(CollectLabelTexts(card), Does.Contain("E"));
            Assert.That(CollectLabelTexts(card), Does.Contain("Забрать концентрат · 11,8 г"));
            Assert.That(_root.Q("ring-mount").style.display.value, Is.EqualTo(DisplayStyle.Flex));
            Assert.That(card.Q(className: "hint-progress-fill"), Is.Not.Null);

            _session.ReportHudState(HudState.Idle);
            yield return null;
            Assert.That(card.style.display.value, Is.EqualTo(DisplayStyle.None));
            Assert.That(_root.Q("ring-mount").style.display.value, Is.EqualTo(DisplayStyle.None));

            _session.enabled = true;
        }

        private static string[] CollectLabelTexts(VisualElement root)
        {
            var labels = root.Query<Label>().ToList();
            var texts = new string[labels.Count];
            for (int i = 0; i < labels.Count; i++)
            {
                texts[i] = labels[i].text;
            }

            return texts;
        }
    }
}
