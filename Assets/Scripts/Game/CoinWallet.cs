using System;
using LevelGen.Core;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>Coins ("xu"): earned after each level, spent in the shop. Stored in PlayerPrefs.</summary>
    public static class CoinWallet
    {
        private const string Key = "levelai_coins";

        // ---- tuning
        public static int StartCoins = 50;
        public static int BaseReward = 10;       // every first-time win
        public static int PerStar = 5;           // + this per star
        public static int BossBonus = 15;        // + for boss levels

        public static event Action Changed;

        public static int Coins { get { return Mathf.Max(0, PlayerPrefs.GetInt(Key, StartCoins)); } }

        public static void Add(int n)
        {
            PlayerPrefs.SetInt(Key, Mathf.Max(0, Coins + n));
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
        }

        public static bool TrySpend(int n)
        {
            if (Coins < n) return false;
            PlayerPrefs.SetInt(Key, Coins - n);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
            return true;
        }

        /// <summary>Coins for winning a level for the first time.</summary>
        public static int RewardFor(int stars, bool boss)
        {
            return BaseReward + PerStar * Mathf.Clamp(stars, 1, 3) + (boss ? BossBonus : 0);
        }
    }

    /// <summary>What the shop sells. Edit names and prices here.</summary>
    public static class Shop
    {
        public class Item
        {
            public string Name;
            public int Price;
            public Func<int> Owned;      // how many the player has (null = hide)
            public Action Give;
        }

        public static readonly Item[] Items =
        {
            new Item { Name = "Thêm lượt (+5)", Price = 30, Owned = () => BoosterInventory.Count(Booster.ExtraMoves),
                       Give = () => BoosterInventory.Add(Booster.ExtraMoves, 1) },
            new Item { Name = "Búa", Price = 50, Owned = () => BoosterInventory.Count(Booster.Hammer),
                       Give = () => BoosterInventory.Add(Booster.Hammer, 1) },
            new Item { Name = "Hoàn tác", Price = 30, Owned = () => BoosterInventory.Count(Booster.Undo),
                       Give = () => BoosterInventory.Add(Booster.Undo, 1) },
            new Item { Name = "1 tim", Price = 60, Owned = () => HeartSystem.Hearts, Give = () => HeartSystem.Add(1) },
            new Item { Name = "Đầy tim", Price = 200, Owned = null, Give = () => HeartSystem.Refill() },
        };

        /// <summary>null on success, else the reason it failed.</summary>
        public static string Buy(Item it)
        {
            if (it.Name == "1 tim" && HeartSystem.IsFull) return "Tim đã đầy";
            if (it.Name == "Đầy tim" && HeartSystem.IsFull) return "Tim đã đầy";
            if (!CoinWallet.TrySpend(it.Price)) return "Không đủ xu";
            it.Give();
            return null;
        }
    }
}
