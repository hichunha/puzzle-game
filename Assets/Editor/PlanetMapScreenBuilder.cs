#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using TextAlign = TMPro.TextAlignmentOptions;

/// <summary>
/// Màn "Bản đồ hành tinh" (Figma node 3:52087).
/// Đặt ở Assets/Editor/PlanetMapScreenBuilder.cs. Menu: ĐATN > Dựng màn > Bản đồ hành tinh
/// </summary>
public static class PlanetMapScreenBuilder
{
    [MenuItem("ĐATN/Dựng màn/Bản đồ hành tinh")]
    public static void Menu()
    {
        ScreenBuildMenu.Finish(Build(), true);
    }

    public static GameObject Build()
    {
        var f = DatnUI.LoadFonts();
        var go = DatnUI.NewScreen("Canvas_PlanetMap", DatnUI.Bg, out var c);

        DatnUI.ResourceBar(c, f, "Linh", "4/5", "240");
        DatnUI.Label(c, "Title", 24, 60, 342, 36, "Vành đai Terra", 26, DatnUI.Ink, f.NunitoBlack);
        DatnUI.Label(c, "Subtitle", 24, 98, 342, 17, "HÀNH TINH 01 · 17 / 30 MÀN", 12, DatnUI.Muted, f.InterMedium);

        // ---- Khung bản đồ 342x404, bo 24, cắt phần tràn ----
        var map = DatnUI.Box(c, "PlanetMap", 24, 131, 342, 404, DatnUI.Hex("#d4ede6"), 24f);
        map.gameObject.AddComponent<Mask>();

        var bgSprite = DatnUI.LoadSprite("Assets/UI/Map/planet_map_bg.png");
        if (bgSprite != null)
        {
            // Dùng ảnh nền xuất từ Figma (đã ẩn các nút màn chơi)
            var bgRT = DatnUI.Stretch("MapArt", map);
            var bgImg = bgRT.gameObject.AddComponent<Image>();
            bgImg.sprite = bgSprite;
            bgImg.raycastTarget = false;
        }
        else
        {
            // Bản vẽ đơn giản hoá khi chưa có ảnh nền
            DatnUI.Box(map, "Lake", -52, 155, 190, 300, DatnUI.Hex("#a9d6d6"), 95f);
            DatnUI.Box(map, "Highland", 187, -50, 270, 320, DatnUI.Hex("#c8e1ca"), 135f);
            Flora(map, 24, 52, "#62baa0");
            Flora(map, 286, 339, "#f2736b");
            Flora(map, 263, 172, "#62baa0");
            Flora(map, 97, 226, "#f2736b");
            Flora(map, 311, 278, "#62baa0");

            // Đường hành trình nối tâm các nút (15 -> 20)
            Vector2[] p =
            {
                new Vector2(70, 365), new Vector2(171, 315), new Vector2(266, 268),
                new Vector2(174, 192), new Vector2(77, 123), new Vector2(180, 58),
            };
            for (int i = 0; i < p.Length - 1; i++)
                DatnUI.Segment(map, "Route", p[i], p[i + 1], 16f, DatnUI.Hex("#f6f5df"));
        }

        // ---- Các nút màn chơi ----
        CompletedLevel(map, f, 42, 337, "15");
        CompletedLevel(map, f, 143, 287, "16");
        CompletedLevel(map, f, 238, 240, "17");
        CurrentLevel(map, f, 146, 164, "18");
        LockedLevel(map, f, 49, 95, "19");
        LockedLevel(map, f, 152, 30, "20");

        DatnUI.PrimaryButton(c, "Btn_Start", 24, 551, 342, 54, "Khởi hành · Màn 18", f);

        DatnUI.NavBar(go.transform, f, 0);
        return go;
    }

    private static void Flora(Transform parent, float x, float y, string hex)
    {
        var col = DatnUI.Hex(hex);
        var root = DatnUI.Rect("Flora", parent, x, y, 27, 47);
        DatnUI.Box(root, "Stem", 12, 15, 2, 32, col);
        DatnUI.Box(root, "Canopy", 0, 0, 27, 31, col, 13.5f);
        DatnUI.Box(root, "LeafLight", 4, 3, 13, 17, new Color(1, 1, 1, 0.35f), 6.5f);
    }

    private static void CompletedLevel(Transform map, DatnUI.Fonts f, float x, float y, string number)
    {
        var n = DatnUI.Box(map, "Level_" + number, x, y, 56, 56, DatnUI.White, 28f, DatnUI.Hex("#62baa0"), 3f);
        DatnUI.Label(n, "Number", 0, 7, 56, 29, number, 21, DatnUI.Ink, f.InterBlack, TextAlign.Center);
        DatnUI.Label(n, "Stars", 0, 36, 56, 13, "★ ★ ★", 9, DatnUI.Hex("#aa741e"), f.InterExtraBold,
            TextAlign.Center);
        AddButton(n);
    }

    private static void CurrentLevel(Transform map, DatnUI.Fonts f, float x, float y, string number)
    {
        // vòng sáng phía sau
        DatnUI.Box(map, "CurrentHalo", x - 7, y - 7, 70, 70, new Color(0.082f, 0.624f, 0.796f, 0.25f), 35f);
        var n = DatnUI.Box(map, "Level_" + number, x, y, 56, 56, DatnUI.Primary, 28f, DatnUI.Teal, 3f);
        DatnUI.Label(n, "Number", 0, 7, 56, 29, number, 21, DatnUI.White, f.InterBlack, TextAlign.Center);
        DatnUI.Label(n, "Play", 0, 36, 56, 13, "CHƠI", 9, DatnUI.White, f.InterExtraBold, TextAlign.Center);
        AddButton(n);
    }

    private static void LockedLevel(Transform map, DatnUI.Fonts f, float x, float y, string number)
    {
        var n = DatnUI.Box(map, "Level_" + number, x, y, 56, 56, DatnUI.Hex("#adc4be"), 28f,
            DatnUI.Hex("#91afa5"), 3f);
        DatnUI.Icon(n, "lock-keyhole", 19, 11.5f, 18, 18);
        DatnUI.Label(n, "Number", 0, 29.5f, 56, 15, number, 11, DatnUI.Hex("#41665d"), f.InterExtraBold,
            TextAlign.Center);
    }

    private static void AddButton(RectTransform node)
    {
        var img = node.GetComponent<Image>();
        img.raycastTarget = true;
        var btn = node.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
    }
}
#endif
