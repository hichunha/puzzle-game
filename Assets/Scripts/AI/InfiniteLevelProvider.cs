using System;
using System.Collections.Generic;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>
    /// Endless, personalised level supply that runs on the device (call it from a background thread).
    /// 1. Ask the player model which difficulty the next level should have (skill + role rhythm + streak rescue).
    /// 2. Score many random level recipes with the surrogate network (milliseconds) and shortlist the closest.
    /// 3. Build the shortlisted levels, let the cheap bots play them and correct the prediction with that measurement.
    /// 4. Return the level whose corrected difficulty is closest to the wanted one.
    /// Same (player, index, salt) always gives the same level.
    /// </summary>
    public sealed class InfiniteLevelProvider
    {
        public readonly CurveSpec Curve;
        public SurrogateModel Surrogate;     // may be null: then only the cheap playtest is used
        public PlayerModel Player;

        public int Candidates = 240;         // recipes scored by the surrogate
        public int Shortlist = 6;            // recipes that get a real playtest
        public int SeedsPerRecipe = 2;       // different boards per recipe
        public int FastGamesRandom = 16;
        public int FastGamesGreedy = 10;
        public int MaxThreads = 2;
        public float FallbackBias = 0.10f;   // used only when there is no surrogate: full difficulty is usually above fast difficulty

        public InfiniteLevelProvider(CurveSpec curve, SurrogateModel surrogate, PlayerModel player)
        {
            Curve = curve;
            Surrogate = surrogate;
            Player = player;
        }

        private sealed class Recipe
        {
            public GeneratorParams P;
            public float PredFull, PredQuality, PredFast;
            public float Score;
        }

        public LevelData Generate(PlayerProfile profile, int index, int salt, Func<bool> cancel)
        {
            LevelRole role = Curve.RoleAt(index);
            float wantedWin = Player.TargetWinRate(role, profile);
            float target = Player.DifficultyFor(profile.Skill, wantedWin);
            LevelLimits lim = Curve.LimitsAt(index);
            Rng rng = new Rng(HashSeed(profile.Id, index, salt));

            // ---- 1. score many recipes with the surrogate
            List<Recipe> pool = new List<Recipe>(Candidates);
            for (int k = 0; k < Candidates; k++)
            {
                Recipe r = new Recipe();
                r.P = GeneratorParams.Random(rng, lim);
                if (Surrogate != null)
                {
                    float[] y = Surrogate.Predict(ParamFeatures.Of(r.P, lim));
                    r.PredFull = y[0];
                    r.PredQuality = y[1];
                    r.PredFast = y[2];
                    r.Score = Math.Abs(r.PredFull - target) - 0.25f * r.PredQuality;
                }
                else
                {
                    r.Score = (float)rng.Double();
                }
                pool.Add(r);
            }
            pool.Sort((a, b) => a.Score.CompareTo(b.Score));

            // ---- 2. build and playtest the shortlist
            BotSpec[] fast = new BotSpec[]
            {
                new BotSpec("Random", () => new RandomBot(), 0.4f, FastGamesRandom),
                new BotSpec("Greedy", () => new GreedyBot(0f), 0.6f, FastGamesGreedy)
            };

            LevelData best = null;
            float bestErr = float.MaxValue;
            LevelMetrics bestMetrics = null;
            float bestCorrected = 0f;

            int take = Math.Min(Shortlist, pool.Count);
            for (int i = 0; i < take; i++)
            {
                Recipe r = pool[i];
                for (int s = 0; s < SeedsPerRecipe; s++)
                {
                    if (cancel != null && cancel() && best != null) break;

                    int seed = rng.Int(1000000000);
                    LevelData level = LevelGenerator.Generate(r.P, seed, index, lim);
                    if (level.Validate() != null) continue;

                    LevelMetrics m = DifficultyEstimator.Evaluate(level, fast, seed + 1, null, MaxThreads);
                    if (m.WinRates[0] > 0.97f) continue; // random bot wins nearly always: trivial level
                    if (m.WinRates[1] < 0.005f && target < 0.75f) continue; // even greedy never wins: likely impossible

                    float corrected = Surrogate != null
                        ? Clamp01(r.PredFull + (m.Difficulty - r.PredFast))
                        : Clamp01(m.Difficulty + FallbackBias);
                    float err = Math.Abs(corrected - target) - 0.15f * m.Quality;
                    if (err < bestErr)
                    {
                        bestErr = err;
                        best = level;
                        bestMetrics = m;
                        bestCorrected = corrected;
                    }
                }
            }

            // ---- 3. fallback: a plain, safe level if nothing passed the checks
            if (best == null)
            {
                GeneratorParams safe = new GeneratorParams();
                safe.ColorCount = lim.MinColors;
                safe.Moves = lim.MaxMoves;
                safe.ColorGoalKinds = 1;
                safe.ColorGoalAmount = 10;
                safe.Clamp(lim);
                best = LevelGenerator.Generate(safe, rng.Int(1000000000), index, lim);
                bestCorrected = Math.Max(0.05f, target - 0.1f);
            }

            best.Id = "G" + (index + 1).ToString("0000");
            best.Index = index;
            best.Role = role.ToString();
            best.TargetDifficulty = target;
            best.Difficulty = bestCorrected;
            if (bestMetrics != null)
            {
                best.Quality = bestMetrics.Quality;
                best.WinRandom = bestMetrics.WinRates[0];
                best.WinGreedy = bestMetrics.WinRates[1];
            }
            return best;
        }

        public LevelData Generate(PlayerProfile profile, int index)
        {
            return Generate(profile, index, 0, null);
        }

        private static int HashSeed(string id, int index, int salt)
        {
            unchecked
            {
                int h = 17;
                for (int i = 0; i < id.Length; i++) h = h * 31 + id[i];
                h = h * 31 + index;
                h = h * 31 + salt;
                return h;
            }
        }

        private static float Clamp01(float x)
        {
            return x < 0f ? 0f : (x > 1f ? 1f : x);
        }
    }
}
