#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using TextAlign = TMPro.TextAlignmentOptions;

/// <summary>
/// Màn "Trạm chỉ huy" (Figma node 3:51858).
/// Đặt ở Assets/Editor/HomeScreenBuilder.cs. Menu: ĐATN > Dựng màn > Trạm chỉ huy
/// </summary>
public static class HomeScreenBuilder
{
    [MenuItem("ĐATN/Dựng màn/Trạm chỉ huy")]
    public static void Menu()
    {
        ScreenBuildMenu.Finish(Build(), true);
    }

    public static GameObject Build()
    {
        var f = DatnUI.LoadFonts();
        var go = DatnUI.NewScreen("Canvas_Home", DatnUI.Bg, out var c);

        DatnUI.ResourceBar(c, f, "Linh", "4/5", "240");

        DatnUI.Label(c, "Eyebrow", 24, 60, 342, 17, "TRẠM CHỈ HUY · QUỸ ĐẠO", 12, DatnUI.Teal, f.InterExtraBold);
        DatnUI.Label(c, "Welcome", 24, 80, 342, 39, "Chào mừng trở lại, Linh!", 28, DatnUI.Ink, f.NunitoBlack);

        DatnUI.ImageOrPlaceholder(c, "Illustration", 24, 135, 342, 228,
            "Assets/UI/Home/illustration_home.png", DatnUI.Hex("#102e48"), 24f);

        DatnUI.Label(c, "MissionTitle", 24, 379, 220, 27, "Terra đang gọi", 19, DatnUI.Ink, f.InterBlack);
        DatnUI.Label(c, "MissionProgress", 266, 379, 100, 17, "17 / 30 màn", 12, DatnUI.Teal, f.InterMedium,
            TextAlign.Right);
        DatnUI.Label(c, "MissionDesc", 24, 416, 342, 18, "Nối các tín hiệu màu, khám phá vành đai xanh.", 13,
            DatnUI.Muted, f.InterMedium);
        // Tạm thời "Tiếp tục" mở màn hướng dẫn, vì chưa có màn chơi. Đổi đích khi có màn chơi.
        DatnUI.Link(DatnUI.PrimaryButton(c, "Btn_Continue", 24, 444, 342, 54, "Tiếp tục · Màn 18", f),
            "TutorialConnect");

        var explore = DatnUI.Label(c, "ExploreLink", 24, 508, 342, 17, "Khám phá bản đồ →", 12, DatnUI.Teal,
            f.InterExtraBold, TextAlign.Center);
        explore.raycastTarget = true;
        var exploreBtn = explore.gameObject.AddComponent<UnityEngine.UI.Button>();
        exploreBtn.targetGraphic = explore;
        DatnUI.Link(exploreBtn, "PlanetMap");

        var panel = DatnUI.Box(c, "DailyGift", 24, 541, 342, 67, DatnUI.White, 18f, DatnUI.Line, 1f);
        DatnUI.Icon(panel, "gift", 14, 19.5f, 28, 28);
        DatnUI.Label(panel, "Title", 54, 14, 244, 20, "Quà ngày 3 đã sẵn sàng", 14, DatnUI.Ink, f.InterExtraBold);
        DatnUI.Label(panel, "Subtitle", 54, 36, 244, 17, "Nhận 40 xu cho chuyến đi hôm nay.", 12,
            DatnUI.Muted, f.InterMedium);
        DatnUI.Icon(panel, "chevron-right", 310, 24.5f, 18, 18);

        DatnUI.NavBar(go.transform, f, 0);
        return go;
    }
}
#endif
