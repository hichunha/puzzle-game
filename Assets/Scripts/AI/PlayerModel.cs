using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LevelGen.AI
{
    /// <summary>One finished level, as logged by the game. Saved as CSV so it can be exported and used for training.</summary>
    [Serializable]
    public class SessionRecord
    {
        public string PlayerId = "";
        public int LevelIndex;
        public string LevelId = "";
        public int Seed;
        public float LevelDifficulty;   // measured/estimated by the AI when the level was generated
        public float SkillBefore;       // the player's skill estimate before this level
        public bool Win;
        public int MovesUsed;
        public int MovesTotal;
        public int Retries;
        public float Seconds;
        public long Timestamp;

        public const string Header = "PlayerId,LevelIndex,LevelId,Seed,LevelDifficulty,SkillBefore,Win,MovesUsed,MovesTotal,Retries,Seconds,Timestamp";

        public string ToCsv()
        {
            CultureInfo c = CultureInfo.InvariantCulture;
            StringBuilder sb = new StringBuilder();
            sb.Append(PlayerId.Replace(',', '_')).Append(',');
            sb.Append(LevelIndex.ToString(c)).Append(',');
            sb.Append(LevelId.Replace(',', '_')).Append(',');
            sb.Append(Seed.ToString(c)).Append(',');
            sb.Append(TextIO.Fmt(LevelDifficulty)).Append(',');
            sb.Append(TextIO.Fmt(SkillBefore)).Append(',');
            sb.Append(Win ? "1" : "0").Append(',');
            sb.Append(MovesUsed.ToString(c)).Append(',');
            sb.Append(MovesTotal.ToString(c)).Append(',');
            sb.Append(Retries.ToString(c)).Append(',');
            sb.Append(TextIO.Fmt(Seconds)).Append(',');
            sb.Append(Timestamp.ToString(c));
            return sb.ToString();
        }

        public static SessionRecord FromCsv(string line)
        {
            string[] p = line.Split(',');
            if (p.Length < 12) return null;
            CultureInfo c = CultureInfo.InvariantCulture;
            SessionRecord r = new SessionRecord();
            r.PlayerId = p[0];
            r.LevelIndex = int.Parse(p[1], c);
            r.LevelId = p[2];
            r.Seed = int.Parse(p[3], c);
            r.LevelDifficulty = float.Parse(p[4], c);
            r.SkillBefore = float.Parse(p[5], c);
            r.Win = p[6] == "1";
            r.MovesUsed = int.Parse(p[7], c);
            r.MovesTotal = int.Parse(p[8], c);
            r.Retries = int.Parse(p[9], c);
            r.Seconds = float.Parse(p[10], c);
            r.Timestamp = long.Parse(p[11], c);
            return r;
        }

        public static string ToCsv(IList<SessionRecord> list)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine(Header);
            for (int i = 0; i < list.Count; i++) sb.AppendLine(list[i].ToCsv());
            return sb.ToString();
        }

        public static List<SessionRecord> ParseCsv(string text)
        {
            List<SessionRecord> list = new List<SessionRecord>();
            if (string.IsNullOrEmpty(text)) return list;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith("PlayerId")) continue;
                SessionRecord r = null;
                try { r = FromCsv(line); } catch (FormatException) { }
                if (r != null) list.Add(r);
            }
            return list;
        }
    }

    /// <summary>What the AI knows about one player.</summary>
    public sealed class PlayerProfile
    {
        public string Id = "local";
        public float Skill = 0.40f;     // same scale as level difficulty (0..1)
        public int Sessions;
        public int NextIndex;           // index of the next level to play
        public int WinStreak;
        public int LossStreak;
        public float WinEma = 0.65f;    // exponential moving average of wins

        public string ToText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("id=" + Id);
            sb.AppendLine("skill=" + TextIO.Fmt(Skill));
            sb.AppendLine("sessions=" + Sessions);
            sb.AppendLine("nextIndex=" + NextIndex);
            sb.AppendLine("winStreak=" + WinStreak);
            sb.AppendLine("lossStreak=" + LossStreak);
            sb.AppendLine("winEma=" + TextIO.Fmt(WinEma));
            return sb.ToString();
        }

        public static PlayerProfile FromText(string text)
        {
            Dictionary<string, string> d = TextIO.ParseKv(text);
            PlayerProfile p = new PlayerProfile();
            p.Id = TextIO.S(d, "id", "local");
            p.Skill = TextIO.F(d, "skill", 0.40f);
            p.Sessions = TextIO.I(d, "sessions", 0);
            p.NextIndex = TextIO.I(d, "nextIndex", 0);
            p.WinStreak = TextIO.I(d, "winStreak", 0);
            p.LossStreak = TextIO.I(d, "lossStreak", 0);
            p.WinEma = TextIO.F(d, "winEma", 0.65f);
            return p;
        }
    }

    /// <summary>
    /// Item-response model of "player vs level": P(win) = sigmoid(A * (skill - difficulty) + B).
    /// A and B are learned from the game's session log (Fit). Each player's skill is tracked online (Elo-like update).
    /// Given a desired win rate it returns the difficulty the next level should have, so the AI can adapt without any
    /// hand-written rules per player.
    /// </summary>
    public sealed class PlayerModel
    {
        public float A = 7f;             // how sharply win rate changes with (skill - difficulty)
        public float B = 0.4f;           // bias: at skill == difficulty the win rate is sigmoid(B) ~ 60%
        public float LearnRate = 0.20f;  // skill update speed for a new player (decays with sessions)
        public float MinLearnRate = 0.03f;

        // win-rate targets per level role, the "rhythm" of the game
        public float WinNormal = 0.65f;
        public float WinBoss = 0.40f;
        public float WinRelax = 0.88f;
        public float WinIntro = 0.80f;

        public static float Sigmoid(float z)
        {
            if (z >= 0f)
            {
                float e = (float)Math.Exp(-z);
                return 1f / (1f + e);
            }
            float f = (float)Math.Exp(z);
            return f / (1f + f);
        }

        public static float Logit(float p)
        {
            p = Math.Min(0.999f, Math.Max(0.001f, p));
            return (float)Math.Log(p / (1f - p));
        }

        public float PredictWin(float skill, float difficulty)
        {
            return Sigmoid(A * (skill - difficulty) + B);
        }

        /// <summary>Difficulty at which a player of this skill wins with probability targetWin.</summary>
        public float DifficultyFor(float skill, float targetWin)
        {
            float d = skill + (B - Logit(targetWin)) / A;
            return Math.Min(0.95f, Math.Max(0.03f, d));
        }

        /// <summary>Win rate we want for the next level: role rhythm plus a gentle rescue after losses / challenge after streaks.</summary>
        public float TargetWinRate(LevelRole role, PlayerProfile p)
        {
            float w;
            switch (role)
            {
                case LevelRole.Boss: w = WinBoss; break;
                case LevelRole.Relax: w = WinRelax; break;
                case LevelRole.Intro: w = WinIntro; break;
                default: w = WinNormal; break;
            }
            if (p.LossStreak >= 2) w += Math.Min(0.20f, 0.07f * (p.LossStreak - 1));
            else if (p.WinStreak >= 4) w -= Math.Min(0.12f, 0.03f * (p.WinStreak - 3));
            return Math.Min(0.95f, Math.Max(0.20f, w));
        }

        /// <summary>Learn from one finished level: updates the player's skill estimate and streaks.</summary>
        public void Update(PlayerProfile p, float levelDifficulty, bool won)
        {
            float pred = PredictWin(p.Skill, levelDifficulty);
            float lr = Math.Max(MinLearnRate, LearnRate / (1f + 0.08f * p.Sessions));
            p.Skill += lr * ((won ? 1f : 0f) - pred);
            p.Skill = Math.Min(0.98f, Math.Max(0.02f, p.Skill));
            p.Sessions++;
            if (won) { p.WinStreak++; p.LossStreak = 0; }
            else { p.LossStreak++; p.WinStreak = 0; }
            p.WinEma = 0.85f * p.WinEma + 0.15f * (won ? 1f : 0f);
            p.NextIndex++;
        }

        // ------------------------------------------------------------------ learning A and B from logs

        /// <summary>
        /// Fits A and B by logistic regression on the session log (x = SkillBefore - LevelDifficulty, y = win).
        /// Needs a few hundred sessions to be meaningful. Returns a new model; the original is untouched.
        /// </summary>
        public PlayerModel Fit(IList<SessionRecord> records, out string report)
        {
            PlayerModel m = new PlayerModel();
            m.LearnRate = LearnRate; m.MinLearnRate = MinLearnRate;
            m.WinNormal = WinNormal; m.WinBoss = WinBoss; m.WinRelax = WinRelax; m.WinIntro = WinIntro;
            m.A = A; m.B = B;

            int n = records.Count;
            if (n < 50)
            {
                report = "Only " + n + " sessions, need at least 50. Keeping A=" + A.ToString("0.00") + " B=" + B.ToString("0.00");
                return m;
            }

            float a = A, b = B;
            double lr = 0.5;
            for (int epoch = 0; epoch < 2000; epoch++)
            {
                double ga = 0.0, gb = 0.0;
                for (int i = 0; i < n; i++)
                {
                    SessionRecord r = records[i];
                    float x = r.SkillBefore - r.LevelDifficulty;
                    double err = Sigmoid(a * x + b) - (r.Win ? 1.0 : 0.0);
                    ga += err * x;
                    gb += err;
                }
                a -= (float)(lr * (ga / n + 0.002 * (a - 7f) / 7f)); // weak pull towards the prior so A cannot explode
                b -= (float)(lr * (gb / n));
                a = Math.Min(25f, Math.Max(1f, a));
                b = Math.Min(3f, Math.Max(-3f, b));
            }
            m.A = a; m.B = b;

            double ll0 = 0.0, ll1 = 0.0;
            for (int i = 0; i < n; i++)
            {
                SessionRecord r = records[i];
                float x = r.SkillBefore - r.LevelDifficulty;
                ll0 += Brier(PredictWin(r.SkillBefore, r.LevelDifficulty), r.Win);
                ll1 += Brier(m.PredictWin(r.SkillBefore, r.LevelDifficulty), r.Win);
            }
            report = "Fitted on " + n + " sessions: A " + A.ToString("0.00") + " -> " + a.ToString("0.00") +
                     ", B " + B.ToString("0.00") + " -> " + b.ToString("0.00") +
                     ". Brier " + (ll0 / n).ToString("0.000") + " -> " + (ll1 / n).ToString("0.000");
            return m;
        }

        private static double Brier(float p, bool win)
        {
            double y = win ? 1.0 : 0.0;
            return (p - y) * (p - y);
        }

        // ------------------------------------------------------------------ persistence

        public string ToText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("a=" + TextIO.Fmt(A));
            sb.AppendLine("b=" + TextIO.Fmt(B));
            sb.AppendLine("learnRate=" + TextIO.Fmt(LearnRate));
            sb.AppendLine("minLearnRate=" + TextIO.Fmt(MinLearnRate));
            sb.AppendLine("winNormal=" + TextIO.Fmt(WinNormal));
            sb.AppendLine("winBoss=" + TextIO.Fmt(WinBoss));
            sb.AppendLine("winRelax=" + TextIO.Fmt(WinRelax));
            sb.AppendLine("winIntro=" + TextIO.Fmt(WinIntro));
            return sb.ToString();
        }

        public static PlayerModel FromText(string text)
        {
            Dictionary<string, string> d = TextIO.ParseKv(text);
            PlayerModel m = new PlayerModel();
            m.A = TextIO.F(d, "a", m.A);
            m.B = TextIO.F(d, "b", m.B);
            m.LearnRate = TextIO.F(d, "learnRate", m.LearnRate);
            m.MinLearnRate = TextIO.F(d, "minLearnRate", m.MinLearnRate);
            m.WinNormal = TextIO.F(d, "winNormal", m.WinNormal);
            m.WinBoss = TextIO.F(d, "winBoss", m.WinBoss);
            m.WinRelax = TextIO.F(d, "winRelax", m.WinRelax);
            m.WinIntro = TextIO.F(d, "winIntro", m.WinIntro);
            return m;
        }
    }
}
