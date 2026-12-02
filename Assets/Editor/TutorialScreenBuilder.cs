#if UNITY_EDITOR
using UnityEngine;
using TextAlign = TMPro.TextAlignmentOptions;

/// <summary>
/// Khung dựng CHUNG cho hai màn hướng dẫn (Học cách nối chấm, Học vòng vuông).
/// Hai màn này cùng bố cục, chỉ khác chữ, đường nối và vị trí bàn tay.
/// Đặt ở Assets/Editor/TutorialScreenBuilder.cs
/// </summary>
public static class TutorialScreenBuilder
{
    public class Config
    {
        public string CanvasName;
        public string Title, Subtitle;
        public string IntroTitle, IntroDesc;
        public string RuleIcon, RuleText;
        public string Hint, ButtonText, Footer;
        /// <summary>Đích khi bấm nút quay lại / nút chính: tên màn, "Back" hoặc "".</summary>
        public string BackTarget, NextTarget;
        /// <summary>Mỗi đoạn nối: {hàng1, cột1, hàng2, cột2} (đếm từ 1).</summary>
        public int[][] Links;
        /// <summary>Vị trí bàn tay trong bàn chơi (góc trên-trái của icon 36x36).</summary>
        public Vector2 HandPos;
    }

    // 4x4 chấm, đọc từ trái sang phải, từ trên xuống dưới
    private static readonly string[] BoardColors =
    {
        "#159fcb", "#f5c04f", "#9b86d6", "#f2736b",
        "#62baa0", "#159fcb", "#159fcb", "#9b86d6",
        "#f2736b", "#159fcb", "#159fcb", "#f5c04f",
        "#9b86d6", "#f2736b", "#62baa0", "#159fcb",
    };

    public static GameObject Build(Config cfg)
    {
        var f = DatnUI.LoadFonts();
        var go = DatnUI.NewScreen(cfg.CanvasName, DatnUI.Bg, out var c);

        // Tiêu đề trang
        DatnUI.Link(DatnUI.BackButton(c, 24, 13.5f), cfg.BackTarget);
        DatnUI.Label(c, "Title", 84, 8, 282, 36, cfg.Title, 26, DatnUI.Ink, f.NunitoBlack);
        DatnUI.Label(c, "Subtitle", 84, 46, 282, 17, cfg.Subtitle, 12, DatnUI.Muted, f.InterMedium);

        // Giới thiệu bài học
        DatnUI.Label(c, "IntroTitle", 24, 95, 342, 38, cfg.IntroTitle, 27, DatnUI.Ink, f.NunitoBlack,
            TextAlign.Center);
        DatnUI.Label(c, "IntroDesc", 24, 143, 342, 40, cfg.IntroDesc, 14, DatnUI.Muted, f.InterMedium,
            TextAlign.Center, true);

        // Bàn chơi mẫu 288x288
        var board = DatnUI.Box(c, "DotBoard", 51, 207, 288, 288, DatnUI.White, 24f, DatnUI.Line, 1f);
        // đường nối vẽ trước để chấm nằm đè lên
        foreach (var l in cfg.Links)
        {
            Vector2 a = CellCenter(l[0], l[1]);
            Vector2 b = CellCenter(l[2], l[3]);
            DatnUI.Segment(board, "Link", a, b, 9f, DatnUI.Primary);
            DatnUI.Box(board, "LinkJoint", b.x - 4.5f, b.y - 4.5f, 9, 9, DatnUI.Primary, 4.5f);
        }
        for (int r = 0; r < 4; r++)
            for (int col = 0; col < 4; col++)
                DatnUI.Box(board, $"Dot_{r + 1}_{col + 1}", col * 72 + 23, r * 72 + 23, 26, 26,
                    DatnUI.Hex(BoardColors[r * 4 + col]), 13f);
        DatnUI.Icon(board, "hand", cfg.HandPos.x, cfg.HandPos.y, 36, 36);

        // Hộp luật
        var panel = DatnUI.Box(c, "RulePanel", 24, 511, 342, 72, DatnUI.White, 18f, DatnUI.Line, 1f);
        DatnUI.Icon(panel, cfg.RuleIcon, 16, 25, 22, 22);
        DatnUI.Label(panel, "RuleText", 50, 16, 276, 40, cfg.RuleText, 14, DatnUI.Ink, f.InterMedium,
            TextAlign.Left, true);

        DatnUI.Label(c, "Hint", 24, 599, 342, 17, cfg.Hint, 12, DatnUI.Teal, f.InterExtraBold, TextAlign.Center);
        DatnUI.Link(DatnUI.PrimaryButton(c, "Btn_Next", 24, 632, 342, 54, cfg.ButtonText, f), cfg.NextTarget);
        DatnUI.Label(c, "Footer", 24, 702, 342, 17, cfg.Footer, 12, DatnUI.Muted, f.InterMedium, TextAlign.Center);
        return go;
    }

    /// <summary>Tâm ô (hàng, cột đếm từ 1) trong bàn 4x4, mỗi ô 72px.</summary>
    private static Vector2 CellCenter(int row, int col)
    {
        return new Vector2((col - 1) * 72 + 36, (row - 1) * 72 + 36);
    }
}
#endif
