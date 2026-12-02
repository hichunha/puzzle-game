using System;
using System.Collections.Generic;
using LevelGen.Core;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Daily quests ("Nhật ký nhiệm vụ"): every day 3 of 6 quest kinds are drawn at random, with random targets and rewards
    /// (coins or a helper). The draw is deterministic for (day, player), so it is the same on every device. Progress is
    /// counted while playing and everything resets at local midnight. Finishing all three gives a bonus.
    /// </summary>
    public static class QuestSystem
    {
        public enum Kind { Dots = 0, Wins = 1, Loops = 2, ThreeStars = 3, Stars = 4, LongPath = 5 }
        public const int KindCount = 6;
        public const int LongPathDots = 8;
        public const int BonusCoins = 30;

        public class Quest
        {
            public Kind Kind;
            public string Title;
            public string Unit;
            public int Target;
            public int Coins;
            public int HelperAmount;     // 0 = coins only
            public Booster Helper;
            public string RewardText;
        }

        public static event Action Changed;

        private const string KDay = "levelai_quest_day";
        private const string KToday = "levelai_quest_coins";
        private const string KSalt = "levelai_quest_salt";
        private const string KBonus = "levelai_quest_bonus";

        private static int _cacheDay = -1;
        private static int _cacheSalt;
        private static Quest[] _cache;

        private static string KP(Kind k) { return "levelai_quest_p_" + (int)k; }
        private static string KC(Kind k) { return "levelai_quest_c_" + (int)k; }

        private static int DayNumber { get { return int.Parse(DateTime.Now.ToString("yyyyMMdd")); } }

        private static int Salt
        {
            get
            {
                int s = PlayerPrefs.GetInt(KSalt, 0);
                if (s == 0)
                {
                    s = (int)((DateTime.UtcNow.Ticks ^ SystemInfo.deviceUniqueIdentifier.GetHashCode()) & 0x7FFFFFFF);
                    if (s == 0) s = 12345;
                    PlayerPrefs.SetInt(KSalt, s);
                    PlayerPrefs.Save();
                    CloudSave.MarkDirty();
                }
                return s;
            }
        }

        /// <summary>Starts a new day when the date changed: clears progress and claims.</summary>
        public static void EnsureDay()
        {
            int d = DayNumber;
            if (PlayerPrefs.GetInt(KDay, 0) == d) return;
            for (int i = 0; i < KindCount; i++)
            {
                PlayerPrefs.DeleteKey(KP((Kind)i));
                PlayerPrefs.DeleteKey(KC((Kind)i));
            }
            PlayerPrefs.SetInt(KToday, 0);
            PlayerPrefs.SetInt(KBonus, 0);
            PlayerPrefs.SetInt(KDay, d);
            PlayerPrefs.Save();
        }

        /// <summary>Today's three quests (random, but stable for the whole day).</summary>
        public static Quest[] Today()
        {
            int day = DayNumber;
            int salt = Salt;
            if (_cache != null && _cacheDay == day && _cacheSalt == salt) return _cache;

            System.Random rnd = new System.Random(unchecked(day * 7919 + salt));
            List<int> pool = new List<int>();
            for (int i = 0; i < KindCount; i++) pool.Add(i);
            List<Quest> list = new List<Quest>();
            for (int n = 0; n < 3; n++)
            {
                int pick = rnd.Next(pool.Count);
                list.Add(Make((Kind)pool[pick], rnd));
                pool.RemoveAt(pick);
            }
            _cache = list.ToArray();
            _cacheDay = day;
            _cacheSalt = salt;
            return _cache;
        }

        private static Quest Make(Kind k, System.Random rnd)
        {
            Quest q = new Quest();
            q.Kind = k;
            int n;
            switch (k)
            {
                case Kind.Dots:
                    n = 30 + 10 * rnd.Next(0, 7);
                    q.Title = "Nối " + n + " chấm"; q.Unit = "chấm đã nối"; q.Target = n; q.Coins = n / 2; break;
                case Kind.Wins:
                    n = rnd.Next(2, 5);
                    q.Title = "Thắng " + n + " màn"; q.Unit = "màn hoàn thành"; q.Target = n; q.Coins = 15 * n; break;
                case Kind.Loops:
                    n = rnd.Next(1, 4);
                    q.Title = "Tạo " + n + " vòng vuông"; q.Unit = "vòng khép kín"; q.Target = n; q.Coins = 15 * n + 5; break;
                case Kind.ThreeStars:
                    n = rnd.Next(1, 3);
                    q.Title = "Đạt 3 sao " + n + " lần"; q.Unit = "lần đạt 3 sao"; q.Target = n; q.Coins = 25 * n; break;
                case Kind.Stars:
                    n = rnd.Next(4, 9);
                    q.Title = "Thu thập " + n + " sao"; q.Unit = "sao đã thu"; q.Target = n; q.Coins = 5 * n; break;
                default:
                    n = rnd.Next(1, 3);
                    q.Title = "Nối chuỗi " + LongPathDots + "+ chấm" + (n > 1 ? " " + n + " lần" : "");
                    q.Unit = "chuỗi dài"; q.Target = n; q.Coins = 20 * n; break;
            }
            // about one quest in three pays in a helper instead of coins
            if (rnd.NextDouble() < 0.33)
            {
                Booster[] hs = { Booster.Hammer, Booster.ExtraMoves, Booster.Undo };
                q.Helper = hs[rnd.Next(hs.Length)];
                q.HelperAmount = 1;
                q.Coins = 0;
            }
            if (q.HelperAmount > 0)
            {
                switch (q.Helper)
                {
                    case Booster.ExtraMoves: q.RewardText = "Thêm lượt"; break;
                    case Booster.Hammer: q.RewardText = "Thêm búa"; break;
                    case Booster.Undo: q.RewardText = "+1 Hoàn tác"; break;
                    default: q.RewardText = "+1 " + BoosterInventory.DisplayName(q.Helper); break;
                }
            }
            else q.RewardText = "+" + q.Coins + " xu";
            return q;
        }

        public static int Progress(Quest q)
        {
            EnsureDay();
            return Mathf.Min(q.Target, PlayerPrefs.GetInt(KP(q.Kind), 0));
        }

        public static bool Claimed(Quest q)
        {
            EnsureDay();
            return PlayerPrefs.GetInt(KC(q.Kind), 0) == 1;
        }

        public static bool CanClaim(Quest q)
        {
            return !Claimed(q) && Progress(q) >= q.Target;
        }

        public static int CoinsClaimedToday
        {
            get { EnsureDay(); return PlayerPrefs.GetInt(KToday, 0); }
        }

        public static int ClaimedCount()
        {
            Quest[] qs = Today();
            int n = 0;
            for (int i = 0; i < qs.Length; i++) if (Claimed(qs[i])) n++;
            return n;
        }

        public static bool BonusClaimed { get { EnsureDay(); return PlayerPrefs.GetInt(KBonus, 0) == 1; } }
        public static bool CanClaimBonus { get { return !BonusClaimed && ClaimedCount() >= 3; } }

        public static bool ClaimBonus()
        {
            if (!CanClaimBonus) return false;
            PlayerPrefs.SetInt(KBonus, 1);
            PlayerPrefs.SetInt(KToday, CoinsClaimedToday + BonusCoins);
            CoinWallet.Add(BonusCoins);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
            GameAudio.PlayQuestReward();
            return true;
        }

        public static int SecondsToReset
        {
            get
            {
                DateTime n = DateTime.Now;
                DateTime next = n.Date.AddDays(1);
                return Mathf.Max(0, (int)(next - n).TotalSeconds);
            }
        }

        /// <summary>Gives the reward. Returns false if it cannot be claimed.</summary>
        public static bool Claim(Quest q)
        {
            if (!CanClaim(q)) return false;
            PlayerPrefs.SetInt(KC(q.Kind), 1);
            AchievementSystem.AddStat(AchievementSystem.KQuests, 1);
            if (q.Coins > 0)
            {
                PlayerPrefs.SetInt(KToday, CoinsClaimedToday + q.Coins);
                CoinWallet.Add(q.Coins);
            }
            if (q.HelperAmount > 0) BoosterInventory.Add(q.Helper, q.HelperAmount);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
            GameAudio.PlayQuestReward();
            return true;
        }

        private static void Add(Kind k, int n)
        {
            EnsureDay();
            PlayerPrefs.SetInt(KP(k), PlayerPrefs.GetInt(KP(k), 0) + n);
        }

        // ---- called by the game

        public static void OnPath(int dots, bool loop)
        {
            Add(Kind.Dots, dots);
            AchievementSystem.AddStat(AchievementSystem.KDots, dots);
            if (dots >= LongPathDots) Add(Kind.LongPath, 1);
            if (loop)
            {
                Add(Kind.Loops, 1);
                PlayerPrefs.SetInt("levelai_stat_loops", PlayerPrefs.GetInt("levelai_stat_loops", 0) + 1);
            }
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
        }

        public static void OnWin(int stars)
        {
            Add(Kind.Wins, 1);
            Add(Kind.Stars, stars);
            if (stars >= 3) Add(Kind.ThreeStars, 1);
            PlayerPrefs.SetInt("levelai_stat_wins", PlayerPrefs.GetInt("levelai_stat_wins", 0) + 1);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
        }

        public static int LifetimeLoops { get { return PlayerPrefs.GetInt("levelai_stat_loops", 0); } }
    }
}
