using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace LevelGen.AI
{
    /// <summary>
    /// Tiny "key=value" text format used to save models and profiles. It needs no JSON library, so the same code
    /// works inside Unity, in the console trainer and on any platform.
    /// </summary>
    public static class TextIO
    {
        public static string Fmt(float v)
        {
            return v.ToString("R", CultureInfo.InvariantCulture);
        }

        public static string Floats(float[] a)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < a.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(Fmt(a[i]));
            }
            return sb.ToString();
        }

        public static float[] ParseFloats(string s)
        {
            if (string.IsNullOrEmpty(s)) return new float[0];
            string[] parts = s.Split(',');
            float[] r = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++) r[i] = float.Parse(parts[i].Trim(), CultureInfo.InvariantCulture);
            return r;
        }

        public static Dictionary<string, string> ParseKv(string text)
        {
            Dictionary<string, string> d = new Dictionary<string, string>();
            if (text == null) return d;
            string[] lines = text.Split('\n');
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line[0] == '#') continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                d[line.Substring(0, eq).Trim()] = line.Substring(eq + 1).Trim();
            }
            return d;
        }

        public static float F(Dictionary<string, string> d, string key, float def)
        {
            string s;
            if (d.TryGetValue(key, out s) && s.Length > 0)
            {
                float v;
                if (float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v)) return v;
            }
            return def;
        }

        public static int I(Dictionary<string, string> d, string key, int def)
        {
            string s;
            if (d.TryGetValue(key, out s) && s.Length > 0)
            {
                int v;
                if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v;
            }
            return def;
        }

        public static string S(Dictionary<string, string> d, string key, string def)
        {
            string s;
            return d.TryGetValue(key, out s) ? s : def;
        }
    }
}
