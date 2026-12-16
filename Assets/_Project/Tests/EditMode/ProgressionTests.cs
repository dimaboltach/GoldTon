using System.Collections.Generic;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Progression;
using NUnit.Framework;
using UnityEngine;

namespace GoldTon.Tests.EditMode
{
    /// <summary>
    /// Stage 3.1: spendable coins, XP/levels, 5 upgrade cards x 5 levels, 15 skill nodes + 3 crowns, bonuses and goals.
    /// </summary>
    public sealed class ProgressionTests
    {
        private static BalanceConfig CreateBalance()
        {
            return ScriptableObject.CreateInstance<BalanceConfig>();
        }

        [Test]
        public void GoldLedger_SpendingCoins_DoesNotReduceMinedGold()
        {
            var ledger = new GoldLedger();
            ledger.AddGold(300);
            Assert.That(ledger.Coins, Is.EqualTo(300));
            Assert.That(ledger.CanAfford(200), Is.True);
            Assert.That(ledger.TrySpendCoins(200), Is.True);
            Assert.That(ledger.Coins, Is.EqualTo(100));
            Assert.That(ledger.TotalGoldDg, Is.EqualTo(300), "Spending coins must not reduce the mined gold counter.");
            Assert.That(ledger.TrySpendCoins(101), Is.False);
            Assert.That(ledger.Coins, Is.EqualTo(100));
            Assert.Throws<System.ArgumentOutOfRangeException>(() => ledger.TrySpendCoins(-1));
        }

        [Test]
        public void UpgradePrices_FollowGrowthCurve_AndBaseValues()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);

            int[][] expected =
            {
                new[] { 80, 136, 231, 393, 668 },
                new[] { 120, 204, 347, 590, 1002 },
                new[] { 140, 238, 405, 688, 1169 },
                new[] { 180, 306, 520, 884, 1503 },
                new[] { 160, 272, 462, 786, 1336 }
            };

            for (int card = 0; card < PlayerProgression.UpgradeCount; card++)
            {
                for (int level = 0; level < 5; level++)
                {
                    Assert.That(progression.GetUpgradePrice(card), Is.EqualTo(expected[card][level]), $"card {card} level {level}");
                    ledger.AddGold(expected[card][level]);
                    Assert.That(progression.TryBuyUpgrade(card), Is.True);
                }

                Assert.That(progression.GetUpgradeLevel(card), Is.EqualTo(5));
                Assert.That(progression.GetUpgradePrice(card), Is.EqualTo(-1), "A maxed card has no next price.");
                Assert.That(progression.TryBuyUpgrade(card), Is.False, "A maxed card cannot be bought again.");
            }
        }

        [Test]
        public void TryBuyUpgrade_RequiresEnoughCoins_AndSpendsThem()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            int purchasedEvents = 0;
            progression.UpgradePurchased += _ => purchasedEvents++;

            Assert.That(progression.TryBuyUpgrade(0), Is.False, "No coins: purchase must fail.");

            ledger.AddGold(100);
            Assert.That(progression.TryBuyUpgrade(0), Is.True, "Hands level 1 costs 80.");
            Assert.That(progression.GetUpgradeLevel(0), Is.EqualTo(1));
            Assert.That(ledger.Coins, Is.EqualTo(20));
            Assert.That(ledger.TotalGoldDg, Is.EqualTo(100));
            Assert.That(progression.TryBuyUpgrade(0), Is.False, "Second level costs 136, only 20 coins left.");
            Assert.That(purchasedEvents, Is.EqualTo(1));
        }

        [Test]
        public void XpLevels_UseThresholds_AndGrantSkillPoints()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            var levels = new List<int>();
            progression.LevelGained += levels.Add;

            Assert.That(progression.Level, Is.EqualTo(1));
            Assert.That(progression.XpNextThreshold, Is.EqualTo(50));

            progression.AddGoldXp(499);
            Assert.That(progression.Xp, Is.EqualTo(49), "Gold XP floors to full grams.");
            Assert.That(progression.Level, Is.EqualTo(1));

            progression.AddGoldXp(500);
            Assert.That(progression.Xp, Is.EqualTo(50));
            Assert.That(progression.Level, Is.EqualTo(2));
            Assert.That(progression.EarnedPoints, Is.EqualTo(1));
            Assert.That(levels, Is.EqualTo(new[] { 2 }));

            progression.AddXp(99);
            Assert.That(progression.Level, Is.EqualTo(2), "149 XP is still level 2.");
            Assert.That(progression.Xp, Is.EqualTo(149));
            Assert.That(levels, Is.EqualTo(new[] { 2 }));

            progression.AddXp(1);
            Assert.That(progression.Level, Is.EqualTo(3), "150 XP reaches level 3.");
            Assert.That(progression.EarnedPoints, Is.EqualTo(2));
            Assert.That(levels, Is.EqualTo(new[] { 2, 3 }));
            Assert.That(progression.XpNextThreshold, Is.EqualTo(350));

            // Full version: 20 levels (thresholds up to 217 000 XP).
            progression.AddXp(5000);
            Assert.That(progression.Level, Is.EqualTo(9), "5 150 XP reaches level 9.");
            Assert.That(progression.EarnedPoints, Is.EqualTo(8), "Levels 2..9 give 8 points.");
            Assert.That(progression.Xp, Is.EqualTo(5150));
            Assert.That(progression.IsMaxLevel, Is.False);
            Assert.That(progression.XpNextThreshold, Is.EqualTo(5800));

            progression.AddXp(300000);
            Assert.That(progression.Level, Is.EqualTo(20));
            Assert.That(progression.IsMaxLevel, Is.True);
            Assert.That(progression.EarnedPoints, Is.EqualTo(19), "Levels 2..20 give 19 points.");
            Assert.That(progression.Xp, Is.EqualTo(217000), "XP is capped at the last threshold.");
            progression.AddXp(100);
            Assert.That(progression.Level, Is.EqualTo(20));
            Assert.That(progression.EarnedPoints, Is.EqualTo(19), "No further levels after the cap.");
        }

        [Test]
        public void Skills_InvestResetAndCrownRules()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            ledger.AddGold(1500);
            progression.AddGoldXp(1500);
            Assert.That(progression.FreePoints, Is.EqualTo(2), "Level 3 gives two points.");

            Assert.That(progression.TryInvestSkill(0), Is.True, "Хват rank 1");
            Assert.That(progression.TryInvestSkill(0), Is.True, "Хват rank 2");
            Assert.That(progression.TryInvestSkill(0), Is.False, "Passive max rank is 2.");
            Assert.That(progression.FreePoints, Is.EqualTo(0));
            Assert.That(progression.TryInvestSkill(1), Is.False, "No free points left.");

            Assert.That(progression.CanInvestSkill(4, out string reason), Is.False);
            Assert.That(reason, Is.EqualTo("Нужно 4 очка в ветке").Or.EqualTo("Нет свободных очков"));

            // Reset returns every point.
            Assert.That(progression.TryResetSkills(), Is.True);
            Assert.That(progression.FreePoints, Is.EqualTo(2));
            Assert.That(progression.GetSkillRank(0), Is.EqualTo(0));

            // A crown needs 4 points in its branch.
            progression.AddXp(1800);
            Assert.That(progression.Level, Is.EqualTo(7), "1 950 XP reaches level 7.");
            Assert.That(progression.FreePoints, Is.EqualTo(6), "Level 7 gives 6 points in total.");
            Assert.That(progression.IsCrownAvailable(4), Is.False);
            Assert.That(progression.TryInvestSkill(4), Is.False, "Crown is locked until the branch has 4 points.");

            Assert.That(progression.TryInvestSkill(0), Is.True);
            Assert.That(progression.TryInvestSkill(1), Is.True);
            Assert.That(progression.TryInvestSkill(2), Is.True);
            Assert.That(progression.TryInvestSkill(3), Is.True);
            Assert.That(progression.BranchPoints(0), Is.EqualTo(4));
            Assert.That(progression.IsCrownAvailable(4), Is.True);
            Assert.That(progression.FreePoints, Is.EqualTo(2));
            Assert.That(progression.TryInvestSkill(4), Is.True, "Crown costs the fifth point.");
            Assert.That(progression.GetSkillRank(4), Is.EqualTo(1));
            Assert.That(progression.FreePoints, Is.EqualTo(1));
            Assert.That(progression.TryInvestSkill(4), Is.False, "Crown is a one-time node.");
            Assert.That(progression.TryResetSkills(), Is.True);
            Assert.That(progression.FreePoints, Is.EqualTo(6));
        }

        [Test]
        public void Bonuses_ApplyUpgradesAndSkills()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);

            Assert.That(progression.PanWashSeconds, Is.EqualTo(7f).Within(0.0001f));
            Assert.That(progression.SluiceCapacity, Is.EqualTo(5));
            Assert.That(progression.CreditedPanGold(20), Is.EqualTo(20));

            ledger.AddGold(5000);
            progression.AddGoldXp(5000);

            Assert.That(progression.TryBuyUpgrade(1), Is.True, "Pan level 1: +8 % speed, +1 % extraction.");
            Assert.That(progression.PanWashSeconds, Is.EqualTo(7f / 1.08f).Within(0.001f));
            Assert.That(progression.CreditedPanGold(200), Is.EqualTo(202));

            Assert.That(progression.TryBuyUpgrade(2), Is.True, "Shovel level 1: +8 % dig speed, +6 % gold.");
            Assert.That(progression.ShovelDigSeconds, Is.EqualTo(1.2f / 1.08f).Within(0.001f));
            Assert.That(progression.CreditedShovelGold(40), Is.EqualTo(42));

            Assert.That(progression.TryBuyUpgrade(3), Is.True, "Sluice level 1: +6 % speed and +1 load.");
            Assert.That(progression.SluiceCapacity, Is.EqualTo(6));
            Assert.That(progression.SluiceWashSeconds, Is.EqualTo(12f / 1.06f).Within(0.001f));
            Assert.That(progression.TryBuyUpgrade(3), Is.True, "Sluice level 2: still 6 loads.");
            Assert.That(progression.SluiceCapacity, Is.EqualTo(6));
            Assert.That(progression.TryBuyUpgrade(3), Is.True, "Sluice level 3: 7 loads.");
            Assert.That(progression.SluiceCapacity, Is.EqualTo(7));

            Assert.That(progression.TryInvestSkill(10), Is.True, "Лёгкий шаг: +8 % walk speed.");
            Assert.That(progression.WalkSpeedMultiplier, Is.EqualTo(1.08f).Within(0.0001f));

            Assert.That(progression.TryInvestSkill(13), Is.True, "Кураж: +5 % to all gold.");
            Assert.That(progression.NuggetGoldBp, Is.EqualTo(500));
            Assert.That(progression.CreditedNuggetGold(50), Is.EqualTo(53));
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
            Assert.That(first.Title, Is.EqualTo("Первые крупинки"));
            Assert.That(first.Total, Is.EqualTo(10), "Seven Verkhovye goals + three Porog goals of the full version.");

            // Buying an upgrade before goal 4 is active must count retroactively.
            goals.RegisterPurchase();
            for (int i = 0; i < balance.GoalNuggets; i++)
            {
                goals.RegisterNugget();
            }

            Assert.That(completed, Is.EqualTo(new[] { 0 }), "Only goal 1 completes; goal 4 is still locked behind 2 and 3.");
            Assert.That(goals.GetCurrentGoal().Number, Is.EqualTo(2));
            Assert.That(goals.GetCurrentGoal().Progress, Is.EqualTo(0f));

            goals.RegisterPanGold(200);
            goals.RegisterPanGold(300);
            Assert.That(completed, Is.EqualTo(new[] { 0, 1 }));
            Assert.That(goals.GetCurrentGoal().Number, Is.EqualTo(3));
            Assert.That(goals.GetCurrentGoal().ProgressText, Is.EqualTo("0 / 3 загрузки"));

            goals.RegisterWashedLoads(2);
            Assert.That(goals.ActiveIndex, Is.EqualTo(2), "Goal 3 also needs the sluice installed.");
            goals.RegisterSluiceInstalled();
            Assert.That(goals.ActiveIndex, Is.EqualTo(2), "Sluice installed, but only 2 of 3 loads are washed so far.");
            Assert.That(goals.GetCurrentGoal().Number, Is.EqualTo(3));

            goals.RegisterWashedLoads(3);
            Assert.That(completed, Is.EqualTo(new[] { 0, 1, 2, 3 }), "Retroactive purchase completes goal 4 immediately.");
            Assert.That(goals.GetCurrentGoal().Number, Is.EqualTo(5));

            goals.RegisterRichTaken();
            Assert.That(goals.GetCurrentGoal().Number, Is.EqualTo(6));
            goals.RegisterSkillPointsSpent(1);
            Assert.That(goals.GetCurrentGoal().Number, Is.EqualTo(7));

            goals.RegisterTotalGold(balance.GoalGoldDg - 1);
            Assert.That(goals.IsCompleted(6), Is.False);
            goals.RegisterTotalGold(balance.GoalGoldDg);
            Assert.That(goals.IsCompleted(6), Is.True, "1 kg closes the Verkhovye but does not end the full version.");
            Assert.That(goals.AllDone, Is.False);
            Assert.That(goals.CompletedCount, Is.EqualTo(7));
            Assert.That(completed, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6 }));
            Assert.That(goals.ActiveIndex, Is.EqualTo(7));

            // Act 2 "Porog": goal 8 = soften a hard stratum, goal 9 = dig down to the bottom of the Gold Mountain
            // (5 strata = 2.5 m), goal 10 = 20 kg mined in total.
            GoalView softenGoal = goals.GetCurrentGoal();
            Assert.That(softenGoal.Number, Is.EqualTo(8));
            Assert.That(softenGoal.Total, Is.EqualTo(10));
            Assert.That(softenGoal.Title, Is.EqualTo("Твёрдый пласт"));
            goals.RegisterSoften();
            Assert.That(goals.IsCompleted(7), Is.True);
            Assert.That(goals.ActiveIndex, Is.EqualTo(8));
            GoalView depthGoal = goals.GetCurrentGoal();
            Assert.That(depthGoal.Number, Is.EqualTo(9));
            Assert.That(depthGoal.Title, Is.EqualTo("Дно горы"));
            Assert.That(depthGoal.Progress, Is.EqualTo(0f));
            Assert.That(depthGoal.ProgressText, Is.EqualTo("глубина 0,0 / 2,5 м"));

            goals.RegisterDepthLayers(3);
            Assert.That(goals.ActiveIndex, Is.EqualTo(8), "Three strata is 1.5 m of the 2.5 m depth goal.");
            Assert.That(goals.GetCurrentGoal().Progress, Is.EqualTo(0.6f).Within(0.001f));
            Assert.That(goals.GetCurrentGoal().ProgressText, Is.EqualTo("глубина 1,5 / 2,5 м"));
            goals.RegisterDepthLayers(5);
            Assert.That(goals.IsCompleted(8), Is.True, "Taking rock from the 5th stratum (the vein core) reaches the bottom.");
            Assert.That(goals.ActiveIndex, Is.EqualTo(9));
            GoalView porogGoal = goals.GetCurrentGoal();
            Assert.That(porogGoal.Number, Is.EqualTo(10));
            Assert.That(porogGoal.Title, Is.EqualTo("Тонна? Пока 20 кг"));
            Assert.That(porogGoal.ProgressText, Is.EqualTo("1 000 / 20 000 г"));

            goals.RegisterTotalGold(balance.GoalAct2GoldDg - 1);
            Assert.That(goals.IsCompleted(9), Is.False);
            goals.RegisterTotalGold(balance.GoalAct2GoldDg);
            Assert.That(goals.AllDone, Is.True);
            Assert.That(goals.CompletedCount, Is.EqualTo(10));
            Assert.That(completed, Is.EqualTo(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8, 9 }));
            Assert.That(goals.GetCurrentGoal().AllDone, Is.True);
            Assert.That(goals.GetCurrentGoal().ProgressText, Is.EqualTo("Порог пройден"));

            // Softening and deep digging before Act 2 opens are remembered and credited retroactively.
            var retro = new GoalSystem(balance);
            retro.RegisterSoften();
            retro.RegisterDepthLayers(5);
            Assert.That(retro.ActiveIndex, Is.EqualTo(0), "Act 2 goals wait for the seven Verkhovye goals.");
            for (int i = 0; i < balance.GoalNuggets; i++)
            {
                retro.RegisterNugget();
            }

            retro.RegisterPanGold(balance.GoalPanGoldDg);
            retro.RegisterSluiceInstalled();
            retro.RegisterWashedLoads(balance.GoalSluiceLoads);
            retro.RegisterPurchase();
            retro.RegisterRichTaken();
            retro.RegisterSkillPointsSpent(1);
            retro.RegisterTotalGold(balance.GoalGoldDg);
            Assert.That(retro.IsCompleted(6), Is.True);
            Assert.That(retro.IsCompleted(7), Is.True, "A soften registered earlier completes goal 8 right after goal 7.");
            Assert.That(retro.IsCompleted(8), Is.True, "Depth reached earlier completes goal 9 right away as well.");
            Assert.That(retro.ActiveIndex, Is.EqualTo(9));
        }
    }
}
