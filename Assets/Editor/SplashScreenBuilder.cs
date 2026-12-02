#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Dựng màn "Khởi động" (Figma node 3:51791) bằng UGUI.
/// Đặt ở Assets/Editor/SplashScreenBuilder.cs, rồi chọn menu: ĐATN > Dựng màn > Khởi động
/// Toạ độ lấy đúng từ Figma, khung tham chiếu 390 x 844.
/// </summary>
public static class SplashScreenBuilder
{
    // ---- Màu (từ Figma) ----
    private const string ColBackground = "#102e48";
    private const string ColTextSoft   = "#a9d9ea";
    private const string ColTrack      = "#244f68";
    private const string ColProgress   = "#159fcb";
    // 5 chấm màu: ước lượng từ ảnh chụp (ở Figma là SVG), bạn có thể chỉnh lại cho khớp
    private static readonly string[] DotColors =
        { "#159fcb", "#f2736b", "#f5c04f", "#6dc49a", "#9b86d6" };

    // ---- Đường dẫn tài nguyên ----
    private const string IllustrationPath = "Assets/UI/Splash/illustration_expedition.png";
    private const string PrefabFolder = "Assets/Prefabs/UI";

    [MenuItem("ĐATN/Dựng màn/Khởi động")]
    public static void Build()
    {
        var roundedSprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        var circleSprite  = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        var illustration  = AssetDatabase.LoadAssetAtPath<Sprite>(IllustrationPath);
        if (illustration == null)
            Debug.LogWarning($"Chưa có ảnh minh hoạ tại {IllustrationPath}. " +
                             "Hãy export frame 'Illustrated expedition' từ Figma ra PNG, " +
                             "đặt vào đúng đường dẫn, chọn Texture Type = Sprite, rồi chạy lại.");

        var fontTitle  = FindFont("Nunito-Black");
        var fontBold   = FindFont("Inter-Bold");
        var fontMedium = FindFont("Inter-Medium");

        // ===== Canvas =====
        var canvasGO = new GameObject("Canvas_Splash",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(canvasGO, "Dựng màn Khởi động");

        var canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100; // draw above the main app canvas until loading finishes

        var scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(390, 844);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        // ===== Nền =====
        var bg = CreateStretch("Background", canvasGO.transform);
        var bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.color = Hex(ColBackground);

        // ===== Content: khung 390 x 776, cách đỉnh 44 (bỏ qua status bar) =====
        var content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(canvasGO.transform, false);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = new Vector2(390, 776);
        content.anchoredPosition = new Vector2(0, -44);

        // ===== Tiêu đề (Launch identity) =====
        Label("Tagline", content, 24, 50, 342, 15,
            "NHẬT KÝ THÁM HIỂM VŨ TRỤ", 11, Hex(ColTextSoft), fontBold, FontStyles.Bold);
        Label("Title", content, 24, 77, 342, 62,
            "QUỸ ĐẠO", 44, Color.white, fontTitle, FontStyles.Bold);
        Label("Subtitle", content, 24, 151, 342, 20,
            "Nối những chấm nhỏ. Mở thế giới lớn.", 14, Hex(ColTextSoft), fontMedium, FontStyles.Normal);

        // ===== Ảnh minh hoạ (342 x 320) =====
        var illRT = Rect("Illustration", content, 24, 203, 342, 320);
        var illImg = illRT.gameObject.AddComponent<Image>();
        illImg.sprite = illustration;
        illImg.preserveAspect = true;
        illImg.raycastTarget = false;
        if (illustration == null) illImg.color = new Color(1, 1, 1, 0.08f); // khung giữ chỗ

        // ===== Thanh tải =====
        var trackRT = Rect("LoadingTrack", content, 52, 565, 286, 8);
        var trackImg = trackRT.gameObject.AddComponent<Image>();
        trackImg.sprite = roundedSprite;
        trackImg.type = Image.Type.Sliced;
        trackImg.pixelsPerUnitMultiplier = 3f;
        trackImg.color = Hex(ColTrack);

        var fillRT = new GameObject("LoadingProgress", typeof(RectTransform)).GetComponent<RectTransform>();
        fillRT.SetParent(trackRT, false);
        fillRT.anchorMin = new Vector2(0, 0);
        fillRT.anchorMax = new Vector2(0, 1);
        fillRT.pivot = new Vector2(0, 0.5f);
        fillRT.anchoredPosition = Vector2.zero;
        fillRT.sizeDelta = new Vector2(206, 0); // 72% như thiết kế
        var fillImg = fillRT.gameObject.AddComponent<Image>();
        fillImg.sprite = roundedSprite;
        fillImg.type = Image.Type.Sliced;
        fillImg.pixelsPerUnitMultiplier = 3f;
        fillImg.color = Hex(ColProgress);

        var status = Label("StatusLabel", content, 52, 587, 286, 17,
            "Đang khởi động tàu… 72%", 12, Hex(ColTextSoft), fontMedium, FontStyles.Normal);

        // ===== 5 chấm màu =====
        var dotsParent = Rect("LoadingDots", content, 24, 644, 342, 9);
        var dotImages = new Image[DotColors.Length];
        for (int i = 0; i < DotColors.Length; i++)
        {
            var d = Rect($"Dot_{i + 1}", dotsParent, 130.5f + i * 18f, 0, 9, 9);
            var img = d.gameObject.AddComponent<Image>();
            img.sprite = circleSprite;
            img.color = Hex(DotColors[i]);
            img.raycastTarget = false;
            dotImages[i] = img;
        }

        // ===== Dòng cuối =====
        Label("Footer", content, 24, 669, 342, 14,
            "MỘT HÀNH TRÌNH MỚI ĐANG CHỜ BẠN", 10, Hex(ColTextSoft), fontMedium, FontStyles.Normal);

        // ===== Gắn script điều khiển =====
        var ctrl = canvasGO.AddComponent<SplashScreenController>();
        var so = new SerializedObject(ctrl);
        so.FindProperty("progressTrack").objectReferenceValue = trackRT;
        so.FindProperty("progressFill").objectReferenceValue = fillRT;
        so.FindProperty("statusLabel").objectReferenceValue = status;
        var dotsProp = so.FindProperty("dots");
        dotsProp.arraySize = dotImages.Length;
        for (int i = 0; i < dotImages.Length; i++)
            dotsProp.GetArrayElementAtIndex(i).objectReferenceValue = dotImages[i];
        so.ApplyModifiedPropertiesWithoutUndo();

        // ===== Lưu prefab =====
        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        if (!AssetDatabase.IsValidFolder(PrefabFolder)) AssetDatabase.CreateFolder("Assets/Prefabs", "UI");
        PrefabUtility.SaveAsPrefabAssetAndConnect(
            canvasGO, $"{PrefabFolder}/Screen_Splash.prefab", InteractionMode.UserAction);

        Selection.activeGameObject = canvasGO;
        Debug.Log("Đã dựng xong màn Khởi động và lưu prefab Screen_Splash.");
    }

    // ---------- Hàm hỗ trợ ----------

    /// <summary>Tạo RectTransform neo góc trên-trái, toạ độ (x, y) tính từ góc trên-trái của cha, giống Figma.</summary>
    private static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    private static RectTransform CreateStretch(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    private static TextMeshProUGUI Label(string name, Transform parent, float x, float y, float w, float h,
        string text, float size, Color color, TMP_FontAsset font, FontStyles style)
    {
        var rt = Rect(name, parent, x, y, w, h);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.fontStyle = style;
        tmp.raycastTarget = false;
        if (font != null) tmp.font = font;
        return tmp;
    }

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }

    /// <summary>Tìm font TMP theo tên trong project. Không thấy thì dùng font mặc định.</summary>
    private static TMP_FontAsset FindFont(string namePart)
    {
        foreach (var guid in AssetDatabase.FindAssets($"t:TMP_FontAsset {namePart}"))
        {
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null) return asset;
        }
        Debug.LogWarning($"Không tìm thấy font TMP '{namePart}', dùng font mặc định.");
        return null;
    }
}
#endif
