using System;
using System.Collections.Generic;
using LevelGen.Core;

namespace LevelGen.AI
{
    [Serializable]
    public class OptimizerConfig
    {
        // genetic algorithm
        public int Population = 16;
        public int Generations = 10;
        public int Elite = 3;
        public int TournamentSize = 3;

        // final verification with the strong bot, then local refinement
        public int FinalCandidates = 3;
        public int RefineIterations = 6;

        // playtest budgets: fast (inside the GA, no Monte-Carlo bot) and full (final verification)
        public int FastGamesRandom = 40;
        public int FastGamesGreedy = 24;
        public int FullGamesRandom = 60;
        public int FullGamesGreedy = 40;
        public int FullGamesStrong = 24;

        // strength of the strong bot
        public int StrongRollouts = 6;
        public int StrongTopK = 6;

        public int Seed = 12345;
        public int MaxThreads = 0; // 0 = all cores
    }

    public static class Specs
    {
        /// <summary>Cheap playtest used inside the genetic algorithm (random + greedy).</summary>
        public static BotSpec[] Fast(OptimizerConfig c)
        {
            return new BotSpec[]
            {
                new BotSpec("Random", () => new RandomBot(), 0.4f, c.FastGamesRandom),
                new BotSpec("Greedy", () => new GreedyBot(0f), 0.6f, c.FastGamesGreedy)
            };
        }

        /// <summary>Full playtest: weak, medium and strong player. difficulty = 1 - (0.2*random + 0.3*greedy + 0.5*strong).</summary>
        public static BotSpec[] Full(OptimizerConfig c)
        {
            int rollouts = c.StrongRollouts;
            int topK = c.StrongTopK;
            return new BotSpec[]
            {
                new BotSpec("Random", () => new RandomBot(), 0.2f, c.FullGamesRandom),
                new BotSpec("Greedy", () => new GreedyBot(0f), 0.3f, c.FullGamesGreedy),
                new BotSpec("MonteCarlo", () => new MonteCarloBot(rollouts, topK), 0.5f, c.FullGamesStrong)
            };
        }
    }

    public sealed class EvolutionResult
    {
        public LevelData Level;
        public LevelMetrics Metrics;
        public GeneratorParams Params;
        public float Target;
        public bool Accepted;
        public string Reason;
    }

    /// <summary>
    /// "Training" of the generator: a genetic algorithm evolves GeneratorParams so that the measured difficulty
    /// matches the target of the curve. Phase 1 uses a cheap playtest, phase 2 verifies the best candidates with
    /// the strong bot and refines them locally.
    /// </summary>
    public static class LevelOptimizer
    {
        private sealed class Individual
        {
            public GeneratorParams P;
            public int LevelSeed;
            public bool Evaluated;
            public float FastDiff;
            public float FastQuality;
            public float Penalty;
            public float Fitness;

            public Individual Copy()
            {
                Individual c = new Individual();
                c.P = P.Clone();
                c.LevelSeed = LevelSeed;
                c.Evaluated = Evaluated;
                c.FastDiff = FastDiff;
                c.FastQuality = FastQuality;
                c.Penalty = Penalty;
                c.Fitness = Fitness;
                return c;
            }
        }

        private sealed class Candidate
        {
            public Individual Ind;
            public LevelData Level;
            public LevelMetrics Metrics;
            public float Fitness;
            public string Reject;
        }

        public static EvolutionResult Evolve(int index, float target, LevelLimits lim, ThresholdRules rules,
                                             OptimizerConfig cfg, int seed, DifficultyModel model,
                                             Func<bool> cancel, Action<string> log)
        {
            Rng rng = new Rng(seed);
            BotSpec[] fast = Specs.Fast(cfg);
            BotSpec[] full = Specs.Full(cfg);
            int evalSeed = unchecked(seed * 31 + 7);

            List<Individual> pop = new List<Individual>();
            for (int i = 0; i < cfg.Population; i++)
            {
                Individual ind = new Individual();
                ind.P = GeneratorParams.Random(rng, lim);
                ind.LevelSeed = rng.Int(1000000000);
                pop.Add(ind);
            }

            float fastTarget = target;
            int calibrateAt = Math.Max(1, cfg.Generations / 2);

            for (int g = 0; g < cfg.Generations; g++)
            {
                if (cancel != null && cancel()) break;

                for (int i = 0; i < pop.Count; i++)
                {
                    if (!pop[i].Evaluated) EvaluateFast(pop[i], index, lim, fast, evalSeed, cfg.MaxThreads);
                }
                Rescore(pop, fastTarget);
                pop.Sort((a, b) => b.Fitness.CompareTo(a.Fitness));

                if (g == calibrateAt)
                {
                    // The fast playtest has no strong bot, so its difficulty is biased. Measure the bias on the
                    // current best individual with the full playtest and shift the fast target to compensate.
                    Candidate probe = EvaluateFull(pop[0], index, target, lim, rules, full, evalSeed, model, cfg.MaxThreads);
                    float bias = probe.Metrics.Difficulty - pop[0].FastDiff;
                    fastTarget = Math.Min(1f, Math.Max(0f, target - bias));
                    Rescore(pop, fastTarget);
                    pop.Sort((a, b) => b.Fitness.CompareTo(a.Fitness));
                    if (log != null) log("  calibrated fast target: " + fastTarget.ToString("0.00") + " (bias " + bias.ToString("0.00") + ")");
                }

                if (log != null)
                    log("  gen " + (g + 1) + "/" + cfg.Generations + " best fast difficulty " + pop[0].FastDiff.ToString("0.00") +
                        " (target " + fastTarget.ToString("0.00") + ")");
                if (g == cfg.Generations - 1) break;

                float strength = 1f - 0.7f * g / Math.Max(1, cfg.Generations - 1);
                List<Individual> next = new List<Individual>();
                for (int e = 0; e < cfg.Elite && e < pop.Count; e++) next.Add(pop[e].Copy());
                while (next.Count < cfg.Population)
                {
                    Individual a = Tournament(pop, rng, cfg.TournamentSize);
                    Individual b = Tournament(pop, rng, cfg.TournamentSize);
                    Individual child = new Individual();
                    child.P = rng.Chance(0.7) ? GeneratorParams.Crossover(a.P, b.P, rng) : a.P.Clone();
                    child.LevelSeed = rng.Chance(0.5) ? a.LevelSeed : b.LevelSeed;
                    child.P.Mutate(rng, strength, lim);
                    if (rng.Chance(0.25)) child.LevelSeed = rng.Int(1000000000);
                    next.Add(child);
                }
                pop = next;
            }

            // ---- phase 2: verify the best distinct individuals with the full playtest ----
            Candidate best = null;
            HashSet<string> seenKeys = new HashSet<string>();
            int verified = 0;
            for (int i = 0; i < pop.Count && verified < cfg.FinalCandidates; i++)
            {
                if (!pop[i].Evaluated) continue;
                string key = pop[i].LevelSeed + "#" + pop[i].P.Key();
                if (!seenKeys.Add(key)) continue;
                Candidate c = EvaluateFull(pop[i], index, target, lim, rules, full, evalSeed, model, cfg.MaxThreads);
                verified++;
                if (best == null || c.Fitness > best.Fitness) best = c;
            }
            if (best == null)
            {
                Individual fallback = new Individual();
                fallback.P = GeneratorParams.Random(rng, lim);
                fallback.LevelSeed = rng.Int(1000000000);
                best = EvaluateFull(fallback, index, target, lim, rules, full, evalSeed, model, cfg.MaxThreads);
            }

            for (int it = 0; it < cfg.RefineIterations; it++)
            {
                if (cancel != null && cancel()) break;
                if (best.Reject == null && Math.Abs(best.Metrics.Difficulty - target) < rules.DifficultyTolerance * 0.5f) break;

                Individual child = best.Ind.Copy();
                child.Evaluated = false;
                child.P.Mutate(rng, 0.2f, lim);
                if (rng.Chance(0.2)) child.LevelSeed = rng.Int(1000000000);
                Candidate c = EvaluateFull(child, index, target, lim, rules, full, evalSeed, model, cfg.MaxThreads);
                if (c.Fitness > best.Fitness) best = c;
            }

            EvolutionResult result = new EvolutionResult();
            result.Level = best.Level;
            result.Metrics = best.Metrics;
            result.Params = best.Ind.P;
            result.Target = target;
            result.Reason = best.Reject;
            result.Accepted = best.Reject == null;
            best.Metrics.WriteTo(best.Level);
            best.Level.TargetDifficulty = target;
            return result;
        }

        // ------------------------------------------------------------------ helpers

        private static void EvaluateFast(Individual ind, int index, LevelLimits lim, BotSpec[] fast, int evalSeed, int maxThreads)
        {
            LevelData level = LevelGenerator.Generate(ind.P, ind.LevelSeed, index, lim);
            ind.Evaluated = true;
            if (level.Validate() != null)
            {
                ind.FastDiff = 1f;
                ind.FastQuality = 0f;
                ind.Penalty = 3f;
                return;
            }

            LevelMetrics m = DifficultyEstimator.Evaluate(level, fast, evalSeed, null, maxThreads);
            ind.FastDiff = m.Difficulty;
            ind.FastQuality = m.Quality;
            ind.Penalty = 0f;
            if (m.WinRates[1] < 0.01f) ind.Penalty += 0.35f; // greedy never wins: likely far too hard
            if (m.WinRates[0] > 0.95f) ind.Penalty += 0.35f; // random almost always wins: trivial
        }

        private static void Rescore(List<Individual> pop, float fastTarget)
        {
            for (int i = 0; i < pop.Count; i++)
            {
                Individual ind = pop[i];
                ind.Fitness = ind.Evaluated
                    ? -2f * Math.Abs(ind.FastDiff - fastTarget) + 0.4f * ind.FastQuality - ind.Penalty
                    : float.NegativeInfinity;
            }
        }

        private static Candidate EvaluateFull(Individual ind, int index, float target, LevelLimits lim, ThresholdRules rules,
                                              BotSpec[] full, int evalSeed, DifficultyModel model, int maxThreads)
        {
            Candidate c = new Candidate();
            c.Ind = ind;
            c.Level = LevelGenerator.Generate(ind.P, ind.LevelSeed, index, lim);

            string invalid = c.Level.Validate();
            if (invalid != null)
            {
                c.Metrics = new LevelMetrics();
                c.Metrics.BotNames = new string[] { "Random", "Greedy", "MonteCarlo" };
                c.Metrics.WinRates = new float[3];
                c.Metrics.AvgProgress = new float[3];
                c.Metrics.Difficulty = 1f;
                c.Reject = "invalid level: " + invalid;
                c.Fitness = -10f;
                return c;
            }

            c.Metrics = DifficultyEstimator.Evaluate(c.Level, full, evalSeed, model, maxThreads);
            c.Reject = rules.Check(c.Metrics, target);
            float structuralPenalty = rules.CheckStructure(c.Metrics) != null ? 0.5f : 0f;
            c.Fitness = -2f * Math.Abs(c.Metrics.Difficulty - target) + 0.5f * c.Metrics.Quality - structuralPenalty;
            return c;
        }

        private static Individual Tournament(List<Individual> pop, Rng rng, int size)
        {
            Individual best = null;
            for (int i = 0; i < size; i++)
            {
                Individual c = pop[rng.Int(pop.Count)];
                if (best == null || c.Fitness > best.Fitness) best = c;
            }
            return best;
        }
    }
}
