using System;
using System.Collections.Generic;
using System.Text;

namespace LevelGen.Core
{
    /// <summary>
    /// A connection. Cells are board indices (row * Width + column).
    /// A loop closes onto an earlier cell of the same path, e.g. a 2x2 square: [a, b, c, d, a].
    /// </summary>
    public sealed class Move
    {
        public int[] Cells;
        public bool IsLoop;
        public int Color;

        public Move(int[] cells, bool isLoop, int color)
        {
            Cells = cells;
            IsLoop = isLoop;
            Color = color;
        }

        /// <summary>Number of different cells in the path (the closing cell of a loop is not counted twice).</summary>
        public int DistinctCount
        {
            get { return IsLoop ? Cells.Length - 1 : Cells.Length; }
        }
    }

    /// <summary>
    /// Pure game rules, no Unity dependency. The real game and the AI bots both run on this class.
    /// Rules implemented: connect same-color dots, loop clears the whole color, ice layers on dots,
    /// falling anchors, blocks, gravity, refill, automatic shuffle when no move is left.
    /// </summary>
    public sealed class GameState
    {
        public readonly LevelData Level;
        public readonly int W;
        public readonly int H;
        public readonly int[] Kind;
        public readonly int[] Hp;
        public readonly int[] GoalProgress;

        public int MovesLeft;
        public int MovesMade;
        public int AnchorSupply;
        public int Shuffles;
        public int LastCleared;

        /// <summary>Cells (board indices, before gravity) cleared by the last move or booster. Used by views to animate. Not copied by Clone().</summary>
        public bool[] LastClearMask;

        /// <summary>A bomb ran out of moves and exploded (the level is lost).</summary>
        public bool Exploded;
        /// <summary>When true every move/booster stores a snapshot so Booster.Undo can revert it. Off for bots (speed).</summary>
        public bool RecordUndo;
        /// <summary>After a successful Undo: -1 if a move was reverted, otherwise the number of the booster that was reverted.</summary>
        public int UndoneAction = -1;
        /// <summary>
        /// Optional, for the view only: after a move, Origin[i] = the cell the piece now at i started from
        /// (i itself = did not move, -1 = a new piece dropped in). Null unless EnableOriginTracking() was called.
        /// </summary>
        public int[] Origin;
        private GameState _prev;
        private int _prevAction = -1;
        public Rng Dice;

        public bool Won { get; private set; }
        public bool Lost { get; private set; }

        public bool IsOver
        {
            get { return Won || Lost; }
        }

        private static readonly int[] DR = { -1, 1, 0, 0 };
        private static readonly int[] DC = { 0, 0, -1, 1 };

        public GameState(LevelData level, int seed)
        {
            Level = level;
            W = level.Width;
            H = level.Height;
            Kind = (int[])level.Kinds.Clone();
            Hp = (int[])level.Hp.Clone();
            GoalProgress = new int[level.Goals.Length];
            MovesLeft = level.Moves;
            AnchorSupply = level.AnchorSupply;
            Dice = new Rng(seed);
            EnsureMoves();
        }

        private GameState(GameState o)
        {
            Level = o.Level;
            W = o.W;
            H = o.H;
            Kind = (int[])o.Kind.Clone();
            Hp = (int[])o.Hp.Clone();
            GoalProgress = (int[])o.GoalProgress.Clone();
            MovesLeft = o.MovesLeft;
            MovesMade = o.MovesMade;
            AnchorSupply = o.AnchorSupply;
            Shuffles = o.Shuffles;
            LastCleared = o.LastCleared;
            Dice = o.Dice.Clone();
            Won = o.Won;
            Lost = o.Lost;
            Exploded = o.Exploded;
        }

        public void EnableOriginTracking()
        {
            Origin = new int[W * H];
            ResetOrigin();
        }

        private void ResetOrigin()
        {
            if (Origin == null) return;
            for (int i = 0; i < Origin.Length; i++) Origin[i] = i;
        }

        public GameState Clone()
        {
            return new GameState(this);
        }

        // ------------------------------------------------------------------ queries

        /// <summary>A plain, unfrozen colored dot that can be connected.</summary>
        public bool IsPlayable(int i)
        {
            return Kind[i] >= 0 && (Hp[i] == 0 || Hp[i] >= Piece.BombBase);
        }

        public bool Adjacent(int a, int b)
        {
            int ra = a / W, ca = a % W, rb = b / W, cb = b % W;
            return Math.Abs(ra - rb) + Math.Abs(ca - cb) == 1;
        }

        /// <summary>Average goal completion in [0, 1].</summary>
        public float Progress()
        {
            GoalData[] goals = Level.Goals;
            if (goals.Length == 0) return 1f;
            float sum = 0f;
            for (int g = 0; g < goals.Length; g++)
            {
                float target = Math.Max(1, goals[g].Count);
                sum += Math.Min(1f, GoalProgress[g] / target);
            }
            return sum / goals.Length;
        }

        public bool HasAnyMove()
        {
            for (int r = 0; r < H; r++)
            {
                for (int c = 0; c < W; c++)
                {
                    int i = r * W + c;
                    if (!IsPlayable(i)) continue;
                    if (c + 1 < W && IsPlayable(i + 1) && Kind[i + 1] == Kind[i]) return true;
                    if (r + 1 < H && IsPlayable(i + W) && Kind[i + W] == Kind[i]) return true;
                }
            }
            return false;
        }

        /// <summary>Checks a player/bot move against the rules (use this for player input).</summary>
        public bool IsValid(Move m)
        {
            if (m == null || m.Cells == null || m.Cells.Length < 2) return false;
            int n = m.Cells.Length;
            int total = W * H;
            for (int k = 0; k < n; k++)
            {
                if (m.Cells[k] < 0 || m.Cells[k] >= total) return false;
            }

            int color = Kind[m.Cells[0]];
            if (color < 0 || m.Color != color) return false;
            int last = m.Cells[n - 1];
            int loopStart = -1;
            for (int j = 0; j < n - 1; j++)
            {
                if (m.Cells[j] == last)
                {
                    loopStart = j;
                    break;
                }
            }

            bool loop = loopStart >= 0;
            if (loop && loopStart > n - 5) return false; // a loop needs at least 4 different cells
            if (loop != m.IsLoop) return false;

            int distinct = loop ? n - 1 : n;
            bool[] seen = new bool[total];
            for (int k = 0; k < distinct; k++)
            {
                int c = m.Cells[k];
                if (seen[c]) return false;
                seen[c] = true;
                if (!IsPlayable(c) || Kind[c] != color) return false;
                if (k > 0 && !Adjacent(m.Cells[k - 1], c)) return false;
            }
            if (loop && !Adjacent(m.Cells[n - 2], last)) return false;
            return true;
        }

        public bool TryApply(Move m)
        {
            if (IsOver || !IsValid(m)) return false;
            Apply(m);
            return true;
        }

        // ------------------------------------------------------------------ apply a move

        /// <summary>Applies a move that was already validated (bots generate valid moves by construction).</summary>
        public void Apply(Move m)
        {
            if (IsOver || m == null) return;
            Commit(Take(), -1);
            ResetOrigin();

            int n = W * H;
            int count = m.DistinctCount;
            int color = m.Color;

            bool[] clear = new bool[n];
            LastClearMask = clear;
            for (int k = 0; k < count; k++) clear[m.Cells[k]] = true;
            if (m.IsLoop)
            {
                for (int i = 0; i < n; i++)
                {
                    if (Kind[i] == color && IsPlayable(i)) clear[i] = true;
                }
            }

            bool[] hit = new bool[n];
            int cleared = 0;
            for (int i = 0; i < n; i++)
            {
                if (!clear[i]) continue;
                cleared++;
                Credit(GoalType.CollectColor, color, 1);
                int r = i / W, c = i % W;
                for (int d = 0; d < 4; d++)
                {
                    int nr = r + DR[d], nc = c + DC[d];
                    if (nr < 0 || nr >= H || nc < 0 || nc >= W) continue;
                    Damage(nr * W + nc, clear, hit);
                }
            }

            for (int i = 0; i < n; i++)
            {
                if (clear[i])
                {
                    Kind[i] = Piece.Empty;
                    Hp[i] = 0;
                }
            }

            LastCleared = cleared;
            Settle();
            MovesLeft--;
            MovesMade++;
            TickBombs();
            UpdateStatus();
            if (!IsOver) EnsureMoves();
        }

        // ------------------------------------------------------------------ boosters (do not cost a move)

        /// <summary>
        /// Laser: clears the whole row of <paramref name="cell"/>. StarBomb: clears the 3x3 area around it.
        /// Shuffle: reshuffles all free dots (cell is ignored). Frozen dots lose one ice layer, blocks take one hit,
        /// anchors are never touched. Returns false (and changes nothing) if the booster would have no effect.
        /// </summary>
        public bool UseBooster(Booster booster, int cell)
        {
            if (IsOver) return false;

            ResetOrigin();
            if (booster == Booster.Undo) return Restore();

            if (booster == Booster.ExtraMoves)
            {
                Commit(Take(), (int)booster);
                LastClearMask = null;
                MovesLeft += 5;
                return true;
            }

            if (booster == Booster.Hammer) return UseHammer(cell);

            if (booster == Booster.Shuffle)
            {
                LastClearMask = null;
                GameState snap = Take();
                if (!ShuffleBoard()) return false;
                Commit(snap, (int)booster);
                EnsureMoves();
                return true;
            }

            int n = W * H;
            if (cell < 0 || cell >= n) return false;
            int r0 = cell / W, c0 = cell % W;

            bool[] target = new bool[n];
            if (booster == Booster.Laser)
            {
                for (int c = 0; c < W; c++) target[r0 * W + c] = true;
            }
            else if (booster == Booster.StarBomb)
            {
                for (int dr = -1; dr <= 1; dr++)
                {
                    for (int dc = -1; dc <= 1; dc++)
                    {
                        int rr = r0 + dr, cc = c0 + dc;
                        if (rr < 0 || rr >= H || cc < 0 || cc >= W) continue;
                        target[rr * W + cc] = true;
                    }
                }
            }
            else
            {
                return false;
            }

            GameState snapBefore = Take();
            bool[] clear = new bool[n];
            LastClearMask = clear;
            bool[] hit = new bool[n];
            int cleared = 0;
            int touched = 0;
            for (int i = 0; i < n; i++)
            {
                if (!target[i]) continue;
                int k = Kind[i];
                if (k >= 0 && (Hp[i] == 0 || Hp[i] >= Piece.BombBase))
                {
                    clear[i] = true;
                    cleared++;
                    Credit(GoalType.CollectColor, k, 1);
                }
                else if (k >= 0 || k == Piece.Block || k == Piece.Lock)
                {
                    int before = Kind[i] * 16 + Hp[i];
                    Damage(i, clear, hit);
                    if (Kind[i] * 16 + Hp[i] != before) touched++;
                }
            }

            if (cleared == 0 && touched == 0) return false;
            Commit(snapBefore, (int)booster);

            for (int i = 0; i < n; i++)
            {
                if (clear[i])
                {
                    Kind[i] = Piece.Empty;
                    Hp[i] = 0;
                }
            }

            LastCleared = cleared;
            Settle();
            UpdateStatus();
            if (!IsOver) EnsureMoves();
            return true;
        }

        // ------------------------------------------------------------------ hammer, undo, bombs

        /// <summary>Hammer: removes exactly what is in one cell (a dot, all ice of a frozen dot, an anchor, a block, a lock or a bomb).</summary>
        private bool UseHammer(int cell)
        {
            int n = W * H;
            if (cell < 0 || cell >= n) return false;
            int k = Kind[cell];
            if (k == Piece.Empty) return false;

            GameState snap = Take();
            bool[] clear = new bool[n];
            LastClearMask = clear;
            LastCleared = 0;

            if (k >= 0 && Hp[cell] > 0 && Hp[cell] < Piece.BombBase)
            {
                Credit(GoalType.BreakIce, -1, Hp[cell]);
                Hp[cell] = 0;
            }
            else
            {
                if (k >= 0)
                {
                    Credit(GoalType.CollectColor, k, 1);
                    LastCleared = 1;
                }
                else if (k == Piece.Anchor) Credit(GoalType.CollectAnchors, -1, 1);
                else if (k == Piece.Block) Credit(GoalType.BreakBlocks, -1, 1);
                clear[cell] = true;
                Kind[cell] = Piece.Empty;
                Hp[cell] = 0;
            }

            Commit(snap, (int)Booster.Hammer);
            Settle();
            UpdateStatus();
            if (!IsOver) EnsureMoves();
            return true;
        }

        private GameState Take()
        {
            return RecordUndo ? Clone() : null;
        }

        private void Commit(GameState snapshot, int action)
        {
            if (snapshot == null) return;
            _prev = snapshot;
            _prevAction = action;
        }

        private bool Restore()
        {
            if (_prev == null) return false;
            GameState o = _prev;
            Array.Copy(o.Kind, Kind, Kind.Length);
            Array.Copy(o.Hp, Hp, Hp.Length);
            Array.Copy(o.GoalProgress, GoalProgress, GoalProgress.Length);
            MovesLeft = o.MovesLeft;
            MovesMade = o.MovesMade;
            AnchorSupply = o.AnchorSupply;
            Shuffles = o.Shuffles;
            LastCleared = o.LastCleared;
            Dice = o.Dice.Clone();
            Won = o.Won;
            Lost = o.Lost;
            Exploded = o.Exploded;
            UndoneAction = _prevAction;
            ResetOrigin();
            _prev = null;
            LastClearMask = null;
            return true;
        }

        /// <summary>Every bomb on the board counts down by one move; at zero it explodes.</summary>
        private void TickBombs()
        {
            for (int i = 0; i < Kind.Length; i++)
            {
                if (Kind[i] < 0 || Hp[i] < Piece.BombBase) continue;
                Hp[i]--;
                if (Hp[i] <= Piece.BombBase) Exploded = true;   // fuse = Hp - BombBase reached 0
            }
        }

        private bool ShuffleBoard()
        {
            List<int> cells = new List<int>();
            List<int> colors = new List<int>();
            for (int i = 0; i < W * H; i++)
            {
                if (IsPlayable(i))
                {
                    cells.Add(i);
                    colors.Add(Kind[i]);
                }
            }
            if (cells.Count < 2) return false;

            for (int attempt = 0; attempt < 10; attempt++)
            {
                for (int k = colors.Count - 1; k > 0; k--)
                {
                    int j = Dice.Int(k + 1);
                    int tmp = colors[k];
                    colors[k] = colors[j];
                    colors[j] = tmp;
                }
                for (int k = 0; k < cells.Count; k++) Kind[cells[k]] = colors[k];
                if (HasAnyMove()) break;
            }
            return true;
        }

        private void Damage(int idx, bool[] clear, bool[] hit)
        {
            if (clear[idx] || hit[idx]) return;
            int k = Kind[idx];
            if (k >= 0 && Hp[idx] > 0 && Hp[idx] < Piece.BombBase)
            {
                hit[idx] = true;
                Hp[idx]--;
                Credit(GoalType.BreakIce, -1, 1);
            }
            else if (k == Piece.Block)
            {
                hit[idx] = true;
                Hp[idx]--;
                if (Hp[idx] <= 0)
                {
                    Kind[idx] = Piece.Empty;
                    Hp[idx] = 0;
                    Credit(GoalType.BreakBlocks, -1, 1);
                }
            }
            else if (k == Piece.Lock)
            {
                hit[idx] = true;
                Hp[idx]--;
                if (Hp[idx] <= 0)
                {
                    Kind[idx] = Piece.Empty;
                    Hp[idx] = 0;
                }
            }

        }

        private void Credit(GoalType type, int color, int amount)
        {
            GoalData[] goals = Level.Goals;
            for (int g = 0; g < goals.Length; g++)
            {
                GoalData goal = goals[g];
                if (goal.Type != type) continue;
                if (type == GoalType.CollectColor && goal.Color != color) continue;
                GoalProgress[g] += amount;
            }
        }

        private void UpdateStatus()
        {
            bool all = true;
            for (int g = 0; g < Level.Goals.Length; g++)
            {
                if (GoalProgress[g] < Level.Goals[g].Count)
                {
                    all = false;
                    break;
                }
            }

            if (all)
            {
                Won = true;
                Lost = false;
            }
            else if (MovesLeft <= 0 || Exploded)
            {
                Lost = true;
            }
        }

        // ------------------------------------------------------------------ gravity and refill

        private void Settle()
        {
            for (int guard = 0; guard < 20; guard++)
            {
                Gravity();
                int got = CollectAnchors();
                Refill();
                got += CollectAnchors();
                if (got == 0) break;
            }
        }

        private void Gravity()
        {
            for (int c = 0; c < W; c++)
            {
                int write = H - 1;
                for (int r = H - 1; r >= 0; r--)
                {
                    int i = r * W + c;
                    if (Kind[i] == Piece.Lock)
                    {
                        // a lock never moves; things above it stack on top of it
                        write = r - 1;
                        continue;
                    }
                    if (Kind[i] == Piece.Empty) continue;
                    if (write != r)
                    {
                        int j = write * W + c;
                        Kind[j] = Kind[i];
                        Hp[j] = Hp[i];
                        Kind[i] = Piece.Empty;
                        Hp[i] = 0;
                        if (Origin != null)
                        {
                            Origin[j] = Origin[i];
                            Origin[i] = -2;
                        }
                    }
                    write--;
                }
            }
        }

        private int CollectAnchors()
        {
            int got = 0;
            int row = (H - 1) * W;
            for (int c = 0; c < W; c++)
            {
                if (Kind[row + c] == Piece.Anchor)
                {
                    Kind[row + c] = Piece.Empty;
                    Hp[row + c] = 0;
                    if (Origin != null) Origin[row + c] = -2;
                    Credit(GoalType.CollectAnchors, -1, 1);
                    got++;
                }
            }
            return got;
        }

        private void Refill()
        {
            for (int c = 0; c < W; c++)
            {
                for (int r = H - 1; r >= 0; r--)
                {
                    int i = r * W + c;
                    if (Kind[i] != Piece.Empty) continue;
                    if (AnchorSupply > 0 && Dice.Double() < Level.AnchorSpawnRate)
                    {
                        Kind[i] = Piece.Anchor;
                        AnchorSupply--;
                    }
                    else
                    {
                        Kind[i] = PickColor();
                    }
                    Hp[i] = 0;
                    if (Origin != null) Origin[i] = -1;
                }
            }
        }

        private int PickColor()
        {
            float[] w = Level.ColorWeights;
            double total = 0.0;
            for (int i = 0; i < w.Length; i++) total += w[i];
            double x = Dice.Double() * total;
            for (int i = 0; i < w.Length; i++)
            {
                x -= w[i];
                if (x < 0.0) return i;
            }
            return w.Length - 1;
        }

        /// <summary>If no connection is possible, reshuffle the unfrozen dots. Gives up (Lost) after 10 tries.</summary>
        private void EnsureMoves()
        {
            if (IsOver || HasAnyMove()) return;

            List<int> cells = new List<int>();
            List<int> colors = new List<int>();
            for (int i = 0; i < W * H; i++)
            {
                if (IsPlayable(i))
                {
                    cells.Add(i);
                    colors.Add(Kind[i]);
                }
            }

            for (int attempt = 0; attempt < 10; attempt++)
            {
                for (int k = colors.Count - 1; k > 0; k--)
                {
                    int j = Dice.Int(k + 1);
                    int tmp = colors[k];
                    colors[k] = colors[j];
                    colors[j] = tmp;
                }
                for (int k = 0; k < cells.Count; k++) Kind[cells[k]] = colors[k];
                if (HasAnyMove())
                {
                    Shuffles++;
                    return;
                }
            }
            Lost = true;
        }

        // ------------------------------------------------------------------ debug

        /// <summary>ASCII picture of the board: A-F colors, a-f frozen colors, @ anchor, # block.</summary>
        public string Dump()
        {
            StringBuilder sb = new StringBuilder();
            for (int r = 0; r < H; r++)
            {
                for (int c = 0; c < W; c++)
                {
                    int i = r * W + c;
                    int k = Kind[i];
                    char ch;
                    if (k == Piece.Anchor) ch = '@';
                    else if (k == Piece.Block) ch = '#';
                    else if (k == Piece.Lock) ch = 'L';
                    else if (k == Piece.Empty) ch = '.';
                    else if (Hp[i] >= Piece.BombBase) ch = '*';
                    else ch = (char)((Hp[i] > 0 ? 'a' : 'A') + k);
                    sb.Append(ch);
                }
                sb.Append('\n');
            }
            return sb.ToString();
        }
    }
}
