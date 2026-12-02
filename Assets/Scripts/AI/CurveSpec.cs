using System;

namespace LevelGen.AI
{
    public enum LevelRole
    {
        Normal,
        Intro,  // introduces a new mechanic: easier, must use it
        Boss,   // periodic hard level
        Relax   // easy level right after a boss
    }

    /// <summary>What the generator is allowed (or forced) to use for one level position.</summary>
    [Serializable]
    public class LevelLimits
    {
        public int BoardWidth = 6;
        public int BoardHeight = 6;
        public int MinColors = 3;
        public int MaxColors = 5;
        public int MinMoves = 10;
        public int MaxMoves = 40;
        public int MaxGoals = 3;

        public bool AllowAnchors = true;
        public bool AllowIce = true;
        public bool AllowBlocks = true;
        public bool AllowLocks = true;
        public bool AllowBombs = true;

        public bool RequireAnchors;
        public bool RequireIce;
        public bool RequireBlocks;
        public bool RequireLocks;
        public bool RequireBombs;

        /// <summary>Chance (0..1) that a level where locks / bombs are allowed actually contains them.</summary>
        public float LockChance = 0.3f;
        public float BombChance = 0.25f;
    }

    /// <summary>
    /// Target difficulty curve and mechanic unlock schedule. Indices are 0-based (index 0 = level 1).
    /// Difficulty is on the same scale as LevelMetrics.Difficulty: 0 = trivial, 1 = nobody wins.
    /// </summary>
    [Serializable]
    public class CurveSpec
    {
        public int TotalLevels = 50;
        public float StartDifficulty = 0.12f;
        public float EndDifficulty = 0.60f;

        public int BossEvery = 10;      // every Nth level is a boss, 0 = none
        public float BossBonus = 0.18f;
        public float RelaxDrop = 0.14f;
        public float IntroDrop = 0.08f;
        public float Wobble = 0.03f;    // small deterministic ripple so the curve is not a straight line

        public int AnchorFrom = 5;      // level index where anchors are introduced
        public int IceFrom = 10;
        public int BlockFrom = 20;
        public int LockFrom = 30;       // locked cells (fixed, break by adjacent clears)
        public int BombFrom = 40;       // time bombs
        public float LockChance = 0.3f;   // 1 = every level after Lock From has locks
        public float BombChance = 0.25f;  // 1 = every level after Bomb From has bombs

        public int BoardWidth = 6;
        public int BoardHeight = 6;

        public LevelRole RoleAt(int index)
        {
            if (BossEvery > 0 && (index + 1) % BossEvery == 0) return LevelRole.Boss;
            if (index == AnchorFrom || index == IceFrom || index == BlockFrom || index == LockFrom || index == BombFrom) return LevelRole.Intro;
            if (BossEvery > 0 && index > 0 && index % BossEvery == 0) return LevelRole.Relax;
            return LevelRole.Normal;
        }

        public float TargetAt(int index)
        {
            float t = TotalLevels > 1 ? Math.Min(1f, Math.Max(0f, index / (float)(TotalLevels - 1))) : 0f;
            float v = StartDifficulty + (EndDifficulty - StartDifficulty) * t;
            v += (float)Math.Sin(index * 1.7) * Wobble;

            switch (RoleAt(index))
            {
                case LevelRole.Boss: v += BossBonus; break;
                case LevelRole.Relax: v -= RelaxDrop; break;
                case LevelRole.Intro: v -= IntroDrop; break;
            }
            return Math.Min(0.92f, Math.Max(0.03f, v));
        }

        public LevelLimits LimitsAt(int index)
        {
            LevelLimits l = new LevelLimits();
            l.BoardWidth = BoardWidth;
            l.BoardHeight = BoardHeight;
            l.MinColors = 3;
            l.MaxColors = index < 4 ? 3 : (index < 25 ? 4 : 5);
            l.MinMoves = 10;
            l.MaxMoves = index < 10 ? 28 : 40;

            l.AllowAnchors = index >= AnchorFrom;
            l.AllowIce = index >= IceFrom;
            l.AllowBlocks = index >= BlockFrom;
            l.RequireAnchors = index == AnchorFrom;
            l.RequireIce = index == IceFrom;
            l.RequireBlocks = index == BlockFrom;
            l.AllowLocks = index >= LockFrom;
            l.AllowBombs = index >= BombFrom;
            l.LockChance = LockChance;
            l.BombChance = BombChance;
            l.RequireLocks = index == LockFrom || (index >= LockFrom && LockChance >= 0.99f);
            l.RequireBombs = index == BombFrom || (index >= BombFrom && BombChance >= 0.99f);
            return l;
        }
    }
}
