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
            Assert.That(progression.EarnedPoints, Is.EqualTo(19 * PlayerProgression.PointsPerLevel), "Levels 2..20 give 6 points each (114 total) — exactly the cost of the whole skill tree.");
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
        public void Upgrades_TwentyFourCards_TwoHundredEightyEightLevels_WithSeparateWeaponStats()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            Assert.That(PlayerProgression.UpgradeCount, Is.EqualTo(24));
            Assert.That(PlayerProgression.TotalUpgradePurchases, Is.EqualTo(288), "24 cards x 12 levels each.");
            Assert.That(PlayerProgression.MaxSkillPoints, Is.EqualTo(114));

            // v2.31 layout: every weapon has separate power / radius / speed cards.
            Assert.That(PlayerProgression.GetUpgradeDef(0).Name, Is.EqualTo("Кирка · Сила"));
            Assert.That(PlayerProgression.GetUpgradeDef(0).Tab, Is.EqualTo(UpgradeTab.Tools));
            Assert.That(PlayerProgression.GetUpgradeDef(0).Tool, Is.EqualTo(ToolId.Pick));
            Assert.That(PlayerProgression.GetUpgradeDef(0).Stat, Is.EqualTo(UpgradeStat.Power));
            Assert.That(PlayerProgression.GetUpgradeDef(1).Name, Is.EqualTo("Кирка · Радиус"));
            Assert.That(PlayerProgression.GetUpgradeDef(1).Stat, Is.EqualTo(UpgradeStat.Radius));
            Assert.That(PlayerProgression.GetUpgradeDef(2).Name, Is.EqualTo("Кирка · Скорость"));
            Assert.That(PlayerProgression.GetUpgradeDef(2).Stat, Is.EqualTo(UpgradeStat.Speed));
            Assert.That(PlayerProgression.GetUpgradeDef(3).Name, Is.EqualTo("Отбойник · Сила"));
            Assert.That(PlayerProgression.GetUpgradeDef(4).Name, Is.EqualTo("Отбойник · Радиус"));
            Assert.That(PlayerProgression.GetUpgradeDef(5).Name, Is.EqualTo("Отбойник · Скорость"));
            Assert.That(PlayerProgression.GetUpgradeDef(6).Name, Is.EqualTo("Динамит · Сила"));
            Assert.That(PlayerProgression.GetUpgradeDef(7).Name, Is.EqualTo("Динамит · Радиус"));
            Assert.That(PlayerProgression.GetUpgradeDef(8).Name, Is.EqualTo("Динамит · Перезарядка"));
            Assert.That(PlayerProgression.GetUpgradeDef(9).Name, Is.EqualTo("Бур · Сила"));
            Assert.That(PlayerProgression.GetUpgradeDef(10).Name, Is.EqualTo("Бур · Радиус"));
            Assert.That(PlayerProgression.GetUpgradeDef(11).Name, Is.EqualTo("Бур · Скорость"));
            Assert.That(PlayerProgression.GetUpgradeDef(12).Name, Is.EqualTo("Резак · Сила"));
            Assert.That(PlayerProgression.GetUpgradeDef(13).Name, Is.EqualTo("Резак · Радиус"));
            Assert.That(PlayerProgression.GetUpgradeDef(14).Name, Is.EqualTo("Резак · Скорость"));
            Assert.That(PlayerProgression.GetUpgradeDef(15).Name, Is.EqualTo("Ловкие руки"));
            Assert.That(PlayerProgression.GetUpgradeDef(16).Name, Is.EqualTo("Фонарь"));
            Assert.That(PlayerProgression.GetUpgradeDef(17).Name, Is.EqualTo("Крепкая обувь"));
            Assert.That(PlayerProgression.GetUpgradeDef(18).Name, Is.EqualTo("Дробилка"));
            Assert.That(PlayerProgression.GetUpgradeDef(18).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(PlayerProgression.GetUpgradeDef(19).Name, Is.EqualTo("Рюкзак"));
            Assert.That(PlayerProgression.GetUpgradeDef(19).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(PlayerProgression.GetUpgradeDef(20).Name, Is.EqualTo("Прыжок"));
            Assert.That(PlayerProgression.GetUpgradeDef(21).Name, Is.EqualTo("Бег"));
            Assert.That(PlayerProgression.GetUpgradeDef(22).TabName, Is.EqualTo("Удача"));
            Assert.That(PlayerProgression.GetUpgradeDef(23).TabName, Is.EqualTo("Удача"));
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                Assert.That(PlayerProgression.GetUpgradeDef(i).Id, Is.Not.EqualTo("shovel"), "The shovel was removed in v2.23.");
            }

            Assert.That(progression.BackpackCapacity, Is.EqualTo(80), "Base backpack holds 80 ore pieces (small on purpose: trips to the crusher are part of the loop).");
            ledger.AddGoldSold(200000L);
            Assert.That(ledger.Coins, Is.EqualTo(20000L), "1 kg of gold (10 dg) pays 1 coin.");

            // Pick: three independent cards — power 24, radius 16, speed 18.
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(24), "Pick power starts at 24 coins.");
            Assert.That(progression.GetUpgradePrice(1), Is.EqualTo(16), "Pick radius starts at 16 coins.");
            Assert.That(progression.GetUpgradePrice(2), Is.EqualTo(18), "Pick speed starts at 18 coins.");
            Assert.That(progression.TryBuyUpgrade(0), Is.True);
            Assert.That(progression.PickPowerBp, Is.EqualTo(1000));
            Assert.That(progression.PickRadiusBp, Is.EqualTo(0), "Power card no longer changes the radius: stats are separate.");
            Assert.That(progression.GetToolPowerBp(ToolId.Pick), Is.EqualTo(1000));
            Assert.That(progression.GetToolRadiusBp(ToolId.Pick), Is.EqualTo(0));
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(32), "Each next level costs x1.35 more (24 -> 32).");
            Assert.That(progression.TryBuyUpgrade(1), Is.True);
            Assert.That(progression.PickRadiusBp, Is.EqualTo(600));
            Assert.That(progression.GetToolRadiusBp(ToolId.Pick), Is.EqualTo(600));
            Assert.That(progression.TryBuyUpgrade(2), Is.True);
            Assert.That(progression.PickSpeedBp, Is.EqualTo(600));
            Assert.That(progression.GetToolSpeedBp(ToolId.Pick), Is.EqualTo(600));
            Assert.That(progression.DescribeUpgradeEffect(0, 1), Does.Contain("+10 %"));
            Assert.That(progression.DescribeUpgradeNext(1, 0), Does.Contain("+6 %"));
            Assert.That(progression.DescribeToolStats(ToolId.Pick), Does.Contain("Сила").And.Contain("Радиус").And.Contain("Удар").And.Contain("ПКМ"));

            // Max pick power only: radius and speed stay where they were.
            for (int i = 0; i < 11; i++)
            {
                Assert.That(progression.TryBuyUpgrade(0), Is.True, "Pick power level " + (i + 2) + " must be buyable.");
            }

            Assert.That(progression.GetUpgradeLevel(0), Is.EqualTo(12));
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(-1));
            Assert.That(progression.TryBuyUpgrade(0), Is.False);
            Assert.That(progression.GetToolPowerBp(ToolId.Pick), Is.EqualTo(12000), "+10 % pick power per level for 12 levels.");
            Assert.That(progression.GetUpgradeLevel(1), Is.EqualTo(1), "Radius card is untouched by power upgrades.");
            Assert.That(progression.GetUpgradeLevel(2), Is.EqualTo(1), "Speed card is untouched by power upgrades.");

            // Dynamite cards: power / radius / cooldown, the most expensive path in the shop.
            Assert.That(progression.GetUpgradePrice(6), Is.EqualTo(1700));
            Assert.That(progression.GetUpgradePrice(7), Is.EqualTo(1500));
            Assert.That(progression.GetUpgradePrice(8), Is.EqualTo(1400));
            Assert.That(progression.TryBuyUpgrade(6), Is.True);
            Assert.That(progression.DynamitePowerBp, Is.EqualTo(600));
            Assert.That(progression.GetToolPowerBp(ToolId.Dynamite), Is.EqualTo(600));
            Assert.That(progression.TryBuyUpgrade(7), Is.True);
            Assert.That(progression.DynamiteRadiusBp, Is.EqualTo(800));
            Assert.That(progression.TryBuyUpgrade(8), Is.True);
            Assert.That(progression.DynamiteCooldownReductionBp, Is.EqualTo(600));
            Assert.That(progression.DynamitePowerBp, Is.EqualTo(600), "Radius / cooldown cards do not change blast power.");

            // Jackhammer, drill and cutter cards.
            Assert.That(progression.TryBuyUpgrade(3), Is.True, "Jackhammer power card.");
            Assert.That(progression.TryBuyUpgrade(4), Is.True, "Jackhammer radius card.");
            Assert.That(progression.TryBuyUpgrade(5), Is.True, "Jackhammer speed card.");
            Assert.That(progression.JackhammerPowerBp, Is.EqualTo(700));
            Assert.That(progression.JackhammerRadiusBp, Is.EqualTo(500));
            Assert.That(progression.JackhammerSpeedBp, Is.EqualTo(700));
            Assert.That(progression.GetToolRadiusBp(ToolId.Jackhammer), Is.EqualTo(500));
            Assert.That(progression.TryBuyUpgrade(9), Is.True);
            Assert.That(progression.TryBuyUpgrade(10), Is.True);
            Assert.That(progression.TryBuyUpgrade(11), Is.True);
            Assert.That(progression.DrillPowerBp, Is.EqualTo(500));
            Assert.That(progression.DrillRadiusBp, Is.EqualTo(500));
            Assert.That(progression.DrillSpeedBp, Is.EqualTo(700));
            Assert.That(progression.TryBuyUpgrade(12), Is.True);
            Assert.That(progression.TryBuyUpgrade(13), Is.True);
            Assert.That(progression.TryBuyUpgrade(14), Is.True);
            Assert.That(progression.CutterPowerBp, Is.EqualTo(600));
            Assert.That(progression.CutterRadiusBp, Is.EqualTo(600));
            Assert.That(progression.CutterSpeedBp, Is.EqualTo(800));
            Assert.That(progression.GetToolPowerBp(ToolId.Cutter), Is.EqualTo(600), "The cutter now has its own power card.");
            Assert.That(progression.TryBuyUpgrade(15), Is.True, "Hands card.");
            Assert.That(progression.TryBuyUpgrade(16), Is.True, "Lamp card.");
            Assert.That(progression.VeinGoldBp, Is.EqualTo(600));
            Assert.That(progression.SenseRadiusBp, Is.EqualTo(1000));
            Assert.That(progression.TryBuyUpgrade(22), Is.True, "Luck card.");
            Assert.That(progression.RockGoldBp, Is.EqualTo(600));
            Assert.That(progression.TryBuyUpgrade(18), Is.True, "Crusher card.");
            Assert.That(progression.CrusherLevel, Is.EqualTo(1));
            Assert.That(progression.CrusherSpeedMultiplier, Is.EqualTo(1.25f).Within(0.0001f), "Crusher +25 % speed per level.");
            Assert.That(progression.TryBuyUpgrade(24), Is.False, "Unknown card index.");

            // Jump, run and boots.
            Assert.That(progression.GetUpgradePrice(20), Is.EqualTo(27), "Jump card starts at 27 coins.");
            Assert.That(progression.TryBuyUpgrade(20), Is.True, "Jump card.");
            Assert.That(progression.JumpHeightBp, Is.EqualTo(800));
            Assert.That(progression.JumpHeightMultiplier, Is.EqualTo(1.08f).Within(0.0001f));
            Assert.That(progression.GetUpgradePrice(21), Is.EqualTo(30), "Run card starts at 30 coins.");
            Assert.That(progression.TryBuyUpgrade(21), Is.True, "Run card.");
            Assert.That(progression.RunSpeedBp, Is.EqualTo(500));
            Assert.That(progression.RunSpeedMultiplier, Is.EqualTo(1.05f).Within(0.0001f));
            Assert.That(progression.WalkSpeedBp, Is.EqualTo(500), "Run adds +5 % to walk/run speed on its own.");
            Assert.That(progression.HeavyToolMultiplier(ToolId.Cutter, 0.78f), Is.EqualTo(0.78f).Within(0.001f));
            Assert.That(progression.TryBuyUpgrade(17), Is.True, "Boots card.");
            Assert.That(progression.HeavyToolMultiplier(ToolId.Cutter, 0.78f), Is.EqualTo(1f - (0.22f * 0.85f)).Within(0.001f));
            Assert.That(progression.WalkSpeedBp, Is.EqualTo(1100), "Boots (+6 %) and Run (+5 %) stack.");
            Assert.That(progression.WalkSpeedMultiplier, Is.EqualTo(1.11f).Within(0.0001f));

            // Backpack card (index 19): 80 + 12 x 30 = 440 ore pieces; grows x1.3 (18 -> 23).
            Assert.That(progression.GetUpgradePrice(19), Is.EqualTo(18));
            Assert.That(progression.TryBuyUpgrade(19), Is.True, "Backpack card (index 19).");
            Assert.That(progression.BackpackCapacity, Is.EqualTo(110));
            Assert.That(progression.GetUpgradePrice(19), Is.EqualTo(23), "Backpack card grows x1.3 per level (18 -> 23).");
            Assert.That(progression.GetUpgradeMaxLevel(19), Is.EqualTo(12));
            Assert.That(progression.GetUpgradeMaxLevel(0), Is.EqualTo(12), "All cards have 12 levels.");
            for (int i = 0; i < 11; i++)
            {
                Assert.That(progression.TryBuyUpgrade(19), Is.True, "Backpack level " + (i + 2) + " must be buyable.");
            }

            Assert.That(progression.GetUpgradeLevel(19), Is.EqualTo(12));
            Assert.That(progression.BackpackCapacity, Is.EqualTo(440), "Max backpack holds 440 ore pieces (12 levels).");
            Assert.That(progression.GetUpgradePrice(19), Is.EqualTo(-1), "Backpack card is maxed at level 12.");
            Assert.That(progression.TryBuyUpgrade(19), Is.False);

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
            Assert.That(progression.FreePoints, Is.EqualTo(30), "Crown costs 2 points now (1+1+1+1 + 2 = 6 spent).");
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
        public void Skills_WholeTreeCostsExactlyAllEarnedPoints_AndReloadKeepsSpentPoints()
        {
            BalanceConfig balance = CreateBalance();
            var progression = new PlayerProgression(balance, new GoldLedger());
            progression.AddXp(500000); // level 20: 19 levels x 6 = 114 points
            Assert.That(progression.Level, Is.EqualTo(20));
            Assert.That(progression.EarnedPoints, Is.EqualTo(114));
            Assert.That(PlayerProgression.MaxSkillPoints, Is.EqualTo(114));
            Assert.That(PlayerProgression.CrownPointCost, Is.EqualTo(2));

            int cost = 0;
            for (int b = 0; b < PlayerProgression.SkillBranchCount; b++)
            {
                int first = b * PlayerProgression.SkillsPerBranch;
                for (int n = 0; n < PlayerProgression.NodesPerBranch; n++)
                {
                    int[] rankCosts = { 1, 1, 2, 2, 3 };
                    for (int r = 0; r < 5; r++)
                    {
                        Assert.That(progression.GetNextSkillCost(first + n), Is.EqualTo(rankCosts[r]));
                        Assert.That(progression.TryInvestSkill(first + n), Is.True, $"Branch {b} passive {n} rank {r + 1}");
                        cost += rankCosts[r];
                    }
                }

                Assert.That(progression.IsCrownAvailable(first + 4), Is.True);
                Assert.That(progression.GetNextSkillCost(first + 4), Is.EqualTo(2));
                Assert.That(progression.CanInvestSkill(first + 4, out string reason), Is.True, "Crown needs 2 points: " + reason);
                Assert.That(progression.TryInvestSkill(first + 4), Is.True);
                cost += 2;
            }

            Assert.That(cost, Is.EqualTo(114), "The whole skill tree costs exactly 114 points.");
            Assert.That(progression.SpentPoints, Is.EqualTo(114));
            Assert.That(progression.FreePoints, Is.EqualTo(0), "Every earned point can be spent — no leftovers.");
            for (int i = 0; i < PlayerProgression.SkillCount; i++)
            {
                Assert.That(progression.CanInvestSkill(i, out _), Is.False, "All skills are maxed.");
            }

            // Regression (v2.31): a save/load restore must keep the real cost of ranks (it used to count ranks only and
            // showed dozens of unspendable free points after every load).
            progression.RestoreState(progression.Xp, progression.Level, progression.EarnedPoints, progression.SpentPoints, progression.GoldXpApplied, progression.GetUpgradeLevelsSnapshot(), progression.GetSkillRanksSnapshot());
            Assert.That(progression.SpentPoints, Is.EqualTo(114), "Restored spent points equal the real rank prices.");
            Assert.That(progression.FreePoints, Is.EqualTo(0), "No phantom free points after loading a fully skilled character.");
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
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(24), "Pick power starts at 24 coins — the cheap first upgrade path.");
            Assert.That(progression.GetUpgradePrice(3), Is.EqualTo(360), "Jackhammer power starts at 360 coins.");
            Assert.That(progression.GetUpgradePrice(9), Is.EqualTo(500), "Drill power starts at 500 coins.");
            Assert.That(progression.GetUpgradePrice(12), Is.EqualTo(800), "Cutter power starts at 800 coins.");
            Assert.That(progression.GetUpgradePrice(6), Is.EqualTo(1700), "Dynamite blast power is the single most expensive card.");
            Assert.That(progression.GetUpgradePrice(18), Is.EqualTo(60), "Crusher card starts at 60 coins.");
            Assert.That(progression.GetUpgradeLevel(3), Is.EqualTo(0), "The jackhammer is locked until one of its cards is bought.");

            // v2.31: dynamite is the most expensive weapon path: every dynamite card costs more than any other card.
            long mostExpensiveOtherBase = 0L;
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                UpgradeDef def = PlayerProgression.GetUpgradeDef(i);
                if (def.Tool.HasValue && def.Tool.Value == ToolId.Dynamite)
                {
                    continue;
                }

                mostExpensiveOtherBase = System.Math.Max(mostExpensiveOtherBase, progression.GetUpgradePrice(i));
            }

            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                UpgradeDef def = PlayerProgression.GetUpgradeDef(i);
                if (def.Tool.HasValue && def.Tool.Value == ToolId.Dynamite)
                {
                    Assert.That(progression.GetUpgradePrice(i), Is.GreaterThan(mostExpensiveOtherBase), "Every dynamite card is pricier than any other card in the shop.");
                }
            }

            long PathOf(params int[] bases)
            {
                long sum = 0L;
                for (int c = 0; c < bases.Length; c++)
                {
                    for (int level = 0; level < PlayerProgression.DefaultUpgradeMaxLevel; level++)
                    {
                        sum += (long)System.Math.Round(bases[c] * System.Math.Pow(1.35, level), System.MidpointRounding.AwayFromZero);
                    }
                }

                return sum;
            }

            long pickPath = PathOf(24, 16, 18);
            long jackPath = PathOf(360, 220, 240);
            long drillPath = PathOf(500, 380, 450);
            long cutterPath = PathOf(800, 700, 900);
            long dynamitePath = PathOf(1700, 1500, 1400);
            Assert.That(pickPath, Is.LessThan(jackPath / 10L), "Maxing the pick is far cheaper than maxing one heavy tool.");
            Assert.That(jackPath, Is.LessThan(drillPath), "The drill path is more expensive than the jackhammer path.");
            Assert.That(drillPath, Is.LessThan(cutterPath), "The cutter path is more expensive than the drill path.");
            Assert.That(cutterPath, Is.LessThan(dynamitePath), "Dynamite is the most expensive path in the game.");
            Assert.That(dynamitePath, Is.GreaterThan(jackPath + drillPath + cutterPath), "The full dynamite path costs more than the jackhammer, drill and cutter paths combined.");

            ledger.AddGoldSold(40000000L); // 40 000 kg of gold -> 4 000 000 coins, plenty for the whole 288-purchase shop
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

            Assert.That(purchases, Is.EqualTo(PlayerProgression.TotalUpgradePurchases), "All 288 upgrades (24 cards x 12 levels) can be bought.");
            Assert.That(total, Is.EqualTo(966181L), "Full upgrade set costs 966 181 coins (x1.35 growth, backpack x1.3, 12 levels, 24 cards).");
            Assert.That(progression.TotalUpgradeLevels, Is.EqualTo(288));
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
            Assert.That(PlayerProgression.GetUpgradeDef(0).Role, Does.Contain("Урон"));
            Assert.That(PlayerProgression.GetUpgradeDef(3).Role, Does.Contain("Твёрдая"));
            Assert.That(PlayerProgression.GetUpgradeDef(6).Role, Does.Contain("самый дорогой"));
            Assert.That(PlayerProgression.GetUpgradeDef(9).Role, Does.Contain("Жилы"));
            Assert.That(PlayerProgression.GetUpgradeDef(12).Role, Does.Contain("Сердце"));
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                Assert.That(PlayerProgression.GetUpgradeDef(i).Role, Is.Not.Null.And.Not.Empty, "Card " + i + " needs a role line.");
            }

            // Tool slots map to their primary (power) upgrade card; each weapon owns three separate stat cards.
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Pick), Is.EqualTo(0));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Jackhammer), Is.EqualTo(3));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Dynamite), Is.EqualTo(6));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Drill), Is.EqualTo(9));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Cutter), Is.EqualTo(12));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Hands), Is.EqualTo(15));
            Assert.That(ToolCatalog.ToolForUpgradeCard(0), Is.EqualTo(ToolId.Pick));
            Assert.That(ToolCatalog.ToolForUpgradeCard(2), Is.EqualTo(ToolId.Pick));
            Assert.That(ToolCatalog.ToolForUpgradeCard(3), Is.EqualTo(ToolId.Jackhammer));
            Assert.That(ToolCatalog.ToolForUpgradeCard(4), Is.EqualTo(ToolId.Jackhammer));
            Assert.That(ToolCatalog.ToolForUpgradeCard(7), Is.EqualTo(ToolId.Dynamite));
            Assert.That(ToolCatalog.ToolForUpgradeCard(11), Is.EqualTo(ToolId.Drill));
            Assert.That(ToolCatalog.ToolForUpgradeCard(14), Is.EqualTo(ToolId.Cutter));
            Assert.That(ToolCatalog.ToolForUpgradeCard(16), Is.Null, "Lamp is gear, not a tool slot.");
            Assert.That(ToolCatalog.ToolForUpgradeCard(18), Is.Null, "Crusher is a machine card, not a tool slot.");
            for (int t = 0; t < ToolCatalog.ToolCount; t++)
            {
                ToolId tool = (ToolId)t;
                Assert.That(ToolCatalog.ToolForUpgradeCard(ToolCatalog.UpgradeCardIndex(tool)), Is.EqualTo(tool));
            }

            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                UpgradeDef def = PlayerProgression.GetUpgradeDef(i);
                if (def.Tool.HasValue && def.Tool.Value != ToolId.Hands)
                {
                    Assert.That(def.Stat, Is.Not.EqualTo(UpgradeStat.None), "Weapon cards must name a characteristic: " + def.Id);
                }
            }

            // Each weapon has exactly one power, one radius and one speed/cooldown card, and the names are distinct.
            var names = new HashSet<string>();
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                Assert.That(names.Add(PlayerProgression.GetUpgradeDef(i).Name), Is.True, "Card names must be unique: " + PlayerProgression.GetUpgradeDef(i).Name);
            }

            Assert.That(ToolCatalog.ShortName(ToolId.Jackhammer), Is.EqualTo("Отбойник"));
            Assert.That(ToolCatalog.DynamiteChargePriceCoins, Is.EqualTo(300));
            Assert.That(ToolCatalog.DynamitePriceStepCoins, Is.EqualTo(150));
        }

        [Test]
        public void SaveStore_Version10_RoundTrip_MigratesV4ToV9_RejectsOldAndFutureVersions_AndFallsBackToBackup()
        {
            string directory = Path.Combine(Application.dataPath, "..", "Temp", "GoldTonSaveTests");
            if (Directory.Exists(directory)) Directory.Delete(directory, true);

            try
            {
                var store = new SaveStore(directory);
                Assert.That(SaveStore.CurrentVersion, Is.EqualTo(10));
                var data = new SaveData
                {
                    totalGoldDg = 12345L,
                    coins = 6789L,
                    level = 7,
                    xp = 2600,
                    earnedPoints = 36,
                    spentPoints = 2,
                    goldXpApplied = 1000,
                    upgradeLevels = new[] { 2, 1, 3, 1, 2, 3, 1, 2, 1, 4, 2, 3, 2, 3, 4, 1, 2, 3, 4, 1, 2, 3, 2, 3 },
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
                Assert.That(loaded.Data.coins, Is.EqualTo(6789L), "Money coins are saved as they are.");
                Assert.That(loaded.Data.upgradeLevels.Length, Is.EqualTo(24), "v10 saves keep all 24 upgrade card levels.");
                Assert.That(loaded.Data.upgradeLevels[0], Is.EqualTo(2));
                Assert.That(loaded.Data.mountainData, Is.EqualTo(new byte[] { 0, 10, 2, 5, 9, 1 }));
                Assert.That(loaded.Data.mountainOpenedCaveMask, Is.EqualTo(3));
                Assert.That(loaded.Data.version, Is.EqualTo(10));
                Assert.That(loaded.Data.mountainSeed, Is.EqualTo(424242), "The mountain generation seed is persisted.");
                Assert.That(loaded.Data.dynamiteBought, Is.EqualTo(7), "The dynamite purchase counter is persisted.");
                Assert.That(loaded.Data.droppedOre.Length, Is.EqualTo(1));
                Assert.That(loaded.Data.droppedOre[0].pieces, Is.EqualTo(9));
                Assert.That(loaded.Data.droppedOre[0].goldDg, Is.EqualTo(777L));
                Assert.That(loaded.Data.backpackCount, Is.EqualTo(37));
                Assert.That(loaded.Data.backpackGoldDg, Is.EqualTo(1234L));
                Assert.That(loaded.Data.dynamiteCharges, Is.EqualTo(5));
                Assert.That(loaded.Data.upgradeLevels[19], Is.EqualTo(1), "Backpack card is index 19 in v10.");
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

                // Old river-era saves (v3) and future versions (v11) are rejected: a new game starts.
                store.Save(data);
                string json = File.ReadAllText(store.SavePath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 10", "\"version\": 3"));
                SaveLoadResult old = store.Load();
                Assert.That(old.Loaded, Is.False);
                Assert.That(old.Failed, Is.True, "A v3 save belongs to the river-era game and is rejected.");

                File.Delete(store.BackupPath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 10", "\"version\": 11"));
                SaveLoadResult future = store.Load();
                Assert.That(future.Loaded, Is.False);
                Assert.That(future.Failed, Is.True);

                // v9 -> v10 migration: 14 combined upgrade cards are split into 24 separate weapon-stat cards.
                File.Delete(store.BackupPath);
                var v9 = new SaveData
                {
                    version = 9,
                    level = 20,
                    earnedPoints = 118,
                    spentPoints = 111,
                    coins = 777L,
                    upgradeLevels = new[] { 3, 2, 1, 4, 2, 1, 2, 3, 0, 1, 2, 3, 2, 3 },
                    skillRanks = new[] { 5, 5, 5, 5, 1, 5, 5, 5, 5, 1, 5, 5, 5, 5, 1 },
                    goalCompleted = new[] { true, true, true, true, true, true, false, false, false, true },
                    dynamiteCharges = 3,
                    dynamiteBought = 4
                };
                File.WriteAllText(store.SavePath, JsonUtility.ToJson(v9, true));
                SaveLoadResult migratedV9 = store.Load();
                Assert.That(migratedV9.Loaded, Is.True);
                Assert.That(migratedV9.Data.version, Is.EqualTo(10));
                Assert.That(migratedV9.Data.upgradeLevels, Is.EqualTo(new[]
                {
                    3, 3, 3, 2, 0, 2, 0, 1, 1, 4, 0, 4, 0, 2, 2, 1, 2, 3, 0, 1, 2, 3, 2, 3
                }), "Old combined pick / jackhammer / dynamite / drill / cutter levels are split into the matching new stat cards.");
                Assert.That(migratedV9.Data.earnedPoints, Is.EqualTo(114), "Excess old free points are trimmed: 19 levels x 6 = 114 = exact cost of the whole skill tree.");
                Assert.That(migratedV9.Data.coins, Is.EqualTo(777L));
                Assert.That(migratedV9.Data.dynamiteCharges, Is.EqualTo(3));
                Assert.That(migratedV9.Data.dynamiteBought, Is.EqualTo(4));
                var restored = new PlayerProgression(ScriptableObject.CreateInstance<BalanceConfig>(), new GoldLedger());
                restored.RestoreState(migratedV9.Data.xp, migratedV9.Data.level, migratedV9.Data.earnedPoints, migratedV9.Data.spentPoints, migratedV9.Data.goldXpApplied, migratedV9.Data.upgradeLevels, migratedV9.Data.skillRanks);
                Assert.That(restored.SpentPoints, Is.EqualTo(114), "Old maxed crowns now cost 2 points each: 12 passives x 9 + 3 crowns x 2 = 114.");
                Assert.That(restored.FreePoints, Is.EqualTo(0), "A migrated maxed save has no unspendable free points.");

                // v7 -> v8 -> v9 -> v10 migration: removes the shovel card, remaps upgrades & toolUsed, adds crusher = 0,
                // then splits the weapon cards into 24 stat cards and normalizes skill points.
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
                Assert.That(migratedV7.Data.version, Is.EqualTo(10));
                Assert.That(migratedV7.Data.mountainSeed, Is.EqualTo(0), "Migrated saves get a fresh random enlarged mountain.");
                Assert.That(migratedV7.Data.mountainData, Is.Empty);
                Assert.That(migratedV7.Data.upgradeLevels, Is.EqualTo(new[]
                {
                    2, 2, 2, 1, 0, 1, 0, 2, 2, 3, 0, 3, 0, 4, 4, 1, 2, 3, 0, 1, 2, 3, 2, 3
                }), "v7 card indices are remapped; the removed shovel level is dropped, crusher starts at 0 and weapon cards are split.");
                Assert.That(migratedV7.Data.toolUsed, Is.EqualTo(new[] { true, true, true, false, true, false }), "v7 toolUsed is remapped without the shovel.");
                Assert.That(migratedV7.Data.earnedPoints, Is.EqualTo(36), "Level 7 earns 6 points per level (36).");
                Assert.That(migratedV7.Data.dynamiteCharges, Is.EqualTo(0));
                Assert.That(migratedV7.Data.backpackCount, Is.EqualTo(20));

                // v8 -> v9 -> v10 migration: the voxel snapshot of the old mountain size is dropped (fresh enlarged
                // mountain), the dynamite purchase counter resets, upgrades are split into 24 stat cards.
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
                Assert.That(migratedV8.Data.version, Is.EqualTo(10));
                Assert.That(migratedV8.Data.mountainSeed, Is.EqualTo(0), "The old snapshot is replaced by a new random mountain.");
                Assert.That(migratedV8.Data.mountainData, Is.Empty, "The 52 x 38 x 52 m snapshot cannot fit the enlarged grid.");
                Assert.That(migratedV8.Data.mountainBlocksBroken, Is.EqualTo(0));
                Assert.That(migratedV8.Data.mountainHeartBroken, Is.False);
                Assert.That(migratedV8.Data.mountainOpenedCaveMask, Is.EqualTo(0));
                Assert.That(migratedV8.Data.dynamiteCharges, Is.EqualTo(5), "Bought dynamite charges survive.");
                Assert.That(migratedV8.Data.dynamiteBought, Is.EqualTo(0), "The dynamic price counters restart at base after migration.");
                Assert.That(migratedV8.Data.coins, Is.EqualTo(6789L));
                Assert.That(migratedV8.Data.upgradeLevels[0], Is.EqualTo(2));
                Assert.That(migratedV8.Data.upgradeLevels.Length, Is.EqualTo(24));
                Assert.That(migratedV8.Data.artifactCollected[0], Is.True, "Collected findings survive the mountain regeneration.");
                Assert.That(migratedV8.Data.shippedGoldDg, Is.EqualTo(450000L));

                // v4 (before the backpack) migrates all the way to v10 with an empty backpack and an old-player intro skip.
                File.Delete(store.BackupPath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 10", "\"version\": 4"));
                SaveLoadResult migrated = store.Load();
                Assert.That(migrated.Loaded, Is.True, "A v4 save of the same mountain game keeps working.");
                Assert.That(migrated.Data.version, Is.EqualTo(10));
                Assert.That(migrated.Data.backpackCount, Is.EqualTo(0));
                Assert.That(migrated.Data.backpackGoldDg, Is.EqualTo(0L));
                Assert.That(migrated.Data.upgradeLevels.Length, Is.EqualTo(24));
                Assert.That(migrated.Data.introSeen, Is.True);
                Assert.That(migrated.Data.shippedGoldDg, Is.EqualTo(0L), "A v4 save has no shipped gold.");
                Assert.That(migrated.Data.totalGoldDg, Is.EqualTo(22222L), "The v4 file was written from the latest test data (22 222 dg).");
                Assert.That(migrated.Data.coins, Is.EqualTo(678L), "Old dg-coins are re-based to money coins (/10) by the v6 -> v7 migration.");
                Assert.That(migrated.Data.tutorialStep, Is.EqualTo(4), "Old players skip the coach tips.");

                // v5 (backpack era, before the story) migrates to v10: keeps the backpack, skips the intro.
                File.Delete(store.BackupPath);
                string v5Json = json.Replace("\"version\": 10", "\"version\": 5")
                    .Replace("\"shippedGoldDg\": 450000", "\"shippedGoldDg\": 0")
                    .Replace("\"godRestored\": true", "\"godRestored\": false")
                    .Replace("\"finaleSeen\": true", "\"finaleSeen\": false")
                    .Replace("\"introSeen\": true", "\"introSeen\": false");
                File.WriteAllText(store.SavePath, v5Json);
                SaveLoadResult v5 = store.Load();
                Assert.That(v5.Loaded, Is.True);
                Assert.That(v5.Data.version, Is.EqualTo(10));
                Assert.That(v5.Data.introSeen, Is.True, "Old saves do not replay the intro film.");
                Assert.That(v5.Data.shippedGoldDg, Is.EqualTo(0L));
                Assert.That(v5.Data.godRestored, Is.False);
                Assert.That(v5.Data.backpackCount, Is.EqualTo(37), "The backpack survives the migration.");
                Assert.That(v5.Data.coins, Is.EqualTo(678L));
                Assert.That(v5.Data.tutorialStep, Is.EqualTo(4));

                // v6 (story era, coins still in dg) -> v10: coins are re-based (/10), everything else is kept.
                File.Delete(store.BackupPath);
                string v6Json = json.Replace("\"version\": 10", "\"version\": 6").Replace("\"tutorialStep\": 3", "\"tutorialStep\": 0");
                File.WriteAllText(store.SavePath, v6Json);
                SaveLoadResult v6 = store.Load();
                Assert.That(v6.Loaded, Is.True);
                Assert.That(v6.Data.version, Is.EqualTo(10));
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
            Assert.That(ToolCatalog.DynamitePrice(0), Is.EqualTo(300), "v2.31: base dynamite charge price is 300 coins (10x the old 30).");
            Assert.That(ToolCatalog.DynamitePrice(1), Is.EqualTo(450), "After the first purchase the next charge costs 450.");
            Assert.That(ToolCatalog.DynamitePrice(2), Is.EqualTo(600));
            Assert.That(ToolCatalog.DynamitePrice(10), Is.EqualTo(1800), "Every purchase adds 150 coins (10x the old 15).");
            Assert.That(ToolCatalog.DynamitePrice(-5), Is.EqualTo(300));
            Assert.That(ToolCatalog.DynamiteChargePriceCoins, Is.EqualTo(300));
            Assert.That(ToolCatalog.DynamitePriceStepCoins, Is.EqualTo(150));
        }

    }
}
