#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Bộ thành phần UI dùng chung cho các màn ĐATN (UGUI + TextMeshPro).
/// Đặt ở Assets/Editor/DatnUI.cs
/// Mọi toạ độ (x, y) tính từ góc TRÊN-TRÁI của khung cha, đúng như Figma.
/// </summary>
public static class DatnUI
{
    // ---------- Bảng màu (từ Figma) ----------
    public static readonly Color Bg        = Hex("#edf6f6");
    public static readonly Color Ink       = Hex("#183d50");
    public static readonly Color Teal      = Hex("#087b9f");
    public static readonly Color Muted     = Hex("#607f8d");
    public static readonly Color Primary   = Hex("#159fcb");
    public static readonly Color Line      = Hex("#cee0e5");
    public static readonly Color AvatarBg  = Hex("#d5f2fa");
    public static readonly Color White     = Color.white;

    public class Fonts
    {
        public TMP_FontAsset NunitoBlack, InterMedium, InterBold, InterExtraBold, InterBlack;
    }

    private static readonly HashSet<string> Missing = new HashSet<string>();

    // ---------- Màu / font / tài nguyên ----------

    public static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString(hex, out var c);
        return c;
    }

    public static Fonts LoadFonts()
    {
        var f = new Fonts
        {
            NunitoBlack    = FindFont("Nunito-Black"),
            InterMedium    = FindFont("Inter-Medium"),
            InterBold      = FindFont("Inter-Bold"),
            InterExtraBold = FindFont("Inter-ExtraBold"),
            InterBlack     = FindFont("Inter-Black"),
        };
        // Thiếu bản đậm nào thì dùng bản gần nhất
        if (f.InterExtraBold == null) f.InterExtraBold = f.InterBold;
        if (f.InterBlack == null) f.InterBlack = f.InterExtraBold != null ? f.InterExtraBold : f.InterBold;
        return f;
    }

    private static TMP_FontAsset FindFont(string namePart)
    {
        foreach (var guid in AssetDatabase.FindAssets($"t:TMP_FontAsset {namePart}"))
        {
            var asset = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetDatabase.GUIDToAssetPath(guid));
            if (asset != null && asset.name.StartsWith(namePart)) return asset;
        }
        Missing.Add("Font TMP: " + namePart);
        return null;
    }

    public static Sprite LoadSprite(string path)
    {
        var s = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (s == null) Missing.Add(path);
        return s;
    }

    public static void ReportMissing()
    {
        if (Missing.Count == 0) { Debug.Log("ĐATN: đủ tài nguyên."); return; }
        Debug.LogWarning("ĐATN: còn thiếu tài nguyên (chỗ thiếu sẽ hiện ô giữ chỗ):\n- " +
                         string.Join("\n- ", Missing));
        Missing.Clear();
    }

    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parent = Path.GetDirectoryName(path).Replace("\\", "/");
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ---------- Sprite bo góc tự tạo ----------

    private const string RoundedPath = "Assets/UI/Generated/rounded_128.png";

    /// <summary>Sprite 128x128 bo góc 32px, có 9-slice. Tự sinh lần đầu.</summary>
    public static Sprite Rounded()
    {
        var existing = AssetDatabase.LoadAssetAtPath<Sprite>(RoundedPath);
        if (existing != null) return existing;

        EnsureFolder("Assets/UI/Generated");
        const int S = 128;
        const float R = 32f;
        var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float px = x + 0.5f, py = y + 0.5f;
                float qx = Mathf.Abs(px - S / 2f) - (S / 2f - R);
                float qy = Mathf.Abs(py - S / 2f) - (S / 2f - R);
                float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
                float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
                float d = outside + inside - R;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(0.5f - d)));
            }
        }
        File.WriteAllBytes(RoundedPath, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(RoundedPath);

        var imp = (TextureImporter)AssetImporter.GetAtPath(RoundedPath);
        imp.textureType = TextureImporterType.Sprite;
        imp.spriteImportMode = SpriteImportMode.Single;
        imp.spriteBorder = new Vector4(R, R, R, R);
        imp.spritePixelsPerUnit = 100;
        imp.mipmapEnabled = false;
        imp.alphaIsTransparency = true;
        imp.filterMode = FilterMode.Bilinear;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(RoundedPath);
    }

    private static void Style(Image img, Color c, float radius)
    {
        img.color = c;
        if (radius > 0.01f)
        {
            img.sprite = Rounded();
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 32f / radius; // góc vẽ ra = 32 / multiplier = radius
        }
    }

    // ---------- Khối dựng cơ bản ----------

    public static RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(x, -y);
        rt.sizeDelta = new Vector2(w, h);
        return rt;
    }

    public static RectTransform Stretch(string name, Transform parent)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    /// <summary>Hình chữ nhật/bo góc, có thể có viền. Con thêm vào sau sẽ nằm trên.</summary>
    public static RectTransform Box(Transform parent, string name, float x, float y, float w, float h,
        Color fill, float radius = 0f, Color? border = null, float borderWidth = 1f)
    {
        var rt = Rect(name, parent, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        if (border.HasValue)
        {
            Style(img, border.Value, radius);
            var inner = Stretch("Fill", rt);
            inner.offsetMin = new Vector2(borderWidth, borderWidth);
            inner.offsetMax = new Vector2(-borderWidth, -borderWidth);
            var ii = inner.gameObject.AddComponent<Image>();
            ii.raycastTarget = false;
            Style(ii, fill, Mathf.Max(0f, radius - borderWidth));
        }
        else
        {
            Style(img, fill, radius);
        }
        return rt;
    }

#pragma warning disable 618
    public static TextMeshProUGUI Label(Transform parent, string name, float x, float y, float w, float h,
        string text, float size, Color color, TMP_FontAsset font,
        TextAlignmentOptions align = TextAlignmentOptions.Left, bool multiline = false)
    {
        var rt = Rect(name, parent, x, y, w, h);
        var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.color = color;
        tmp.alignment = align;
        tmp.raycastTarget = false;
#if UNITY_6000_0_OR_NEWER
        tmp.textWrappingMode = multiline ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
#else
        tmp.enableWordWrapping = multiline;
#endif
        if (multiline) tmp.lineSpacing = 15f;
        if (font != null) tmp.font = font;
        return tmp;
    }
#pragma warning restore 618

    public static Image Icon(Transform parent, string iconName, float x, float y, float w, float h)
    {
        var sprite = LoadSprite($"Assets/UI/Icons/{iconName}.png");
        var rt = Rect("Icon_" + iconName, parent, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        img.preserveAspect = true;
        if (sprite != null) img.sprite = sprite;
        else img.color = new Color(1f, 0f, 1f, 0.3f); // ô tím = thiếu icon
        return img;
    }

    /// <summary>Ảnh từ file nếu có, không thì ô giữ chỗ.</summary>
    public static RectTransform ImageOrPlaceholder(Transform parent, string name, float x, float y, float w, float h,
        string spritePath, Color placeholder, float radius)
    {
        var sprite = LoadSprite(spritePath);
        if (sprite == null) return Box(parent, name, x, y, w, h, placeholder, radius);
        var rt = Rect(name, parent, x, y, w, h);
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return rt;
    }

    /// <summary>Đoạn thẳng (xoay được) nối hai điểm a, b. Toạ độ tính từ góc trên-trái của cha.</summary>
    public static RectTransform Segment(Transform parent, string name, Vector2 a, Vector2 b,
        float thickness, Color color)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0, 1);
        rt.pivot = new Vector2(0.5f, 0.5f);
        Vector2 mid = (a + b) / 2f;
        rt.anchoredPosition = new Vector2(mid.x, -mid.y);
        rt.sizeDelta = new Vector2(Vector2.Distance(a, b), thickness);
        float ang = Mathf.Atan2(b.y - a.y, b.x - a.x) * Mathf.Rad2Deg;
        rt.localRotation = Quaternion.Euler(0, 0, -ang);
        var img = rt.gameObject.AddComponent<Image>();
        img.raycastTarget = false;
        Style(img, color, thickness / 2f);
        return rt;
    }

    // ---------- Thành phần dùng chung ----------

    /// <summary>Nút chính xanh dương có viền đáy dày (kiểu 3D).</summary>
    public static Button PrimaryButton(Transform parent, string name, float x, float y, float w, float h,
        string text, Fonts f)
    {
        var outer = Box(parent, name, x, y, w, h, Hex("#087b9f"), 8f);
        var face = Box(outer, "Face", 1, 1, w - 2, h - 5, Primary, 7f);
        Label(face, "Label", 0, 0, w - 2, h - 5, text, 16, White, f.InterExtraBold, TextAlignmentOptions.Center);
        var outerImg = outer.GetComponent<Image>();
        outerImg.raycastTarget = true;
        var btn = outer.gameObject.AddComponent<Button>();
        btn.targetGraphic = outerImg;
        return btn;
    }

    /// <summary>Nút quay lại (tấm kim loại Kenney + mũi tên trái), khung 48x44.</summary>
    public static Button BackButton(Transform parent, float x, float y)
    {
        var root = Rect("Btn_Back", parent, x, y, 48, 44);
        var rootImg = root.gameObject.AddComponent<Image>();
        rootImg.color = new Color(0, 0, 0, 0);
        var plate = ImageOrPlaceholder(root, "Plate", 0, 4, 48, 36, "Assets/UI/kenney_button.png",
            Hex("#d9dfe2"), 6f);
        plate.GetComponent<Image>().raycastTarget = false;
        Icon(root, "chevron-left", 14, 12, 20, 20);
        var btn = root.gameObject.AddComponent<Button>();
        btn.targetGraphic = rootImg;
        return btn;
    }

    /// <summary>Gắn đích chuyển màn cho nút: tên màn, "Back" = quay lại, "" = chưa có.</summary>
    public static void Link(Button button, string targetScreen)
    {
        var nt = button.gameObject.AddComponent<NavTarget>();
        nt.TargetScreen = targetScreen;
    }

    /// <summary>Hàng trên cùng: avatar + tên, và hai viên thuốc tim / xu.</summary>
    public static void ResourceBar(Transform c, Fonts f, string player, string hearts, string coins)
    {
        var av = Box(c, "Avatar", 24, 8, 36, 36, AvatarBg, 18f);
        Icon(av, "orbit", 6.5f, 6.5f, 23, 23);
        Label(c, "PlayerName", 68, 15.5f, 120, 21, player, 15, Ink, f.InterExtraBold);
        Pill(c, "HeartPill", 224, 10, 65, "heart", hearts, f);
        Pill(c, "CoinPill", 297, 10, 69, "circle-dollar-sign", coins, f);
    }

    private static void Pill(Transform c, string name, float x, float y, float w, string icon, string text, Fonts f)
    {
        var p = Box(c, name, x, y, w, 32, White, 16f);
        Icon(p, icon, 10, 7.5f, 17, 17);
        Label(p, "Value", 32, 7, w - 38, 18, text, 13, Ink, f.InterExtraBold);
    }

    private static readonly string[] NavLabels = { "Bản đồ", "Nhiệm vụ", "Sự kiện", "Cửa hàng", "Hồ sơ" };
    private static readonly string[] NavIcons  = { "orbit", "clipboard-check", "telescope", "shopping-bag", "user-round" };
    // Màn đích của từng tab. Tab nào chưa có màn thì để "" (bấm chỉ ghi log).
    private static readonly string[] NavScreens = { "Home", "", "", "", "" };

    /// <summary>Thanh điều hướng dưới cùng (72px + 24px vùng vuốt). active: 0..4</summary>
    public static void NavBar(Transform root, Fonts f, int active)
    {
        var bar = new GameObject("MainNavigation", typeof(RectTransform)).GetComponent<RectTransform>();
        bar.SetParent(root, false);
        bar.anchorMin = new Vector2(0, 0);
        bar.anchorMax = new Vector2(1, 0);
        bar.pivot = new Vector2(0.5f, 0);
        bar.sizeDelta = new Vector2(0, 96);
        bar.anchoredPosition = Vector2.zero;
        var barImg = bar.gameObject.AddComponent<Image>();
        barImg.color = White;
        barImg.raycastTarget = true; // chặn chạm xuyên xuống nền

        var line = new GameObject("TopBorder", typeof(RectTransform)).GetComponent<RectTransform>();
        line.SetParent(bar, false);
        line.anchorMin = new Vector2(0, 1);
        line.anchorMax = new Vector2(1, 1);
        line.pivot = new Vector2(0.5f, 1);
        line.sizeDelta = new Vector2(0, 1);
        line.anchoredPosition = Vector2.zero;
        var lineImg = line.gameObject.AddComponent<Image>();
        lineImg.color = Line;
        lineImg.raycastTarget = false;

        var items = new GameObject("Items", typeof(RectTransform)).GetComponent<RectTransform>();
        items.SetParent(bar, false);
        items.anchorMin = new Vector2(0, 1);
        items.anchorMax = new Vector2(1, 1);
        items.pivot = new Vector2(0.5f, 1);
        items.sizeDelta = new Vector2(0, 72);
        items.offsetMin = new Vector2(8, -72);
        items.offsetMax = new Vector2(-8, 0);
        items.anchoredPosition = Vector2.zero;

        for (int i = 0; i < NavLabels.Length; i++)
        {
            bool on = i == active;
            var item = Rect("Nav_" + NavLabels[i], items, 0, 10, 0, 48);
            item.anchorMin = new Vector2(i / (float)NavLabels.Length, 1);
            item.anchorMax = new Vector2((i + 1) / (float)NavLabels.Length, 1);
            item.pivot = new Vector2(0, 1);
            item.sizeDelta = new Vector2(0, 48);
            var hit = item.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0);
            var btn = item.gameObject.AddComponent<Button>();
            btn.targetGraphic = hit;
            Link(btn, NavScreens[i]);

            var icon = Icon(item, NavIcons[i], 0, 0, 23, 23).rectTransform;
            icon.anchorMin = icon.anchorMax = new Vector2(0.5f, 1);
            icon.pivot = new Vector2(0.5f, 1);
            icon.anchoredPosition = new Vector2(0, 0);
            var label = Label(item, "Label", 0, 27, 0, 14, NavLabels[i], 10,
                on ? Teal : Muted, on ? f.InterExtraBold : f.InterMedium, TextAlignmentOptions.Center);
            label.rectTransform.anchorMin = new Vector2(0, 1);
            label.rectTransform.anchorMax = new Vector2(1, 1);
            label.rectTransform.sizeDelta = new Vector2(0, 14);
            var marker = on ? Box(item, "ActiveMarker", 0, 45, 18, 3, Primary, 3f) : null;
            if (marker != null)
            {
                marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 1);
                marker.pivot = new Vector2(0.5f, 1);
                marker.anchoredPosition = new Vector2(0, -45);
            }
        }
    }

    // ---------- Canvas / prefab / EventSystem ----------

    /// <summary>Tạo Canvas 390x844 + nền + khung Content (390x776, cách đỉnh 44).</summary>
    public static GameObject NewScreen(string canvasName, Color background, out RectTransform content)
    {
        var go = new GameObject(canvasName, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Undo.RegisterCreatedObjectUndo(go, "Dựng màn " + canvasName);

        go.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(390, 844);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        var bg = Stretch("Background", go.transform);
        var bgImg = bg.gameObject.AddComponent<Image>();
        bgImg.color = background;

        content = new GameObject("Content", typeof(RectTransform)).GetComponent<RectTransform>();
        content.SetParent(go.transform, false);
        content.anchorMin = content.anchorMax = new Vector2(0.5f, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = new Vector2(390, 776);
        content.anchoredPosition = new Vector2(0, -44);
        return go;
    }

    public static void SavePrefab(GameObject go, string prefabName)
    {
        EnsureFolder("Assets/Prefabs/UI");
        PrefabUtility.SaveAsPrefabAssetAndConnect(go, $"Assets/Prefabs/UI/{prefabName}.prefab",
            InteractionMode.UserAction);
    }

    /// <summary>Tạo EventSystem nếu scene chưa có (cần để bấm nút). Tự chọn đúng Input Module.</summary>
    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>() != null) return;
        var es = new GameObject("EventSystem", typeof(EventSystem));
        var newInput = Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        if (newInput != null) es.AddComponent(newInput);
        else es.AddComponent<StandaloneInputModule>();
        Undo.RegisterCreatedObjectUndo(es, "EventSystem");
    }
}
#endif
