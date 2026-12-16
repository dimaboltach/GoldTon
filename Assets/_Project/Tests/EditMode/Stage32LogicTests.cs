using System.Collections.Generic;
using System.IO;
using GoldTon.Deposits;
using GoldTon.Economy;
using GoldTon.Goals;
using GoldTon.Progression;
using GoldTon.Save;
using GoldTon.Washing;
using GoldTon.World;
using NUnit.Framework;
using UnityEngine;

namespace GoldTon.Tests.EditMode
{
    /// <summary>
    /// Stage 3.2-3.3 logic: crown timers and fever, golden fish event, heaps, save store (atomic write,
    /// backup fallback, versioned reset) and state restore on the rules classes.
    /// </summary>
    public sealed class Stage32LogicTests
    {
        private static BalanceConfig CreateBalance()
        {
            return ScriptableObject.CreateInstance<BalanceConfig>();
        }

        [Test]
        public void ActiveSkills_TimersCooldownAndFever_WorkAsSpecified()
        {
            var skills = new ActiveSkills();
            skills.ConfigureBonuses(3000, 3500);

            Assert.That(skills.TryActivate(ActiveSkills.SlotSpeed, false, 8f, 60f), Is.False, "A locked crown cannot be activated.");
            Assert.That(skills.TryActivate(ActiveSkills.SlotSpeed, true, 8f, 60f), Is.True);
            Assert.That(skills.IsActive(ActiveSkills.SlotSpeed), Is.True);
            Assert.That(skills.ToolSpeedBonusBp, Is.EqualTo(3000));
            Assert.That(skills.MovementBonusBp, Is.EqualTo(0));
            Assert.That(skills.TryActivate(ActiveSkills.SlotSpeed, true, 8f, 60f), Is.False, "No re-activation while active / on cooldown.");

            // Ticks report display changes.
            bool changedAny = false;
            for (int i = 0; i < 80; i++)
            {
                changedAny |= skills.Tick(0.1f);
            }

            Assert.That(changedAny, Is.True);
            Assert.That(skills.IsActive(ActiveSkills.SlotSpeed), Is.False);
            Assert.That(skills.ToolSpeedBonusBp, Is.EqualTo(0));
            Assert.That(skills.CooldownRemaining(ActiveSkills.SlotSpeed), Is.EqualTo(52f).Within(0.01f), "Cooldown counts down from activation.");

            Assert.That(skills.TryActivate(ActiveSkills.SlotSpeed, true, 8f, 60f), Is.False, "Still on cooldown.");
            skills.Tick(52f);
            Assert.That(skills.CooldownRemaining(ActiveSkills.SlotSpeed), Is.EqualTo(0f));
            Assert.That(skills.TryActivate(ActiveSkills.SlotSpeed, true, 8f, 60f), Is.True);

            // R: +35 % to tools and movement, water immunity while active.
            Assert.That(skills.TryActivate(ActiveSkills.SlotBreath, true, 8f, 45f), Is.True);
            Assert.That(skills.ToolSpeedBonusBp, Is.EqualTo(3000 + 3500));
            Assert.That(skills.MovementBonusBp, Is.EqualTo(3500));
            Assert.That(skills.HasWaterImmunity, Is.True);
            Assert.That(skills.TryActivate(ActiveSkills.SlotSense, true, 4f, 25f), Is.True);
            Assert.That(skills.HasRichSense, Is.True);

            skills.StartFever(20f);
            Assert.That(skills.IsFeverActive, Is.True);
            Assert.That(skills.FeverRemaining, Is.EqualTo(20f));
            skills.Tick(20f);
            Assert.That(skills.IsFeverActive, Is.False);
            Assert.That(skills.HasWaterImmunity, Is.False);
            Assert.That(skills.HasRichSense, Is.False);
            Assert.That(skills.ToolSpeedBonusBp, Is.EqualTo(0));
        }

        [Test]
        public void FishEvent_Cycle_UnlockWindowEscapeReturnCatch_AndRestore()
        {
            var fish = new FishEvent(12f, 10f, 60f);
            int appeared = 0;
            int escaped = 0;
            int caught = 0;
            fish.Appeared += () => appeared++;
            fish.Escaped += () => escaped++;
            fish.Caught += () => caught++;

            Assert.That(fish.Stage, Is.EqualTo(FishStage.Locked));
            fish.Tick(20f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Locked));

            fish.Unlock();
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Waiting));
            fish.Tick(11.9f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Waiting));
            fish.Tick(0.2f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Active));
            Assert.That(appeared, Is.EqualTo(1));

            fish.Tick(9.9f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Active), "The catch window lasts 10 seconds.");
            fish.Tick(0.2f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Escaped));
            Assert.That(escaped, Is.EqualTo(1));
            Assert.That(fish.TimeRemaining, Is.EqualTo(60f).Within(0.001f));

            fish.Tick(60f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Active), "The fish returns after the escape delay.");
            Assert.That(appeared, Is.EqualTo(2));

            Assert.That(fish.TryCatch(), Is.True);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Caught));
            Assert.That(caught, Is.EqualTo(1));
            Assert.That(fish.TryCatch(), Is.False, "The fish is caught once per demo.");
            fish.Tick(100f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Caught));

            // Delays reduced by "Рыбак" and restore: an active fish returns as a short waiting state.
            fish.SetDelays(6f, 30f);
            fish.Restore(FishStage.Active, 5f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Waiting));
            fish.Tick(3.1f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Active));
            fish.Tick(10.1f);
            Assert.That(fish.Stage, Is.EqualTo(FishStage.Escaped));
            Assert.That(fish.TimeRemaining, Is.EqualTo(30f).Within(0.001f));
        }

        [Test]
        public void HeapStore_DumpsUpToThreeMergesFourth_TakesPanAndShovelPortions()
        {
            var store = new HeapStore(3, 2.5f);
            Assert.That(store.AddDump(0f, 0f, 0f, 0L, 2, out _), Is.EqualTo(-1), "Empty dump is ignored.");

            int first = store.AddDump(1f, 0f, 1f, 50L, 2, out bool mergedFirst);
            Assert.That(first, Is.EqualTo(0));
            Assert.That(mergedFirst, Is.False);
            Assert.That(store.Count, Is.EqualTo(1));
            Assert.That(store.Heaps[0].TotalGoldDg, Is.EqualTo(50L));
            Assert.That(store.Heaps[0].PortionGoldDg.Count, Is.EqualTo(2));

            store.AddDump(5f, 0f, 5f, 40L, 1, out _);
            store.AddDump(9f, 0f, 9f, 60L, 2, out _);
            Assert.That(store.Count, Is.EqualTo(3));

            // Fourth dump merges into the nearest heap.
            store.AddDump(5.2f, 0f, 5.4f, 30L, 1, out bool merged);
            Assert.That(merged, Is.True);
            Assert.That(store.Count, Is.EqualTo(3));
            Assert.That(store.Heaps[1].TotalGoldDg, Is.EqualTo(70L));

            // Pan takes one portion; shovel load takes up to two.
            Assert.That(store.TryTakePortion(0, out long panGold), Is.True);
            Assert.That(panGold, Is.EqualTo(25L));
            Assert.That(store.Heaps[0].PortionGoldDg.Count, Is.EqualTo(1));
            long load = store.TakeLoad(2, 2, out int taken);
            Assert.That(taken, Is.EqualTo(2));
            Assert.That(load, Is.EqualTo(60L));
            Assert.That(store.Count, Is.EqualTo(2), "An emptied heap disappears.");

            // Pan tail return: puts the portion back at the source heap position or recreates the heap there.
            int returned = store.ReturnPortion(9f, 0f, 9f, 60L);
            Assert.That(returned, Is.GreaterThanOrEqualTo(0));
            HeapEntry recreated = store.Heaps[returned];
            Assert.That(recreated.X, Is.EqualTo(9f).Within(0.001f));
            Assert.That(recreated.TotalGoldDg, Is.EqualTo(60L));
        }

        [Test]
        public void DepositMaterials_ClayAndDenseGravel_StartHard_UntilSoftened()
        {
            // Sand / gravel are loose from the start and cannot be "softened".
            var sand = new DepositGrid(1, 1, 5, 3, 3, 20, 20, DepositMaterial.Sand);
            Assert.That(sand.IsSoftenableMaterial, Is.False);
            Assert.That(sand.IsHardAt(0), Is.False);
            Assert.That(sand.CanPanTake(0), Is.True);
            Assert.That(sand.CanShovelTake(0), Is.True);
            Assert.That(sand.CanEjectorTake(0), Is.True);
            Assert.That(sand.Soften(0), Is.False);

            // Clay: hard until softened; the pan never takes clay, the shovel and ejector take it only after softening.
            var clay = new DepositGrid(1, 2, 5, 3, 3, 20, 20, DepositMaterial.Clay);
            Assert.That(clay.GetCell(0).Material, Is.EqualTo(DepositMaterial.Clay));
            Assert.That(clay.GetCell(0).IsHard, Is.True);
            Assert.That(clay.CanPanTake(0), Is.False);
            Assert.That(clay.CanShovelTake(0), Is.False);
            Assert.That(clay.CanEjectorTake(0), Is.False);
            Assert.That(clay.Soften(0), Is.True);
            Assert.That(clay.Soften(0), Is.False, "Soften is idempotent.");
            Assert.That(clay.GetCell(0).IsHard, Is.False);
            Assert.That(clay.CanPanTake(0), Is.False, "The pan does not take clay even when soft.");
            Assert.That(clay.CanShovelTake(0), Is.True);
            Assert.That(clay.CanEjectorTake(0), Is.True);
            Assert.That(clay.IsHardAt(1), Is.True, "Soften affects only the aimed cell.");

            // Dense gravel: hard until softened; afterwards pan, shovel and ejector all work.
            var dense = new DepositGrid(1, 2, 5, 3, 3, 20, 20, DepositMaterial.DenseGravel);
            Assert.That(dense.CanPanTake(0), Is.False);
            Assert.That(dense.CanShovelTake(0), Is.False);
            Assert.That(dense.CanEjectorTake(0), Is.False);
            Assert.That(dense.Soften(0), Is.True);
            Assert.That(dense.CanPanTake(0), Is.True);
            Assert.That(dense.CanShovelTake(0), Is.True);
            Assert.That(dense.CanEjectorTake(0), Is.True);

            // Ejector takes exactly one portion; soften state survives a save snapshot and restore.
            long portion = dense.TakeOnePortion(0);
            Assert.That(portion, Is.EqualTo(dense.GetCell(0).PortionGoldDg));
            bool[] softenSnapshot = dense.GetSoftenSnapshot();
            Assert.That(softenSnapshot[0], Is.True);
            Assert.That(softenSnapshot[1], Is.False);
            var restored = new DepositGrid(1, 2, 5, 3, 3, 20, 20, DepositMaterial.DenseGravel);
            restored.RestoreSoften(softenSnapshot);
            Assert.That(restored.CanPanTake(0), Is.True);
            Assert.That(restored.IsHardAt(1), Is.True);
        }

        [Test]
        public void SaveStore_MigratesVersion1Save_ToVersion2()
        {
            string directory = Path.Combine(Application.dataPath, "..", "Temp", "GoldTonSaveMigrationTests");
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }

            try
            {
                var store = new SaveStore(directory);
                Directory.CreateDirectory(directory);
                // A v1 save written by the MVP build: no "softened" fields, version 1.
                var oldData = new SaveData
                {
                    version = 1,
                    totalGoldDg = 5000L,
                    coins = 500L,
                    level = 4,
                    xp = 400,
                    goalActiveIndex = 3,
                    goalCompleted = new[] { true, true, true, false, false, false, false },
                    deposits = new[] { new DepositSave { portionsRemaining = new[] { 3, 2 } } }
                };
                File.WriteAllText(store.SavePath, JsonUtility.ToJson(oldData, true));

                SaveLoadResult result = store.Load();
                Assert.That(result.Loaded, Is.True, "A v1 save must still load after the v2 schema update.");
                Assert.That(result.UsedBackup, Is.False);
                Assert.That(result.Data.version, Is.EqualTo(SaveStore.CurrentVersion));
                Assert.That(result.Data.totalGoldDg, Is.EqualTo(5000L));
                Assert.That(result.Data.level, Is.EqualTo(4));
                Assert.That(result.Data.deposits[0].portionsRemaining, Is.EqualTo(new[] { 3, 2 }));
                Assert.That(result.Data.deposits[0].softened, Is.Null.Or.Empty, "v1 saves have no softened flags; cells default to hard.");
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void SluiceCycle_ReportsLoadedWashedAndUnwashedProgress()
        {
            var cycle = new SluiceCycle(5, 12f);
            cycle.TryAddLoad(40L);
            cycle.TryAddLoad(55L);
            cycle.TryAddLoad(60L);
            Assert.That(cycle.LoadedGoldDg, Is.EqualTo(155L));
            Assert.That(cycle.WashedGoldDg, Is.EqualTo(0L));
            Assert.That(cycle.UnwashedGoldDg, Is.EqualTo(155L));
            Assert.That(cycle.WashedLoadsInTrough, Is.EqualTo(0));

            cycle.Tick(12f);
            Assert.That(cycle.ConcentrateDg, Is.EqualTo(40L));
            Assert.That(cycle.WashedGoldDg, Is.EqualTo(40L));
            Assert.That(cycle.UnwashedGoldDg, Is.EqualTo(115L));
            Assert.That(cycle.LoadedGoldDg, Is.EqualTo(155L));
            Assert.That(cycle.WashedLoadsInTrough, Is.EqualTo(1));

            cycle.Tick(12f);
            Assert.That(cycle.WashedGoldDg, Is.EqualTo(95L));
            Assert.That(cycle.UnwashedGoldDg, Is.EqualTo(60L));
            Assert.That(cycle.WashedLoadsInTrough, Is.EqualTo(2));

            Assert.That(cycle.TryCollect(out long collected), Is.True);
            Assert.That(collected, Is.EqualTo(95L));
            Assert.That(cycle.LoadedGoldDg, Is.EqualTo(60L), "Collected concentrate leaves the trough; the remaining load is still counted.");
            Assert.That(cycle.WashedLoadsInTrough, Is.EqualTo(0));
        }

        [Test]
        public void SaveStore_WritesAtomically_BacksUp_AndFallsBackOnCorruption()
        {
            string directory = Path.Combine(Application.dataPath, "..", "Temp", "GoldTonSaveTests");
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }

            try
            {
                var store = new SaveStore(directory);
                var data = new SaveData
                {
                    totalGoldDg = 12345L,
                    coins = 678L,
                    xp = 260,
                    level = 3,
                    earnedPoints = 2,
                    spentPoints = 1,
                    upgradeLevels = new[] { 1, 0, 2, 0, 0 },
                    skillRanks = new[] { 1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 },
                    goalActiveIndex = 2,
                    goalCompleted = new[] { true, true, false, false, false, false, false },
                    deposits = new[] { new DepositSave { portionsRemaining = new[] { 3, 2, 0 } } },
                    heaps = new[] { new HeapSave { x = 1.5f, y = 0f, z = 2.5f, portionGoldDg = new[] { 25, 27 } } },
                    sluice = new SluiceSave
                    {
                        installed = true,
                        padIndex = 1,
                        loadGoldDg = new long[] { 40L, 55L },
                        loadRemainingSeconds = new float[] { 0f, 7.5f },
                        loadWashed = new bool[] { true, false },
                        washedLoadsCount = 4
                    }
                };

                SaveLoadResult none = store.Load();
                Assert.That(none.Loaded, Is.False);
                Assert.That(none.Failed, Is.False, "No save yet is a normal new game, not a failure.");

                Assert.That(store.Save(data), Is.True);
                Assert.That(File.Exists(store.SavePath), Is.True);
                SaveLoadResult loaded = store.Load();
                Assert.That(loaded.Loaded, Is.True);
                Assert.That(loaded.UsedBackup, Is.False);
                Assert.That(loaded.Data.totalGoldDg, Is.EqualTo(12345L));
                Assert.That(loaded.Data.coins, Is.EqualTo(678L));
                Assert.That(loaded.Data.level, Is.EqualTo(3));
                Assert.That(loaded.Data.upgradeLevels[2], Is.EqualTo(2));
                Assert.That(loaded.Data.heaps[0].portionGoldDg, Is.EqualTo(new[] { 25, 27 }));
                Assert.That(loaded.Data.sluice.loadGoldDg, Is.EqualTo(new long[] { 40L, 55L }));
                Assert.That(loaded.Data.sluice.loadRemainingSeconds[1], Is.EqualTo(7.5f).Within(0.001f));
                Assert.That(loaded.Data.version, Is.EqualTo(SaveStore.CurrentVersion));

                // Second save moves the previous save into .bak.
                data.totalGoldDg = 20000L;
                Assert.That(store.Save(data), Is.True);
                Assert.That(File.Exists(store.BackupPath), Is.True, "The previous save must be kept as .bak.");
                Assert.That(store.Load().Data.totalGoldDg, Is.EqualTo(20000L));

                // Corrupted primary: fall back to the backup.
                File.WriteAllText(store.SavePath, "{ not valid json");
                SaveLoadResult fromBackup = store.Load();
                Assert.That(fromBackup.Loaded, Is.True);
                Assert.That(fromBackup.UsedBackup, Is.True);
                Assert.That(fromBackup.Data.totalGoldDg, Is.EqualTo(12345L));

                // Corrupted primary and backup: failed load (new game + notice), no exception.
                File.WriteAllText(store.BackupPath, "broken");
                SaveLoadResult failed = store.Load();
                Assert.That(failed.Loaded, Is.False);
                Assert.That(failed.Failed, Is.True);

                // Unknown future version is rejected.
                File.WriteAllText(store.SavePath, "{\"version\": 999, \"totalGoldDg\": 1}");
                Assert.That(store.Load().Loaded, Is.False);

                store.Delete();
                Assert.That(File.Exists(store.SavePath), Is.False);
                Assert.That(File.Exists(store.BackupPath), Is.False);
            }
            finally
            {
                if (Directory.Exists(directory))
                {
                    Directory.Delete(directory, true);
                }
            }
        }

        [Test]
        public void RulesClasses_RestoreSavedState()
        {
            BalanceConfig balance = CreateBalance();

            // Deposit grid portions restore.
            var grid = new DepositGrid(2, 2, 11, 3, 4, 20, 26);
            int[] before = grid.GetPortionsSnapshot();
            grid.TakePanPortion(0);
            int[] savedPortions = grid.GetPortionsSnapshot();
            grid.RestorePortions(before);
            Assert.That(grid.GetPortionsSnapshot(), Is.EqualTo(before));
            grid.RestorePortions(savedPortions);
            var fresh = new DepositGrid(2, 2, 11, 3, 4, 20, 26);
            Assert.That(grid.RemainingGoldDg, Is.EqualTo(fresh.RemainingGoldDg - fresh.GetCell(0).PortionGoldDg));

            // Sluice loads restore (washed + washing + concentrate).
            var cycle = new SluiceCycle(5, 12f);
            cycle.TryAddLoad(40L);
            cycle.TryAddLoad(55L);
            cycle.Tick(6f);
            var restored = new SluiceCycle(5, 12f);
            restored.RestoreCounters(3);
            for (int i = 0; i < cycle.LoadCount; i++)
            {
                cycle.GetLoad(i, out long gold, out float remaining, out bool washed);
                restored.RestoreLoad(gold, remaining, washed);
            }

            Assert.That(restored.LoadCount, Is.EqualTo(2));
            Assert.That(restored.WashedLoadsCount, Is.EqualTo(3));
            Assert.That(restored.ActiveLoadGoldDg, Is.EqualTo(40L));
            Assert.That(restored.ActiveRemainingSeconds, Is.EqualTo(6f).Within(0.001f));
            Assert.That(restored.ActiveProgress, Is.EqualTo(0.5f).Within(0.01f));

            // Goals restore keeps all counters and the active index.
            var goals = new GoalSystem(balance);
            goals.RestoreState(3, new[] { true, true, true, false, false, false, false }, 500L, 3, 5, true, false, 1, 0, 900L);
            Assert.That(goals.ActiveIndex, Is.EqualTo(3));
            Assert.That(goals.IsCompleted(2), Is.True);
            Assert.That(goals.SluiceInstalled, Is.True);
            Assert.That(goals.NuggetsCollected, Is.EqualTo(5));
            goals.RegisterPurchase();
            Assert.That(goals.ActiveIndex, Is.EqualTo(4), "A restored goal 4 is satisfied retroactively by the purchase count.");
            goals.RegisterFishCaught();
            Assert.That(goals.FishCaught, Is.True);

            // Ledger + progression restore.
            var ledger = new GoldLedger();
            ledger.Restore(1500L, 350L);
            Assert.That(ledger.TotalGoldDg, Is.EqualTo(1500L));
            Assert.That(ledger.Coins, Is.EqualTo(350L));
            var progression = new PlayerProgression(balance, ledger);
            var levels = new List<int>();
            progression.LevelGained += levels.Add;
            progression.RestoreState(260, 4, 3, 1, 26, new[] { 1, 0, 0, 2, 0 }, new[] { 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 });
            Assert.That(progression.Level, Is.EqualTo(4));
            Assert.That(progression.Xp, Is.EqualTo(260));
            Assert.That(progression.FreePoints, Is.EqualTo(1));
            Assert.That(progression.GetUpgradeLevel(3), Is.EqualTo(2));
            Assert.That(progression.PanGoldBp, Is.EqualTo(2000), "2 ranks of Набитая рука are restored.");
            Assert.That(levels, Is.Empty, "Restoring must not raise level-up events.");

            progression.GrantBonusPoint();
            Assert.That(progression.EarnedPoints, Is.EqualTo(4));
            Assert.That(progression.FreePoints, Is.EqualTo(2));
        }

        [Test]
        public void DerivedBonuses_DurationHoldLuckMiniNuggetFisherWater()
        {
            BalanceConfig balance = CreateBalance();
            var ledger = new GoldLedger();
            var progression = new PlayerProgression(balance, ledger);
            ledger.AddGold(20000L);
            progression.AddGoldXp(20000L);
            Assert.That(progression.Level, Is.EqualTo(7), "2 000 g = 2 000 XP reaches level 7 in the 20-level curve.");
            Assert.That(progression.EarnedPoints, Is.EqualTo(6));

            Assert.That(progression.TryInvestSkill(6), Is.True, "Шлих 1");
            Assert.That(progression.PanMiniNuggetChanceBonusBp, Is.EqualTo(2500));
            Assert.That(progression.TryInvestSkill(7), Is.True, "Рыбак 1");
            Assert.That(progression.FisherXpBonusBp, Is.EqualTo(2500));
            Assert.That(progression.FisherDelayReductionBp, Is.EqualTo(2500));
            Assert.That(progression.TryInvestSkill(8), Is.True, "Фарт 1");
            Assert.That(progression.LuckGoldBp, Is.EqualTo(1000));
            Assert.That(progression.TryInvestSkill(10), Is.True, "Лёгкий шаг 1");
            Assert.That(progression.WaterSlowdownReductionBp, Is.EqualTo(2000));
            Assert.That(progression.TryInvestSkill(12), Is.True, "Выдержка 1");
            Assert.That(progression.HoldDurationBonusBp, Is.EqualTo(1500));
            Assert.That(progression.FreePoints, Is.EqualTo(1));

            // Crowns are learned flags.
            progression.TryResetSkills();
            Assert.That(progression.IsCrownLearned(4), Is.False);
            Assert.That(progression.TryInvestSkill(0), Is.True);
            Assert.That(progression.TryInvestSkill(1), Is.True);
            Assert.That(progression.TryInvestSkill(2), Is.True);
            Assert.That(progression.TryInvestSkill(3), Is.True);
            Assert.That(progression.IsCrownAvailable(4), Is.True);
            Assert.That(progression.TryInvestSkill(4), Is.True);
            Assert.That(progression.IsCrownLearned(4), Is.True);
            Assert.That(progression.IsCrownLearned(9), Is.False);
        }
    }
}
