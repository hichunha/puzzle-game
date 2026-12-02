using System;
using LevelGen.Core;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Daily check-in ("7 ngày giữa các vì sao"): one gift per day, a 7-day cycle. Missing a day restarts the cycle;
    /// after day 7 it starts again from day 1. Stored in PlayerPrefs (synced to the cloud with the rest of the progress).
    /// </summary>
    public static class CheckInSystem
    {
        public class Reward
        {
            public int Coins;
            public Booster Helper;
            public int HelperAmount;
            public string Label;
            public string Detail;
        }

        public static event Action Changed;

        private const string KStreak = "levelai_ci_streak";
        private const string KLast = "levelai_ci_last";

        public static readonly Reward[] Rewards = Build();

        private static Reward[] Build()
        {
            Reward[] r = new Reward[7];
            r[0] = Coin(20);
            r[1] = Coin(30);
            r[2] = Coin(40);
            r[3] = Helper(Booster.Hammer, 1);
            r[4] = Coin(60);
            r[5] = Helper(Booster.Undo, 1);
            r[6] = new Reward();
            r[6].Coins = 100; r[6].Helper = Booster.ExtraMoves; r[6].HelperAmount = 2;
            r[6].Label = "100 xu + 2 thêm lượt"; r[6].Detail = "100 xu + 2 thêm lượt";
            return r;
        }

        private static Reward Coin(int n)
        {
            Reward r = new Reward(); r.Coins = n; r.Label = n + " xu"; r.Detail = n + " xu"; return r;
        }

        private static Reward Helper(Booster b, int n)
        {
            Reward r = new Reward(); r.Helper = b; r.HelperAmount = n;
            r.Label = n + " " + BoosterInventory.DisplayName(b).ToLowerInvariant(); r.Detail = r.Label; return r;
        }

        private static int Today { get { return int.Parse(DateTime.Now.ToString("yyyyMMdd")); } }
        private static int Yesterday { get { return int.Parse(DateTime.Now.AddDays(-1).ToString("yyyyMMdd")); } }

        /// <summary>Days claimed in the current cycle (0..7).</summary>
        public static int Streak
        {
            get
            {
                int last = PlayerPrefs.GetInt(KLast, 0);
                int s = PlayerPrefs.GetInt(KStreak, 0);
                if (last == Today) return s;
                if (last == Yesterday) return s >= 7 ? 0 : s;
                return 0;
            }
        }

        public static bool ClaimedToday { get { return PlayerPrefs.GetInt(KLast, 0) == Today; } }
        public static bool CanClaim { get { return !ClaimedToday; } }

        /// <summary>Index (0..6) of the gift that is claimed next (today if CanClaim, otherwise tomorrow's).</summary>
        public static int NextIndex { get { int s = Streak; return s >= 7 ? 0 : s; } }

        public static Reward Next { get { return Rewards[NextIndex]; } }

        public static bool Claim()
        {
            if (!CanClaim) return false;
            int idx = NextIndex;
            Reward r = Rewards[idx];
            if (r.Coins > 0) CoinWallet.Add(r.Coins);
            if (r.HelperAmount > 0) BoosterInventory.Add(r.Helper, r.HelperAmount);
            AchievementSystem.AddStat(AchievementSystem.KCheckIns, 1);
            PlayerPrefs.SetInt(KStreak, idx + 1);
            PlayerPrefs.SetInt(KLast, Today);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
            GameAudio.PlayCheckInReward();
            return true;
        }

        public static int SecondsToNext
        {
            get
            {
                DateTime n = DateTime.Now;
                return Mathf.Max(0, (int)(n.Date.AddDays(1) - n).TotalSeconds);
            }
        }
    }
}
