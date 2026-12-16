using GoldTon.Save;
using NUnit.Framework;
using UnityEngine;

namespace GoldTon.Tests.PlayMode
{
    /// <summary>
    /// Shared helpers for PlayMode tests: keep the real save slot and PlayerPrefs settings clean between tests,
    /// and complete goals 1-2 when a test needs the shovel / sluice unlocked (GDD 11.3).
    /// </summary>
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

        /// <summary>Collects 5 nuggets (goal 1) and washes 50 g with the pan (goal 2): unlocks the shovel and the sluice.</summary>
        public static void UnlockShovelAndSluice(GameSession session)
        {
            int collected = 0;
            for (int i = 0; i < session.Nuggets.Length && collected < session.Balance.GoalNuggets; i++)
            {
                if (session.Nuggets[i] != null && session.TryCollectNugget(session.Nuggets[i]))
                {
                    collected++;
                }
            }

            session.CreditPanGold(session.Balance.GoalPanGoldDg);
            Assert.That(session.IsSluiceUnlocked, Is.True, "Goals 1-2 must unlock the shovel and the sluice.");
        }
    }
}
