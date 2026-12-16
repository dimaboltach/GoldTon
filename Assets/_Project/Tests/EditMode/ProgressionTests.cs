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
        public void Levels_OneToTwenty_GrantNineteenPoints_AndCapAtMax()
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
            Assert.That(progression.EarnedPoints, Is.EqualTo(4));
            progression.AddXp(1);
            Assert.That(progression.Level, Is.EqualTo(6));
            Assert.That(progression.EarnedPoints, Is.EqualTo(5));
            Assert.That(levels, Is.EqualTo(new[] { 2, 3, 4, 5, 6 }));

            progression.AddXp(500000);
            Assert.That(progression.Level, Is.EqualTo(20));
            Assert.That(progression.IsMaxLevel, Is.True);
            Assert.That(progression.EarnedPoints, Is.EqualTo(19), "Levels 2..20 give 19 points.");
            Assert.That(progression.Xp, Is.EqualTo(70000), "XP is capped at the last threshold.");
            progression.AddXp(100);
            Assert.That(progression.EarnedPoints, Is.EqualTo(19));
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
        public void Upgrades_ElevenCards_FiftyFiveLevels_WithBonuses()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            Assert.That(PlayerProgression.UpgradeCount, Is.EqualTo(12));
            Assert.That(PlayerProgression.TotalUpgradePurchases, Is.EqualTo(60));
            Assert.That(PlayerProgression.GetUpgradeDef(0).Name, Is.EqualTo("Кирка"));
            Assert.That(PlayerProgression.GetUpgradeDef(0).Tab, Is.EqualTo(UpgradeTab.Tools));
            Assert.That(PlayerProgression.GetUpgradeDef(7).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(PlayerProgression.GetUpgradeDef(9).TabName, Is.EqualTo("Удача"));
            Assert.That(PlayerProgression.GetUpgradeDef(3).Name, Is.EqualTo("Динамит"));
            Assert.That(PlayerProgression.GetUpgradeDef(5).Name, Is.EqualTo("Резак"));
            Assert.That(PlayerProgression.GetUpgradeDef(11).Name, Is.EqualTo("Рюкзак"));
            Assert.That(PlayerProgression.GetUpgradeDef(11).TabName, Is.EqualTo("Снаряжение"));
            Assert.That(progression.BackpackCapacity, Is.EqualTo(80), "Base backpack holds 80 ore pieces (small on purpose: trips to the crusher are part of the loop).");

            ledger.AddGold(100000L);
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(240));
            Assert.That(progression.TryBuyUpgrade(0), Is.True);
            Assert.That(progression.GetUpgradeLevel(0), Is.EqualTo(1));
            Assert.That(progression.PickPowerBp, Is.EqualTo(1000));
            Assert.That(progression.PickRadiusBp, Is.EqualTo(600));
            Assert.That(progression.GetToolPowerBp(ToolId.Pick), Is.EqualTo(1000));
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(480), "Each level doubles the price.");

            // Buy the pick to max: 5 levels, then the card is maxed out.
            for (int i = 0; i < 4; i++)
            {
                Assert.That(progression.TryBuyUpgrade(0), Is.True);
            }

            Assert.That(progression.GetUpgradeLevel(0), Is.EqualTo(5));
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(-1));
            Assert.That(progression.TryBuyUpgrade(0), Is.False);
            Assert.That(progression.GetToolPowerBp(ToolId.Pick), Is.EqualTo(5000));

            Assert.That(progression.TryBuyUpgrade(3), Is.True, "Dynamite card.");
            Assert.That(progression.DynamiteRadiusBp, Is.EqualTo(1000));
            Assert.That(progression.DynamiteCooldownReductionBp, Is.EqualTo(800));
            Assert.That(progression.TryBuyUpgrade(7), Is.True, "Lamp card.");
            Assert.That(progression.VeinGoldBp, Is.EqualTo(600));
            Assert.That(progression.SenseRadiusBp, Is.EqualTo(1000));
            Assert.That(progression.TryBuyUpgrade(9), Is.True, "Luck card.");
            Assert.That(progression.RockGoldBp, Is.EqualTo(600));
            Assert.That(progression.TotalUpgradeLevels, Is.EqualTo(8));
            Assert.That(progression.TryBuyUpgrade(11), Is.True, "Backpack card.");
            Assert.That(progression.BackpackCapacity, Is.EqualTo(120), "Each backpack level adds 40 pieces.");
            Assert.That(progression.GetUpgradePrice(11), Is.EqualTo(360), "Backpack card doubles in price like the others.");
            Assert.That(progression.TotalUpgradeLevels, Is.EqualTo(9));
            Assert.That(progression.TryBuyUpgrade(12), Is.False, "Unknown card index.");

            // Heavy tool penalty is softened by the boots upgrade.
            Assert.That(progression.HeavyToolMultiplier(ToolId.Cutter, 0.78f), Is.EqualTo(0.78f).Within(0.001f));
            Assert.That(progression.TryBuyUpgrade(8), Is.True);
            Assert.That(progression.HeavyToolMultiplier(ToolId.Cutter, 0.78f), Is.EqualTo(1f - (0.22f * 0.85f)).Within(0.001f));
            Assert.That(progression.WalkSpeedBp, Is.EqualTo(600));
        }

        [Test]
        public void Skills_InvestResetAndCrowns_Work()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            progression.AddXp(1950); // level 7: 6 points
            Assert.That(progression.Level, Is.EqualTo(7));
            Assert.That(progression.FreePoints, Is.EqualTo(6));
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
            Assert.That(progression.FreePoints, Is.EqualTo(1));
            Assert.That(progression.TryInvestSkill(4), Is.False, "Crown is one-time.");

            // Passive effects: pickup, gold, XP bonus, sense, nugget chance.
            Assert.That(progression.PickupRadiusBp, Is.EqualTo(1200));
            Assert.That(progression.RockGoldBp, Is.EqualTo(200));
            Assert.That(progression.TryInvestSkill(5), Is.True);
            Assert.That(progression.SenseRadiusBp, Is.EqualTo(2000));
            Assert.That(progression.TryResetSkills(), Is.True);
            Assert.That(progression.FreePoints, Is.EqualTo(6));
            Assert.That(progression.GetSkillRank(0), Is.EqualTo(0));
            Assert.That(progression.TryInvestSkill(9), Is.False, "Crown unavailable after reset.");

            progression.GrantBonusPoint();
            Assert.That(progression.EarnedPoints, Is.EqualTo(7));
        }

        [Test]
        public void Skills_HaveFiveRanks_WithRisingPointCosts()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            progression.AddXp(50000); // level 18: 17 points
            int startPoints = progression.FreePoints;
            Assert.That(startPoints, Is.EqualTo(17));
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
            poor.AddXp(100); // level 2: 1 point
            Assert.That(poor.TryInvestSkill(1), Is.True, "Rank 1 costs 1 point.");
            Assert.That(poor.FreePoints, Is.EqualTo(0));
            Assert.That(poor.GetNextSkillCost(1), Is.EqualTo(1));
            Assert.That(poor.CanInvestSkill(1, out string reason), Is.False);
            Assert.That(reason, Is.EqualTo("Нет свободных очков"));
        }

        [Test]
        public void HudFormatting_CompactGold_UsesGramsAndKilograms()
        {
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(240L), Is.EqualTo("24 г"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(136L), Is.EqualTo("13,6 г"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(3600L), Is.EqualTo("360 г"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(9990L), Is.EqualTo("999 г"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(12000L), Is.EqualTo("1,2 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(300080L), Is.EqualTo("30 кг"));
            Assert.That(GoldTon.UI.HudFormatting.FormatGoldCompact(12345L), Is.EqualTo("1,23 кг"));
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
            Assert.That(goals.GetCurrentGoal().ProgressText, Is.EqualTo("30 / 1 000 г"));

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
            Assert.That(goals.AllDone, Is.False, "One truck (20 kg) is not enough.");
            Assert.That(goals.GetCurrentGoal().Progress, Is.EqualTo(1f / 3f).Within(0.001f));
            Assert.That(goals.FullTrucks, Is.EqualTo(1));
            Assert.That(goals.GetCurrentGoal().ProgressText, Does.Contain("20 кг из 60 кг"));
            goals.RegisterShippedGold(GoalSystem.FinaleGoldDg - 1L);
            Assert.That(goals.AllDone, Is.False, "One tenth of a gram short of 60 kg is still not the finale.");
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
            Assert.That(progression.GetUpgradePrice(0), Is.EqualTo(240), "Pick starts at 240 dg (24 g).");
            Assert.That(progression.GetUpgradePrice(2), Is.EqualTo(840), "Jackhammer starts at 840 dg — the key to hard rock.");
            Assert.That(progression.GetUpgradePrice(5), Is.EqualTo(3600), "Cutter starts at 3600 dg (360 g) for the Heart.");
            Assert.That(progression.GetUpgradeLevel(1), Is.EqualTo(0), "The shovel is locked until its card is bought.");

            ledger.AddGold(1000000L);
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

            Assert.That(purchases, Is.EqualTo(PlayerProgression.TotalUpgradePurchases), "All 60 upgrades (12 cards x 5) can be bought.");
            Assert.That(total, Is.EqualTo(305505L), "Full upgrade set costs 305 505 dg (~30,5 kg) with x2.0 price growth.");
            Assert.That(progression.TotalUpgradeLevels, Is.EqualTo(60));

            var grid = new GoldTon.World.MountainGrid();
            Debug.Log($"[Economy] totalUpgradeCostDg={total} mountainGoldDg={grid.InitialGoldDg} ratio={(grid.InitialGoldDg / (double)total):0.00}");
            Assert.That(grid.InitialGoldDg, Is.GreaterThanOrEqualTo(total * 8L), "The big mountain holds far more gold than all upgrades cost: it is a real mountain to work through, not a finite shopping list.");
            Assert.That(grid.InitialGoldDg, Is.LessThanOrEqualTo(total * 12L), "But not an absurdly bottomless pile either.");
        }

        [Test]
        public void UpgradeCards_HaveRoleLines_ForToolsAndGear()
        {
            Assert.That(PlayerProgression.GetUpgradeDef(0).Role, Does.Contain("Универсальная"));
            Assert.That(PlayerProgression.GetUpgradeDef(1).Role, Does.Contain("Рыхлое"));
            Assert.That(PlayerProgression.GetUpgradeDef(2).Role, Does.Contain("Твёрдое"));
            Assert.That(PlayerProgression.GetUpgradeDef(4).Role, Does.Contain("Жилы"));
            Assert.That(PlayerProgression.GetUpgradeDef(5).Role, Does.Contain("Сердце"));
            for (int i = 0; i < PlayerProgression.UpgradeCount; i++)
            {
                Assert.That(PlayerProgression.GetUpgradeDef(i).Role, Is.Not.Null.And.Not.Empty, "Card " + i + " needs a role line.");
            }

            // Tool slots map to their upgrade cards (the card that unlocks them is not the slot index).
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Shovel), Is.EqualTo(1));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Dynamite), Is.EqualTo(3));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Cutter), Is.EqualTo(5));
            Assert.That(ToolCatalog.UpgradeCardIndex(ToolId.Hands), Is.EqualTo(6));
            Assert.That(ToolCatalog.ToolForUpgradeCard(1), Is.EqualTo(ToolId.Shovel));
            Assert.That(ToolCatalog.ToolForUpgradeCard(3), Is.EqualTo(ToolId.Dynamite));
            Assert.That(ToolCatalog.ToolForUpgradeCard(5), Is.EqualTo(ToolId.Cutter));
            Assert.That(ToolCatalog.ToolForUpgradeCard(7), Is.Null, "Lamp is gear, not a tool slot.");
            for (int t = 0; t < ToolCatalog.ToolCount; t++)
            {
                ToolId tool = (ToolId)t;
                Assert.That(ToolCatalog.ToolForUpgradeCard(ToolCatalog.UpgradeCardIndex(tool)), Is.EqualTo(tool));
            }
        }

        [Test]
        public void SaveStore_Version6_RoundTrip_MigratesV4AndV5_RejectsOldAndFutureVersions_AndFallsBackToBackup()
        {
            string directory = Path.Combine(Application.dataPath, "..", "Temp", "GoldTonSaveTests");
            if (Directory.Exists(directory)) Directory.Delete(directory, true);

            try
            {
                var store = new SaveStore(directory);
                Assert.That(SaveStore.CurrentVersion, Is.EqualTo(6));
                var data = new SaveData
                {
                    totalGoldDg = 12345L,
                    coins = 6789L,
                    level = 7,
                    xp = 2600,
                    earnedPoints = 6,
                    spentPoints = 2,
                    goldXpApplied = 1000,
                    upgradeLevels = new[] { 2, 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1 },
                    skillRanks = new[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    goalActiveIndex = 4,
                    goalCompleted = new[] { true, true, true, false, false, false, false, false, false, false },
                    mountainData = new byte[] { 0, 10, 2, 5, 9, 1 },
                    mountainOpenedCaveMask = 3,
                    mountainBlocksBroken = 42,
                    backpackCount = 37,
                    backpackGoldDg = 1234L,
                    shippedGoldDg = 450000L,
                    godRestored = true,
                    finaleSeen = true,
                    introSeen = true,
                    artifactCollected = new[] { true, false },
                    nuggetCollected = new[] { false, true },
                    playerX = 1.5f,
                    playerY = 0.1f,
                    playerZ = -8f
                };
                Assert.That(store.Save(data), Is.True);
                SaveLoadResult loaded = store.Load();
                Assert.That(loaded.Loaded, Is.True);
                Assert.That(loaded.Data.totalGoldDg, Is.EqualTo(12345L));
                Assert.That(loaded.Data.upgradeLevels[0], Is.EqualTo(2));
                Assert.That(loaded.Data.mountainData, Is.EqualTo(new byte[] { 0, 10, 2, 5, 9, 1 }));
                Assert.That(loaded.Data.mountainOpenedCaveMask, Is.EqualTo(3));
                Assert.That(loaded.Data.version, Is.EqualTo(6));
                Assert.That(loaded.Data.backpackCount, Is.EqualTo(37));
                Assert.That(loaded.Data.backpackGoldDg, Is.EqualTo(1234L));
                Assert.That(loaded.Data.upgradeLevels[11], Is.EqualTo(1));
                Assert.That(loaded.Data.shippedGoldDg, Is.EqualTo(450000L));
                Assert.That(loaded.Data.godRestored, Is.True);
                Assert.That(loaded.Data.finaleSeen, Is.True);
                Assert.That(loaded.Data.introSeen, Is.True);

                // Backup fallback: a second save keeps the first as .bak; corrupting the primary loads the backup.
                data.totalGoldDg = 22222L;
                Assert.That(store.Save(data), Is.True);
                File.WriteAllText(store.SavePath, "{ broken json");
                SaveLoadResult backup = store.Load();
                Assert.That(backup.Loaded, Is.True);
                Assert.That(backup.UsedBackup, Is.True);
                Assert.That(backup.Data.totalGoldDg, Is.EqualTo(12345L));

                // Old river-era saves (v3) and future versions (v7) are rejected: a new game starts.
                store.Save(data);
                string json = File.ReadAllText(store.SavePath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 6", "\"version\": 3"));
                SaveLoadResult old = store.Load();
                Assert.That(old.Loaded, Is.False);
                Assert.That(old.Failed, Is.True, "A v3 save belongs to the river-era game and is rejected.");

                File.Delete(store.BackupPath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 6", "\"version\": 7"));
                SaveLoadResult future = store.Load();
                Assert.That(future.Loaded, Is.False);
                Assert.That(future.Failed, Is.True);

                // v4 (before the backpack) migrates all the way to v6 with an empty backpack and an old-player intro skip.
                File.Delete(store.BackupPath);
                File.WriteAllText(store.SavePath, json.Replace("\"version\": 6", "\"version\": 4"));
                SaveLoadResult migrated = store.Load();
                Assert.That(migrated.Loaded, Is.True, "A v4 save of the same mountain game keeps working.");
                Assert.That(migrated.Data.version, Is.EqualTo(6));
                Assert.That(migrated.Data.backpackCount, Is.EqualTo(0));
                Assert.That(migrated.Data.backpackGoldDg, Is.EqualTo(0L));
                Assert.That(migrated.Data.introSeen, Is.True);
                Assert.That(migrated.Data.shippedGoldDg, Is.EqualTo(0L));
                Assert.That(migrated.Data.totalGoldDg, Is.EqualTo(22222L));

                // v5 (backpack era, before the story) migrates to v6: keeps the backpack, skips the intro, no shipped gold.
                File.Delete(store.BackupPath);
                string v5Json = json.Replace("\"version\": 6", "\"version\": 5")
                    .Replace("\"shippedGoldDg\": 450000", "\"shippedGoldDg\": 0")
                    .Replace("\"godRestored\": true", "\"godRestored\": false")
                    .Replace("\"finaleSeen\": true", "\"finaleSeen\": false")
                    .Replace("\"introSeen\": true", "\"introSeen\": false");
                File.WriteAllText(store.SavePath, v5Json);
                SaveLoadResult v5 = store.Load();
                Assert.That(v5.Loaded, Is.True);
                Assert.That(v5.Data.version, Is.EqualTo(6));
                Assert.That(v5.Data.introSeen, Is.True, "Old saves do not replay the intro.");
                Assert.That(v5.Data.shippedGoldDg, Is.EqualTo(0L));
                Assert.That(v5.Data.godRestored, Is.False);
                Assert.That(v5.Data.backpackCount, Is.EqualTo(37), "The backpack survives the v5 -> v6 migration.");
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }
    }
}
