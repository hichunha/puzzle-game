using System;
using System.Collections.Generic;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>All settings of a generation run, in one serializable object (works with JsonUtility and as a ScriptableObject field).</summary>
    [Serializable]
    public class LevelAIConfig
    {
        public CurveSpec Curve = new CurveSpec();
        public ThresholdRules Rules = new ThresholdRules();
        public OptimizerConfig Optimizer = new OptimizerConfig();

        public int FirstIndex = 0; // 0-based index of the first level to generate
        public int Count = 50;

        /// <summary>Much cheaper settings for quick experiments (noisier difficulty estimates).</summary>
        public static LevelAIConfig Quick()
        {
            LevelAIConfig c = new LevelAIConfig();
            c.Count = 10;
            c.Optimizer.Population = 10;
            c.Optimizer.Generations = 6;
            c.Optimizer.Elite = 2;
            c.Optimizer.FinalCandidates = 2;
            c.Optimizer.RefineIterations = 3;
            c.Optimizer.FastGamesRandom = 24;
            c.Optimizer.FastGamesGreedy = 12;
            c.Optimizer.FullGamesRandom = 30;
            c.Optimizer.FullGamesGreedy = 20;
            c.Optimizer.FullGamesStrong = 8;
            c.Rules.DifficultyTolerance = 0.12f;
            return c;
        }
    }

    public static class LevelPipeline
    {
        /// <summary>
        /// Generates levels FirstIndex .. FirstIndex + Count - 1 following the curve.
        /// Levels in <paramref name="existing"/> that are Locked are kept untouched and returned as they are.
        /// </summary>
        /// <param name="progress">(levelsDone, levelsTotal, message). May be called from a worker thread.</param>
        public static List<LevelData> Run(LevelAIConfig cfg, IList<LevelData> existing, DifficultyModel model,
                                          Func<bool> cancel, Action<int, int, string> progress)
        {
            List<LevelData> output = new List<LevelData>();
            int total = cfg.Count;

            for (int n = 0; n < total; n++)
            {
                if (cancel != null && cancel()) break;

                int index = cfg.FirstIndex + n;
                LevelData locked = FindLocked(existing, index);
                if (locked != null)
                {
                    output.Add(locked);
                    if (progress != null) progress(n + 1, total, locked.Id + " locked, kept as is");
                    continue;
                }

                LevelRole role = cfg.Curve.RoleAt(index);
                float target = cfg.Curve.TargetAt(index);
                LevelLimits limits = cfg.Curve.LimitsAt(index);
                string name = "L" + (index + 1).ToString("000");
                if (progress != null) progress(n, total, name + " (" + role + ") target difficulty " + target.ToString("0.00"));

                Action<string> log = null;
                if (progress != null) log = msg => progress(n, total, name + msg);

                int seed = unchecked(cfg.Optimizer.Seed + index * 977);
                EvolutionResult r = LevelOptimizer.Evolve(index, target, limits, cfg.Rules, cfg.Optimizer, seed, model, cancel, log);

                r.Level.Role = role.ToString();
                r.Level.Notes = r.Accepted ? "" : "NOT ACCEPTED: " + r.Reason;
                output.Add(r.Level);

                if (progress != null)
                {
                    string verdict = r.Accepted ? "OK" : "REJECTED (" + r.Reason + ")";
                    progress(n + 1, total, name + " -> difficulty " + r.Metrics.Difficulty.ToString("0.00") +
                             " quality " + r.Metrics.Quality.ToString("0.00") + " " + verdict);
                }
            }
            return output;
        }

        private static LevelData FindLocked(IList<LevelData> existing, int index)
        {
            if (existing == null) return null;
            for (int i = 0; i < existing.Count; i++)
            {
                if (existing[i] != null && existing[i].Locked && existing[i].Index == index) return existing[i];
            }
            return null;
        }
    }
}
