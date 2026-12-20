using System.Collections;
using System.IO;
using GoldTon.Save;
using GoldTon.UI;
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

        /// <summary>
        /// v2.29: a normal scene load opens the main menu first. Tests that exercise gameplay call this helper to press
        /// «Играть» and skip the fresh-save intro film, landing in the live world with the HUD visible.
        /// </summary>
        public static IEnumerator EnterGameplay(MenuView menu, GameSession session)
        {
            if (menu != null && menu.CurrentScreen == MenuScreen.MainMenu)
            {
                menu.PlayFromMainMenu();
                yield return null;
            }

            if (menu != null && menu.CurrentScreen == MenuScreen.Intro)
            {
                menu.CloseScreen();
                yield return null;
            }

            if (session != null && session.IntroFilmActive)
            {
                session.FinishIntroFilm();
                yield return null;
            }

            yield return null;
            yield return null;
        }
    }
}
