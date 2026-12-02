using System.IO;
using LevelGen.Core;
using LevelGen.Unity;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Remembers every level the AI generated (as JSON in persistentDataPath/levels) and the best result per level,
    /// so a level can be replayed later with exactly the same layout, goals and difficulty.
    /// A level is saved the moment it is generated; it is only replaced when the player loses it and the AI re-tunes it.
    /// </summary>
    public static class LevelStore
    {
        private static string Dir
        {
            get { return Path.Combine(Application.persistentDataPath, "levels"); }
        }

        private static string FileOf(int index)
        {
            return Path.Combine(Dir, "level_" + index + ".json");
        }

        public static bool Has(int index)
        {
            try { return File.Exists(FileOf(index)); } catch { return false; }
        }

        public static void Save(LevelData level)
        {
            if (level == null) return;
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FileOf(level.Index), LevelJson.ToJson(level));
                CloudSave.QueueLevel(level.Index);
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("LevelStore: could not save level " + level.Index + ": " + e.Message);
            }
        }

        public static LevelData Load(int index)
        {
            try
            {
                if (!File.Exists(FileOf(index))) return null;
                LevelData lv = LevelJson.FromJson(File.ReadAllText(FileOf(index)));
                if (lv != null) lv.Index = index;
                return lv;
            }
            catch (System.Exception e)
            {
                Debug.LogWarning("LevelStore: could not read level " + index + ": " + e.Message);
                return null;
            }
        }

        public static void Delete(int index)
        {
            try { if (File.Exists(FileOf(index))) File.Delete(FileOf(index)); } catch { }
        }

        /// <summary>The stored JSON of a level (for the cloud copy), or null.</summary>
        public static string ReadRaw(int index)
        {
            try { return File.Exists(FileOf(index)) ? File.ReadAllText(FileOf(index)) : null; } catch { return null; }
        }

        /// <summary>Writes a level that came from the cloud.</summary>
        public static void WriteRaw(int index, string json)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FileOf(index), json);
            }
            catch (System.Exception e) { Debug.LogWarning("LevelStore: could not restore level " + index + ": " + e.Message); }
        }

        public static void ForceStars(int index, int stars)
        {
            // A cloud restore must never erase a better local result.
            stars = Mathf.Clamp(stars, 0, 3);
            if (stars <= Stars(index)) return;
            PlayerPrefs.SetInt(StarKey(index), stars);
            PlayerPrefs.Save();
        }

        // ---- results

        private static string StarKey(int index) { return "levelai_stars_" + index; }

        /// <summary>0 = never completed, 1..3 = best stars.</summary>
        public static int Stars(int index)
        {
            return PlayerPrefs.GetInt(StarKey(index), 0);
        }

        public static void SetStars(int index, int stars)
        {
            if (stars <= Stars(index)) return;
            PlayerPrefs.SetInt(StarKey(index), Mathf.Clamp(stars, 1, 3));
            PlayerPrefs.Save();
            CloudSave.QueueLevel(index);
        }

        public static int StarsFor(int movesLeft, int movesTotal)
        {
            if (movesTotal <= 0) return 1;
            float r = (float)movesLeft / movesTotal;
            return r >= 0.3f ? 3 : (r >= 0.1f ? 2 : 1);
        }
    }
}
