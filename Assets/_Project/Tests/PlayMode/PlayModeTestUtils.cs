using GoldTon.Save;
using UnityEngine;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>Shared helpers for PlayMode tests: keep the real save slot and PlayerPrefs settings clean between tests.</summary>
    internal static class PlayModeTestUtils
    {
        private static readonly string[] SettingKeys =
        {
            "gt_volume_overall", "gt_volume_music", "gt_volume_sfx", "gt_sensitivity", "gt_invert_y", "gt_fullscreen"
        };

        public static void CleanPersistentState()
        {
            new SaveStore().Delete();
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
