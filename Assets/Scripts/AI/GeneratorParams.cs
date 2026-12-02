using System;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>
    /// The "genome" of a level: a small vector of numbers that LevelGenerator turns into a concrete level.
    /// The optimizer evolves these numbers; it never edits cells directly, which keeps the search space small.
    /// </summary>
    [Serializable]
    public class GeneratorParams
    {
        public int ColorCount = 4;
        public int Moves = 20;
        public float ColorSkew = 0f;          // 0 = all colors equally frequent, 1 = color 0 is 4x as frequent as the last

        public int ColorGoalKinds = 1;        // how many "clear N dots of color X" goals (0..2)
        public int ColorGoalAmount = 14;      // N per goal

        public int AnchorGoal = 0;            // anchors to bring down (0 = no anchor goal)
        public int AnchorExtra = 1;           // anchors beyond the goal (slack)
        public float AnchorSpawnRate = 0.06f; // chance that a refilled cell is an anchor (while supply lasts)

        public float IceDensity = 0f;         // fraction of cells that are frozen dots
        public int IceHp = 1;                 // ice layers per frozen dot (1..2)
        public float IceGoalFraction = 1f;    // fraction of all ice layers that must be broken

        public float BlockDensity = 0f;       // fraction of cells that are blocks
        public int BlockHp = 1;               // hits needed to destroy a block (1..3)
        public float BlockGoalFraction = 1f;  // fraction of blocks that must be destroyed

        public float LockDensity = 0f;        // fraction of cells that are fixed locks (not a goal, just in the way)
        public int LockHp = 1;                // hits needed to break a lock (1..2)

        public int BombCount = 0;             // time bombs on the board at the start (0..2)
        public int BombFuse = 10;             // moves until a bomb explodes; it is defused by any adjacent clear

        public GeneratorParams Clone()
        {
            return (GeneratorParams)MemberwiseClone();
        }

        public string Key()
        {
            return string.Join("|", new string[]
            {
                ColorCount.ToString(), Moves.ToString(), ColorSkew.ToString("0.00"),
                ColorGoalKinds.ToString(), ColorGoalAmount.ToString(),
                AnchorGoal.ToString(), AnchorExtra.ToString(), AnchorSpawnRate.ToString("0.000"),
                IceDensity.ToString("0.00"), IceHp.ToString(), IceGoalFraction.ToString("0.00"),
                BlockDensity.ToString("0.00"), BlockHp.ToString(), BlockGoalFraction.ToString("0.00"),
                LockDensity.ToString("0.00"), LockHp.ToString(), BombCount.ToString(), BombFuse.ToString()
            });
        }

        /// <summary>Normalized distance in [0,1] between two parameter vectors (used to keep served levels diverse).</summary>
        public static float Distance(GeneratorParams a, GeneratorParams b)
        {
            float d = 0f;
            d += Math.Abs(a.ColorCount - b.ColorCount) / 3f;
            d += Math.Abs(a.Moves - b.Moves) / 30f;
            d += Math.Abs(a.ColorGoalAmount - b.ColorGoalAmount) / 30f;
            d += Math.Abs(a.ColorGoalKinds - b.ColorGoalKinds) / 2f;
            d += Math.Abs(a.AnchorGoal - b.AnchorGoal) / 5f;
            d += Math.Abs(a.IceDensity - b.IceDensity) / 0.3f;
            d += Math.Abs(a.BlockDensity - b.BlockDensity) / 0.15f;
            d += Math.Abs(a.ColorSkew - b.ColorSkew);
            d += Math.Abs(a.LockDensity - b.LockDensity) / 0.1f;
            d += Math.Abs(a.BombCount - b.BombCount) / 2f;
            return Math.Min(1f, d / 4f);
        }

        // ------------------------------------------------------------------ constraints

        public void Clamp(LevelLimits lim)
        {
            ColorCount = CI(ColorCount, lim.MinColors, lim.MaxColors);
            Moves = CI(Moves, lim.MinMoves, lim.MaxMoves);
            ColorSkew = CF(ColorSkew, 0f, 1f);
            ColorGoalKinds = CI(ColorGoalKinds, 0, Math.Min(2, ColorCount));
            ColorGoalAmount = CI(ColorGoalAmount, 4, 40);

            if (!lim.AllowAnchors) AnchorGoal = 0;
            AnchorGoal = CI(AnchorGoal, 0, 6);
            AnchorExtra = CI(AnchorExtra, 0, 3);
            AnchorSpawnRate = CF(AnchorSpawnRate, 0.02f, 0.2f);
            if (lim.RequireAnchors && AnchorGoal == 0) AnchorGoal = 2;

            if (!lim.AllowIce) IceDensity = 0f;
            IceDensity = CF(IceDensity, 0f, 0.35f);
            IceHp = CI(IceHp, 1, 2);
            IceGoalFraction = CF(IceGoalFraction, 0.4f, 1f);
            if (lim.RequireIce && IceDensity < 0.08f) IceDensity = 0.12f;

            if (!lim.AllowBlocks) BlockDensity = 0f;
            BlockDensity = CF(BlockDensity, 0f, 0.2f);
            BlockHp = CI(BlockHp, 1, 3);
            BlockGoalFraction = CF(BlockGoalFraction, 0.4f, 1f);
            if (lim.RequireBlocks && BlockDensity < 0.05f) BlockDensity = 0.08f;

            if (!lim.AllowLocks) LockDensity = 0f;
            LockDensity = CF(LockDensity, 0f, 0.12f);
            LockHp = CI(LockHp, 1, 2);
            if (lim.RequireLocks && LockDensity < 0.04f) LockDensity = 0.06f;

            if (!lim.AllowBombs) BombCount = 0;
            BombCount = CI(BombCount, 0, 2);
            BombFuse = CI(BombFuse, 6, 16);
            if (lim.RequireBombs && BombCount < 1) BombCount = 1;

            // keep the number of goals within the HUD limit: drop color goals first
            while (GoalCount() > lim.MaxGoals && ColorGoalKinds > 0) ColorGoalKinds--;
            if (GoalCount() == 0) ColorGoalKinds = 1;
        }

        public bool HasIce { get { return IceDensity >= 0.02f; } }
        public bool HasBlocks { get { return BlockDensity >= 0.02f; } }
        public bool HasAnchors { get { return AnchorGoal > 0; } }
        public bool HasLocks { get { return LockDensity >= 0.02f; } }
        public bool HasBombs { get { return BombCount >= 1; } }

        public int GoalCount()
        {
            return ColorGoalKinds + (HasAnchors ? 1 : 0) + (HasIce ? 1 : 0) + (HasBlocks ? 1 : 0);
        }

        // ------------------------------------------------------------------ genetic operators

        public static GeneratorParams Random(Rng r, LevelLimits lim)
        {
            GeneratorParams p = new GeneratorParams();
            p.ColorCount = r.Range(lim.MinColors, lim.MaxColors);
            p.Moves = r.Range(lim.MinMoves, lim.MaxMoves);
            p.ColorSkew = (float)(r.Double() * 0.6);
            p.ColorGoalKinds = r.Range(1, 2);
            p.ColorGoalAmount = r.Range(8, 30);

            if (lim.AllowAnchors && (lim.RequireAnchors || r.Chance(0.4)))
            {
                p.AnchorGoal = r.Range(1, 4);
                p.AnchorExtra = r.Range(0, 2);
            }
            p.AnchorSpawnRate = (float)(0.03 + r.Double() * 0.12);

            if (lim.AllowIce && (lim.RequireIce || r.Chance(0.4)))
            {
                p.IceDensity = (float)(0.08 + r.Double() * 0.2);
                p.IceHp = r.Range(1, 2);
            }
            p.IceGoalFraction = (float)(0.5 + r.Double() * 0.5);

            if (lim.AllowBlocks && (lim.RequireBlocks || r.Chance(0.4)))
            {
                p.BlockDensity = (float)(0.04 + r.Double() * 0.10);
                p.BlockHp = r.Range(1, 3);
            }
            p.BlockGoalFraction = (float)(0.5 + r.Double() * 0.5);

            if (lim.AllowLocks && (lim.RequireLocks || r.Chance(lim.LockChance)))
            {
                p.LockDensity = (float)(0.04 + r.Double() * 0.06);
                p.LockHp = r.Range(1, 2);
            }
            if (lim.AllowBombs && (lim.RequireBombs || r.Chance(lim.BombChance)))
            {
                p.BombCount = r.Range(1, 2);
                p.BombFuse = r.Range(8, 14);
            }

            p.Clamp(lim);
            return p;
        }

        public void Mutate(Rng r, float strength, LevelLimits lim)
        {
            float s = Math.Max(0.05f, strength);
            BumpInt(r, ref ColorCount, 0.30, 1);
            BumpInt(r, ref Moves, 0.60, (int)Math.Ceiling(2 + 8 * s));
            BumpFloat(r, ref ColorSkew, 0.20, 0.35f * s);
            BumpInt(r, ref ColorGoalKinds, 0.20, 1);
            BumpInt(r, ref ColorGoalAmount, 0.70, (int)Math.Ceiling(2 + 8 * s));
            BumpInt(r, ref AnchorGoal, 0.25, 1);
            BumpInt(r, ref AnchorExtra, 0.15, 1);
            BumpFloat(r, ref AnchorSpawnRate, 0.25, 0.05f * s);
            BumpFloat(r, ref IceDensity, 0.30, 0.12f * s);
            BumpInt(r, ref IceHp, 0.15, 1);
            BumpFloat(r, ref IceGoalFraction, 0.15, 0.3f * s);
            BumpFloat(r, ref BlockDensity, 0.25, 0.07f * s);
            BumpInt(r, ref BlockHp, 0.15, 1);
            BumpFloat(r, ref BlockGoalFraction, 0.15, 0.3f * s);
            BumpFloat(r, ref LockDensity, 0.20, 0.05f * s);
            BumpInt(r, ref LockHp, 0.10, 1);
            BumpInt(r, ref BombCount, 0.15, 1);
            BumpInt(r, ref BombFuse, 0.30, 3);

            // allow mechanics to switch on from zero (small steps alone would stay below the threshold)
            if (lim.AllowAnchors && AnchorGoal <= 0 && r.Chance(0.08)) AnchorGoal = 2;
            if (lim.AllowIce && !HasIce && r.Chance(0.08)) IceDensity = 0.1f;
            if (lim.AllowBlocks && !HasBlocks && r.Chance(0.08)) BlockDensity = 0.08f;
            if (lim.AllowLocks && !HasLocks && r.Chance(0.05)) LockDensity = 0.06f;
            if (lim.AllowBombs && !HasBombs && r.Chance(0.05)) BombCount = 1;

            Clamp(lim);
        }

        public static GeneratorParams Crossover(GeneratorParams a, GeneratorParams b, Rng r)
        {
            GeneratorParams c = a.Clone();
            if (r.Chance(0.5)) c.ColorCount = b.ColorCount;
            if (r.Chance(0.5)) c.Moves = b.Moves;
            if (r.Chance(0.5)) c.ColorSkew = b.ColorSkew;
            if (r.Chance(0.5)) c.ColorGoalKinds = b.ColorGoalKinds;
            if (r.Chance(0.5)) c.ColorGoalAmount = b.ColorGoalAmount;
            if (r.Chance(0.5)) c.AnchorGoal = b.AnchorGoal;
            if (r.Chance(0.5)) c.AnchorExtra = b.AnchorExtra;
            if (r.Chance(0.5)) c.AnchorSpawnRate = b.AnchorSpawnRate;
            if (r.Chance(0.5)) c.IceDensity = b.IceDensity;
            if (r.Chance(0.5)) c.IceHp = b.IceHp;
            if (r.Chance(0.5)) c.IceGoalFraction = b.IceGoalFraction;
            if (r.Chance(0.5)) c.BlockDensity = b.BlockDensity;
            if (r.Chance(0.5)) c.BlockHp = b.BlockHp;
            if (r.Chance(0.5)) c.BlockGoalFraction = b.BlockGoalFraction;
            if (r.Chance(0.5)) c.LockDensity = b.LockDensity;
            if (r.Chance(0.5)) c.LockHp = b.LockHp;
            if (r.Chance(0.5)) c.BombCount = b.BombCount;
            if (r.Chance(0.5)) c.BombFuse = b.BombFuse;
            return c;
        }

        private static void BumpInt(Rng r, ref int v, double p, int magnitude)
        {
            if (!r.Chance(p)) return;
            int d = r.Range(1, Math.Max(1, magnitude));
            v += r.Chance(0.5) ? d : -d;
        }

        private static void BumpFloat(Rng r, ref float v, double p, float magnitude)
        {
            if (!r.Chance(p)) return;
            v += (float)((r.Double() * 2.0 - 1.0) * magnitude);
        }

        private static int CI(int v, int lo, int hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }

        private static float CF(float v, float lo, float hi)
        {
            return v < lo ? lo : (v > hi ? hi : v);
        }
    }
}
