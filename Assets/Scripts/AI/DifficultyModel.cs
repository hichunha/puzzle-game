using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>One training row: bot statistics of a level plus the win rate real players had on it.</summary>
    [Serializable]
    public class PlayerSample
    {
        public float WinWeak;
        public float WinMid;
        public float WinStrong;
        public float Luck;
        public float Slack;
        public float PlayerWinRate;
    }

    /// <summary>
    /// Calibration model (the "training" step that needs real data): logistic regression that predicts the
    /// win rate of real players from bot statistics. Until you have analytics, the hand-written formula is used.
    /// Once you have a few hundred levels with real win rates, call Fit() and pass the model to the pipeline.
    /// </summary>
    public sealed class DifficultyModel
    {
        public const int FeatureCount = 5;

        // W[0] = bias, W[1..5] = weights of the features
        public float[] W = new float[FeatureCount + 1];

        public static float[] Features(LevelMetrics m)
        {
            int n = m.WinRates.Length;
            float mid = n >= 3 ? m.WinRates[n / 2] : m.WinRates[0];
            return new float[] { m.WinRates[0], mid, m.WinStrong, m.LuckStrong, m.SlackStrong };
        }

        /// <summary>Features rebuilt from the metadata stored in a saved level (WinRandom, WinGreedy, WinStrong, Luck, Slack).</summary>
        public static float[] Features(LevelData level)
        {
            return new float[] { level.WinRandom, level.WinGreedy, level.WinStrong, level.Luck, level.Slack };
        }

        public float Predict(float[] f)
        {
            double z = W[0];
            for (int i = 0; i < FeatureCount; i++) z += W[i + 1] * f[i];
            return (float)(1.0 / (1.0 + Math.Exp(-z)));
        }

        public static DifficultyModel Fit(IList<PlayerSample> samples, int epochs = 3000, float learningRate = 0.5f, float l2 = 0.001f)
        {
            DifficultyModel model = new DifficultyModel();
            int n = samples.Count;
            if (n == 0) return model;

            for (int epoch = 0; epoch < epochs; epoch++)
            {
                double[] grad = new double[FeatureCount + 1];
                for (int s = 0; s < n; s++)
                {
                    PlayerSample p = samples[s];
                    float[] f = { p.WinWeak, p.WinMid, p.WinStrong, p.Luck, p.Slack };
                    double err = model.Predict(f) - p.PlayerWinRate; // gradient of cross-entropy with soft labels
                    grad[0] += err;
                    for (int i = 0; i < FeatureCount; i++) grad[i + 1] += err * f[i];
                }
                for (int i = 0; i <= FeatureCount; i++)
                {
                    double g = grad[i] / n + (i > 0 ? l2 * model.W[i] : 0.0);
                    model.W[i] -= (float)(learningRate * g);
                }
            }
            return model;
        }

        /// <summary>Mean absolute error of the prediction on a sample set (use a held-out set to judge the model).</summary>
        public float MeanAbsError(IList<PlayerSample> samples)
        {
            if (samples.Count == 0) return 0f;
            double sum = 0.0;
            for (int s = 0; s < samples.Count; s++)
            {
                PlayerSample p = samples[s];
                float[] f = { p.WinWeak, p.WinMid, p.WinStrong, p.Luck, p.Slack };
                sum += Math.Abs(Predict(f) - p.PlayerWinRate);
            }
            return (float)(sum / samples.Count);
        }

        // ---------------------------------------------------------------- csv io

        public void SaveToFile(string path)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < W.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(W[i].ToString("R", CultureInfo.InvariantCulture));
            }
            File.WriteAllText(path, sb.ToString());
        }

        public static DifficultyModel LoadFromFile(string path)
        {
            string[] parts = File.ReadAllText(path).Trim().Split(',');
            DifficultyModel model = new DifficultyModel();
            for (int i = 0; i < model.W.Length && i < parts.Length; i++)
                model.W[i] = float.Parse(parts[i], CultureInfo.InvariantCulture);
            return model;
        }

        /// <summary>CSV with header: WinWeak,WinMid,WinStrong,Luck,Slack,PlayerWinRate</summary>
        public static List<PlayerSample> LoadSamples(string csvPath)
        {
            List<PlayerSample> list = new List<PlayerSample>();
            string[] lines = File.ReadAllLines(csvPath);
            for (int i = 1; i < lines.Length; i++)
            {
                if (string.IsNullOrWhiteSpace(lines[i])) continue;
                string[] c = lines[i].Split(',');
                if (c.Length < 6) continue;
                PlayerSample p = new PlayerSample();
                p.WinWeak = float.Parse(c[0], CultureInfo.InvariantCulture);
                p.WinMid = float.Parse(c[1], CultureInfo.InvariantCulture);
                p.WinStrong = float.Parse(c[2], CultureInfo.InvariantCulture);
                p.Luck = float.Parse(c[3], CultureInfo.InvariantCulture);
                p.Slack = float.Parse(c[4], CultureInfo.InvariantCulture);
                p.PlayerWinRate = float.Parse(c[5], CultureInfo.InvariantCulture);
                list.Add(p);
            }
            return list;
        }
    }
}
