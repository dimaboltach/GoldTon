using System;
using GoldTon.Deposits;
using GoldTon.Economy;
using GoldTon.UI;
using GoldTon.Washing;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;

namespace GoldTon.Tests.EditMode
{
    public sealed class EconomyRulesTests
    {
        [Test]
        public void CalculateCreditedDg_WithoutBonuses_ReturnsBase ()
        {
            Assert.That(EconomyRules.CalculateCreditedDg(24, 0, false), Is.EqualTo(24));
            Assert.That(EconomyRules.CalculateCreditedDg(0, 0, false), Is.EqualTo(0));
            Assert.That(EconomyRules.CalculateCreditedDg(-5, 0, false), Is.EqualTo(0));
        }

        [Test]
        public void CalculateCreditedDg_AppliesBonusAdditivelyAndRoundsHalfUp ()
        {
            Assert.That(EconomyRules.CalculateCreditedDg(200, 1600, false), Is.EqualTo(232));
            Assert.That(EconomyRules.CalculateCreditedDg(35, 1000, false), Is.EqualTo(39));
            Assert.That(EconomyRules.CalculateCreditedDg(5, 1000, false), Is.EqualTo(6));
        }

        [Test]
        public void CalculateCreditedDg_AppliesFeverLastWithHalfUpRounding ()
        {
            Assert.That(EconomyRules.CalculateCreditedDg(15, 0, true), Is.EqualTo(23));
            Assert.That(EconomyRules.CalculateCreditedDg(23, 0, true), Is.EqualTo(35));
            Assert.That(EconomyRules.CalculateCreditedDg(24, 0, true), Is.EqualTo(36));
            Assert.That(EconomyRules.CalculateCreditedDg(20, 1600, true), Is.EqualTo(35));
            Assert.That(EconomyRules.CalculateCreditedDg(15, 1600, true), Is.EqualTo(26));
            Assert.That(EconomyRules.CalculateCreditedDg(25, 1600, true), Is.EqualTo(44));
        }

        [Test]
        public void CalculateCreditedDg_PositiveBaseNeverCreditsLessThanOneDg ()
        {
            Assert.That(EconomyRules.CalculateCreditedDg(1, 0, false), Is.EqualTo(1));
            Assert.That(EconomyRules.CalculateCreditedDg(1, 5000, true), Is.EqualTo(2));
        }

        [Test]
        public void CalculateCreditedDg_NegativeBonus_Throws ()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => EconomyRules.CalculateCreditedDg(10, -1, false));
        }

        [Test]
        public void CalculateDurationSeconds_UsesAdditiveSpeedFormula ()
        {
            Assert.That(EconomyRules.CalculateDurationSeconds(7f, 0), Is.EqualTo(7f).Within(0.0001f));
            Assert.That(EconomyRules.CalculateDurationSeconds(7f, 1600), Is.EqualTo(7f / 1.16f).Within(0.0001f));
            Assert.That(EconomyRules.CalculateDurationSeconds(12f, 2000), Is.EqualTo(10f).Within(0.0001f));
            Assert.Throws<ArgumentOutOfRangeException>(() => EconomyRules.CalculateDurationSeconds(0f, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => EconomyRules.CalculateDurationSeconds(7f, -100));
        }

        [Test]
        public void CalculateXpFromGold_FloorsTenthsOfGram ()
        {
            Assert.That(EconomyRules.CalculateXpFromGold(0), Is.EqualTo(0));
            Assert.That(EconomyRules.CalculateXpFromGold(9), Is.EqualTo(0));
            Assert.That(EconomyRules.CalculateXpFromGold(10), Is.EqualTo(1));
            Assert.That(EconomyRules.CalculateXpFromGold(19), Is.EqualTo(1));
            Assert.That(EconomyRules.CalculateXpFromGold(10000), Is.EqualTo(1000));
            Assert.That(EconomyRules.CalculateXpFromGold(-10), Is.EqualTo(0));
        }

        [Test]
        public void GoldLedger_AutoSellsOneGramAsTenCoins ()
        {
            var ledger = new GoldLedger();
            Assert.That(ledger.AddGold(10), Is.EqualTo(10));
            Assert.That(ledger.TotalGoldDg, Is.EqualTo(10));
            Assert.That(ledger.Coins, Is.EqualTo(10));

            ledger.AddGold(25);
            Assert.That(ledger.TotalGoldDg, Is.EqualTo(35));
            Assert.That(ledger.Coins, Is.EqualTo(35));

            ledger.AddGold(0);
            Assert.That(ledger.TotalGoldDg, Is.EqualTo(35));
            Assert.Throws<ArgumentOutOfRangeException>(() => ledger.AddGold(-1));
        }
    }

    public sealed class BalanceConfigTests
    {
        [Test]
        public void Defaults_MatchStageOneNumbers ()
        {
            BalanceConfig balance = ScriptableObject.CreateInstance<BalanceConfig>();
            Assert.That(balance.GoalGoldDg, Is.EqualTo(10000));
            Assert.That(balance.WalkSpeed, Is.EqualTo(4.16f), "+30 % character speed (feedback 16.12.2026).");
            Assert.That(balance.WaterWalkSpeed, Is.EqualTo(3.12f));
            Assert.That(balance.JumpHeightMeters, Is.EqualTo(0.75f));
            Assert.That(balance.EyeHeight, Is.EqualTo(1.65f));
            Assert.That(balance.FieldOfView, Is.InRange(70f, 80f));
            Assert.That(balance.PanPortionKg, Is.EqualTo(3f));
            Assert.That(balance.PanWashSeconds, Is.EqualTo(7f));
            Assert.That(balance.ShovelLoadKg, Is.EqualTo(10f));
            Assert.That(balance.ShovelDigSeconds, Is.EqualTo(1.2f));
            Assert.That(balance.ShovelRangeMeters, Is.EqualTo(2.2f));
            Assert.That(balance.ShovelLoadPortions, Is.EqualTo(2));
            Assert.That(balance.DepositColumns, Is.EqualTo(10));
            Assert.That(balance.DepositRows, Is.EqualTo(5));
            Assert.That(balance.DepositColumns * balance.DepositRows, Is.InRange(35, 50));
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
            Assert.That(balance.XpPerNugget, Is.EqualTo(20));
            Assert.That(balance.XpFirstToolUse, Is.EqualTo(30));
            Assert.That(balance.XpRichNest, Is.EqualTo(50));
            Assert.That(balance.XpFishBase, Is.EqualTo(40));
            Assert.That(balance.XpCloseVerkhovye, Is.EqualTo(100));
            Assert.That(balance.FishCatchWindowSeconds, Is.EqualTo(10f));
            Assert.That(balance.FeverSeconds, Is.EqualTo(20f));
            Assert.That(balance.CrownSpeedBonusBp, Is.EqualTo(3000));
            Assert.That(balance.CrownBreathBonusBp, Is.EqualTo(3500));
            Assert.That(balance.MaxHeaps, Is.EqualTo(3));
        }
    }

    public sealed class DepositGridTests
    {
        private static BalanceConfig CreateBalance ()
        {
            return ScriptableObject.CreateInstance<BalanceConfig>();
        }

        [Test]
        public void Create_FromBalance_GeneratesCellsInConfiguredRanges ()
        {
            BalanceConfig balance = CreateBalance();
            DepositGrid grid = DepositGrid.Create(balance.DepositColumns, balance.DepositRows, 101, balance);

            Assert.That(grid.Columns, Is.EqualTo(10));
            Assert.That(grid.Rows, Is.EqualTo(5));
            Assert.That(grid.CellCount, Is.EqualTo(50));

            long expectedTotal = 0L;
            for (int i = 0; i < grid.CellCount; i++)
            {
                DepositCell cell = grid.GetCell(i);
                Assert.That(cell.PortionsRemaining, Is.InRange(balance.CellPortionsMin, balance.CellPortionsMax));
                Assert.That(cell.PortionGoldDg, Is.InRange(balance.CellPortionGoldMinDg, balance.CellPortionGoldMaxDg));
                expectedTotal += cell.GoldRemainingDg;
            }

            Assert.That(grid.RemainingGoldDg, Is.EqualTo(expectedTotal));
            Assert.That(grid.IsEmpty, Is.False);
        }

        [Test]
        public void SameSeed_IsDeterministic_DifferentSeed_Differs ()
        {
            BalanceConfig balance = CreateBalance();
            DepositGrid first = DepositGrid.Create(6, 4, 101, balance);
            DepositGrid second = DepositGrid.Create(6, 4, 101, balance);
            DepositGrid other = DepositGrid.Create(6, 4, 202, balance);

            bool anyDifferent = false;
            for (int i = 0; i < first.CellCount; i++)
            {
                Assert.That(second.GetCell(i).PortionsRemaining, Is.EqualTo(first.GetCell(i).PortionsRemaining));
                Assert.That(second.GetCell(i).PortionGoldDg, Is.EqualTo(first.GetCell(i).PortionGoldDg));
                if (other.GetCell(i).PortionGoldDg != first.GetCell(i).PortionGoldDg
                    || other.GetCell(i).PortionsRemaining != first.GetCell(i).PortionsRemaining)
                {
                    anyDifferent = true;
                }
            }

            Assert.That(anyDifferent, Is.True);
        }

        [Test]
        public void TakePanPortion_RemovesOnePortionAndReturnsItsGold ()
        {
            var grid = new DepositGrid(1, 1, 7, 3, 3, 20, 20);
            DepositCell before = grid.GetCell(0);

            long goldDg = grid.TakePanPortion(0);

            Assert.That(goldDg, Is.EqualTo(before.PortionGoldDg));
            Assert.That(grid.GetCell(0).PortionsRemaining, Is.EqualTo(before.PortionsRemaining - 1));
            Assert.That(grid.RemainingGoldDg, Is.EqualTo((before.PortionsRemaining - 1) * before.PortionGoldDg));
        }

        [Test]
        public void ReturnPortion_RestoresTakenPortionAndGold ()
        {
            var grid = new DepositGrid(1, 1, 7, 3, 3, 20, 20);
            long initialGold = grid.RemainingGoldDg;

            long taken = grid.TakePanPortion(0);
            Assert.That(grid.GetCell(0).PortionsRemaining, Is.EqualTo(2));
            Assert.That(grid.RemainingGoldDg, Is.EqualTo(initialGold - taken));

            grid.ReturnPortion(0);
            Assert.That(grid.GetCell(0).PortionsRemaining, Is.EqualTo(3));
            Assert.That(grid.RemainingGoldDg, Is.EqualTo(initialGold));

            Assert.Throws<ArgumentOutOfRangeException>(() => grid.ReturnPortion(5));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.ReturnPortion(-1));
        }

        [Test]
        public void TakeShovelLoad_TakesTwoPortionsAndAllowsOnePortionTail ()
        {
            var grid = new DepositGrid(1, 1, 7, 3, 3, 20, 20);

            long firstLoad = grid.TakeShovelLoad(0, 2, out int firstTaken);
            Assert.That(firstTaken, Is.EqualTo(2));
            Assert.That(firstLoad, Is.EqualTo(40));
            Assert.That(grid.GetCell(0).PortionsRemaining, Is.EqualTo(1));

            long tailLoad = grid.TakeShovelLoad(0, 2, out int tailTaken);
            Assert.That(tailTaken, Is.EqualTo(1));
            Assert.That(tailLoad, Is.EqualTo(20));
            Assert.That(grid.IsEmpty, Is.True);

            long emptyLoad = grid.TakeShovelLoad(0, 2, out int emptyTaken);
            Assert.That(emptyTaken, Is.EqualTo(0));
            Assert.That(emptyLoad, Is.EqualTo(0));
        }

        [Test]
        public void PanAndShovel_ExtractExactlyStoredGold ()
        {
            BalanceConfig balance = CreateBalance();
            DepositGrid grid = DepositGrid.Create(6, 4, 303, balance);
            long initialGold = grid.RemainingGoldDg;
            long extracted = 0L;
            int mode = 0;

            while (!grid.IsEmpty)
            {
                for (int cellIndex = 0; cellIndex < grid.CellCount; cellIndex++)
                {
                    if (grid.GetCell(cellIndex).IsEmpty)
                    {
                        continue;
                    }

                    if ((mode % 2) == 0)
                    {
                        extracted += grid.TakePanPortion(cellIndex);
                    }
                    else
                    {
                        extracted += grid.TakeShovelLoad(cellIndex, 2, out _);
                    }

                    mode++;
                }
            }

            Assert.That(extracted, Is.EqualTo(initialGold));
            Assert.That(grid.RemainingGoldDg, Is.EqualTo(0));
            Assert.That(grid.IsEmpty, Is.True);
            for (int i = 0; i < grid.CellCount; i++)
            {
                Assert.That(grid.GetCell(i).PortionsRemaining, Is.EqualTo(0));
            }
        }

        [Test]
        public void InvalidCellIndex_Throws ()
        {
            var grid = new DepositGrid(2, 2, 1, 2, 2, 20, 20);
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.GetCell(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.TakePanPortion(4));
            Assert.Throws<ArgumentOutOfRangeException>(() => grid.TakeShovelLoad(0, 0, out _));
        }
    }

    public sealed class SluiceCycleTests
    {
        [Test]
        public void NewCycle_IsEmpty ()
        {
            var cycle = new SluiceCycle(5, 12f);
            Assert.That(cycle.Capacity, Is.EqualTo(5));
            Assert.That(cycle.LoadCount, Is.EqualTo(0));
            Assert.That(cycle.IsEmpty, Is.True);
            Assert.That(cycle.IsFull, Is.False);
            Assert.That(cycle.CanAcceptLoad, Is.True);
            Assert.That(cycle.IsWashing, Is.False);
            Assert.That(cycle.State, Is.EqualTo(SluiceState.Empty));
            Assert.That(cycle.ConcentrateDg, Is.EqualTo(0));
        }

        [Test]
        public void TryAddLoad_AcceptsFiveLoads_RejectsSixthAndNonPositive ()
        {
            var cycle = new SluiceCycle(5, 12f);
            for (int i = 0; i < 5; i++)
            {
                Assert.That(cycle.TryAddLoad(40 + i), Is.True);
            }

            Assert.That(cycle.LoadCount, Is.EqualTo(5));
            Assert.That(cycle.IsFull, Is.True);
            Assert.That(cycle.CanAcceptLoad, Is.False);
            Assert.That(cycle.TryAddLoad(99), Is.False);
            Assert.That(cycle.LoadCount, Is.EqualTo(5));
            Assert.That(new SluiceCycle(5, 12f).TryAddLoad(0), Is.False);
            Assert.That(new SluiceCycle(5, 12f).TryAddLoad(-10), Is.False);
        }

        [Test]
        public void Tick_WashesLoadsSequentially ()
        {
            var cycle = new SluiceCycle(5, 12f);
            cycle.TryAddLoad(40);
            cycle.TryAddLoad(50);

            Assert.That(cycle.State, Is.EqualTo(SluiceState.Washing));
            Assert.That(cycle.ActiveLoadGoldDg, Is.EqualTo(40));
            Assert.That(cycle.ActiveRemainingSeconds, Is.EqualTo(12f).Within(0.0001f));

            cycle.Tick(5f);
            Assert.That(cycle.ActiveLoadGoldDg, Is.EqualTo(40));
            Assert.That(cycle.ActiveRemainingSeconds, Is.EqualTo(7f).Within(0.0001f));
            Assert.That(cycle.ConcentrateDg, Is.EqualTo(0));

            cycle.Tick(6.9f);
            Assert.That(cycle.ActiveLoadGoldDg, Is.EqualTo(40));
            Assert.That(cycle.ConcentrateDg, Is.EqualTo(0));

            cycle.Tick(0.2f);
            Assert.That(cycle.ConcentrateDg, Is.EqualTo(40));
            Assert.That(cycle.ActiveLoadGoldDg, Is.EqualTo(50));
            Assert.That(cycle.ActiveRemainingSeconds, Is.EqualTo(12f).Within(0.0001f));
            Assert.That(cycle.State, Is.EqualTo(SluiceState.Washing));

            cycle.Tick(12f);
            Assert.That(cycle.ConcentrateDg, Is.EqualTo(90));
            Assert.That(cycle.IsWashing, Is.False);
            Assert.That(cycle.State, Is.EqualTo(SluiceState.Ready));
        }

        [Test]
        public void TryCollect_TakesOnlyWashedGold_AndKeepsCurrentProgress ()
        {
            var cycle = new SluiceCycle(5, 12f);
            cycle.TryAddLoad(40);
            cycle.TryAddLoad(50);

            cycle.Tick(12f);
            cycle.Tick(6f);
            Assert.That(cycle.ActiveRemainingSeconds, Is.EqualTo(6f).Within(0.0001f));

            bool collectedResult = cycle.TryCollect(out long collectedDg);
            Assert.That(collectedResult, Is.True);
            Assert.That(collectedDg, Is.EqualTo(40));
            Assert.That(cycle.ConcentrateDg, Is.EqualTo(0));
            Assert.That(cycle.LoadCount, Is.EqualTo(1));
            Assert.That(cycle.ActiveLoadGoldDg, Is.EqualTo(50));
            Assert.That(cycle.ActiveRemainingSeconds, Is.EqualTo(6f).Within(0.0001f));
            Assert.That(cycle.CanAcceptLoad, Is.True);

            Assert.That(cycle.TryCollect(out long nothingDg), Is.False);
            Assert.That(nothingDg, Is.EqualTo(0));

            cycle.Tick(5.9f);
            Assert.That(cycle.IsWashing, Is.True);
            cycle.Tick(0.2f);
            Assert.That(cycle.IsWashing, Is.False);
            Assert.That(cycle.State, Is.EqualTo(SluiceState.Ready));
            Assert.That(cycle.TryCollect(out long secondDg), Is.True);
            Assert.That(secondDg, Is.EqualTo(50));
            Assert.That(cycle.IsEmpty, Is.True);
            Assert.That(cycle.State, Is.EqualTo(SluiceState.Empty));
        }

        [Test]
        public void Tick_ReportsVisibleChangesOnWholeSecondBoundariesAndCompletion ()
        {
            var cycle = new SluiceCycle(5, 12f);
            Assert.That(cycle.Tick(1f), Is.False);

            cycle.TryAddLoad(40);
            Assert.That(cycle.Tick(0.05f), Is.False);
            Assert.That(cycle.Tick(1f), Is.True);
            Assert.That(cycle.Tick(0.05f), Is.False);
            Assert.That(cycle.Tick(11f), Is.True);
            Assert.That(cycle.Tick(1f), Is.False);
        }
    }

    public sealed class InteractionAndHudTests
    {
        [Test]
        public void HorizontalDistanceAndPickupRadius_UseXZOnly ()
        {
            var player = new Vector3(1f, 0f, 1f);
            var nugget = new Vector3(4f, 0.5f, 5f);
            Assert.That(InteractionRules.HorizontalDistance(player, nugget), Is.EqualTo(5f).Within(0.0001f));
            Assert.That(InteractionRules.CanPickupNugget(player, new Vector3(2.8f, 0f, 1f), 1.8f), Is.True);
            Assert.That(InteractionRules.CanPickupNugget(player, new Vector3(2.81f, 0f, 1f), 1.8f), Is.False);
            Assert.That(InteractionRules.IsWithinRange(2.2f, 2.2f), Is.True);
            Assert.That(InteractionRules.IsWithinRange(2.21f, 2.2f), Is.False);
        }

        [Test]
        public void WaterArea_MeasuresDistanceInXZToRiverRectangle ()
        {
            var area = new WaterArea(new Vector2(3f, 7f), new Vector2(30f, 9f));
            Assert.That(area.HorizontalDistance(new Vector3(0f, 1f, 5f)), Is.EqualTo(0f).Within(0.0001f));
            Assert.That(area.HorizontalDistance(new Vector3(0f, 0f, -0.5f)), Is.EqualTo(3f).Within(0.0001f));
            Assert.That(area.IsNear(new Vector3(0f, 0f, -0.5f), 3f), Is.True);
            Assert.That(area.IsNear(new Vector3(0f, 0f, -0.51f), 3f), Is.False);
            Assert.That(area.IsNear(new Vector3(-15f, 0f, 1.5f), 3.2f), Is.True);
            Assert.That(area.IsNear(new Vector3(-15f, 0f, 1.5f), 3.1f), Is.False);
            Assert.That(area.ContainsXz(new Vector3(18f, 0f, 11.5f)), Is.True);
            Assert.That(area.ContainsXz(new Vector3(18.1f, 0f, 11.5f)), Is.False);
        }

        [Test]
        public void HudFormatting_UsesCommaForTenthsAndSpacesForThousands ()
        {
            Assert.That(HudFormatting.FormatGrams(0), Is.EqualTo("0,0"));
            Assert.That(HudFormatting.FormatGrams(1), Is.EqualTo("0,1"));
            Assert.That(HudFormatting.FormatGrams(1284), Is.EqualTo("128,4"));
            Assert.That(HudFormatting.FormatGrams(10000), Is.EqualTo("1 000,0"));
            Assert.That(HudFormatting.FormatGrams(12345), Is.EqualTo("1 234,5"));
            Assert.That(HudFormatting.FormatInteger(0), Is.EqualTo("0"));
            Assert.That(HudFormatting.FormatInteger(1280), Is.EqualTo("1 280"));
            Assert.That(HudFormatting.FormatInteger(1000), Is.EqualTo("1 000"));
        }

        [Test]
        public void HudState_HasSamePresentation_ComparesTextRowsAndRingTolerance ()
        {
            var first = new HudState(
                isRingVisible: true,
                ringProgress: 0.5f,
                hintKind: HudHintKind.Simple,
                hintStatus: "Режим строительства",
                hintRows: new[]
                {
                    new HudHintRow(HudHintSegment.KeyText("ЛКМ", "поставить"), HudHintSegment.Separator("·"), HudHintSegment.KeyText("ПКМ", "отмена"))
                });
            var same = new HudState(
                isRingVisible: true,
                ringProgress: 0.501f,
                hintKind: HudHintKind.Simple,
                hintStatus: "Режим строительства",
                hintRows: new[]
                {
                    new HudHintRow(HudHintSegment.KeyText("ЛКМ", "поставить"), HudHintSegment.Separator("·"), HudHintSegment.KeyText("ПКМ", "отмена"))
                });
            var differentText = new HudState(
                isRingVisible: true,
                ringProgress: 0.5f,
                hintKind: HudHintKind.Simple,
                hintStatus: "Режим строительства",
                hintRows: new[]
                {
                    new HudHintRow(HudHintSegment.KeyText("ЛКМ", "поставить"), HudHintSegment.Separator("·"), HudHintSegment.KeyText("ПКМ", "отмена!"))
                });
            var differentRing = new HudState(isRingVisible: true, ringProgress: 0.7f);

            Assert.That(HudState.HasSamePresentation(first, same), Is.True);
            Assert.That(HudState.HasSamePresentation(first, differentText), Is.False);
            Assert.That(HudState.HasSamePresentation(first, differentRing), Is.False);
        }
    }
}
