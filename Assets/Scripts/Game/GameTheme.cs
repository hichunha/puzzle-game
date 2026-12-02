using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>Colours and names taken from the Figma design (screen "Màn chơi tiêu chuẩn").</summary>
    public static class GameTheme
    {
        public static readonly Color Background = Hex(0xEDF6F6);
        public static readonly Color Dark = Hex(0x183D50);      // main text
        public static readonly Color Muted = Hex(0x607F8D);     // secondary text
        public static readonly Color Border = Hex(0xC2D6DE);
        public static readonly Color Accent = Hex(0x0B829F);
        public static readonly Color Danger = Hex(0xEE796C);
        public static readonly Color Dim = new Color(0.094f, 0.239f, 0.314f, 0.55f);

        // dot colours by LevelData colour index: blue, red, green, purple, yellow, orange
        private static readonly Color[] Dots =
        {
            Hex(0x159FCB), Hex(0xEE796C), Hex(0x62BAA0), Hex(0x9A8BD2), Hex(0xF4BF54), Hex(0xF08A4B)
        };

        private static readonly string[] Planets =
        {
            "TERRA", "AQUA", "FLORA", "IGNIS", "LUNA", "NOVA", "AETHER", "ZEPHYR"
        };

        public const int LevelsPerPlanet = 30;

        public static Color Hex(int rgb)
        {
            return new Color32((byte)((rgb >> 16) & 255), (byte)((rgb >> 8) & 255), (byte)(rgb & 255), 255);
        }

        public static Color Dot(int kind)
        {
            if (kind < 0) return Color.white;
            return Dots[kind % Dots.Length];
        }

        /// <summary>Planet shown above the level number (levels 1-30 = Terra, 31-60 = Aqua, ...).</summary>
        public static string PlanetName(int levelIndex)
        {
            int p = Mathf.Max(0, levelIndex) / LevelsPerPlanet;
            return Planets[p % Planets.Length];
        }
    }
}
