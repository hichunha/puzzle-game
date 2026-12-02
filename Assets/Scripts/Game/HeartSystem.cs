using System;
using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Lives ("tim"): up to Max hearts, one heart comes back every RegenSeconds (also while the game is closed).
    /// A heart is spent when the player loses a level. Stored in PlayerPrefs with a UTC timestamp.
    /// Change Max / RegenSeconds below. Replace later with a server clock if you need anti-cheat.
    /// </summary>
    public static class HeartSystem
    {
        public static int Max = 5;
        public static int RegenSeconds = 1200;   // 20 minutes per heart

        private const string KHearts = "levelai_hearts";
        private const string KStamp = "levelai_hearts_t";

        private static long Now { get { return DateTimeOffset.UtcNow.ToUnixTimeSeconds(); } }

        private static long Stamp
        {
            get
            {
                long v;
                return long.TryParse(PlayerPrefs.GetString(KStamp, "0"), out v) ? v : 0L;
            }
            set { PlayerPrefs.SetString(KStamp, value.ToString()); }
        }

        private static int Raw
        {
            get { return Mathf.Clamp(PlayerPrefs.GetInt(KHearts, Max), 0, Max); }
        }

        /// <summary>Current hearts, after applying the time that has passed.</summary>
        public static int Hearts
        {
            get
            {
                int h = Raw;
                if (h >= Max) return Max;
                long now = Now;
                long st = Stamp;
                if (st <= 0 || st > now) { Stamp = now; PlayerPrefs.Save(); return h; }   // first run, or the clock moved back
                long gained = (now - st) / Mathf.Max(1, RegenSeconds);
                if (gained > 0)
                {
                    h = (int)Mathf.Min(Max, h + gained);
                    PlayerPrefs.SetInt(KHearts, h);
                    Stamp = h >= Max ? now : st + gained * RegenSeconds;
                    PlayerPrefs.Save();
                }
                return h;
            }
        }

        public static bool IsFull { get { return Hearts >= Max; } }
        public static bool HasHeart { get { return Hearts > 0; } }

        /// <summary>Seconds until the next heart (0 when full).</summary>
        public static int SecondsToNext
        {
            get
            {
                if (Hearts >= Max) return 0;
                long left = Stamp + RegenSeconds - Now;
                return (int)Mathf.Clamp(left, 0, RegenSeconds);
            }
        }

        public static bool TrySpend()
        {
            int h = Hearts;
            if (h <= 0) return false;
            if (h >= Max) Stamp = Now;           // the regen clock starts when the first heart is lost
            PlayerPrefs.SetInt(KHearts, h - 1);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            return true;
        }

        public static void Add(int n)
        {
            int h = Mathf.Clamp(Hearts + n, 0, Max);
            PlayerPrefs.SetInt(KHearts, h);
            if (h >= Max) Stamp = Now;
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        public static void Refill()
        {
            PlayerPrefs.SetInt(KHearts, Max);
            Stamp = Now;
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        /// <summary>For testing.</summary>
        public static void Empty()
        {
            PlayerPrefs.SetInt(KHearts, 0);
            Stamp = Now;
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
        }

        public static string Format(int seconds)
        {
            seconds = Mathf.Max(0, seconds);
            return (seconds / 60).ToString("D2") + ":" + (seconds % 60).ToString("D2");
        }
    }
}
