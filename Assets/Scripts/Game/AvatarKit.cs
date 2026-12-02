using System;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>
    /// Player avatar: one of 8 built-in pictures, or the photo of the signed-in Google account.
    /// The choice is stored in PlayerPrefs "levelai_avatar" ("g" = Google photo, "p0".."p7" = preset) and synced to the cloud.
    /// </summary>
    public static class AvatarKit
    {
        public const int PresetCount = 8;
        public const string KChoice = "levelai_avatar";

        public static event Action Changed;
        public static Sprite Google { get; private set; }
        public static Sprite Custom { get; private set; }   // picture picked from the device

        private static Sprite _rocket, _planet, _star, _spark, _heart, _coin, _orbit;

        static AvatarKit()
        {
            LocalData.Reset += delegate { Google = null; Custom = null; Raise(); };
        }

        public static void Setup(Sprite rocket, Sprite planet, Sprite star, Sprite sparkle, Sprite heart, Sprite coin, Sprite orbit)
        {
            _rocket = rocket; _planet = planet; _star = star; _spark = sparkle; _heart = heart; _coin = coin; _orbit = orbit;
        }

        public static void SetGoogle(Sprite s)
        {
            Google = s;
            Raise();
        }

        public static void SetCustom(Sprite s)
        {
            Custom = s;
            Raise();
        }

        public static string CustomFile { get { return System.IO.Path.Combine(Application.persistentDataPath, "level_ai_avatar_custom.png"); } }

        public static Sprite SpriteFromPng(byte[] png)
        {
            Texture2D t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!t.LoadImage(png)) return null;
            t.filterMode = FilterMode.Bilinear;
            return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), 100f);
        }

        private static void Raise() { if (Changed != null) Changed(); }

        /// <summary>The effective choice: what the player picked, else the Google photo if there is one, else the orbit picture.</summary>
        public static string Choice
        {
            get
            {
                string c = PlayerPrefs.GetString(KChoice, "");
                if (string.IsNullOrEmpty(c)) c = Google != null ? "g" : "p6";
                if (c == "g" && Google == null) c = "p6";
                if (c == "c" && Custom == null) c = Google != null ? "g" : "p6";
                return c;
            }
        }

        public static void SetChoice(string c)
        {
            PlayerPrefs.SetString(KChoice, c);
            PlayerPrefs.Save();
            CloudSave.MarkDirty();
            Raise();
        }

        public static void Preset(int i, out Sprite icon, out Color tint, out Color bg, out float scale)
        {
            scale = 0.6f;
            switch (i)
            {
                case 0: icon = _rocket; tint = Color.white; bg = GameTheme.Hex(0xD5F2FA); scale = 0.66f; break;
                case 1: icon = _planet; tint = GameTheme.Hex(0x7BD6C8); bg = GameTheme.Hex(0x1D2B5E); scale = 0.66f; break;
                case 2: icon = _star; tint = Color.white; bg = GameTheme.Hex(0x2C3E7A); break;
                case 3: icon = _spark; tint = Color.white; bg = GameTheme.Hex(0x5B3E9E); scale = 0.7f; break;
                case 4: icon = _heart; tint = GameTheme.Hex(0xE5564F); bg = GameTheme.Hex(0xFFE3E0); break;
                case 5: icon = _coin; tint = Color.white; bg = GameTheme.Hex(0xFFF1C9); break;
                case 7: icon = _planet; tint = GameTheme.Hex(0xFFB27A); bg = GameTheme.Hex(0x3A1450); scale = 0.66f; break;
                default: icon = _orbit; tint = GameTheme.Accent; bg = GameTheme.Hex(0xD5F2FA); break;
            }
        }
    }

    /// <summary>A round avatar picture. Create() draws it and keeps it up to date; CreateStatic() draws one fixed choice.</summary>
    public class AvatarView : MonoBehaviour
    {
        private Image _bg, _icon, _photo;
        private float _size;
        private string _fixed;   // null = follow the player's choice

        public static AvatarView Create(Transform parent, float x, float y, float size, bool ring, UnityAction onClick)
        {
            if (ring) PageKit.Img(parent, "AvatarRing", x - size * 0.06f, y - size * 0.06f, size * 1.12f, size * 1.12f, PageKit.Circle, GameTheme.Accent);
            return Build(parent, x, y, size, null, onClick);
        }

        public static AvatarView CreateStatic(Transform parent, float x, float y, float size, string choice, UnityAction onClick)
        {
            return Build(parent, x, y, size, choice, onClick);
        }

        private static AvatarView Build(Transform parent, float x, float y, float size, string fixedChoice, UnityAction onClick)
        {
            Image bg = PageKit.Img(parent, "Avatar", x, y, size, size, PageKit.Circle, GameTheme.Hex(0xD5F2FA));
            Mask m = bg.gameObject.AddComponent<Mask>();
            m.showMaskGraphic = true;
            Image icon = PageKit.Img(bg.transform, "Icon", 0f, 0f, size, size, PageKit.Circle, Color.white);
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            Image photo = PageKit.Img(bg.transform, "Photo", 0f, 0f, size, size, PageKit.Circle, Color.white);
            photo.raycastTarget = false;
            AvatarView v = bg.gameObject.AddComponent<AvatarView>();
            v._bg = bg; v._icon = icon; v._photo = photo; v._size = size; v._fixed = fixedChoice;
            if (onClick != null) PageKit.Btn(bg, onClick);
            else bg.raycastTarget = false;
            v.Refresh();
            return v;
        }

        private void OnEnable()
        {
            if (_fixed == null) AvatarKit.Changed += Refresh;
            if (_bg != null) Refresh();
        }

        private void OnDisable()
        {
            AvatarKit.Changed -= Refresh;
        }

        public void Refresh()
        {
            if (_bg == null) return;
            string c = _fixed ?? AvatarKit.Choice;
            Sprite photo = c == "g" ? AvatarKit.Google : (c == "c" ? AvatarKit.Custom : null);
            if (photo != null)
            {
                _photo.sprite = photo;
                _photo.gameObject.SetActive(true);
                _icon.gameObject.SetActive(false);
                _bg.color = Color.white;
                return;
            }
            _photo.gameObject.SetActive(false);
            int idx = 6;
            if (c.Length > 1 && c[0] == 'p') int.TryParse(c.Substring(1), out idx);
            Sprite sp; Color tint, bgc; float scale;
            AvatarKit.Preset(idx, out sp, out tint, out bgc, out scale);
            _bg.color = bgc;
            _icon.sprite = sp != null ? sp : PageKit.Circle;
            _icon.color = tint;
            float s = _size * scale;
            RectTransform rt = _icon.rectTransform;
            rt.sizeDelta = new Vector2(s, s);
            rt.anchoredPosition = new Vector2((_size - s) * 0.5f, -(_size - s) * 0.5f);
            _icon.gameObject.SetActive(true);
        }

        public void SetRemotePhoto(Sprite photo)
        {
            if (_bg == null || photo == null) return;
            _photo.sprite = photo;
            _photo.gameObject.SetActive(true);
            _icon.gameObject.SetActive(false);
            _bg.color = Color.white;
        }
    }
}
