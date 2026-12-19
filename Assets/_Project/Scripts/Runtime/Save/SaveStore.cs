using System;
using System.IO;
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
        public const int CurrentVersion = 7;
        public const int MinimumMigratableVersion = 4;
        public const string SaveFileName = "save_v1.json";
        public const string BackupFileName = "save_v1.bak.json";
        public const string TempFileName = "save_v1.tmp.json";

        private readonly string _directory;

        /// <summary>
        /// Optional directory override for automated tests (null in the game). Lets PlayMode tests use their own clean
        /// save slot without colliding with a running build that writes to the real persistentDataPath at the same time.
        /// </summary>
        public static string DirectoryOverride { get; set; }

        public SaveStore(string directory = null)
        {
            _directory = !string.IsNullOrEmpty(directory)
                ? directory
                : (!string.IsNullOrEmpty(DirectoryOverride) ? DirectoryOverride : Application.persistentDataPath);
        }

        public string DirectoryPath => _directory;

        public string SavePath => Path.Combine(_directory, SaveFileName);

        public string BackupPath => Path.Combine(_directory, BackupFileName);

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
                string tempPath = Path.Combine(_directory, TempFileName);
                File.WriteAllText(tempPath, json);
                if (File.Exists(SavePath))
                {
                    // Atomic swap: the previous save becomes .bak, the temp file becomes the new save.
                    File.Replace(tempPath, SavePath, BackupPath);
                }
                else
                {
                    File.Move(tempPath, SavePath);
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
            TryDelete(Path.Combine(_directory, TempFileName));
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
                else if (data.version != CurrentVersion)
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
