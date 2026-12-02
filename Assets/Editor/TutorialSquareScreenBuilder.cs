#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Màn "Học vòng vuông" (Figma node 3:52022).
/// Đặt ở Assets/Editor/TutorialSquareScreenBuilder.cs. Menu: ĐATN > Dựng màn > Học vòng vuông
/// </summary>
public static class TutorialSquareScreenBuilder
{
    [MenuItem("ĐATN/Dựng màn/Học vòng vuông")]
    public static void Menu()
    {
        ScreenBuildMenu.Finish(Build(), true);
    }

    public static GameObject Build()
    {
        return TutorialScreenBuilder.Build(new TutorialScreenBuilder.Config
        {
            CanvasName = "Canvas_TutorialSquare",
            Title = "Vòng nối kỳ diệu",
            Subtitle = "HUẤN LUYỆN · 2 / 2",
            IntroTitle = "Khép vuông. Bừng sáng!",
            IntroDesc = "Nối ít nhất 4 chấm thành một hình vuông khép kín cùng màu.",
            RuleIcon = "sparkles",
            RuleText = "Thu thập tất cả chấm màu xanh trên bàn, không chỉ các chấm trong vòng!",
            Hint = "Thả tay → thu thập toàn bộ chấm xanh",
            ButtonText = "Sẵn sàng khám phá!",
            Footer = "Mỗi đường nối hoàn tất dùng 1 lượt.",
            // Vòng vuông khép kín quanh 4 chấm xanh ở giữa bàn
            Links = new[]
            {
                new[] { 2, 2, 2, 3 }, new[] { 2, 3, 3, 3 },
                new[] { 3, 3, 3, 2 }, new[] { 3, 2, 2, 2 },
            },
            HandPos = new Vector2(104, 116),
            BackTarget = "Back",
            NextTarget = "PlanetMap",
        });
    }
}
#endif
