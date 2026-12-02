using System;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Achievements ("Dấu ấn hành trình"): 12 badges unlocked by lifetime stats. Unlocking is derived from the stats, so it
    /// is always consistent; only "reward claimed" is stored (bit mask in PlayerPrefs, synced to the cloud).
    /// </summary>
    public static class AchievementSystem
    {
        public enum Stat { Levels, Stars, Wins, Loops, Dots, CheckIns, Quests, Helpers }
        public enum Icon { Rocket, Loop, Check, Star, Planet, Route, Trophy, Medal, Flag, Radar, Hammer, Gift }

        public class Def
        {
            public string Title, Desc, Unit;
            public Stat Stat;
            public int Target, Coins;
            public Icon Icon;
        }

        public static event Action Changed;

        private const string KClaimed = "levelai_ach_claimed";
        public const string KDots = "levelai_stat_dots";
        public const string KCheckIns = "levelai_ci_total";
        public const string KQuests = "levelai_stat_quests";
        public const string KHelpers = "levelai_stat_helpers";

        public static readonly Def[] All = Build();

        private static Def D(string title, string desc, string unit, Stat stat, int target, int coins, Icon icon)
        {
            Def d = new Def();
            d.Title = title; d.Desc = desc; d.Unit = unit; d.Stat = stat; d.Target = target; d.Coins = coins; d.Icon = icon;
            return d;
        }

        private static Def[] Build()
        {
            return new Def[]
            {
                D("Cất cánh", "Thắng màn đầu", "màn", Stat.Wins, 1, 10, Icon.Rocket),
                D("Vuông diệu kỳ", "Tạo 10 vòng vuông", "vòng", Stat.Loops, 10, 30, Icon.Loop),
                D("Chăm chỉ", "Điểm danh 3 ngày", "ngày", Stat.CheckIns, 3, 20, Icon.Check),
                D("Nhà săn sao", "Thu thập 30 sao", "sao", Stat.Stars, 30, 40, Icon.Star),
                D("Khám phá Terra", "Hoàn thành 30 màn của Terra", "màn", Stat.Levels, 30, 100, Icon.Planet),
                D("Thợ nối chấm", "Nối tổng cộng 500 chấm", "chấm", Stat.Dots, 500, 40, Icon.Route),
                D("Bậc thầy", "Thắng 50 màn", "màn", Stat.Wins, 50, 80, Icon.Trophy),
                D("Người làm nhiệm vụ", "Nhận thưởng 10 nhiệm vụ", "nhiệm vụ", Stat.Quests, 10, 40, Icon.Radar),
                D("Kiên trì", "Điểm danh 7 ngày", "ngày", Stat.CheckIns, 7, 50, Icon.Gift),
                D("Nhà sưu tầm", "Thu thập 100 sao", "sao", Stat.Stars, 100, 80, Icon.Medal),
                D("Hoàng đế vuông", "Tạo 50 vòng vuông", "vòng", Stat.Loops, 50, 80, Icon.Loop),
                D("Bạn của trợ giúp", "Dùng 20 trợ giúp", "lần", Stat.Helpers, 20, 40, Icon.Hammer),
            };
        }

        public struct Snapshot
        {
            public int Levels, Stars, Wins, Loops, Dots, CheckIns, Quests, Helpers;
            public int Get(Stat s)
            {
                switch (s)
                {
                    case Stat.Levels: return Levels;
                    case Stat.Stars: return Stars;
                    case Stat.Wins: return Wins;
                    case Stat.Loops: return Loops;
                    case Stat.Dots: return Dots;
                    case Stat.CheckIns: return CheckIns;
                    case Stat.Quests: return Quests;
                    default: return Helpers;
                }
            }
        }

        private static LevelGen.Unity.InfiniteLevelService _svc;

        public static Snapshot Now()
        {
            Snapshot s = new Snapshot();
            int chain = 0;
            while (chain < 5000 && LevelStore.Stars(chain) > 0) chain++;
            // the player's real progress is the profile's next level; a gap in the saved stars must not cut it short
            int reached = chain;
            if (_svc == null) _svc = UnityEngine.Object.FindFirstObjectByType<LevelGen.Unity.InfiniteLevelService>();
            if (_svc != null && _svc.Profile != null) reached = Mathf.Max(reached, _svc.Profile.NextIndex);
            reached = Mathf.Min(reached, 5000);
            int total = 0;
            for (int i = 0; i < reached; i++) total += Mathf.Max(0, LevelStore.Stars(i));
            s.Stars = total;
            s.Levels = reached;
            s.Wins = Mathf.Max(PlayerPrefs.GetInt("levelai_stat_wins", 0), s.Levels);
            s.Loops = PlayerPrefs.GetInt("levelai_stat_loops", 0);
            s.Dots = PlayerPrefs.GetInt(KDots, 0);
            s.CheckIns = PlayerPrefs.GetInt(KCheckIns, 0);
            s.Quests = PlayerPrefs.GetInt(KQuests, 0);
            s.Helpers = PlayerPrefs.GetInt(KHelpers, 0);
            return s;
        }

        public static int Progress(Def d, Snapshot s) { return Mathf.Min(d.Target, s.Get(d.Stat)); }
        public static bool Unlocked(Def d, Snapshot s) { return s.Get(d.Stat) >= d.Target; }

        public static bool Claimed(int index) { return (PlayerPrefs.GetInt(KClaimed, 0) & (1 << index)) != 0; }
        public static bool CanClaim(int index, Snapshot s) { return !Claimed(index) && Unlocked(All[index], s); }

        public static int UnlockedCount(Snapshot s)
        {
            int n = 0;
            for (int i = 0; i < All.Length; i++) if (Unlocked(All[i], s)) n++;
            return n;
        }

        public static int ClaimableCount()
        {
            Snapshot s = Now();
            int n = 0;
            for (int i = 0; i < All.Length; i++) if (CanClaim(i, s)) n++;
            return n;
        }

        public static bool Claim(int index)
        {
            Snapshot s = Now();
            if (!CanClaim(index, s)) return false;
            PlayerPrefs.SetInt(KClaimed, PlayerPrefs.GetInt(KClaimed, 0) | (1 << index));
            PlayerPrefs.Save();
            CoinWallet.Add(All[index].Coins);   // also marks the cloud save dirty
            CloudSave.MarkDirty();
            if (Changed != null) Changed();
            GameAudio.PlayAchievementReward();
            return true;
        }

        public static void AddStat(string key, int n)
        {
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, 0) + n);
        }
    }
}
