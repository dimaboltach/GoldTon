using System.IO;
using GoldTon.Save;
using UnityEngine;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>Shared helpers for PlayMode tests: keep the real save slot and PlayerPrefs settings clean between tests.</summary>
    internal static class PlayModeTestUtils
    {
        private static readonly string[] SettingKeys =
        {
            "gt_volume_overall", "gt_volume_music", "gt_volume_sfx", "gt_sensitivity", "gt_invert_y", "gt_fullscreen", "gt_nickname",
            "gt_character_look"
        };

        public static void CleanPersistentState()
        {
            // Isolated test save slot: a running standalone build may keep writing to the real persistentDataPath
            // during the PlayMode run, which used to leak its save (coins, ladders, torches...) into test scenes.
            SaveStore.DirectoryOverride = Path.Combine(Application.persistentDataPath, "PlayModeTestsSave");
            new SaveStore().Delete();
            new SaveStore(null, "save_coop").Delete();
            for (int i = 0; i < SettingKeys.Length; i++)
            {
                PlayerPrefs.DeleteKey(SettingKeys[i]);
            }

            PlayerPrefs.Save();
            Time.timeScale = 1f;
            AudioListener.volume = 1f;
        }
    }
}
