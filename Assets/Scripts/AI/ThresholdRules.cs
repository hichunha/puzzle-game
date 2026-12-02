using System;

namespace LevelGen.AI
{
    /// <summary>
    /// Acceptance thresholds for a generated level. Tune these after your first real playtests; the defaults are starting points only.
    /// </summary>
    [Serializable]
    public class ThresholdRules
    {
        /// <summary>The strongest bot must win at least this often, otherwise the level is probably unwinnable or far too hard.</summary>
        public float MinStrongWin = 0.04f;

        /// <summary>The weakest (random) bot must not win more than this, otherwise the level is trivial.</summary>
        public float MaxWeakWin = 0.90f;

        /// <summary>Strongest win rate minus weakest win rate. Too small means skill does not matter (no depth).</summary>
        public float MinSkillGap = 0.08f;

        /// <summary>Maximum std-dev of final progress of the strongest bot (too high = decided by luck).</summary>
        public float MaxLuck = 0.35f;

        public float MinQuality = 0.35f;

        /// <summary>Allowed distance between measured difficulty and the target of the curve.</summary>
        public float DifficultyTolerance = 0.08f;

        /// <summary>Structural checks only (everything except hitting the target). Returns null when OK.</summary>
        public string CheckStructure(LevelMetrics m)
        {
            if (m.WinStrong < MinStrongWin) return "strong bot almost never wins (unwinnable or too hard)";
            if (m.WinWeak > MaxWeakWin) return "random bot wins too often (too easy)";
            if (m.SkillGap < MinSkillGap) return "skill gap too small (no tactical depth)";
            if (m.LuckStrong > MaxLuck) return "outcome depends too much on luck";
            if (m.Quality < MinQuality) return "quality score too low";
            return null;
        }

        /// <summary>Structural checks plus distance to the target difficulty. Returns null when the level is accepted.</summary>
        public string Check(LevelMetrics m, float target)
        {
            string structural = CheckStructure(m);
            if (structural != null) return structural;
            if (Math.Abs(m.Difficulty - target) > DifficultyTolerance)
                return "difficulty " + m.Difficulty.ToString("0.00") + " is off target " + target.ToString("0.00");
            return null;
        }
    }
}
