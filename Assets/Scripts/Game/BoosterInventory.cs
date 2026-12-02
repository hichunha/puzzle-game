using LevelGen.Core;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// How many of each booster the player owns, kept in PlayerPrefs. New players start with the numbers shown in the
    /// design (2 laser, 2 shuffle, 1 star bomb, 2 extra moves, 1 hammer, 2 undo). Replace this with your real inventory/shop when you have one.
    /// </summary>
    public static class BoosterInventory
    {
        private static readonly int[] Defaults = { 2, 2, 1, 2, 1, 2 };

        private static string Key(Booster b)
        {
            return "levelai_booster_" + (int)b;
        }

        public static int Count(Booster b)
        {
            int i = (int)b;
            return PlayerPrefs.GetInt(Key(b), i >= 0 && i < Defaults.Length ? Defaults[i] : 1);
        }

        public static void Add(Booster b, int amount)
        {
            PlayerPrefs.SetInt(Key(b), Mathf.Max(0, Count(b) + amount));
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        public static bool TryConsume(Booster b)
        {
            int c = Count(b);
            if (c <= 0) return false;
            PlayerPrefs.SetInt(Key(b), c - 1);
            AchievementSystem.AddStat(AchievementSystem.KHelpers, 1);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            return true;
        }

        public static string DisplayName(Booster b)
        {
            switch (b)
            {
                case Booster.Laser: return "Tia laser";
                case Booster.Shuffle: return "Xáo trộn";
                case Booster.StarBomb: return "Bom sao";
                case Booster.ExtraMoves: return "Thêm lượt";
                case Booster.Hammer: return "Búa";
                default: return "Hoàn tác";
            }
        }
    }
}
