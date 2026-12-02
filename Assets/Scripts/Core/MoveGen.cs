using System;
using System.Collections.Generic;

namespace LevelGen.Core
{
    /// <summary>
    /// Generates a manageable set of candidate moves for the bots. Enumerating every possible path is
    /// exponential, so for every connected group of same-colored dots we produce:
    ///   1. every adjacent pair (fine-grained control over where things get cleared),
    ///   2. a few long "snake" paths that cover most of the group,
    ///   3. every 2x2 square loop (clears the whole color).
    /// </summary>
    public static class MoveGen
    {
        private static readonly int[] DR = { -1, 1, 0, 0 };
        private static readonly int[] DC = { 0, 0, -1, 1 };

        public static List<Move> Candidates(GameState s)
        {
            int W = s.W, H = s.H, N = W * H;
            List<Move> result = new List<Move>(64);
            HashSet<ulong> seen = new HashSet<ulong>();
            int[] comp = new int[N];
            for (int i = 0; i < N; i++) comp[i] = -1;
            int[] stack = new int[N];
            List<int> cells = new List<int>(N);
            int compId = 0;

            for (int i = 0; i < N; i++)
            {
                if (comp[i] != -1 || !s.IsPlayable(i)) continue;
                int color = s.Kind[i];
                cells.Clear();
                int sp = 0;
                stack[sp++] = i;
                comp[i] = compId;
                while (sp > 0)
                {
                    int cur = stack[--sp];
                    cells.Add(cur);
                    int r = cur / W, c = cur % W;
                    for (int d = 0; d < 4; d++)
                    {
                        int nr = r + DR[d], nc = c + DC[d];
                        if (nr < 0 || nr >= H || nc < 0 || nc >= W) continue;
                        int ni = nr * W + nc;
                        if (comp[ni] == -1 && s.IsPlayable(ni) && s.Kind[ni] == color)
                        {
                            comp[ni] = compId;
                            stack[sp++] = ni;
                        }
                    }
                }

                if (cells.Count >= 2)
                {
                    AddPairsAndSquares(W, H, comp, compId, cells, color, result, seen);
                    if (cells.Count >= 3) AddSnakes(W, H, comp, compId, cells, color, result, seen);
                }
                compId++;
            }
            return result;
        }

        private static void AddPairsAndSquares(int W, int H, int[] comp, int compId, List<int> cells,
                                               int color, List<Move> result, HashSet<ulong> seen)
        {
            for (int k = 0; k < cells.Count; k++)
            {
                int cell = cells[k];
                int r = cell / W, c = cell % W;
                if (c + 1 < W && comp[cell + 1] == compId)
                    TryAdd(new int[] { cell, cell + 1 }, 2, false, color, result, seen);
                if (r + 1 < H && comp[cell + W] == compId)
                    TryAdd(new int[] { cell, cell + W }, 2, false, color, result, seen);

                if (r + 1 < H && c + 1 < W)
                {
                    int b = cell + 1, d = cell + W + 1, e = cell + W;
                    if (comp[b] == compId && comp[d] == compId && comp[e] == compId)
                        TryAdd(new int[] { cell, b, d, e, cell }, 4, true, color, result, seen);
                }
            }
        }

        private static void AddSnakes(int W, int H, int[] comp, int compId, List<int> cells,
                                      int color, List<Move> result, HashSet<ulong> seen)
        {
            int n = cells.Count;
            int[] keys = new int[n];
            int[] vals = new int[n];
            for (int k = 0; k < n; k++)
            {
                int cell = cells[k];
                int r = cell / W, c = cell % W;
                int deg = 0;
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + DR[d], nc = c + DC[d];
                    if (nr < 0 || nr >= H || nc < 0 || nc >= W) continue;
                    if (comp[nr * W + nc] == compId) deg++;
                }
                keys[k] = deg * 4096 + cell;
                vals[k] = cell;
            }
            Array.Sort(keys, vals);

            int starts = Math.Min(3, n);
            for (int t = 0; t < starts; t++)
            {
                int[] path = Snake(W, H, comp, compId, vals[t]);
                if (path.Length >= 3) TryAdd(path, path.Length, false, color, result, seen);
            }
        }

        private static int[] Snake(int W, int H, int[] comp, int compId, int start)
        {
            bool[] visited = new bool[W * H];
            List<int> path = new List<int>(16);
            int cur = start;
            visited[cur] = true;
            path.Add(cur);

            while (true)
            {
                int best = -1, bestDeg = int.MaxValue;
                int r = cur / W, c = cur % W;
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + DR[d], nc = c + DC[d];
                    if (nr < 0 || nr >= H || nc < 0 || nc >= W) continue;
                    int ni = nr * W + nc;
                    if (visited[ni] || comp[ni] != compId) continue;

                    int deg = 0;
                    for (int e = 0; e < 4; e++)
                    {
                        int rr = nr + DR[e], cc = nc + DC[e];
                        if (rr < 0 || rr >= H || cc < 0 || cc >= W) continue;
                        int mi = rr * W + cc;
                        if (!visited[mi] && comp[mi] == compId) deg++;
                    }
                    if (deg < bestDeg || (deg == bestDeg && ni < best))
                    {
                        bestDeg = deg;
                        best = ni;
                    }
                }
                if (best < 0) break;
                visited[best] = true;
                path.Add(best);
                cur = best;
            }
            return path.ToArray();
        }

        private static void TryAdd(int[] cells, int distinctCount, bool loop, int color,
                                   List<Move> result, HashSet<ulong> seen)
        {
            ulong h = loop ? 0x000ABCDEF1234567UL : 0UL;
            for (int k = 0; k < distinctCount; k++) h += Mix(cells[k]);
            if (seen.Add(h)) result.Add(new Move(cells, loop, color));
        }

        private static ulong Mix(int c)
        {
            ulong x = (ulong)(c + 1) * 0x9E3779B97F4A7C15UL;
            x ^= x >> 29;
            x *= 0xBF58476D1CE4E5B9UL;
            x ^= x >> 32;
            return x;
        }

        /// <summary>
        /// Cheap, goal-aware score of a move (no simulation). Used to rank candidates, to break ties in
        /// the greedy bot and as the rollout policy of the Monte-Carlo bot.
        /// </summary>
        public static float CheapValue(GameState s, Move m)
        {
            GoalData[] goals = s.Level.Goals;
            int W = s.W, H = s.H;
            int n = m.DistinctCount;

            bool wantColor = false, wantAnchor = false, wantIce = false, wantBlock = false;
            for (int g = 0; g < goals.Length; g++)
            {
                if (s.GoalProgress[g] >= goals[g].Count) continue;
                switch (goals[g].Type)
                {
                    case GoalType.CollectColor:
                        if (goals[g].Color == m.Color) wantColor = true;
                        break;
                    case GoalType.CollectAnchors: wantAnchor = true; break;
                    case GoalType.BreakIce: wantIce = true; break;
                    case GoalType.BreakBlocks: wantBlock = true; break;
                }
            }

            float v = n * 0.5f + (m.IsLoop ? 6f : 0f);
            if (wantColor) v += n * 3f;

            for (int k = 0; k < n; k++)
            {
                int cell = m.Cells[k];
                int r = cell / W, c = cell % W;

                if (wantIce || wantBlock)
                {
                    for (int d = 0; d < 4; d++)
                    {
                        int nr = r + DR[d], nc = c + DC[d];
                        if (nr < 0 || nr >= H || nc < 0 || nc >= W) continue;
                        int ni = nr * W + nc;
                        if (wantIce && s.Kind[ni] >= 0 && s.Hp[ni] > 0 && s.Hp[ni] < Piece.BombBase) v += 1.5f;
                        else if (wantBlock && s.Kind[ni] == Piece.Block) v += 1.5f;
                    }
                }

                for (int d = 0; d < 4; d++)
                {
                    int nr = r + DR[d], nc = c + DC[d];
                    if (nr < 0 || nr >= H || nc < 0 || nc >= W) continue;
                    if (s.Kind[nr * W + nc] == Piece.Lock) v += 0.8f;
                }
                if (s.Kind[cell] >= 0 && s.Hp[cell] >= Piece.BombBase) v += 6f;   // defusing a bomb matters most

                if (wantAnchor)
                {
                    for (int rr = r - 1; rr >= 0; rr--)
                    {
                        if (s.Kind[rr * W + c] == Piece.Anchor)
                        {
                            v += 2f;
                            break;
                        }
                    }
                }
            }
            return v;
        }
    }
}
