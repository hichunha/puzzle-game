using System;
using System.Text;
using System.Threading.Tasks;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>One bot used in the playtest: how to build it, how many games to play, how much it weighs in the difficulty formula.</summary>
    public sealed class BotSpec
    {
        public string Name;
        public Func<IBot> Factory;
        public float Weight;
        public int Games;

        public BotSpec(string name, Func<IBot> factory, float weight, int games)
        {
            Name = name;
            Factory = factory;
            Weight = weight;
            Games = games;
        }
    }

    /// <summary>Result of playtesting one level. Bots are ordered from weakest to strongest.</summary>
    public sealed class LevelMetrics
    {
        public string[] BotNames;
        public float[] WinRates;
        public float[] AvgProgress;

        public float SlackStrong;   // fraction of moves left when the strongest bot wins
        public float LuckStrong;    // std-dev of final progress of the strongest bot (high = results depend on luck)
        public float SkillGap;      // win rate of strongest bot minus weakest bot (tactical depth)
        public float Difficulty;    // 0 = trivial, 1 = nobody wins
        public float Quality;       // 0..1

        public float WinWeak { get { return WinRates[0]; } }
        public float WinStrong { get { return WinRates[WinRates.Length - 1]; } }

        public void WriteTo(LevelData level)
        {
            level.Difficulty = Difficulty;
            level.Quality = Quality;
            level.WinRandom = WinRates.Length > 0 ? WinRates[0] : 0f;
            level.WinGreedy = WinRates.Length > 1 ? WinRates[1] : 0f;
            level.WinStrong = WinStrong;
            level.Luck = LuckStrong;
            level.Slack = SlackStrong;
            level.FullMetrics = WinRates.Length >= 3;
        }

        public override string ToString()
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < WinRates.Length; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(BotNames[i]).Append('=').Append(WinRates[i].ToString("0.00"));
            }
            sb.Append(" | diff ").Append(Difficulty.ToString("0.00"));
            sb.Append(" quality ").Append(Quality.ToString("0.00"));
            sb.Append(" luck ").Append(LuckStrong.ToString("0.00"));
            return sb.ToString();
        }
    }

    public static class DifficultyEstimator
    {
        /// <summary>
        /// Plays every bot many times on the level (in parallel) and summarizes the results.
        /// If a trained DifficultyModel is given (and exactly 3 bots are used) it replaces the hand-written formula.
        /// </summary>
        public static LevelMetrics Evaluate(LevelData level, BotSpec[] specs, int baseSeed,
                                            DifficultyModel model = null, int maxThreads = 0)
        {
            int nb = specs.Length;
            LevelMetrics m = new LevelMetrics();
            m.BotNames = new string[nb];
            m.WinRates = new float[nb];
            m.AvgProgress = new float[nb];

            float weightSum = 0f, weighted = 0f;
            float[] strongProgress = null;
            float slackSum = 0f;
            int strongWins = 0;

            for (int b = 0; b < nb; b++)
            {
                BotSpec spec = specs[b];
                int games = Math.Max(1, spec.Games);
                bool[] won = new bool[games];
                float[] progress = new float[games];
                float[] slack = new float[games];
                int botIndex = b;

                ParallelOptions options = new ParallelOptions();
                if (maxThreads > 0) options.MaxDegreeOfParallelism = maxThreads;

                Action<int> body = i =>
                {
                    int seed = unchecked(baseSeed * 7919 + i * 104729 + botIndex * 31 + 17);
                    IBot bot = spec.Factory();
                    GameState s = new GameState(level, seed);
                    Rng rng = new Rng(unchecked(seed ^ 0x5bd1e995));
                    int guard = 0;
                    while (!s.IsOver && guard++ < 300)
                    {
                        Move mv = bot.Choose(s, rng);
                        if (mv == null) break;
                        s.Apply(mv);
                    }
                    won[i] = s.Won;
                    progress[i] = s.Progress();
                    slack[i] = s.Won ? s.MovesLeft / (float)Math.Max(1, level.Moves) : 0f;
                };

                // Parallel.For is skipped when one thread is requested, and used as a fast path otherwise. If the platform
                // refuses it (some mobile runtimes do), the same games are simply played one after another.
                bool played = false;
                if (maxThreads != 1)
                {
                    try { Parallel.For(0, games, options, body); played = true; }
                    catch (Exception) { played = false; }
                }
                if (!played) for (int i = 0; i < games; i++) body(i);

                int wins = 0;
                float progSum = 0f;
                for (int i = 0; i < games; i++)
                {
                    if (won[i]) wins++;
                    progSum += progress[i];
                }

                m.BotNames[b] = spec.Name;
                m.WinRates[b] = wins / (float)games;
                m.AvgProgress[b] = progSum / games;
                weightSum += spec.Weight;
                weighted += spec.Weight * m.WinRates[b];

                if (b == nb - 1)
                {
                    strongProgress = progress;
                    strongWins = wins;
                    for (int i = 0; i < games; i++)
                    {
                        if (won[i]) slackSum += slack[i];
                    }
                }
            }

            m.SlackStrong = strongWins > 0 ? slackSum / strongWins : 0f;
            m.LuckStrong = StdDev(strongProgress);
            m.SkillGap = m.WinStrong - m.WinWeak;

            if (model != null && nb == 3)
                m.Difficulty = 1f - model.Predict(DifficultyModel.Features(m));
            else
                m.Difficulty = 1f - weighted / Math.Max(0.0001f, weightSum);

            m.Quality = QualityScore(m.SkillGap, m.LuckStrong, m.SlackStrong, m.WinStrong);
            return m;
        }

        /// <summary>The hand-written difficulty formula: 1 - (0.2*random + 0.3*greedy + 0.5*strong).</summary>
        public static float Combine(float winRandom, float winGreedy, float winStrong)
        {
            return 1f - (0.2f * winRandom + 0.3f * winGreedy + 0.5f * winStrong);
        }

        /// <summary>Quality in [0,1]: rewards tactical depth (skill gap), low luck and tight (non-trivial) wins.</summary>
        public static float QualityScore(float skillGap, float luck, float slack, float winStrong)
        {
            float gapScore = Clamp01(skillGap / 0.4f);
            float luckScore = 1f - Clamp01(luck / 0.35f);
            float tightScore = winStrong > 0f ? 1f - Clamp01(slack / 0.5f) : 0f;
            return 0.45f * gapScore + 0.30f * luckScore + 0.25f * tightScore;
        }

        private static float StdDev(float[] a)
        {
            if (a == null || a.Length < 2) return 0f;
            double mean = 0.0;
            for (int i = 0; i < a.Length; i++) mean += a[i];
            mean /= a.Length;
            double v = 0.0;
            for (int i = 0; i < a.Length; i++) v += (a[i] - mean) * (a[i] - mean);
            return (float)Math.Sqrt(v / a.Length);
        }

        private static float Clamp01(float x)
        {
            return x < 0f ? 0f : (x > 1f ? 1f : x);
        }
    }
}
