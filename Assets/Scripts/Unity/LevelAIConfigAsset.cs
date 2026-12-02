using LevelGen.AI;
using UnityEngine;

namespace LevelGen.Unity
{
    /// <summary>
    /// Designer-facing settings asset: difficulty curve, thresholds and optimizer budget.
    /// Create it via Assets > Create > Level AI > Config, then open Tools > Level AI.
    /// </summary>
    [CreateAssetMenu(fileName = "LevelAIConfig", menuName = "Level AI/Config")]
    public class LevelAIConfigAsset : ScriptableObject
    {
        public LevelAIConfig Config = new LevelAIConfig();
    }
}
