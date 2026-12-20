using System;
using System.IO;
using GoldTon.Progression;
using UnityEngine;

namespace GoldTon.Save
{
    public sealed class SaveLoadResult
    {
        public SaveData Data;
        public bool Loaded;
        public bool UsedBackup;
        public bool Failed;
    }

    /// <summary>
    /// Single-slot versioned JSON save (GDD 14.2-14.4): Application.persistentDataPath/save_v1.json with a
    /// save_v1.bak.json backup, atomic temp-file replace and safe fallback to the backup or a new game.
    /// Plain C# so EditMode tests can point it at a temporary directory.
    /// </summary>
    public sealed class SaveStore
    {
        public const int CurrentVersion = 10;
        public const int MinimumMigratableVersion = 4;
        public const string SaveFileName = "save_v1.json";
        public const string BackupFileName = "save_v1.bak.json";
        public const string TempFileName = "save_v1.tmp.json";

        private readonly string _directory;
        private readonly string _tempPath;

        /// <summary>
        /// Optional directory override for automated tests (null in the game). Lets PlayMode tests use their own clean
        /// save slot without colliding with a running build that writes to the real persistentDataPath at the same time.
        /// </summary>
        public static string DirectoryOverride { get; set; }

        public SaveStore(string directory = null, string slot = null)
        {
            _directory = !string.IsNullOrEmpty(directory)
                ? directory
                : (!string.IsNullOrEmpty(DirectoryOverride) ? DirectoryOverride : Application.persistentDataPath);
            string prefix = string.IsNullOrEmpty(slot) ? "save_v1" : slot;
            SavePath = Path.Combine(_directory, prefix + ".json");
            BackupPath = Path.Combine(_directory, prefix + ".bak.json");
            _tempPath = Path.Combine(_directory, prefix + ".tmp.json");
        }

        public string DirectoryPath => _directory;

        public string SavePath { get; }

        public string BackupPath { get; }

        public bool Save(SaveData data)
        {
            if (data == null)
            {
                return false;
            }

            try
            {
                System.IO.Directory.CreateDirectory(_directory);
                data.version = CurrentVersion;
                data.savedAtUtc = DateTime.UtcNow.ToString("o");
                string json = JsonUtility.ToJson(data, true);
                File.WriteAllText(_tempPath, json);
                if (File.Exists(SavePath))
                {
                    // Atomic swap: the previous save becomes .bak, the temp file becomes the new save.
                    File.Replace(_tempPath, SavePath, BackupPath);
                }
                else
                {
                    File.Move(_tempPath, SavePath);
                }

                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[SaveStore] Failed to save: " + exception.Message);
                return false;
            }
        }

        public SaveLoadResult Load()
        {
            var result = new SaveLoadResult();
            SaveData primary = TryRead(SavePath);
            if (primary != null)
            {
                result.Data = primary;
                result.Loaded = true;
                return result;
            }

            if (File.Exists(SavePath) || File.Exists(BackupPath))
            {
                SaveData backup = TryRead(BackupPath);
                if (backup != null)
                {
                    result.Data = backup;
                    result.Loaded = true;
                    result.UsedBackup = true;
                    return result;
                }

                result.Failed = true;
            }

            return result;
        }

        public void Delete()
        {
            TryDelete(SavePath);
            TryDelete(BackupPath);
            TryDelete(_tempPath);
        }

        private static SaveData TryRead(string path)
        {
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                string json = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(json))
                {
                    return null;
                }

                SaveData data = JsonUtility.FromJson<SaveData>(json);
                if (data == null || data.version < MinimumMigratableVersion || data.version > CurrentVersion)
                {
                    return null;
                }

                // The «Сердце горы» world starts at v4; older river-era saves (v1-v3) describe a different game
                // and are rejected (a new game starts with a notice).
                //   v4 -> v5 adds an empty backpack (ore now turns into coins only at the crusher);
                //   v5 -> v6 adds shipped gold, the God restore flag and the intro/finale flags;
                //   v6 -> v7 separates money from gold (coins are re-based from dg to coins: /10) and adds the
                //            tutorial step; old saves skip the coach tips and the intro film.
                //   v7 -> v8 (game v2.23): removes the shovel card (remaps upgrade indices, adds the crusher card and
                //            dynamite charges) and grants 6 skill points per level so all skills can be maxed.
                //   v8 -> v9 (game v2.28): the enlarged randomized mountain has new grid dimensions, so old voxel
                //            snapshots are dropped (the fresh mountain is generated from a new seed); adds the
                //            dynamite purchase counter and dropped-ore piles. Story/economy/pickup flags are kept.
                if (data.version == 4)
                {
                    data.backpackCount = 0;
                    data.backpackGoldDg = 0L;
                    data.version = 5;
                }

                if (data.version == 5)
                {
                    data.shippedGoldDg = 0L;
                    data.godRestored = false;
                    data.finaleSeen = false;
                    data.introSeen = true;
                    data.version = 6;
                }

                if (data.version == 6)
                {
                    data.coins = data.coins / 10L;
                    data.tutorialStep = 4;
                    data.version = 7;
                }

                if (data.version == 7)
                {
                    data.upgradeLevels = MigrateUpgradeLevelsV7toV8(data.upgradeLevels);
                    data.toolUsed = MigrateToolUsedV7toV8(data.toolUsed);
                    if (data.dynamiteCharges < 0)
                    {
                        data.dynamiteCharges = 0;
                    }

                    // Old saves earned 1 point per level; v2.23 gives PointsPerLevel (6) per level plus milestone points,
                    // so a level-20 character can max every skill. Preserve already-spent points.
                    int milestones = CountMilestones(data.goalCompleted);
                    int newEarned = Math.Max(Math.Max(0, data.level - 1) * GoldTon.Progression.PlayerProgression.PointsPerLevel + milestones, data.spentPoints);
                    data.earnedPoints = Math.Max(data.earnedPoints, newEarned);
                    data.version = 8;
                }

                if (data.version == 8)
                {
                    // The v2.28 mountain is much bigger (160 x 180 x 160 voxels vs 104 x 76 x 104): the old voxel
                    // snapshot cannot be applied, so a fresh enlarged random mountain is generated while all
                    // economy, upgrades, story and collected pickup flags carry over.
                    data.mountainSeed = 0;
                    data.mountainData = Array.Empty<byte>();
                    data.mountainOpenedCaveMask = 0;
                    data.mountainHeartBroken = false;
                    data.mountainBlocksBroken = 0;
                    data.mountainVeinVoxels = 0;
                    data.mountainCrystalVoxels = 0;
                    data.mountainDeepestDepth = 0f;
                    data.mountainDeepestMaterial = -1;
                    data.announcedDepthMeters = 0f;
                    data.visitedStrataMask = 0;
                    data.crystalsFound = 0;
                    data.dynamiteBought = 0;
                    data.droppedOre = Array.Empty<DroppedOreSaveData>();
                    data.version = 9;
                }

                if (data.version == 9)
                {
                    // v9 -> v10 (game v2.31): 14 combined upgrade cards became 24 cards — every weapon now has separate
                    // power / radius / speed cards (the old combined levels are split into the matching new cards).
                    // Skill points: milestones no longer grant bonus points and crowns cost 2 points, so total earned
                    // points at level 20 equal the exact cost of the whole skill tree (114); trim excess free points
                    // that old saves could accumulate (and that RestoreState used to inflate even further).
                    data.upgradeLevels = MigrateUpgradeLevelsV9toV10(data.upgradeLevels);
                    int pointCap = Math.Max(0, data.level - 1) * GoldTon.Progression.PlayerProgression.PointsPerLevel;
                    if (data.earnedPoints > pointCap)
                    {
                        data.earnedPoints = pointCap;
                    }

                    data.dynamiteBought = Math.Max(0, data.dynamiteBought);
                    data.version = 10;
                }

                if (data.version != CurrentVersion)
                {
                    return null;
                }

                return data;
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[SaveStore] Failed to read " + path + ": " + exception.Message);
                return null;
            }
        }

        // v7 card order: 0 pick, 1 shovel, 2 jackhammer, 3 dynamite, 4 drill, 5 cutter, 6 hands, 7 lamp, 8 boots,
        // 9 luck, 10 sense, 11 backpack, 12 jump, 13 run.
        // v8 card order: 0 pick, 1 jackhammer, 2 dynamite, 3 drill, 4 cutter, 5 hands, 6 lamp, 7 boots, 8 crusher,
        // 9 backpack, 10 jump, 11 run, 12 luck, 13 sense. The removed shovel's level is dropped; crusher starts at 0.
        private static int[] MigrateUpgradeLevelsV7toV8(int[] old)
        {
            var result = new int[14];
            if (old == null)
            {
                return result;
            }

            int Old(int index) => index >= 0 && index < old.Length ? Math.Max(0, old[index]) : 0;
            result[0] = Old(0);   // pick
            result[1] = Old(2);   // jackhammer
            result[2] = Old(3);   // dynamite
            result[3] = Old(4);   // drill
            result[4] = Old(5);   // cutter
            result[5] = Old(6);   // hands
            result[6] = Old(7);   // lamp
            result[7] = Old(8);   // boots
            result[8] = 0;        // crusher (new card)
            result[9] = Old(11);  // backpack
            result[10] = Old(12); // jump
            result[11] = Old(13); // run
            result[12] = Old(9);  // luck
            result[13] = Old(10); // sense
            return result;
        }

        // v9 card order (14): 0 pick, 1 jackhammer, 2 dynamite, 3 drill, 4 cutter, 5 hands, 6 lamp, 7 boots, 8 crusher,
        // 9 backpack, 10 jump, 11 run, 12 luck, 13 sense.
        // v10 card order (24): 0..2 pick power/radius/speed; 3..5 jackhammer power/radius/speed; 6..8 dynamite
        // power/radius/cooldown; 9..11 drill power/radius/speed; 12..14 cutter power/radius/speed; 15 hands, 16 lamp,
        // 17 boots, 18 crusher, 19 backpack, 20 jump, 21 run, 22 luck, 23 sense.
        private static int[] MigrateUpgradeLevelsV9toV10(int[] old)
        {
            var result = new int[24];
            if (old == null)
            {
                return result;
            }

            int Old(int index) => index >= 0 && index < old.Length ? Math.Max(0, old[index]) : 0;
            int pick = Old(0);
            int jack = Old(1);
            int dynamite = Old(2);
            int drill = Old(3);
            int cutter = Old(4);
            // Old pick improved both power and radius (and heavy cooldown): carry its level into all three new cards.
            result[PlayerProgression.PickPowerUpgradeIndex] = pick;
            result[PlayerProgression.PickRadiusUpgradeIndex] = pick;
            result[PlayerProgression.PickSpeedUpgradeIndex] = pick;
            // Old jackhammer improved power + speed; its radius card is new and starts at 0.
            result[PlayerProgression.JackhammerPowerUpgradeIndex] = jack;
            result[PlayerProgression.JackhammerSpeedUpgradeIndex] = jack;
            // Old dynamite improved radius + cooldown; the new blast-power card starts at 0.
            result[PlayerProgression.DynamiteRadiusUpgradeIndex] = dynamite;
            result[PlayerProgression.DynamiteSpeedUpgradeIndex] = dynamite;
            // Old drill improved power + speed; radius is new.
            result[PlayerProgression.DrillPowerUpgradeIndex] = drill;
            result[PlayerProgression.DrillSpeedUpgradeIndex] = drill;
            // Old cutter improved radius + speed; power is new.
            result[PlayerProgression.CutterRadiusUpgradeIndex] = cutter;
            result[PlayerProgression.CutterSpeedUpgradeIndex] = cutter;
            // Gear cards keep their levels (shifted from 5..13 to 15..23).
            result[PlayerProgression.HandsUpgradeIndex] = Old(5);
            result[PlayerProgression.LampUpgradeIndex] = Old(6);
            result[PlayerProgression.BootsUpgradeIndex] = Old(7);
            result[PlayerProgression.CrusherUpgradeIndex] = Old(8);
            result[PlayerProgression.BackpackUpgradeIndex] = Old(9);
            result[PlayerProgression.JumpUpgradeIndex] = Old(10);
            result[PlayerProgression.RunUpgradeIndex] = Old(11);
            result[PlayerProgression.LuckUpgradeIndex] = Old(12);
            result[PlayerProgression.SenseUpgradeIndex] = Old(13);
            return result;
        }

        // v7 toolUsed: 0 hands, 1 pick, 2 shovel, 3 jackhammer, 4 dynamite, 5 drill, 6 cutter.
        private static bool[] MigrateToolUsedV7toV8(bool[] old)
        {
            var result = new bool[6];
            if (old == null)
            {
                return result;
            }

            bool Old(int index) => index >= 0 && index < old.Length && old[index];
            result[0] = Old(0); // hands
            result[1] = Old(1); // pick
            result[2] = Old(3); // jackhammer
            result[3] = Old(4); // dynamite
            result[4] = Old(5); // drill
            result[5] = Old(6); // cutter
            return result;
        }

        private static int CountMilestones(bool[] goalCompleted)
        {
            if (goalCompleted == null)
            {
                return 0;
            }

            int count = 0;
            int[] milestoneGoals = { 1, 5, 8, 9 }; // FirstGold, Depth, Collector, Heart
            for (int i = 0; i < milestoneGoals.Length; i++)
            {
                int index = milestoneGoals[i];
                if (index < goalCompleted.Length && goalCompleted[index])
                {
                    count++;
                }
            }

            return count;
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("[SaveStore] Failed to delete " + path + ": " + exception.Message);
            }
        }
    }
}
