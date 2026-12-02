using System;
using System.Collections.Generic;
using LevelGen.Core;
using UnityEngine;

namespace LevelGen.Unity
{
    /// <summary>JSON helpers for LevelData, usable at runtime (load a level in the game) and in the editor tool.</summary>
    public static class LevelJson
    {
        public static string ToJson(LevelData level)
        {
            return JsonUtility.ToJson(level, true);
        }

        public static LevelData FromJson(string json)
        {
            return JsonUtility.FromJson<LevelData>(json);
        }

        public static LevelData Load(TextAsset asset)
        {
            LevelData level = FromJson(asset.text);
            string error = level.Validate();
            if (error != null) Debug.LogWarning(asset.name + ": invalid level (" + error + ")");
            return level;
        }

        /// <summary>Create the rules engine for a level. Use the same GameState in the real game to guarantee identical rules.</summary>
        public static GameState NewGame(LevelData level, int seed)
        {
            return new GameState(level, seed);
        }
    }
}
