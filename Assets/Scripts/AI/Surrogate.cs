using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using LevelGen.Core;

namespace LevelGen.AI
{
    /// <summary>Turns a GeneratorParams vector into the numeric input of the surrogate network.</summary>
    public static class ParamFeatures
    {
        public const int Count = 16;

        public static float[] Of(GeneratorParams p, LevelLimits lim)
        {
            float cells = lim.BoardWidth * lim.BoardHeight;
            float ice = p.HasIce ? 1f : 0f;
            float blk = p.HasBlocks ? 1f : 0f;
            float anc = p.HasAnchors ? 1f : 0f;
            float need = (p.ColorGoalKinds * p.ColorGoalAmount) / (float)Math.Max(1, p.Moves);
            return new float[]
            {
                p.ColorCount / 6f,
                p.Moves / 40f,
                p.ColorSkew,
                p.ColorGoalKinds / 2f,
                p.ColorGoalAmount / 40f,
                p.AnchorGoal / 6f,
                anc * p.AnchorExtra / 3f,
                anc * p.AnchorSpawnRate / 0.2f,
                ice * p.IceDensity / 0.35f,
                ice * p.IceHp / 2f,
                ice * p.IceGoalFraction,
                blk * p.BlockDensity / 0.2f,
                blk * p.BlockHp / 3f,
                blk * p.BlockGoalFraction,
                need / 4f,
                cells / 100f
            };
        }
    }

    /// <summary>One training example: level parameters and what the bots measured on a level built from them.</summary>
    public sealed class TrainingRow
    {
        public float[] X;
        public float Difficulty;      // full playtest (random + greedy + Monte-Carlo)
        public float Quality;
        public float FastDifficulty;  // cheap playtest (random + greedy), used on-device to correct the prediction

        public float[] Y()
        {
            return new float[] { Difficulty, Quality, FastDifficulty };
        }
    }

    /// <summary>
    /// A small neural network (1 hidden layer) that predicts, from generator parameters alone, the difficulty that the
    /// expensive bot playtest would measure. It makes "infinite" level generation cheap: thousands of candidates can be
    /// scored in milliseconds, and only a few finalists are actually played by bots on the device.
    /// Outputs: [0] difficulty, [1] quality, [2] fast-playtest difficulty (all in 0..1).
    /// </summary>
    public sealed class SurrogateModel
    {
        public const int OutCount = 3;

        public int In, Hid, Out;
        public float[] W1, B1, W2, B2, Mean, Std;
        public float ValMae;     // mean absolute error of the difficulty output on held-out rows
        public int Samples;

        public SurrogateModel(int inN, int hidden, int outN, Rng rng)
        {
            In = inN; Hid = hidden; Out = outN;
            W1 = new float[Hid * In]; B1 = new float[Hid];
            W2 = new float[Out * Hid]; B2 = new float[Out];
            Mean = new float[In]; Std = new float[In];
            for (int i = 0; i < In; i++) Std[i] = 1f;
            float s1 = (float)Math.Sqrt(2.0 / (In + Hid)), s2 = (float)Math.Sqrt(2.0 / (Hid + Out));
            for (int i = 0; i < W1.Length; i++) W1[i] = (float)((rng.Double() * 2.0 - 1.0) * s1 * 1.7);
            for (int i = 0; i < W2.Length; i++) W2[i] = (float)((rng.Double() * 2.0 - 1.0) * s2 * 1.7);
        }

        private SurrogateModel() { }

        public float[] Predict(float[] x)
        {
            float[] z = new float[In];
            float[] h = new float[Hid];
            float[] o = new float[Out];
            Forward(x, z, h, o);
            return o;
        }

        private void Forward(float[] x, float[] z, float[] h, float[] o)
        {
            for (int i = 0; i < In; i++) z[i] = (x[i] - Mean[i]) / Std[i];
            for (int j = 0; j < Hid; j++)
            {
                float s = B1[j];
                int row = j * In;
                for (int i = 0; i < In; i++) s += W1[row + i] * z[i];
                h[j] = (float)Math.Tanh(s);
            }
            for (int k = 0; k < Out; k++)
            {
                float s = B2[k];
                int row = k * Hid;
                for (int j = 0; j < Hid; j++) s += W2[row + j] * h[j];
                o[k] = PlayerModel.Sigmoid(s);
            }
        }

        // ------------------------------------------------------------------ training (Adam, mini-batch)

        public static SurrogateModel Train(IList<TrainingRow> rows, int epochs, int hidden, float learningRate,
                                           int seed, Action<string> log)
        {
            Rng rng = new Rng(seed);
            int total = rows.Count;
            int[] order = new int[total];
            for (int i = 0; i < total; i++) order[i] = i;
            Shuffle(order, rng);

            int valCount = total >= 60 ? total / 8 : 0;
            int trainCount = total - valCount;

            SurrogateModel m = new SurrogateModel(ParamFeatures.Count, hidden, OutCount, rng);
            m.Samples = total;

            // input standardization from the training part only
            for (int i = 0; i < m.In; i++)
            {
                double mean = 0.0;
                for (int t = 0; t < trainCount; t++) mean += rows[order[t]].X[i];
                mean /= Math.Max(1, trainCount);
                double variance = 0.0;
                for (int t = 0; t < trainCount; t++)
                {
                    double dv = rows[order[t]].X[i] - mean;
                    variance += dv * dv;
                }
                variance /= Math.Max(1, trainCount);
                m.Mean[i] = (float)mean;
                m.Std[i] = variance < 1e-8 ? 1f : (float)Math.Sqrt(variance);
            }

            float[] mW1 = new float[m.W1.Length], vW1 = new float[m.W1.Length];
            float[] mB1 = new float[m.B1.Length], vB1 = new float[m.B1.Length];
            float[] mW2 = new float[m.W2.Length], vW2 = new float[m.W2.Length];
            float[] mB2 = new float[m.B2.Length], vB2 = new float[m.B2.Length];
            float[] gW1 = new float[m.W1.Length], gB1 = new float[m.B1.Length];
            float[] gW2 = new float[m.W2.Length], gB2 = new float[m.B2.Length];
            float[] z = new float[m.In], h = new float[m.Hid], o = new float[m.Out], dh = new float[m.Hid];

            const int batch = 32;
            int step = 0;
            SurrogateModel best = null;
            float bestVal = float.MaxValue;
            int[] trainIdx = new int[trainCount];
            Array.Copy(order, trainIdx, trainCount);

            for (int epoch = 0; epoch < epochs; epoch++)
            {
                Shuffle(trainIdx, rng);
                float epochLoss = 0f;
                for (int start = 0; start < trainCount; start += batch)
                {
                    int end = Math.Min(trainCount, start + batch);
                    Array.Clear(gW1, 0, gW1.Length); Array.Clear(gB1, 0, gB1.Length);
                    Array.Clear(gW2, 0, gW2.Length); Array.Clear(gB2, 0, gB2.Length);

                    for (int t = start; t < end; t++)
                    {
                        TrainingRow row = rows[trainIdx[t]];
                        m.Forward(row.X, z, h, o);
                        float[] y = row.Y();
                        Array.Clear(dh, 0, dh.Length);
                        for (int k = 0; k < m.Out; k++)
                        {
                            float e = o[k] - y[k];
                            epochLoss += e * e;
                            float d = e * o[k] * (1f - o[k]);
                            gB2[k] += d;
                            int r2 = k * m.Hid;
                            for (int j = 0; j < m.Hid; j++)
                            {
                                gW2[r2 + j] += d * h[j];
                                dh[j] += d * m.W2[r2 + j];
                            }
                        }
                        for (int j = 0; j < m.Hid; j++)
                        {
                            float dz = dh[j] * (1f - h[j] * h[j]);
                            gB1[j] += dz;
                            int r1 = j * m.In;
                            for (int i = 0; i < m.In; i++) gW1[r1 + i] += dz * z[i];
                        }
                    }

                    float inv = 1f / (end - start);
                    step++;
                    Adam(m.W1, gW1, mW1, vW1, inv, step, learningRate, 1e-4f);
                    Adam(m.B1, gB1, mB1, vB1, inv, step, learningRate, 0f);
                    Adam(m.W2, gW2, mW2, vW2, inv, step, learningRate, 1e-4f);
                    Adam(m.B2, gB2, mB2, vB2, inv, step, learningRate, 0f);
                }

                bool report = (epoch + 1) % Math.Max(1, epochs / 10) == 0 || epoch == epochs - 1;
                if (valCount > 0 && ((epoch + 1) % 5 == 0 || epoch == epochs - 1))
                {
                    float val = m.Mae(rows, order, trainCount, total);
                    if (val < bestVal)
                    {
                        bestVal = val;
                        best = m.Copy();
                    }
                    if (report && log != null)
                        log("  epoch " + (epoch + 1) + "/" + epochs + " train loss " + (epochLoss / trainCount).ToString("0.0000") +
                            " val MAE(difficulty) " + val.ToString("0.0000"));
                }
                else if (report && log != null)
                {
                    log("  epoch " + (epoch + 1) + "/" + epochs + " train loss " + (epochLoss / trainCount).ToString("0.0000"));
                }
            }

            SurrogateModel result = best != null ? best : m;
            result.ValMae = valCount > 0 ? bestVal : m.Mae(rows, order, 0, total);
            result.Samples = total;
            return result;
        }

        private float Mae(IList<TrainingRow> rows, int[] order, int from, int to)
        {
            if (to <= from) return 0f;
            double sum = 0.0;
            for (int t = from; t < to; t++)
            {
                TrainingRow row = rows[order[t]];
                float[] p = Predict(row.X);
                sum += Math.Abs(p[0] - row.Difficulty);
            }
            return (float)(sum / (to - from));
        }

        private static void Adam(float[] p, float[] g, float[] m, float[] v, float inv, int t, float lr, float l2)
        {
            const float b1 = 0.9f, b2 = 0.999f, eps = 1e-8f;
            float c1 = 1f - (float)Math.Pow(b1, t);
            float c2 = 1f - (float)Math.Pow(b2, t);
            for (int i = 0; i < p.Length; i++)
            {
                float grad = g[i] * inv + l2 * p[i];
                m[i] = b1 * m[i] + (1f - b1) * grad;
                v[i] = b2 * v[i] + (1f - b2) * grad * grad;
                p[i] -= lr * (m[i] / c1) / ((float)Math.Sqrt(v[i] / c2) + eps);
            }
        }

        private static void Shuffle(int[] a, Rng rng)
        {
            for (int i = a.Length - 1; i > 0; i--)
            {
                int j = rng.Int(i + 1);
                int tmp = a[i];
                a[i] = a[j];
                a[j] = tmp;
            }
        }

        private SurrogateModel Copy()
        {
            SurrogateModel c = new SurrogateModel();
            c.In = In; c.Hid = Hid; c.Out = Out;
            c.W1 = (float[])W1.Clone(); c.B1 = (float[])B1.Clone();
            c.W2 = (float[])W2.Clone(); c.B2 = (float[])B2.Clone();
            c.Mean = (float[])Mean.Clone(); c.Std = (float[])Std.Clone();
            c.ValMae = ValMae; c.Samples = Samples;
            return c;
        }

        // ------------------------------------------------------------------ persistence

        public string ToText()
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# LevelAI surrogate model");
            sb.AppendLine("in=" + In);
            sb.AppendLine("hid=" + Hid);
            sb.AppendLine("out=" + Out);
            sb.AppendLine("samples=" + Samples);
            sb.AppendLine("valMae=" + TextIO.Fmt(ValMae));
            sb.AppendLine("mean=" + TextIO.Floats(Mean));
            sb.AppendLine("std=" + TextIO.Floats(Std));
            sb.AppendLine("w1=" + TextIO.Floats(W1));
            sb.AppendLine("b1=" + TextIO.Floats(B1));
            sb.AppendLine("w2=" + TextIO.Floats(W2));
            sb.AppendLine("b2=" + TextIO.Floats(B2));
            return sb.ToString();
        }

        /// <summary>Returns null if the text is empty or does not match the current feature layout.</summary>
        public static SurrogateModel FromText(string text)
        {
            Dictionary<string, string> d = TextIO.ParseKv(text);
            if (!d.ContainsKey("w1")) return null;
            SurrogateModel m = new SurrogateModel();
            m.In = TextIO.I(d, "in", 0);
            m.Hid = TextIO.I(d, "hid", 0);
            m.Out = TextIO.I(d, "out", 0);
            if (m.In != ParamFeatures.Count || m.Out != OutCount || m.Hid <= 0) return null;
            m.Samples = TextIO.I(d, "samples", 0);
            m.ValMae = TextIO.F(d, "valMae", 0f);
            m.Mean = TextIO.ParseFloats(TextIO.S(d, "mean", ""));
            m.Std = TextIO.ParseFloats(TextIO.S(d, "std", ""));
            m.W1 = TextIO.ParseFloats(TextIO.S(d, "w1", ""));
            m.B1 = TextIO.ParseFloats(TextIO.S(d, "b1", ""));
            m.W2 = TextIO.ParseFloats(TextIO.S(d, "w2", ""));
            m.B2 = TextIO.ParseFloats(TextIO.S(d, "b2", ""));
            if (m.Mean.Length != m.In || m.Std.Length != m.In || m.W1.Length != m.Hid * m.In ||
                m.B1.Length != m.Hid || m.W2.Length != m.Out * m.Hid || m.B2.Length != m.Out) return null;
            return m;
        }
    }

    /// <summary>Generates training data with the bots and trains the surrogate. Used by the Unity window and the console tool.</summary>
    public static class SurrogateTrainer
    {
        public static List<TrainingRow> Collect(int rows, CurveSpec curve, OptimizerConfig cfg, int seed,
                                                Func<bool> cancel, Action<int, int> progress)
        {
            Rng rng = new Rng(seed);
            BotSpec[] full = Specs.Full(cfg);
            BotSpec[] fast = Specs.Fast(cfg);
            List<TrainingRow> list = new List<TrainingRow>(rows);
            int span = Math.Max(60, curve.TotalLevels);

            for (int n = 0; n < rows; n++)
            {
                if (cancel != null && cancel()) break;
                if (progress != null) progress(n, rows);

                int index = rng.Int(span);
                LevelLimits lim = curve.LimitsAt(index);
                GeneratorParams p = GeneratorParams.Random(rng, lim);
                int levelSeed = rng.Int(1000000000);
                LevelData level = LevelGenerator.Generate(p, levelSeed, index, lim);
                if (level.Validate() != null) continue;

                LevelMetrics mFull = DifficultyEstimator.Evaluate(level, full, levelSeed, null, cfg.MaxThreads);
                LevelMetrics mFast = DifficultyEstimator.Evaluate(level, fast, levelSeed + 1, null, cfg.MaxThreads);

                TrainingRow row = new TrainingRow();
                row.X = ParamFeatures.Of(p, lim);
                row.Difficulty = mFull.Difficulty;
                row.Quality = mFull.Quality;
                row.FastDifficulty = mFast.Difficulty;
                list.Add(row);
            }
            if (progress != null) progress(rows, rows);
            return list;
        }

        // ---- dataset csv: 16 features, then difficulty, quality, fastDifficulty

        public static string ToCsv(IList<TrainingRow> rows)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < ParamFeatures.Count; i++) sb.Append('f').Append(i).Append(',');
            sb.AppendLine("difficulty,quality,fastDifficulty");
            for (int r = 0; r < rows.Count; r++)
            {
                TrainingRow row = rows[r];
                for (int i = 0; i < row.X.Length; i++) sb.Append(TextIO.Fmt(row.X[i])).Append(',');
                sb.Append(TextIO.Fmt(row.Difficulty)).Append(',');
                sb.Append(TextIO.Fmt(row.Quality)).Append(',');
                sb.AppendLine(TextIO.Fmt(row.FastDifficulty));
            }
            return sb.ToString();
        }

        public static List<TrainingRow> ParseCsv(string text)
        {
            List<TrainingRow> list = new List<TrainingRow>();
            string[] lines = text.Split('\n');
            for (int l = 1; l < lines.Length; l++)
            {
                string line = lines[l].Trim();
                if (line.Length == 0) continue;
                float[] v = TextIO.ParseFloats(line);
                if (v.Length != ParamFeatures.Count + 3) continue;
                TrainingRow row = new TrainingRow();
                row.X = new float[ParamFeatures.Count];
                Array.Copy(v, row.X, ParamFeatures.Count);
                row.Difficulty = v[ParamFeatures.Count];
                row.Quality = v[ParamFeatures.Count + 1];
                row.FastDifficulty = v[ParamFeatures.Count + 2];
                list.Add(row);
            }
            return list;
        }
    }
}
