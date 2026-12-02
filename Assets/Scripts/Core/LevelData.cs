using System;

namespace LevelGen.Core
{
    /// <summary>Values stored in a board cell.</summary>
    public static class Piece
    {
        public const int Empty = -1;   // temporary, only while the board is settling
        public const int Anchor = -2;  // falls, collected when it reaches the bottom row
        public const int Block = -3;   // falls, cannot be connected, broken by adjacent clears
        public const int Lock = -4;    // fixed in place (does not fall), cannot be connected, Hp hits by adjacent clears break it

        /// <summary>
        /// A colored dot whose Hp is BombBase + fuse is a time bomb: it is an ordinary dot you connect, but when the fuse
        /// (moves) reaches 0 it explodes and the level is lost. Clearing the dot defuses it. Hp 1..3 stays ice.
        /// </summary>
        public const int BombBase = 100;
        // 0..5 = colored dot (Hp > 0 means the dot is frozen in ice)
        public const int MaxColors = 6;
    }

    public enum GoalType
    {
        CollectColor = 0,   // clear Count dots of Color
        CollectAnchors = 1, // bring Count anchors to the bottom
        BreakIce = 2,       // break Count ice layers
        BreakBlocks = 3     // destroy Count blocks
    }

    [Serializable]
    public class GoalData
    {
        public GoalType Type;
        public int Color;
        public int Count;

        public GoalData() { }

        public GoalData(GoalType type, int color, int count)
        {
            Type = type;
            Color = color;
            Count = count;
        }
    }

    /// <summary>
    /// Everything that defines one level. Plain serializable class (public fields, arrays only),
    /// so it works with both UnityEngine.JsonUtility and System.Text.Json (IncludeFields).
    /// </summary>
    [Serializable]
    public class LevelData
    {
        public int SchemaVersion = 1;
        public string Id = "";
        public int Index;
        public int Seed;

        public int Width = 6;
        public int Height = 6;
        public int ColorCount = 4;
        public float[] ColorWeights = new float[0];
        public int Moves = 20;
        public GoalData[] Goals = new GoalData[0];

        // Initial layout, row 0 = top row, index = row * Width + column.
        public int[] Kinds = new int[0];
        public int[] Hp = new int[0];

        // Anchors that are not on the board at the start but will drop in later.
        public int AnchorSupply;
        public float AnchorSpawnRate = 0.06f;

        // ---- metadata written by the AI pipeline ----
        public string Role = "Normal";
        public bool Locked;
        public string Notes = "";
        public float TargetDifficulty;
        public float Difficulty;
        public float Quality;
        public float WinRandom;
        public float WinGreedy;
        public float WinStrong;
        public float Luck;
        public float Slack;

        // ---- extra metadata for the learning loop ----
        public string Source = "";      // pipeline / stream / dataset / hand
        public bool FullMetrics;        // true when all three bots (incl. the strong one) were measured
        public int HumanPlays;          // real-player attempts seen by LevelLearner
        public int HumanWins;
        public bool HasHumanBeta;
        public float HumanBeta;         // learned hardness for real players (logit scale, higher = harder)

        /// <summary>Returns null if the level is structurally valid, otherwise a short reason.</summary>
        public string Validate()
        {
            int n = Width * Height;
            if (Width < 3 || Height < 3) return "board too small";
            if (Kinds == null || Hp == null || Kinds.Length != n || Hp.Length != n) return "layout size mismatch";
            if (ColorCount < 2 || ColorCount > Piece.MaxColors) return "bad color count";
            if (ColorWeights == null || ColorWeights.Length != ColorCount) return "color weights mismatch";
            if (Moves < 1) return "no moves";
            if (Goals == null || Goals.Length == 0) return "no goals";

            int anchors = 0, blocks = 0, iceLayers = 0;
            for (int i = 0; i < n; i++)
            {
                int k = Kinds[i];
                if (k < Piece.Lock || k == Piece.Empty) return "bad cell kind";
                if (k == Piece.Lock && Hp[i] < 1) return "lock needs hp >= 1";
                if (k >= 0 && Hp[i] > 3 && Hp[i] <= Piece.BombBase) return "bad dot hp";
                if (k >= ColorCount) return "color out of range";
                if (k == Piece.Anchor) anchors++;
                else if (k == Piece.Block) blocks++;
                else if (k == Piece.Lock) { }
                else if (Hp[i] >= Piece.BombBase) { }
                else iceLayers += Hp[i];
            }

            for (int g = 0; g < Goals.Length; g++)
            {
                GoalData goal = Goals[g];
                if (goal.Count < 1) return "goal count < 1";
                switch (goal.Type)
                {
                    case GoalType.CollectColor:
                        if (goal.Color < 0 || goal.Color >= ColorCount) return "goal color out of range";
                        break;
                    case GoalType.CollectAnchors:
                        if (anchors + AnchorSupply < goal.Count) return "not enough anchors for goal";
                        break;
                    case GoalType.BreakIce:
                        if (iceLayers < goal.Count) return "not enough ice for goal";
                        break;
                    case GoalType.BreakBlocks:
                        if (blocks < goal.Count) return "not enough blocks for goal";
                        break;
                }
            }
            return null;
        }
    }
}
