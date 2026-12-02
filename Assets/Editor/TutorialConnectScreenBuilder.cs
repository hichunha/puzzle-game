#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Màn "Học cách nối chấm" (Figma node 3:51957).
/// Đặt ở Assets/Editor/TutorialConnectScreenBuilder.cs. Menu: ĐATN > Dựng màn > Học cách nối chấm
/// </summary>
public static class TutorialConnectScreenBuilder
{
    [MenuItem("ĐATN/Dựng màn/Học cách nối chấm")]
    public static void Menu()
    {
        ScreenBuildMenu.Finish(Build(), true);
    }

    public static GameObject Build()
    {
        return TutorialScreenBuilder.Build(new TutorialScreenBuilder.Config
        {
            CanvasName = "Canvas_TutorialConnect",
            Title = "Tín hiệu đầu tiên",
            Subtitle = "HUẤN LUYỆN · 1 / 2",
            IntroTitle = "Nối màu. Bắt sóng.",
            IntroDesc = "Chạm và kéo qua các chấm cùng màu nằm cạnh nhau để thu thập.",
            RuleIcon = "move",
            RuleText = "Nối ngang hoặc dọc. Không nối chéo, thuyền trưởng nhé!",
            Hint = "Kéo theo đường xanh · 3 chấm = 3 tín hiệu",
            ButtonText = "Đã hiểu · Tiếp theo",
            Footer = "Bạn có thể xem lại hướng dẫn trong Cài đặt.",
            // Đường nối: (hàng2,cột2) -> (hàng2,cột3) -> (hàng3,cột3)
            Links = new[] { new[] { 2, 2, 2, 3 }, new[] { 2, 3, 3, 3 } },
            HandPos = new Vector2(176, 188),
            BackTarget = "Back",
            NextTarget = "TutorialSquare",
        });
    }
}
#endif
