using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>Small UI-building helpers shared by the pages behind the navigation bar. AppShell sets the sprites once.</summary>
    public static class PageKit
    {
        public static Sprite Card12, Card16, Card22, Circle, Pixel, Soft, Heart, Coin, IconMap;
        public static TMP_FontAsset Font;
        public static bool DarkSurfaces;

        public static string PlayerName
        {
            get
            {
                string saved = PlayerPrefs.GetString("levelai_name", "").Trim();
                return string.IsNullOrEmpty(saved) ? "Người chơi " + PlayerIdSuffix : saved;
            }
        }

        public static string PlayerIdSuffix
        {
            get
            {
                string id = CloudSave.UserId;
                if (string.IsNullOrEmpty(id)) id = SystemInfo.deviceUniqueIdentifier;
                return PlayerIdSuffixFor(id);
            }
        }

        public static string PlayerIdSuffixFor(string id)
        {
            if (string.IsNullOrEmpty(id)) id = SystemInfo.deviceUniqueIdentifier;
            uint h = 5381;
            for (int i = 0; i < id.Length; i++) h = unchecked(h * 33u + id[i]);
            return (h % 10000u).ToString("D4");
        }

        public static RectTransform Rect(Transform parent, string name, float x, float y, float w, float h)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -y);
            rt.sizeDelta = new Vector2(w, h);
            return rt;
        }

        public static Image Img(Transform parent, string name, float x, float y, float w, float h, Sprite sprite, Color color)
        {
            RectTransform rt = Rect(parent, name, x, y, w, h);
            Image img = rt.gameObject.AddComponent<Image>();
            img.sprite = sprite;
            img.color = DarkSurfaces && IsSurfaceImage(name) && Luminance(color) > 0.58f
                ? DarkSurfaceColor(color, name)
                : color;
            img.raycastTarget = false;
            if (sprite != null && sprite.border.sqrMagnitude > 0f) img.type = Image.Type.Sliced;
            return img;
        }

        public static TextMeshProUGUI Txt(Transform parent, string name, float x, float y, float w, float h, string text,
            float size, Color color, FontStyles style, TextAlignmentOptions align, bool wrap = false)
        {
            RectTransform rt = Rect(parent, name, x, y, w, h);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = DarkSurfaces && IsDarkTextSurface(parent) ? LightTextColor(color) : color;
            t.fontStyle = style;
            t.alignment = align;
            t.overflowMode = TextOverflowModes.Overflow;
#if UNITY_6000_0_OR_NEWER
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
#else
            t.enableWordWrapping = wrap;
#endif
            t.raycastTarget = false;
            return t;
        }

        public static Button Btn(Image img, UnityAction onClick)
        {
            img.raycastTarget = true;
            Button b = img.gameObject.AddComponent<Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            img.gameObject.AddComponent<ButtonPressFeedback>();
            b.onClick.AddListener(onClick);
            return b;
        }

        /// <summary>Rounded card with a lifted shadow, cool edge and restrained top sheen.</summary>
        public static Image Card(Transform parent, float x, float y, float w, float h, Sprite sprite, Color fill, bool border = true)
        {
            Color cardFill = DarkSurfaces ? DarkSurfaceColor(fill, "Card") : fill;
            Img(parent, "Shadow", x, y + 3f, w, h, sprite != null ? sprite : Pixel,
                DarkSurfaces ? new Color(0f, 0.025f, 0.07f, 0.58f) : new Color(0.08f, 0.19f, 0.28f, 0.13f));
            if (border) Img(parent, "Border", x - 1.5f, y - 1.5f, w + 3f, h + 3f, sprite,
                DarkSurfaces ? GameTheme.Hex(0x36566D) : GameTheme.Border);
            Image card = Img(parent, "Card", x, y, w, h, sprite, cardFill);
            VerticalGradient gradient = card.gameObject.AddComponent<VerticalGradient>();
            gradient.Set(Color.white, DarkSurfaces ? new Color(0.88f, 0.94f, 0.98f, 1f) : new Color(0.965f, 0.985f, 0.995f, 1f));
            if (Pixel != null && h >= 34f)
                Img(card.transform, "TopSheen", 12f, 2f, Mathf.Max(0f, w - 24f), 1f, Pixel,
                    new Color(1f, 1f, 1f, DarkSurfaces ? 0.12f : 0.68f));
            return card;
        }

        public static Color TextColor(Color color, Transform parent)
        {
            return DarkSurfaces && IsDarkTextSurface(parent) ? LightTextColor(color) : color;
        }

        private static bool IsDarkTextSurface(Transform parent)
        {
            Transform t = parent;
            while (t != null)
            {
                Image image = t.GetComponent<Image>();
                if (image != null && image.color.a > 0.08f)
                {
                    VerticalGradient gradient = image.GetComponent<VerticalGradient>();
                    Color surface = gradient != null
                        ? Color.Lerp(gradient.Top, gradient.Bottom, 0.5f) * image.color
                        : image.color;
                    return Luminance(surface) < 0.48f;
                }
                t = t.parent;
            }
            return DarkSurfaces;
        }

        private static Color LightTextColor(Color color)
        {
            if (color == GameTheme.Dark || Luminance(color) < 0.12f) return GameTheme.Hex(0xF2F7FA);
            if (color == GameTheme.Muted) return GameTheme.Hex(0xB4C9D7);
            if (color == GameTheme.Accent || color == GameTheme.Hex(0x087B9F)) return GameTheme.Hex(0x75D8E5);
            if (color == GameTheme.Hex(0x3E9C80)) return GameTheme.Hex(0x82DDB0);
            return color;
        }

        private static Color DarkSurfaceColor(Color color, string name)
        {
            if (color.a < 0.08f) return color;
            string n = name.ToLowerInvariant();
            if (n.Contains("border")) return GameTheme.Hex(0x36566D);
            if (n.Contains("track")) return GameTheme.Hex(0x29475F);
            if (n.Contains("fill")) return GameTheme.Hex(0x203E58);
            Color baseColor = GameTheme.Hex(0x183650);
            return Color.Lerp(baseColor, color, 0.14f);
        }

        private static bool IsSurfaceImage(string name)
        {
            string n = name.ToLowerInvariant();
            return n.Contains("card") || n.Contains("panel") || n.Contains("sheet") || n.Contains("banner") ||
                n.Contains("field") || n.Contains("pill") || n.Contains("border") || n.Contains("track") ||
                n.Contains("fill") || n.Contains("seg") || n.Contains("btn") || n.Contains("button") ||
                n.Contains("plate") || n.Contains("background") || n.Contains("backdrop") || n.Contains("view") ||
                n.Contains("dialog") || n.Contains("tab") || n.Contains("surface") || n.Contains("shadow") ||
                n.Contains("rewardchip") || n.Contains("tilebg");
        }

        /// <summary>Avatar + name on the left, hearts and coins pills on the right (Figma top bar of every main page).</summary>
        public static void Header(Transform parent, float y, out TextMeshProUGUI name, out TextMeshProUGUI hearts, out TextMeshProUGUI coins)
        {
            AvatarView.Create(parent, 24f, y, 34f, true, null);
            name = Txt(parent, "Name", 68f, y, 130f, 34f, PlayerName, 15f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            Border(parent, 208f, y, 76f, 34f);
            Img(parent, "HeartsPill", 208f, y, 76f, 34f, Card12, DarkSurfaces ? GameTheme.Hex(0x173A57) : Color.white);
            Img(parent, "HeartIcon", 218f, y + 9f, 16f, 16f, Heart != null ? Heart : Circle, GameTheme.Danger);
            hearts = Txt(parent, "Hearts", 240f, y, 44f, 34f, "5/5", 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            Border(parent, 292f, y, 74f, 34f);
            Img(parent, "CoinsPill", 292f, y, 74f, 34f, Card12, DarkSurfaces ? GameTheme.Hex(0x173A57) : Color.white);
            Img(parent, "CoinIcon", 301f, y + 8f, 18f, 18f, Coin != null ? Coin : Circle, Coin != null ? Color.white : GameTheme.Hex(0xF4BF54));
            coins = Txt(parent, "Coins", 323f, y, 41f, 34f, "0", 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        }

        private static void Border(Transform parent, float x, float y, float w, float h)
        {
            Img(parent, "Border", x - 1.5f, y - 1.5f, w + 3f, h + 3f, Card12,
                DarkSurfaces ? GameTheme.Hex(0x36566D) : GameTheme.Border);
        }

        private static float Luminance(Color c)
        {
            return 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
        }

        public static void RefreshHeader(TextMeshProUGUI name, TextMeshProUGUI hearts, TextMeshProUGUI coins)
        {
            if (name != null) name.text = PlayerName;
            if (hearts != null) hearts.text = HeartSystem.Hearts + "/" + HeartSystem.Max;
            if (coins != null) coins.text = CoinWallet.Coins.ToString();
        }
    }
}
