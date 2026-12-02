using System;
using System.Collections.Generic;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>Turns a GeneratorParams vector and a seed into a concrete LevelData. Deterministic for the same input.</summary>
    public static class LevelGenerator
    {
        public static LevelData Generate(GeneratorParams source, int seed, int index, LevelLimits limits)
        {
            GeneratorParams p = source.Clone();
            p.Clamp(limits);

            Rng rng = new Rng(seed);
            LevelData level = null;
            for (int attempt = 0; attempt < 40; attempt++)
            {
                level = Build(p, rng, limits.BoardWidth, limits.BoardHeight);
                level.Seed = seed;
                level.Index = index;
                level.Id = "L" + (index + 1).ToString("000");

                // The starting board must already contain a legal move (no shuffle on the first turn).
                GameState probe = new GameState(level, seed);
                if (probe.Shuffles == 0 && !probe.IsOver) break;
            }
            return level;
        }

        public static float[] ColorWeights(GeneratorParams p)
        {
            float[] w = new float[p.ColorCount];
            float sum = 0f;
            for (int i = 0; i < w.Length; i++)
            {
                w[i] = 1f + p.ColorSkew * 3f * (p.ColorCount - 1 - i) / Math.Max(1, p.ColorCount - 1);
                sum += w[i];
            }
            for (int i = 0; i < w.Length; i++) w[i] /= sum;
            return w;
        }

        private static LevelData Build(GeneratorParams p, Rng rng, int W, int H)
        {
            int N = W * H;
            int[] kinds = new int[N];
            int[] hp = new int[N];
            float[] weights = ColorWeights(p);

            List<int> free = new List<int>(N);
            for (int i = 0; i < N; i++) free.Add(i);
            Shuffle(free, rng);

            // blocks
            int blockCount = 0;
            if (p.HasBlocks)
            {
                int want = (int)Math.Round(p.BlockDensity * N);
                for (int k = 0; k < want; k++)
                {
                    int cell = Pop(free, null);
                    if (cell < 0) break;
                    kinds[cell] = Piece.Block;
                    hp[cell] = p.BlockHp;
                    blockCount++;
                }
            }

            // locks (fixed) and time bombs
            if (p.HasLocks)
            {
                int want = Math.Max(1, (int)Math.Round(p.LockDensity * N));
                for (int k = 0; k < want; k++)
                {
                    // keep the bottom row free so a lock can never trap an anchor on the goal line
                    int cell = Pop(free, c => c / W < H - 1);
                    if (cell < 0) break;
                    kinds[cell] = Piece.Lock;
                    hp[cell] = p.LockHp;
                }
            }

            // anchors: some start in the upper half, the rest drop in later
            int anchorTotal = p.HasAnchors ? p.AnchorGoal + p.AnchorExtra : 0;
            int anchorInitial = 0;
            if (anchorTotal > 0)
            {
                int wantInitial = Math.Min(p.AnchorGoal, Math.Max(1, W / 2));
                bool[] columnUsed = new bool[W];
                int rowLimit = Math.Max(1, H / 2);
                for (int k = 0; k < wantInitial; k++)
                {
                    int cell = Pop(free, c => c / W < rowLimit && !columnUsed[c % W]);
                    if (cell < 0) cell = Pop(free, c => c / W < rowLimit);
                    if (cell < 0) break;
                    kinds[cell] = Piece.Anchor;
                    columnUsed[cell % W] = true;
                    anchorInitial++;
                }
            }

            // everything else is a colored dot
            List<int> dotCells = new List<int>(free.Count);
            for (int k = 0; k < free.Count; k++)
            {
                int cell = free[k];
                kinds[cell] = PickColor(weights, rng);
                dotCells.Add(cell);
            }

            // time bombs: ordinary colored dots with a fuse (Hp = BombBase + fuse)
            if (p.HasBombs)
            {
                Shuffle(dotCells, rng);
                int fuse = Math.Min(p.BombFuse, Math.Max(3, p.Moves - 2));
                for (int k = 0; k < p.BombCount && dotCells.Count > 0; k++)
                {
                    hp[dotCells[0]] = Piece.BombBase + fuse;
                    dotCells.RemoveAt(0);
                }
            }

            // ice on some of the dots
            int iceCount = 0;
            if (p.HasIce)
            {
                Shuffle(dotCells, rng);
                int want = Math.Min((int)Math.Round(p.IceDensity * N), dotCells.Count);
                for (int k = 0; k < want; k++)
                {
                    hp[dotCells[k]] = p.IceHp;
                    iceCount++;
                }
            }

            // goals
            List<GoalData> goals = new List<GoalData>();
            if (p.ColorGoalKinds > 0)
            {
                List<int> colors = new List<int>();
                for (int c = 0; c < p.ColorCount; c++) colors.Add(c);
                Shuffle(colors, rng);
                for (int k = 0; k < p.ColorGoalKinds && k < colors.Count; k++)
                    goals.Add(new GoalData(GoalType.CollectColor, colors[k], p.ColorGoalAmount));
            }
            if (anchorTotal > 0)
                goals.Add(new GoalData(GoalType.CollectAnchors, -1, p.AnchorGoal));
            if (iceCount > 0)
            {
                int layers = iceCount * p.IceHp;
                goals.Add(new GoalData(GoalType.BreakIce, -1, Math.Max(1, (int)Math.Round(p.IceGoalFraction * layers))));
            }
            if (blockCount > 0)
                goals.Add(new GoalData(GoalType.BreakBlocks, -1, Math.Max(1, (int)Math.Round(p.BlockGoalFraction * blockCount))));
            if (goals.Count == 0)
                goals.Add(new GoalData(GoalType.CollectColor, 0, 12));

            LevelData level = new LevelData();
            level.Width = W;
            level.Height = H;
            level.ColorCount = p.ColorCount;
            level.ColorWeights = weights;
            level.Moves = p.Moves;
            level.Goals = goals.ToArray();
            level.Kinds = kinds;
            level.Hp = hp;
            level.AnchorSupply = Math.Max(0, anchorTotal - anchorInitial);
            level.AnchorSpawnRate = p.AnchorSpawnRate;
            return level;
        }

        private static int PickColor(float[] weights, Rng rng)
        {
            double x = rng.Double();
            double acc = 0.0;
            for (int i = 0; i < weights.Length; i++)
            {
                acc += weights[i];
                if (x < acc) return i;
            }
            return weights.Length - 1;
        }

        private static int Pop(List<int> list, Func<int, bool> accept)
        {
            for (int i = 0; i < list.Count; i++)
            {
                int c = list[i];
                if (accept == null || accept(c))
                {
                    list.RemoveAt(i);
                    return c;
                }
            }
            return -1;
        }

        private static void Shuffle(List<int> list, Rng rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = rng.Int(i + 1);
                int tmp = list[i];
                list[i] = list[j];
                list[j] = tmp;
            }
        }
    }
}
