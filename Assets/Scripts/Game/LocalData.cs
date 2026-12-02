using System;
using System.IO;
using LevelGen.AI;
using LevelGen.Unity;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>Everything the player owns on this device, in one place: used when switching accounts (login / logout).</summary>
    public static class LocalData
    {
        /// <summary>Raised after all local progress was erased; screens drop their cached state.</summary>
        public static event Action Reset;

        public static void Wipe(InfiniteLevelService service, string leaderboardUserId = null)
        {
            try
            {
                string dir = Application.persistentDataPath;
                string lv = Path.Combine(dir, "levels");
                if (Directory.Exists(lv)) Directory.Delete(lv, true);
                foreach (string f in Directory.GetFiles(dir, "level_ai_*")) File.Delete(f);
            }
            catch (Exception e) { Debug.LogWarning("LocalData: " + e.Message); }

            for (int i = 0; i < 3000; i++) PlayerPrefs.DeleteKey("levelai_stars_" + i);
            for (int i = 0; i < 8; i++) PlayerPrefs.DeleteKey("levelai_booster_" + i);
            PlayerPrefs.DeleteKey("levelai_hearts");
            PlayerPrefs.DeleteKey("levelai_hearts_t");
            PlayerPrefs.DeleteKey("levelai_coins");
            for (int i = 0; i < CloudSave.IntKeys.Count; i++) PlayerPrefs.DeleteKey(CloudSave.IntKeys[i]);
            for (int i = 0; i < CloudSave.StringKeys.Count; i++) PlayerPrefs.DeleteKey(CloudSave.StringKeys[i]);
            if (!string.IsNullOrEmpty(leaderboardUserId))
            {
                PlayerPrefs.DeleteKey("levelai_lb_cache_stars_" + leaderboardUserId);
                PlayerPrefs.DeleteKey("levelai_lb_cache_levels_" + leaderboardUserId);
            }
            PlayerPrefs.Save();

            if (service != null) service.ReplaceProfile(new PlayerProfile().ToText());
            if (Reset != null) Reset();
        }
    }
}
