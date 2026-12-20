using System.Collections.Generic;
using System.IO;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Progression;
using GoldTon.Save;
using NUnit.Framework;
using UnityEngine;

namespace GoldTon.Tests.EditMode
{
    public sealed class ProgressionTests
    {
        private static BalanceConfig CreateBalance()
        {
            return ScriptableObject.CreateInstance<BalanceConfig>();
        }

        [Test]
        public void Levels_OneToTwenty_GrantSixPointsPerLevel_AndCapAtMax()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            var levels = new List<int>();
            progression.LevelGained += levels.Add;

            Assert.That(progression.Level, Is.EqualTo(1));
            Assert.That(progression.MaxLevel, Is.EqualTo(20));
            progression.AddXp(1299);
            Assert.That(progression.Level, Is.EqualTo(5));
            Assert.That(progression.EarnedPoints, Is.EqualTo(4 * PlayerProgression.PointsPerLevel));
            progression.AddXp(1);
            Assert.That(progression.Level, Is.EqualTo(6));
            Assert.That(progression.EarnedPoints, Is.EqualTo(5 * PlayerProgression.PointsPerLevel));
            Assert.That(levels, Is.EqualTo(new[] { 2, 3, 4, 5, 6 }));

            progression.AddXp(500000);
            Assert.That(progression.Level, Is.EqualTo(20));
            Assert.That(progression.IsMaxLevel, Is.True);
            Assert.That(PlayerProgression.PointsPerLevel, Is.EqualTo(6));
            Assert.That(progression.EarnedPoints, Is.EqualTo(19 * PlayerProgression.PointsPerLevel), "Levels 2..20 give 6 points each (114 total) — enough to max all 111 skill points.");
            Assert.That(progression.Xp, Is.EqualTo(70000), "XP is capped at the last threshold.");
            progression.AddXp(100);
            Assert.That(progression.EarnedPoints, Is.EqualTo(114));
        }

        [Test]
        public void GoldXp_IsOnePerFullGram_WithFractionalCarry()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            ledger.AddGold(105L);
            var progression = new PlayerProgression(balance, ledger);
            progression.AddGoldXp(105L);
            Assert.That(progression.Xp, Is.EqualTo(10));
            ledger.AddGold(45L);
            progression.AddGoldXp(ledger.TotalGoldDg);
            Assert.That(progression.Xp, Is.EqualTo(15));
        }

        [Test]
        public void Upgrades_FourteenCards_OneHundredSixtyEightLevels_WithBonuses()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            Assert.That(PlayerProgression.UpgradeCount, Is.EqualTo(14));
            Assert.That(PlayerProgression.TotalUpgradePurchases, Is.EqualTo(168), "14 cards x 12 levels each.");
            Assert.That(PlayerProgression.GetUpgradeDef(10).Name, Is.EqualTo("Прыжок"));
            Assert.That(PlayerProgression.GetUpgradeDef(11).Name, Is.EqualTo("Бег"));
            Assert.That(PlayerProgression.GetUpgradeDef(10).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(PlayerProgression.GetUpgradeDef(11).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(PlayerProgression.GetUpgradeDef(0).Name, Is.EqualTo("Кирка"));
            Assert.That(PlayerProgression.GetUpgradeDef(0).Tab, Is.EqualTo(UpgradeTab.Tools));
            Assert.That(PlayerProgression.GetUpgradeDef(6).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(PlayerProgression.GetUpgradeDef(12).TabName, Is.EqualTo("Удача"));
            Assert.That(PlayerProgression.GetUpgradeDef(2).Name, Is.EqualTo("Динамит"));
            Assert.That(PlayerProgression.GetUpgradeDef(4).Name, Is.EqualTo("Резак"));
            Assert.That(PlayerProgression.GetUpgradeDef(8).Name, Is.EqualTo("Дробилка"));
            Assert.That(PlayerProgression.GetUpgradeDef(8).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(PlayerProgression.GetUpgradeDef(9).Name, Is.EqualTo("Рюкзак"));
            Assert.That(PlayerProgression.GetUpgradeDef(9).TabName, Is.EqualTo("Снаряжение"));
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                Assert.That(PlayerProgression.GetUpgradeDef(i).Id, Is.Not.EqualTo("shovel"), "The shovel was removed in v2.23.");
            }

            Assert.That(progression.BackpackCapacity, Is.EqualTo(80), "Base backpack holds 80 ore pieces (small on purpose: trips to the crusher are part of the loop).");

            ledger.AddGoldSold(100000L); // sells gold: 100 000 dg = 10 kg -> 10 000 coins
            Assert.That(ledger.Coins, Is.EqualTo(10000L), "1 kg of gold (10 000 dg) pays 1 000 coins.");
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(24), "Prices are in money coins, not grams of gold.");
            Assert.That(progression.TryBuyUpgrade(0), Is.True);
            Assert.That(progression.GetUpgradeLevel(0), Is.EqualTo(1));
            Assert.That(progression.PickPowerBp, Is.EqualTo(1000));
            Assert.That(progression.PickRadiusBp, Is.EqualTo(600));
            Assert.That(progression.GetToolPowerBp(ToolId.Pick), Is.EqualTo(1000));
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(32), "Each next level costs x1.35 more (24 -> 32).");

            // Buy the pick to max: 12 levels, then the card is maxed out.
            for (int i = 0; i < 11; i++)
            {
                Assert.That(progression.TryBuyUpgrade(0), Is.True, "Pick level " + (i + 2) + " must be buyable.");
            }

            Assert.That(progression.GetUpgradeLevel(0), Is.EqualTo(12));
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(-1));
            Assert.That(progression.TryBuyUpgrade(0), Is.False);
            Assert.That(progression.GetToolPowerBp(ToolId.Pick), Is.EqualTo(12000), "+10 % pick power per level for 12 levels.");

            Assert.That(progression.TryBuyUpgrade(2), Is.True, "Dynamite card (index 2).");
            Assert.That(progression.DynamiteRadiusBp, Is.EqualTo(800), "Dynamite radius +8 % per level after the v2.23 nerf.");
            Assert.That(progression.DynamiteCooldownReductionBp, Is.EqualTo(600));
            Assert.That(progression.TryBuyUpgrade(6), Is.True, "Lamp card (index 6).");
            Assert.That(progression.VeinGoldBp, Is.EqualTo(600));
            Assert.That(progression.SenseRadiusBp, Is.EqualTo(1000));
            Assert.That(progression.TryBuyUpgrade(12), Is.True, "Luck card (index 12).");
            Assert.That(progression.RockGoldBp, Is.EqualTo(600));
            Assert.That(progression.TotalUpgradeLevels, Is.EqualTo(15), "Pick 12 + dynamite 1 + lamp 1 + luck 1.");
            Assert.That(progression.TryBuyUpgrade(9), Is.True, "Backpack card (index 9).");
            Assert.That(progression.BackpackCapacity, Is.EqualTo(110), "Each backpack level adds 30 pieces after the v2.23 nerf.");
            Assert.That(progression.GetUpgradePrice(9), Is.EqualTo(23), "Backpack card grows x1.3 per level (18 -> 23).");
            Assert.That(progression.TotalUpgradeLevels, Is.EqualTo(16));
            Assert.That(progression.TryBuyUpgrade(14), Is.False, "Unknown card index.");

            // Jackhammer, drill and crusher cards.
            Assert.That(progression.TryBuyUpgrade(1), Is.True, "Jackhammer card.");
            Assert.That(progression.JackhammerSpeedBp, Is.EqualTo(700), "Jackhammer bonuses nerfed to +7 % speed/power.");
            Assert.That(progression.JackhammerPowerBp, Is.EqualTo(700));
            Assert.That(progression.TryBuyUpgrade(3), Is.True, "Drill card.");
            Assert.That(progression.DrillSpeedBp, Is.EqualTo(700));
            Assert.That(progression.DrillPowerBp, Is.EqualTo(500));
            Assert.That(progression.TryBuyUpgrade(8), Is.True, "Crusher card.");
            Assert.That(progression.CrusherLevel, Is.EqualTo(1));
            Assert.That(progression.CrusherSpeedMultiplier, Is.EqualTo(1.25f).Within(0.0001f), "Crusher +25 % speed per level.");

            // Jump and run cards: +8 % jump height and +5 % run speed per level.
            Assert.That(progression.GetUpgradePrice(10), Is.EqualTo(27), "Jump card starts at 27 coins.");
            Assert.That(progression.TryBuyUpgrade(10), Is.True, "Jump card.");
            Assert.That(progression.JumpHeightBp, Is.EqualTo(800));
            Assert.That(progression.JumpHeightMultiplier, Is.EqualTo(1.08f).Within(0.0001f));
            Assert.That(progression.GetUpgradePrice(11), Is.EqualTo(30), "Run card starts at 30 coins.");
            Assert.That(progression.TryBuyUpgrade(11), Is.True, "Run card.");
            Assert.That(progression.RunSpeedBp, Is.EqualTo(500));
            Assert.That(progression.RunSpeedMultiplier, Is.EqualTo(1.05f).Within(0.0001f));
            Assert.That(progression.WalkSpeedBp, Is.EqualTo(500), "Run adds +5 % to walk/run speed on its own.");

            // Heavy tool penalty is softened by the boots upgrade; boots + run speed stack in WalkSpeedBp.
            Assert.That(progression.HeavyToolMultiplier(ToolId.Cutter, 0.78f), Is.EqualTo(0.78f).Within(0.001f));
            Assert.That(progression.TryBuyUpgrade(7), Is.True);
            Assert.That(progression.HeavyToolMultiplier(ToolId.Cutter, 0.78f), Is.EqualTo(1f - (0.22f * 0.85f)).Within(0.001f));
            Assert.That(progression.WalkSpeedBp, Is.EqualTo(1100), "Boots (+6 %) and Run (+5 %) stack.");
            Assert.That(progression.WalkSpeedMultiplier, Is.EqualTo(1.11f).Within(0.0001f));

            // Backpack card goes to level 12: 80 + 12 x 30 = 440 ore pieces.
            Assert.That(progression.GetUpgradeMaxLevel(9), Is.EqualTo(12));
            Assert.That(progression.GetUpgradeMaxLevel(0), Is.EqualTo(12), "All cards now have 12 levels (up from 5).");
            for (int i = 0; i < 11; i++)
            {
                Assert.That(progression.TryBuyUpgrade(9), Is.True, "Backpack level " + (i + 2) + " must be buyable.");
            }

            Assert.That(progression.GetUpgradeLevel(9), Is.EqualTo(12));
            Assert.That(progression.BackpackCapacity, Is.EqualTo(440), "Max backpack holds 440 ore pieces (12 levels).");
            Assert.That(progression.GetUpgradePrice(9), Is.EqualTo(-1), "Backpack card is maxed at level 12.");
            Assert.That(progression.TryBuyUpgrade(9), Is.False);

            // Unique findings give permanent boosts through the artifact mask.
            Assert.That(progression.PickPowerBp, Is.EqualTo(12000));
            progression.SetArtifactMask(1 << 0);
            Assert.That(progression.PickPowerBp, Is.EqualTo(12800), "Golden pick finding adds +8 % pick power.");
            progression.SetArtifactMask((1 << 0) | (1 << 7));
            Assert.That(progression.XpBonusBp, Is.EqualTo(1000), "Wisdom ingot finding adds +10 % XP.");
        }

        [Test]
        public void Skills_InvestResetAndCrowns_Work()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            progression.AddXp(1950); // level 7: 6 levels x 6 = 36 points
            Assert.That(progression.Level, Is.EqualTo(7));
            Assert.That(progression.FreePoints, Is.EqualTo(36));
            Assert.That(progression.IsCrownAvailable(4), Is.False, "A crown needs 4 points in its branch.");
            Assert.That(progression.TryInvestSkill(4), Is.False);

            Assert.That(progression.TryInvestSkill(1), Is.True, "Крепкий замах rank 1.");
            Assert.That(progression.ToolSpeedSkillBp, Is.EqualTo(800));
            Assert.That(progression.ToolPowerSkillBp, Is.EqualTo(600));
            Assert.That(progression.GetToolSpeedBp(ToolId.Pick), Is.EqualTo(800));
            Assert.That(progression.TryInvestSkill(0), Is.True);
            Assert.That(progression.TryInvestSkill(2), Is.True);
            Assert.That(progression.TryInvestSkill(3), Is.True);
            Assert.That(progression.BranchPoints(0), Is.EqualTo(4));
            Assert.That(progression.IsCrownAvailable(4), Is.True);
            Assert.That(progression.TryInvestSkill(4), Is.True);
            Assert.That(progression.IsCrownLearned(4), Is.True);
            Assert.That(progression.FreePoints, Is.EqualTo(31));
            Assert.That(progression.TryInvestSkill(4), Is.False, "Crown is one-time.");

            // Passive effects: pickup, gold, XP bonus, sense, nugget chance.
            Assert.That(progression.PickupRadiusBp, Is.EqualTo(1200));
            Assert.That(progression.RockGoldBp, Is.EqualTo(200));
            Assert.That(progression.TryInvestSkill(5), Is.True);
            Assert.That(progression.SenseRadiusBp, Is.EqualTo(2000));
            Assert.That(progression.TryResetSkills(), Is.True);
            Assert.That(progression.FreePoints, Is.EqualTo(36));
            Assert.That(progression.GetSkillRank(0), Is.EqualTo(0));
            Assert.That(progression.TryInvestSkill(9), Is.False, "Crown unavailable after reset.");

            progression.GrantBonusPoint();
            Assert.That(progression.EarnedPoints, Is.EqualTo(37));
        }

        [Test]
        public void Skills_HaveFiveRanks_WithRisingPointCosts()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            progression.AddXp(50000); // level 18: 17 levels x 6 = 102 points
            int startPoints = progression.FreePoints;
            Assert.That(startPoints, Is.EqualTo(102));
            Assert.That(PlayerProgression.GetSkillDef(0).MaxRank, Is.EqualTo(5), "Passive skills have 5 ranks, like upgrade cards.");
            Assert.That(PlayerProgression.GetSkillDef(4).MaxRank, Is.EqualTo(1), "Crowns stay one-time.");
            Assert.That(PlayerProgression.GetSkillDef(5).MaxRank, Is.EqualTo(5));

            int[] costs = { 1, 1, 2, 2, 3 };
            int spent = 0;
            for (int rank = 0; rank < 5; rank++)
            {
                Assert.That(progression.GetNextSkillCost(0), Is.EqualTo(costs[rank]), $"Rank {rank + 1} cost.");
                Assert.That(PlayerProgression.PassiveRankCost(rank), Is.EqualTo(costs[rank]));
                Assert.That(progression.TryInvestSkill(0), Is.True);
                spent += costs[rank];
            }

            Assert.That(progression.GetSkillRank(0), Is.EqualTo(5));
            Assert.That(progression.FreePoints, Is.EqualTo(startPoints - spent), "Rising costs are charged from the point pool.");
            Assert.That(progression.GetNextSkillCost(0), Is.EqualTo(0), "No next rank after 5.");
            Assert.That(progression.TryInvestSkill(0), Is.False);
            Assert.That(progression.PickupRadiusBp, Is.EqualTo(5 * 1200), "Rank 5 gives +60 % pickup radius.");

            Assert.That(progression.TryResetSkills(), Is.True);
            Assert.That(progression.FreePoints, Is.EqualTo(startPoints), "Reset refunds all spent points.");
            Assert.That(progression.GetSkillRank(0), Is.EqualTo(0));

            // Not enough points for a 2-point rank: the skill refuses and reports the cost.
            var poor = new PlayerProgression(balance, new GoldLedger());
            poor.RestoreState(0, 2, 1, 0, 0, null, null); // exactly 1 point for the edge case below
            Assert.That(poor.FreePoints, Is.EqualTo(1));
            Assert.That(poor.TryInvestSkill(1), Is.True, "Rank 1 costs 1 point.");
            Assert.That(poor.FreePoints, Is.EqualTo(0));
            Assert.That(poor.GetNextSkillCost(1), Is.EqualTo(1));
            Assert.That(poor.CanInvestSkill(1, out string reason), Is.False);
            Assert.That(reason, Is.EqualTo("Нет свободных очков"));
        }

        [Test]
        public void HudFormatting_ShowsGoldInKilograms_AndMoneyInCoins()
        {
            // v2.30: 1 displayed kg = 10 dg, so gold is shown in whole kilograms and even the smallest positive
            // amount reads "1 кг" (no more awkward "0,001 кг"); 1 kg still pays 1 coin, keeping prices unchanged.
            Assert.That(GoldTon.UI.HudFormatting.DgPerKilogram, Is.EqualTo(10L));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(0L), Is.EqualTo("0 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(1L), Is.EqualTo("1 кг"), "Smallest positive amount is a whole kilogram.");
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(5L), Is.EqualTo("1 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(9L), Is.EqualTo("1 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(10L), Is.EqualTo("1 кг"), "10 dg = 1 kg.");
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(14L), Is.EqualTo("1 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(15L), Is.EqualTo("2 кг"), "Rounded half up to whole kilograms.");
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(240L), Is.EqualTo("24 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(300L), Is.EqualTo("30 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(10000L), Is.EqualTo("1 000 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(200000L), Is.EqualTo("20 000 кг"), "One full truck = 20 000 displayed kg.");
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKg(600000L), Is.EqualTo("60 000 кг"), "The finale = three trucks = 60 000 kg.");
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKgNumber(0L), Is.EqualTo("0"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKgNumber(136L), Is.EqualTo("14"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldKgNumber(300080L), Is.EqualTo("30 008"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(240L), Is.EqualTo("24 кг"), "Legacy alias also shows kilograms.");
            Assert.That(GoldTon.UI.HudFormatting.FormatMoney(0L), Is.EqualTo("0"));
            Assert.That(GoldTon.UI.HudFormatting.FormatMoney(24L), Is.EqualTo("24"));
            Assert.That(GoldTon.UI.HudFormatting.FormatMoney(30566L), Is.EqualTo("30 566"));
            Assert.That(EconomyRules.GoldToMoney(10L), Is.EqualTo(1L), "1 displayed kg (10 dg) = 1 coin.");
            Assert.That(EconomyRules.GoldToMoney(10000L), Is.EqualTo(1000L), "Prices and economy stay unchanged: 1 000 kg = 1 000 coins.");
            Assert.That(EconomyRules.GoldToMoney(4L), Is.EqualTo(0L));
            Assert.That(EconomyRules.GoldToMoney(5L), Is.EqualTo(1L), "Rounded half up.");
        }

        [Test]
        public void Goals_CompleteStrictlyInOrder_WithRetroactiveCredit()
        {
            BalanceConfig balance = CreateBalance();
            var goals = new GoalSystem(balance);
            var completed = new List<int>();
            goals.GoalCompleted += completed.Add;

            GoalView first = goals.GetCurrentGoal();
            Assert.That(first.Number, Is.EqualTo(1));
            Assert.That(first.Total, Is.EqualTo(11));
            Assert.That(first.Title, Is.EqualTo("Первый удар"));

            // Gold earned before the first strike is credited retroactively for goal 2.
            goals.RegisterTotalGold(300);
            Assert.That(completed, Is.Empty, "Goal 2 waits for the first broken block.");
            goals.RegisterBlocks(1);
            Assert.That(completed, Is.EqualTo(new[] { 0, 1 }), "First strike completes goal 1, retroactive gold completes goal 2.");
            Assert.That(goals.ActiveIndex, Is.EqualTo(2));
            Assert.That(goals.GetCurrentGoal().Title, Is.EqualTo("Золотая жила"));

            goals.RegisterVeinVoxels(1);
            Assert.That(goals.ActiveIndex, Is.EqualTo(3));
            Assert.That(goals.GetCurrentGoal().Title, Is.EqualTo("Тайны внутри"));
            goals.RegisterCavesOpened(1);
            Assert.That(goals.ActiveIndex, Is.EqualTo(4));
            goals.RegisterArtifactsFound(1);
            Assert.That(goals.ActiveIndex, Is.EqualTo(5));

            goals.RegisterDepth(2.5f);
            Assert.That(goals.ActiveIndex, Is.EqualTo(5), "2.5 m is not deep enough for the 5 m goal.");
            Assert.That(goals.GetCurrentGoal().Progress, Is.EqualTo(0.5f).Within(0.001f));
            Assert.That(goals.GetCurrentGoal().ProgressText, Is.EqualTo("глубина 2,5 / 5,0 м"));
            goals.RegisterDepth(5.1f);
            Assert.That(goals.ActiveIndex, Is.EqualTo(6));
            Assert.That(goals.GetCurrentGoal().Title, Is.EqualTo("Тонна"), "v2.30: the 1 000 kg goal is titled «Тонна».");
            Assert.That(goals.GetCurrentGoal().ProgressText, Is.EqualTo("30 кг / 1 000 кг"), "Gold is shown in whole kilograms.");

            goals.RegisterTotalGold(10000);
            Assert.That(goals.ActiveIndex, Is.EqualTo(7));
            Assert.That(goals.GetCurrentGoal().Title, Is.EqualTo("Кристаллы"));
            goals.RegisterCrystalVoxels(4);
            Assert.That(goals.ActiveIndex, Is.EqualTo(7));
            goals.RegisterCrystalVoxels(5);
            Assert.That(goals.ActiveIndex, Is.EqualTo(8));
            Assert.That(goals.GetCurrentGoal().Title, Is.EqualTo("Коллекционер"));
            goals.RegisterArtifactsFound(2);
            Assert.That(goals.ActiveIndex, Is.EqualTo(8), "Two findings are not enough for the collector goal.");
            goals.RegisterArtifactsFound(3);
            Assert.That(goals.ActiveIndex, Is.EqualTo(9));
            Assert.That(goals.GetCurrentGoal().Title, Is.EqualTo("Сердце горы"));

            goals.RegisterHeartBroken();
            Assert.That(goals.AllDone, Is.False, "The Heart is the mid-game milestone; the finale is three full trucks.");
            Assert.That(goals.CompletedCount, Is.EqualTo(10));
            Assert.That(goals.GetCurrentGoal().Title, Is.EqualTo("Три фуры"));
            Assert.That(goals.GetCurrentGoal().Number, Is.EqualTo(11));
            goals.RegisterShippedGold(GoalSystem.TruckGoldDg);
            Assert.That(goals.AllDone, Is.False, "One truck (20 000 kg) is not enough.");
            Assert.That(goals.GetCurrentGoal().Progress, Is.EqualTo(1f / 3f).Within(0.001f));
            Assert.That(goals.FullTrucks, Is.EqualTo(1));
            Assert.That(goals.GetCurrentGoal().ProgressText, Does.Contain("20 000 кг из 60 000 кг"));
            goals.RegisterShippedGold(GoalSystem.FinaleGoldDg - 1L);
            Assert.That(goals.AllDone, Is.False, "A tiny bit short of 60 000 kg is still not the finale.");
            goals.RegisterShippedGold(GoalSystem.FinaleGoldDg);
            Assert.That(goals.AllDone, Is.True);
            Assert.That(goals.CompletedCount, Is.EqualTo(11));
            Assert.That(goals.FullTrucks, Is.EqualTo(3));
            Assert.That(goals.GetCurrentGoal().AllDone, Is.True);
            Assert.That(goals.GetCurrentGoal().ProgressText, Does.Contain("вода"));
        }

        [Test]
        public void Economy_FullUpgradeSet_IsAMultiHourGoal_BackedByPlentyOfGoldInTheMountain()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(24), "Pick starts at 24 coins — the cheap first upgrade path.");
            Assert.That(progression.GetUpgradePrice(1), Is.EqualTo(420), "Jackhammer starts at 420 coins (5x the old 84).");
            Assert.That(progression.GetUpgradePrice(3), Is.EqualTo(900), "Drill starts at 900 coins (over 4x the old 210).");
            Assert.That(progression.GetUpgradePrice(4), Is.EqualTo(1800), "Cutter starts at 1 800 coins (5x the old 360) for the Heart.");
            Assert.That(progression.GetUpgradePrice(8), Is.EqualTo(60), "Crusher card starts at 60 coins.");
            Assert.That(progression.GetUpgradeLevel(1), Is.EqualTo(0), "The jackhammer is locked until its card is bought.");

            // Tool price ladder: the pick's whole 12-level path is much cheaper than the jackhammer path, which in
            // turn is cheaper than the drill and the cutter.
            long pickPath = 0L, jackPath = 0L, drillPath = 0L, cutterPath = 0L;
            for (int level = 0; level < PlayerProgression.DefaultUpgradeMaxLevel; level++)
            {
                pickPath += (long)System.Math.Round(24 * System.Math.Pow(1.35, level));
                jackPath += (long)System.Math.Round(420 * System.Math.Pow(1.35, level));
                drillPath += (long)System.Math.Round(900 * System.Math.Pow(1.35, level));
                cutterPath += (long)System.Math.Round(1800 * System.Math.Pow(1.35, level));
            }

            Assert.That(pickPath, Is.LessThan(jackPath / 10L), "Maxing the pick is far cheaper than maxing the jackhammer.");
            Assert.That(jackPath, Is.LessThan(drillPath), "The drill path is more expensive than the jackhammer path.");
            Assert.That(drillPath, Is.LessThan(cutterPath), "The cutter is the most expensive tool path.");

            ledger.AddGoldSold(40000000L); // 4 000 kg of gold -> 4 000 000 coins, plenty for the whole 168-purchase shop
            long total = 0L;
            int purchases = 0;
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                int price;
                while ((price = progression.GetUpgradePrice(i)) >= 0)
                {
                    total += price;
                    Assert.That(progression.TryBuyUpgrade(i), Is.True);
                    purchases++;
                }
            }

            Assert.That(purchases, Is.EqualTo(PlayerProgression.TotalUpgradePurchases), "All 168 upgrades (14 cards x 12 levels) can be bought.");
            Assert.That(total, Is.EqualTo(360835L), "Full upgrade set costs 360 835 coins (x1.35 growth, backpack x1.3, 12 levels, steep tool bases).");
            Assert.That(progression.TotalUpgradeLevels, Is.EqualTo(168));
            Assert.That(progression.BackpackCapacity, Is.EqualTo(440), "Fully upgraded backpack holds 440 ore pieces.");
            Assert.That(progression.CrusherSpeedMultiplier, Is.EqualTo(4.0f).Within(0.0001f));

            var grid = new GoldTon.World.MountainGrid();
            Debug.Log($"[Economy] totalUpgradeCostCoins={total} mountainGoldDg={grid.InitialGoldDg} ratioKg={(grid.InitialGoldDg / (double)(total * EconomyRules.MoneyCoinDg)):0.00}");
            Assert.That(grid.InitialGoldDg, Is.GreaterThanOrEqualTo(total * EconomyRules.MoneyCoinDg * 8L), "The mountain holds far more gold than all upgrades cost in gold-equivalent: a real mountain to work through.");
            Assert.That(grid.InitialGoldDg, Is.LessThanOrEqualTo(total * EconomyRules.MoneyCoinDg * 160L), "The huge enlarged mountain is rich, but still a finite pile.");
        }

        [Test]
        public void UpgradeCards_HaveRoleLines_ForToolsAndGear()
        {
            Assert.That(PlayerProgression.GetUpgradeDef(0).Role, Does.Contain("Универсальная"));
            Assert.That(PlayerProgression.GetUpgradeDef(1).Role, Does.Contain("Твёрдое"));
            Assert.That(PlayerProgression.GetUpgradeDef(2).Role, Does.Contain("поштучно"));
            Assert.That(PlayerProgression.GetUpgradeDef(3).Role, Does.Contain("Жилы"));
            Assert.That(PlayerProgression.GetUpgradeDef(4).Role, Does.Contain("Сердце"));
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                Assert.That(PlayerProgression.GetUpgradeDef(i).Role, Is.Not.Null.And.Not.Empty, "Card " + i + " needs a role line.");
            }

            // Tool slots map to their upgrade cards (the card that unlocks them is not the slot index).
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Jackhammer), Is.EqualTo(1));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Dynamite), Is.EqualTo(2));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Drill), Is.EqualTo(3));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Cutter), Is.EqualTo(4));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Hands), Is.EqualTo(5));
            Assert.That(ToolCatalog.ToolForUpgradeCard(1), Is.EqualTo(ToolId.Jackhammer));
            Assert.That(ToolCatalog.ToolForUpgradeCard(2), Is.EqualTo(ToolId.Dynamite));
            Assert.That(ToolCatalog.ToolForUpgradeCard(4), Is.EqualTo(ToolId.Cutter));
            Assert.That(ToolCatalog.ToolForUpgradeCard(6), Is.Null, "Lamp is gear, not a tool slot.");
            Assert.That(ToolCatalog.ToolForUpgradeCard(8), Is.Null, "Crusher is a machine card, not a tool slot.");
            for (int t = 0; t < ToolCatalog.ToolCount; t++)
            {
                ToolId tool = (ToolId)t;
                Assert.That(ToolCatalog.ToolForUpgradeCard(ToolCatalog.UpgradeCardIndex(tool)), Is.EqualTo(tool));
            }
        }

        [Test]
        public void SaveStore_Version9_RoundTrip_MigratesV4V5V6V7V8_RejectsOldAndFutureVersions_AndFallsBackToBackup()
        {
            string directory = Path.Combine(Application.dataPath, "..", "Temp", "GoldTonSaveTests");
            if (Directory.Exists(directory)) Directory.Delete(directory, true);

            try
            {
                var store = new SaveStore(directory);
                Assert.That(SaveStore.CurrentVersion, Is.EqualTo(9));
                var data = new SaveData
                {
                    totalGoldDg = 12345L,
                    coins = 6789L,
                    level = 7,
                    xp = 2600,
                    earnedPoints = 36,
                    spentPoints = 2,
                    goldXpApplied = 1000,
                    upgradeLevels = new[] { 2, 1, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 2, 3 },
                    skillRanks = new[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    goalActiveIndex = 4,
                    goalCompleted = new[] { true, true, true, false, false, false, false, false, false, false },
                    mountainSeed = 424242,
                    mountainData = new byte[] { 0, 10, 2, 5, 9, 1 },
                    mountainOpenedCaveMask = 3,
                    mountainBlocksBroken = 42,
                    backpackCount = 37,
                    backpackGoldDg = 1234L,
                    dynamiteCharges = 5,
                    dynamiteBought = 7,
                    droppedOre = new[] { new DroppedOreSaveData { x = 1.5f, y = 2.5f, z = -3.5f, pieces = 9, goldDg = 777L } },
                    shippedGoldDg = 450000L,
                    godRestored = true,
                    finaleSeen = true,
                    introSeen = true,
                    tutorialStep = 3,
                    artifactCollected = new[] { true, false },
                    nuggetCollected = new[] { false, true },
                    toolUsed = new[] { true, true, false, true, false, true },
                    playerX = 1.5f,
                    playerY = 0.1f,
                    playerZ = -8f
                };
                Assert.That(store.Save(data), Is.True);
                SaveLoadResult loaded = store.Load();
                Assert.That(loaded.Loaded, Is.True);
                Assert.That(loaded.Data.totalGoldDg, Is.EqualTo(12345L));
                Assert.That(loaded.Data.coins, Is.EqualTo(6789L), "Money coins are saved as they are in v9.");
                Assert.That(loaded.Data.upgradeLevels[0], Is.EqualTo(2));
                Assert.That(loaded.Data.mountainData, Is.EqualTo(new byte[] { 0, 10, 2, 5, 9, 1 }));
                Assert.That(loaded.Data.mountainOpenedCaveMask, Is.EqualTo(3));
                Assert.That(loaded.Data.version, Is.EqualTo(9));
                Assert.That(loaded.Data.mountainSeed, Is.EqualTo(424242), "The mountain generation seed is persisted.");
                Assert.That(loaded.Data.dynamiteBought, Is.EqualTo(7), "The dynamite purchase counter is persisted.");
                Assert.That(loaded.Data.droppedOre.Length, Is.EqualTo(1));
                Assert.That(loaded.Data.droppedOre[0].pieces, Is.EqualTo(9));
                Assert.That(loaded.Data.droppedOre[0].goldDg, Is.EqualTo(777L));
                Assert.That(loaded.Data.backpackCount, Is.EqualTo(37));
                Assert.That(loaded.Data.backpackGoldDg, Is.EqualTo(1234L));
                Assert.That(loaded.Data.dynamiteCharges, Is.EqualTo(5));
                Assert.That(loaded.Data.upgradeLevels[9], Is.EqualTo(1));
                Assert.That(loaded.Data.shippedGoldDg, Is.EqualTo(450000L));
                Assert.That(loaded.Data.godRestored, Is.True);
                Assert.That(loaded.Data.finaleSeen, Is.True);
                Assert.That(loaded.Data.introSeen, Is.True);
                Assert.That(loaded.Data.tutorialStep, Is.EqualTo(3));

                // Backup fallback: a second save keeps the first as .bak; corrupting the primary loads the backup.
                data.totalGoldDg = 22222L;
                Assert.That(store.Save(data), Is.True);
                File.WriteAllText(store.SavePath, "{ broken json");
                SaveLoadResult backup = store.Load();
                Assert.That(backup.Loaded, Is.True);
                Assert.That(backup.UsedBackup, Is.True);
                Assert.That(backup.Data.totalGoldDg, Is.EqualTo(12345L));

                // Old river-era saves (v3) and future versions (v10) are rejected: a new game starts.
                store.Save(data);
                string json = File.ReadAllText(store.SavePath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 9", "\"version\": 3"));
                SaveLoadResult old = store.Load();
                Assert.That(old.Loaded, Is.False);
                Assert.That(old.Failed, Is.True, "A v3 save belongs to the river-era game and is rejected.");

                File.Delete(store.BackupPath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 9", "\"version\": 10"));
                SaveLoadResult future = store.Load();
                Assert.That(future.Loaded, Is.False);
                Assert.That(future.Failed, Is.True);

                // v7 -> v8 migration: removes the shovel card, remaps upgrades & toolUsed, adds crusher = 0 and
                // grants 6 skill points per level.
                File.Delete(store.BackupPath);
                var v7 = new SaveData
                {
                    version = 7,
                    level = 7,
                    earnedPoints = 6,
                    spentPoints = 2,
                    goalCompleted = new[] { true, false, false, false, false, false, false, false, false, false },
                    upgradeLevels = new[] { 2, 3, 1, 2, 3, 4, 1, 2, 3, 2, 3, 1, 2, 3 },
                    toolUsed = new[] { true, true, true, true, false, true, false },
                    backpackCount = 20,
                    coins = 500
                };
                File.WriteAllText(store.SavePath, JsonUtility.ToJson(v7, true));
                SaveLoadResult migratedV7 = store.Load();
                Assert.That(migratedV7.Loaded, Is.True);
                Assert.That(migratedV7.Data.version, Is.EqualTo(9));
                Assert.That(migratedV7.Data.mountainSeed, Is.EqualTo(0), "Migrated saves get a fresh random enlarged mountain.");
                Assert.That(migratedV7.Data.mountainData, Is.Empty);
                Assert.That(migratedV7.Data.upgradeLevels, Is.EqualTo(new[] { 2, 1, 2, 3, 4, 1, 2, 3, 0, 1, 2, 3, 2, 3 }), "v7 card indices are remapped; the removed shovel level is dropped and crusher starts at 0.");
                Assert.That(migratedV7.Data.toolUsed, Is.EqualTo(new[] { true, true, true, false, true, false }), "v7 toolUsed is remapped without the shovel.");
                Assert.That(migratedV7.Data.earnedPoints, Is.EqualTo(36), "Level 7 now earns 6 points per level (36).");
                Assert.That(migratedV7.Data.dynamiteCharges, Is.EqualTo(0));
                Assert.That(migratedV7.Data.backpackCount, Is.EqualTo(20));

                // v8 -> v9 migration: the voxel snapshot of the old mountain size is dropped (fresh enlarged mountain),
                // the dynamite purchase counter resets, while economy, upgrades and collected pickups survive.
                File.Delete(store.BackupPath);
                var v8 = new SaveData
                {
                    version = 8,
                    coins = 6789L,
                    level = 7,
                    upgradeLevels = new[] { 2, 1, 2, 3, 4, 1, 2, 3, 0, 1, 2, 3, 2, 3 },
                    goalCompleted = new[] { true, true, true, false, false, false, false, false, false, false },
                    mountainData = new byte[] { 0, 10, 2, 5, 9, 1 },
                    mountainOpenedCaveMask = 3,
                    mountainHeartBroken = true,
                    mountainBlocksBroken = 42,
                    mountainDeepestDepth = 12f,
                    dynamiteCharges = 5,
                    dynamiteBought = 3,
                    artifactCollected = new[] { true, false },
                    shippedGoldDg = 450000L,
                    tutorialStep = 3
                };
                File.WriteAllText(store.SavePath, JsonUtility.ToJson(v8, true));
                SaveLoadResult migratedV8 = store.Load();
                Assert.That(migratedV8.Loaded, Is.True);
                Assert.That(migratedV8.Data.version, Is.EqualTo(9));
                Assert.That(migratedV8.Data.mountainSeed, Is.EqualTo(0), "The old snapshot is replaced by a new random mountain.");
                Assert.That(migratedV8.Data.mountainData, Is.Empty, "The 52 x 38 x 52 m snapshot cannot fit the enlarged grid.");
                Assert.That(migratedV8.Data.mountainBlocksBroken, Is.EqualTo(0));
                Assert.That(migratedV8.Data.mountainHeartBroken, Is.False);
                Assert.That(migratedV8.Data.mountainOpenedCaveMask, Is.EqualTo(0));
                Assert.That(migratedV8.Data.dynamiteCharges, Is.EqualTo(5), "Bought dynamite charges survive.");
                Assert.That(migratedV8.Data.dynamiteBought, Is.EqualTo(0), "The dynamic price counters restart at base after migration.");
                Assert.That(migratedV8.Data.coins, Is.EqualTo(6789L));
                Assert.That(migratedV8.Data.artifactCollected[0], Is.True, "Collected findings survive the mountain regeneration.");
                Assert.That(migratedV8.Data.shippedGoldDg, Is.EqualTo(450000L));

                // v4 (before the backpack) migrates all the way to v9 with an empty backpack and an old-player intro skip.
                File.Delete(store.BackupPath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 9", "\"version\": 4"));
                SaveLoadResult migrated = store.Load();
                Assert.That(migrated.Loaded, Is.True, "A v4 save of the same mountain game keeps working.");
                Assert.That(migrated.Data.version, Is.EqualTo(9));
                Assert.That(migrated.Data.backpackCount, Is.EqualTo(0));
                Assert.That(migrated.Data.backpackGoldDg, Is.EqualTo(0L));
                Assert.That(migrated.Data.introSeen, Is.True);
                Assert.That(migrated.Data.shippedGoldDg, Is.EqualTo(0L), "A v4 save has no shipped gold.");
                Assert.That(migrated.Data.totalGoldDg, Is.EqualTo(22222L), "The v4 file was written from the latest test data (22 222 dg).");
                Assert.That(migrated.Data.coins, Is.EqualTo(678L), "Old dg-coins are re-based to money coins (/10) by the v6 -> v7 migration.");
                Assert.That(migrated.Data.tutorialStep, Is.EqualTo(4), "Old players skip the coach tips.");

                // v5 (backpack era, before the story) migrates to v8: keeps the backpack, skips the intro.
                File.Delete(store.BackupPath);
                string v5Json = json.Replace("\"version\": 9", "\"version\": 5")
                    .Replace("\"shippedGoldDg\": 450000", "\"shippedGoldDg\": 0")
                    .Replace("\"godRestored\": true", "\"godRestored\": false")
                    .Replace("\"finaleSeen\": true", "\"finaleSeen\": false")
                    .Replace("\"introSeen\": true", "\"introSeen\": false");
                File.WriteAllText(store.SavePath, v5Json);
                SaveLoadResult v5 = store.Load();
                Assert.That(v5.Loaded, Is.True);
                Assert.That(v5.Data.version, Is.EqualTo(9));
                Assert.That(v5.Data.introSeen, Is.True, "Old saves do not replay the intro film.");
                Assert.That(v5.Data.shippedGoldDg, Is.EqualTo(0L));
                Assert.That(v5.Data.godRestored, Is.False);
                Assert.That(v5.Data.backpackCount, Is.EqualTo(37), "The backpack survives the migration.");
                Assert.That(v5.Data.coins, Is.EqualTo(678L));
                Assert.That(v5.Data.tutorialStep, Is.EqualTo(4));

                // v6 (story era, coins still in dg) -> v8: coins are re-based (/10), everything else is kept.
                File.Delete(store.BackupPath);
                string v6Json = json.Replace("\"version\": 9", "\"version\": 6").Replace("\"tutorialStep\": 3", "\"tutorialStep\": 0");
                File.WriteAllText(store.SavePath, v6Json);
                SaveLoadResult v6 = store.Load();
                Assert.That(v6.Loaded, Is.True);
                Assert.That(v6.Data.version, Is.EqualTo(9));
                Assert.That(v6.Data.coins, Is.EqualTo(678L), "v6 coins were dg-scaled: 6789 dg -> 678 money coins.");
                Assert.That(v6.Data.shippedGoldDg, Is.EqualTo(450000L));
                Assert.That(v6.Data.godRestored, Is.True);
                Assert.That(v6.Data.introSeen, Is.True);
                Assert.That(v6.Data.tutorialStep, Is.EqualTo(4), "A v6 player does not get the coach tips again.");
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        [Test]
        public void DynamitePrice_RisesAfterEveryPurchase()
        {
            Assert.That(ToolCatalog.DynamitePrice(0), Is.EqualTo(30), "Base dynamite price is 30 coins.");
            Assert.That(ToolCatalog.DynamitePrice(1), Is.EqualTo(45), "After the first purchase the next charge costs 45.");
            Assert.That(ToolCatalog.DynamitePrice(2), Is.EqualTo(60));
            Assert.That(ToolCatalog.DynamitePrice(10), Is.EqualTo(180), "Every purchase adds 15 coins (dynamic price).");
            Assert.That(ToolCatalog.DynamitePrice(-5), Is.EqualTo(30));
        }
    }
}
