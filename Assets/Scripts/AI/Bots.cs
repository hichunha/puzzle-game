using System;
using System.Collections.Generic;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>A player model. Every bot plays on the same GameState rules as the real game.</summary>
    public interface IBot
    {
        string Name { get; }
        Move Choose(GameState state, Rng rng);
    }

    /// <summary>Picks any candidate move at random. Lower bound of skill (a very new player).</summary>
    public sealed class RandomBot : IBot
    {
        public string Name { get { return "Random"; } }

        public Move Choose(GameState state, Rng rng)
        {
            List<Move> moves = MoveGen.Candidates(state);
            if (moves.Count == 0) return null;
            return moves[rng.Int(moves.Count)];
        }
    }

    public static class Heuristics
    {
        /// <summary>State value used by the greedy bot: goal progress plus a bonus for anchors that are low on the board.</summary>
        public static float Evaluate(GameState s)
        {
            if (s.Won) return 1000f;
            float v = s.Progress() * 100f;

            int anchorTarget = 0;
            GoalData[] goals = s.Level.Goals;
            for (int g = 0; g < goals.Length; g++)
            {
                if (goals[g].Type == GoalType.CollectAnchors)
                    anchorTarget += Math.Max(0, goals[g].Count - s.GoalProgress[g]);
            }

            if (anchorTarget > 0)
            {
                float w = 30f / anchorTarget;
                int W = s.W, H = s.H;
                for (int i = 0; i < W * H; i++)
                {
                    if (s.Kind[i] == Piece.Anchor)
                        v += w * ((i / W) / (float)Math.Max(1, H - 1));
                }
            }

            if (s.Lost) v -= 10f;
            return v;
        }
    }

    /// <summary>
    /// Plays the candidate move that gives the best immediate progress (one-step lookahead).
    /// Epsilon makes it make random mistakes, which models weaker players.
    /// </summary>
    public sealed class GreedyBot : IBot
    {
        public float Epsilon;

        public GreedyBot(float epsilon)
        {
            Epsilon = epsilon;
        }

        public string Name { get { return "Greedy"; } }

        public Move Choose(GameState state, Rng rng)
        {
            List<Move> moves = MoveGen.Candidates(state);
            if (moves.Count == 0) return null;
            if (Epsilon > 0f && rng.Chance(Epsilon)) return moves[rng.Int(moves.Count)];

            float baseValue = Heuristics.Evaluate(state);
            Move best = null;
            float bestScore = float.NegativeInfinity;
            for (int i = 0; i < moves.Count; i++)
            {
                GameState sim = state.Clone();
                sim.Apply(moves[i]);
                float score = Heuristics.Evaluate(sim) - baseValue + 0.01f * MoveGen.CheapValue(state, moves[i]);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = moves[i];
                }
            }
            return best;
        }
    }

    /// <summary>
    /// Flat Monte-Carlo search: rank candidates with a cheap heuristic, then for the best K candidates play
    /// several random-ish rollouts to the end of the level and keep the candidate with the best average outcome.
    /// Needs no training. It is the "strong player" in the difficulty estimate.
    /// </summary>
    public sealed class MonteCarloBot : IBot
    {
        public int Rollouts = 6;
        public int TopK = 6;

        public MonteCarloBot() { }

        public MonteCarloBot(int rollouts, int topK)
        {
            Rollouts = rollouts;
            TopK = topK;
        }

        public string Name { get { return "MonteCarlo"; } }

        public Move Choose(GameState state, Rng rng)
        {
            List<Move> moves = MoveGen.Candidates(state);
            if (moves.Count == 0) return null;
            if (moves.Count == 1) return moves[0];

            int count = moves.Count;
            float[] keys = new float[count];
            int[] order = new int[count];
            for (int i = 0; i < count; i++)
            {
                keys[i] = MoveGen.CheapValue(state, moves[i]);
                order[i] = i;
            }
            Array.Sort(keys, order); // ascending, best candidates are at the end

            int k = Math.Min(TopK, count);
            Move bestMove = moves[order[count - 1]];
            double bestAvg = double.NegativeInfinity;
            for (int a = 0; a < k; a++)
            {
                Move m = moves[order[count - 1 - a]];
                double sum = 0.0;
                for (int r = 0; r < Rollouts; r++)
                {
                    GameState sim = state.Clone();
                    sim.Dice = new Rng(rng.Next());
                    sim.Apply(m);
                    Rollout(sim, rng);
                    sum += Value(sim);
                }
                double avg = sum / Rollouts;
                if (avg > bestAvg)
                {
                    bestAvg = avg;
                    bestMove = m;
                }
            }
            return bestMove;
        }

        private static double Value(GameState s)
        {
            if (s.Won) return 1.0 + 0.3 * (s.MovesLeft / (double)Math.Max(1, s.Level.Moves));
            return 0.7 * s.Progress();
        }

        private static void Rollout(GameState sim, Rng rng)
        {
            int guard = 0;
            while (!sim.IsOver && guard++ < 200)
            {
                List<Move> moves = MoveGen.Candidates(sim);
                if (moves.Count == 0) break;
                Move best = null;
                float bestValue = float.NegativeInfinity;
                int samples = Math.Min(4, moves.Count);
                for (int t = 0; t < samples; t++)
                {
                    Move m = moves[rng.Int(moves.Count)];
                    float v = MoveGen.CheapValue(sim, m) + (float)rng.Double();
                    if (v > bestValue)
                    {
                        bestValue = v;
                        best = m;
                    }
                }
                sim.Apply(best);
            }
        }
    }
}
