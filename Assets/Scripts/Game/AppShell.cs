using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>
    /// The main app frame: a bottom navigation bar (Bản đồ, Nhiệm vụ, Sự kiện, Cửa hàng, Hồ sơ) and the pages behind it.
    /// "Bản đồ" is the LevelSelectScreen, "Cửa hàng" opens its shop, the other pages are built here.
    /// The bar hides while a level is being played (GameScreen is active). Built in code, 390x844 design space.
    /// </summary>
    public class AppShell : MonoBehaviour
    {
        public LevelSelectScreen Map;
        public GameScreen Game;

        public Sprite Card16;
        public Sprite Card22;
        public Sprite Circle;
        public Sprite Pixel;
        public Sprite Soft;
        public Sprite IconMap;
        public Sprite IconTasks;
        public Sprite IconEvents;
        public Sprite IconShop;
        public Sprite IconProfile;
        public Sprite Heart;
        public Sprite Coin;
        public Sprite StarOn;
        public Sprite Card12;
        public Sprite IconQuestRoute, IconQuestFlag, IconQuestLoop, IconQuestStar, IconRadar;
        public Sprite IconMedal, IconTrophy, IconGoogle, IconArrow;
        public Sprite IconEdit, IconCrown;
        public Sprite IconCheck, IconGift, IconHammer, IconUndo, IconMoves, IconLock;
        public TMP_FontAsset Font;

        public enum Tab { Map = 0, Quests = 1, Events = 2, Shop = 3, Profile = 4 }

        private static readonly string[] Labels = { "Bản đồ", "Nhiệm vụ", "Sự kiện", "Cửa hàng", "Hồ sơ" };

        private bool _built;
        private Tab _tab = Tab.Map;
        private RectTransform _pagesRoot;
        private RectTransform _navRoot;
        private readonly RectTransform[] _pages = new RectTransform[5];
        private readonly Image[] _icons = new Image[5];
        private readonly TextMeshProUGUI[] _labels = new TextMeshProUGUI[5];
        private readonly Image[] _bars = new Image[5];
        private readonly Image[] _navPills = new Image[5];
        private int _shown = -1;
        private bool _wasPlaying;
        private bool _swipeTracking, _swipeIsTouch;
        private Vector2 _swipeStart;
        private readonly List<RaycastResult> _swipeRaycasts = new List<RaycastResult>();

        private static readonly Color Off = new Color(0.78f, 0.87f, 0.93f, 0.78f);

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            if (Application.isPlaying) GameAudio.Ensure();
            Build();
        }

        private void Start()
        {
            Show(Tab.Map);
        }

        private void Update()
        {
            bool playing = Game != null && Game.gameObject.activeSelf;
            PollPageSwipe(playing);
            if (_navRoot != null && _navRoot.gameObject.activeSelf == playing) _navRoot.gameObject.SetActive(!playing);
            if (_pagesRoot != null && _pagesRoot.gameObject.activeSelf == playing) _pagesRoot.gameObject.SetActive(!playing);
            if (_wasPlaying && !playing) Show(_tab);   // back from a level: show the page again
            _wasPlaying = playing;

            int hi = (int)_tab;
            if (hi != _shown) Highlight(hi);
        }

        private void PollPageSwipe(bool playing)
        {
            if (playing || (_lbPage != null && _lbPage.activeSelf)
                || _pagesRoot == null || !_pagesRoot.gameObject.activeInHierarchy)
            {
                _swipeTracking = false;
                return;
            }

            if (Touchscreen.current != null)
            {
                var touch = Touchscreen.current.primaryTouch;
                if (touch.press.wasPressedThisFrame)
                    BeginSwipe(touch.position.ReadValue(), true);
                else if (_swipeTracking && _swipeIsTouch && touch.press.wasReleasedThisFrame)
                    EndSwipe(touch.position.ReadValue());
            }

            if (Mouse.current != null)
            {
                var mouse = Mouse.current.leftButton;
                if (mouse.wasPressedThisFrame && !_swipeTracking)
                    BeginSwipe(Mouse.current.position.ReadValue(), false);
                else if (_swipeTracking && !_swipeIsTouch && mouse.wasReleasedThisFrame)
                    EndSwipe(Mouse.current.position.ReadValue());
            }
        }

        private void BeginSwipe(Vector2 position, bool isTouch)
        {
            _swipeTracking = !StartsOnModal(position);
            _swipeIsTouch = isTouch;
            _swipeStart = position;
        }

        private void EndSwipe(Vector2 position)
        {
            Vector2 delta = position - _swipeStart;
            _swipeTracking = false;
            float threshold = Mathf.Max(64f, Screen.width * 0.16f);
            if (Mathf.Abs(delta.x) < threshold || Mathf.Abs(delta.x) < Mathf.Abs(delta.y) * 1.35f) return;

            int next = Mathf.Clamp((int)_tab + (delta.x < 0f ? 1 : -1), 0, _pages.Length - 1);
            if (next != (int)_tab) Show((Tab)next);
        }

        private bool StartsOnModal(Vector2 position)
        {
            EventSystem es = EventSystem.current;
            if (es == null) return false;
            PointerEventData data = new PointerEventData(es);
            data.position = position;
            _swipeRaycasts.Clear();
            es.RaycastAll(data, _swipeRaycasts);
            if (_swipeRaycasts.Count == 0) return false;

            Transform t = _swipeRaycasts[0].gameObject.transform;
            while (t != null)
            {
                Canvas canvas = t.GetComponent<Canvas>();
                if (canvas != null && canvas.overrideSorting && canvas.sortingOrder >= 50) return true;
                t = t.parent;
            }
            return false;
        }

        // ------------------------------------------------------------------ navigation

        public void Show(Tab t)
        {
            _tab = t;
            SetMapActive(t == Tab.Map);
            for (int i = 0; i < _pages.Length; i++)
                if (_pages[i] != null) _pages[i].gameObject.SetActive(i == (int)t);
            Highlight((int)t);
        }

        private void SetMapActive(bool on)
        {
            if (Map != null && Map.gameObject.activeSelf != on) Map.gameObject.SetActive(on);
        }

        private void Highlight(int idx)
        {
            _shown = idx;
            for (int i = 0; i < 5; i++)
            {
                Color c = i == idx ? GameTheme.Hex(0x7CE5E0) : Off;
                if (_icons[i] != null) _icons[i].color = c;
                if (_labels[i] != null)
                {
                    _labels[i].color = c;
                    _labels[i].fontStyle = i == idx ? FontStyles.Bold : FontStyles.Normal;
                }
                if (_bars[i] != null) _bars[i].gameObject.SetActive(i == idx);
                if (_navPills[i] != null) _navPills[i].gameObject.SetActive(i == idx);
            }
        }

        // ------------------------------------------------------------------ build

        private void Build()
        {
            if (_built) return;
            _built = true;
            RectTransform root = (RectTransform)transform;
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            PageKit.DarkSurfaces = true;
            PageKit.Card12 = Card12 != null ? Card12 : Card16; PageKit.Card16 = Card16; PageKit.Card22 = Card22;
            PageKit.Circle = Circle; PageKit.Pixel = Pixel; PageKit.Soft = Soft; PageKit.Heart = Heart; PageKit.Coin = Coin;
            PageKit.IconMap = IconMap; PageKit.Font = Font;
            AvatarKit.Setup(Map != null ? Map.Rocket : null, Map != null ? Map.PlanetBall : null, StarOn, Map != null ? Map.Sparkle : null, Heart, Coin, IconMap);

            _pagesRoot = Stretch("Pages", root);
            SafeAreaFitter pageSafeArea = _pagesRoot.gameObject.AddComponent<SafeAreaFitter>();
            // The page designs already leave room for the status bar in their header spacing.
            // Applying the OS top inset again caused every page to sit too low.
            pageSafeArea.RespectTop = false;
            try { _pages[(int)Tab.Quests] = BuildQuestPage(); } catch (System.Exception e) { Debug.LogException(e); }
            try { _pages[(int)Tab.Events] = BuildEventsPage(); } catch (System.Exception e) { Debug.LogException(e); }
            try { _pages[(int)Tab.Shop] = BuildShopPage(); } catch (System.Exception e) { Debug.LogException(e); }
            try { _pages[(int)Tab.Profile] = BuildProfilePage(); } catch (System.Exception e) { Debug.LogException(e); }
            if (Map != null) Map.ShopRequested = delegate { Show(Tab.Shop); };

            _navRoot = Stretch("NavBar", root);
            _navRoot.gameObject.AddComponent<SafeAreaFitter>();
            RectTransform design = Rect("Design", _navRoot, 0f, 0f, 390f, 92f);
            DesignSpaceFitter fit = _navRoot.gameObject.AddComponent<DesignSpaceFitter>();
            fit.BottomAligned = true;
            fit.BarHeight = 92f;
            fit.Targets = new RectTransform[] { design };
            _navRoot.SetAsLastSibling();

            // Floating dark glass dock: the compact frame gives each page a clear bottom anchor.
            Image("DockShadow", design, 10f, 10f, 370f, 78f, Card22, new Color(0.06f, 0.16f, 0.25f, 0.18f));
            Image bar = Image("Bar", design, 10f, 5f, 370f, 78f, Card22, GameTheme.Hex(0x122D49));
            bar.raycastTarget = true;

            Sprite[] icons = { IconMap, IconTasks, IconEvents, IconShop, IconProfile };
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                float x = 6f + i * 75.6f;
                Image hit = Image("Tab" + i, design, x, 0f, 78f, 76f, Pixel, new Color(1f, 1f, 1f, 0f));
                hit.raycastTarget = true;
                Button b = hit.gameObject.AddComponent<Button>();
                b.transition = Selectable.Transition.None;
                b.targetGraphic = hit;
                hit.gameObject.AddComponent<ButtonPressFeedback>();
                b.onClick.AddListener(delegate { Show((Tab)idx); });

                float pillWidth = (i == 0 || i == 4) ? 54f : 68f;
                float pillX = (78f - pillWidth) * 0.5f;
                float pillY = (i == 0 || i == 4) ? 10f : 4f;
                float pillHeight = (i == 0 || i == 4) ? 62f : 66f;
                _navPills[i] = Image("ActivePill", hit.rectTransform, pillX, pillY, pillWidth, pillHeight,
                    Card16, new Color(0.49f, 0.90f, 0.88f, 0.18f));
                _navPills[i].gameObject.SetActive(false);
                _icons[i] = Image("Icon", hit.rectTransform, 26f, 9f, 26f, 26f, icons[i], Off);
                _labels[i] = Text("Label", hit.rectTransform, 0f, 43f, 78f, 18f, Labels[i], 10f, Off,
                    FontStyles.Normal, TextAlignmentOptions.Center);
                _bars[i] = Image("Bar", hit.rectTransform, 31f, 66f, 16f, 3f, Pixel, GameTheme.Hex(0x7CE5E0));
            }
            Highlight(0);
            try { BuildLeaderboardPage(root); } catch (System.Exception e) { Debug.LogException(e); }
        }

        private RectTransform BuildQuestPage()
        {
            RectTransform d = NewPage(null);
            QuestScreen qs = d.parent.gameObject.AddComponent<QuestScreen>();
            qs.IconRoute = IconQuestRoute; qs.IconFlag = IconQuestFlag; qs.IconLoop = IconQuestLoop;
            qs.IconStar = IconQuestStar; qs.IconRadar = IconRadar; qs.IconGift = IconGift; qs.IconArrow = IconArrow;
            qs.OpenCheckIn = delegate { Show(Tab.Events); };
            qs.IconRocket = Map != null ? Map.Rocket : null; qs.IconPlanet = Map != null ? Map.PlanetBall : null;
            qs.IconCheck = IconCheck; qs.IconTrophy = IconTrophy; qs.IconMedal = IconMedal; qs.IconHammer = IconHammer; qs.IconLock = IconLock;
            qs.Build(d);
            return d.parent as RectTransform;
        }

        private RectTransform NewPage(string title)
        {
            RectTransform page = Stretch("Page " + title, _pagesRoot);
            Image bg = page.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.color = Color.white;
            bg.raycastTarget = true;
            VerticalGradient gradient = page.gameObject.AddComponent<VerticalGradient>();
            gradient.Set(GameTheme.Hex(0x08182F), GameTheme.Hex(0x123A56));
            RectTransform design = Rect("Design", page, 0f, 0f, 390f, 844f);
            DesignSpaceFitter fit = page.gameObject.AddComponent<DesignSpaceFitter>();
            fit.Targets = new RectTransform[] { design };
            if (!string.IsNullOrEmpty(title))
                Text("Title", design, 24f, 56f, 342f, 34f, title, 24f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            return design;
        }

        private RectTransform BuildSimplePage(string title, string headline, string body, Sprite icon)
        {
            RectTransform d = NewPage(title);
            Image card = Image("Card", d, 24f, 130f, 342f, 300f, Card22, Color.white);
            Image("Badge", card.rectTransform, 121f, 50f, 100f, 100f, Circle, GameTheme.Hex(0xE3F1EE));
            Image("Icon", card.rectTransform, 146f, 75f, 50f, 50f, icon, GameTheme.Accent);
            Text("Headline", card.rectTransform, 0f, 172f, 342f, 28f, headline, 20f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            TextMeshProUGUI t = Text("Body", card.rectTransform, 40f, 206f, 262f, 50f, body, 13f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Top);
            return d.parent as RectTransform;
        }

        private GameObject _lbPage;
        private LeaderboardScreen _lb;

        private void BuildLeaderboardPage(RectTransform root)
        {
            RectTransform page = Stretch("Leaderboard", root);
            _lbPage = page.gameObject;
            _lbPage.SetActive(false);   // hidden from the start, even if building below fails
            Image bg = page.gameObject.AddComponent<UnityEngine.UI.Image>();
            bg.color = Color.white;
            bg.raycastTarget = true;
            VerticalGradient gradient = page.gameObject.AddComponent<VerticalGradient>();
            gradient.Set(GameTheme.Hex(0x08182F), GameTheme.Hex(0x123A56));
            RectTransform design = Rect("Design", page, 0f, 0f, 390f, 844f);
            DesignSpaceFitter fit = page.gameObject.AddComponent<DesignSpaceFitter>();
            fit.Targets = new RectTransform[] { design };
            _lb = page.gameObject.AddComponent<LeaderboardScreen>();
            _lb.IconBack = IconArrow;
            _lb.IconMedal = IconMedal; _lb.IconCrown = IconCrown;
            _lb.OnBack = delegate { _lbPage.SetActive(false); };
            _lb.Build(design);
        }

        public void ShowLeaderboard()
        {
            if (_lbPage == null) return;
            _lbPage.SetActive(true);
            _lbPage.transform.SetAsLastSibling();
            _lb.Open();
        }

        private RectTransform BuildEventsPage()
        {
            RectTransform d = NewPage(null);
            CheckInScreen cs = d.parent.gameObject.AddComponent<CheckInScreen>();
            cs.IconCheck = IconCheck; cs.IconGift = IconGift; cs.IconHammer = IconHammer;
            cs.IconUndo = IconUndo; cs.IconMoves = IconMoves; cs.IconLock = IconLock;
            cs.IconTrophy = IconTrophy; cs.IconArrow = IconArrow;
            cs.OpenLeaderboard = ShowLeaderboard;
            cs.Build(d);
            return d.parent as RectTransform;
        }

        private RectTransform BuildProfilePage()
        {
            RectTransform d = NewPage(null);
            ProfileScreen ps = d.parent.gameObject.AddComponent<ProfileScreen>();
            ps.Map = Map;
            ps.IconAvatar = IconProfile; ps.IconMedal = IconMedal; ps.IconTrophy = IconTrophy;
            AchievementPanel ap = new AchievementPanel();
            ap.IconRocket = Map != null ? Map.Rocket : null; ap.IconPlanet = Map != null ? Map.PlanetBall : null;
            ap.IconLoop = IconQuestLoop; ap.IconCheck = IconCheck; ap.IconStar = IconQuestStar; ap.IconRoute = IconQuestRoute;
            ap.IconTrophy = IconTrophy; ap.IconMedal = IconMedal; ap.IconFlag = IconQuestFlag; ap.IconRadar = IconRadar;
            ap.IconHammer = IconHammer; ap.IconGift = IconGift; ap.IconLock = IconLock;
            ps.Detail = ap;
            ps.OpenLeaderboard = ShowLeaderboard;
            ps.IconGoogle = IconGoogle; ps.IconArrow = IconArrow; ps.IconEdit = IconEdit; ps.IconPlus = IconMoves;
            ps.Build(d);
            return d.parent as RectTransform;
        }

        private RectTransform BuildShopPage()
        {
            RectTransform d = NewPage(null);
            ShopScreen shop = d.parent.gameObject.AddComponent<ShopScreen>();
            shop.Card12 = Card12;
            shop.Card16 = Card16;
            shop.Card22 = Card22;
            shop.Circle = Circle;
            shop.Pixel = Pixel;
            shop.Coin = Coin;
            shop.Heart = Heart;
            shop.Rocket = Map != null ? Map.Rocket : null;
            shop.BoosterExtra = Map != null ? Map.BtnExtra : null;
            shop.BoosterHammer = Map != null ? Map.BtnHammer : null;
            shop.BoosterUndo = Map != null ? Map.BtnUndo : null;
            shop.Font = Font;
            shop.Build(d);
            return d.parent as RectTransform;
        }

        // ------------------------------------------------------------------ ui helpers

        private RectTransform Stretch(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        private RectTransform Rect(string name, Transform parent, float x, float y, float w, float h)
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

        private UnityEngine.UI.Image Image(string name, Transform parent, float x, float y, float w, float h, Sprite sprite, Color color)
        {
            RectTransform rt = Rect(name, parent, x, y, w, h);
            UnityEngine.UI.Image img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sprite != null && sprite.border.sqrMagnitude > 0f) img.type = UnityEngine.UI.Image.Type.Sliced;
            return img;
        }

        private TextMeshProUGUI Text(string name, Transform parent, float x, float y, float w, float h,
            string text, float size, Color color, FontStyles style, TextAlignmentOptions align)
        {
            RectTransform rt = Rect(name, parent, x, y, w, h);
            TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            if (Font != null) t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.fontStyle = style;
            t.alignment = align;
            t.overflowMode = TextOverflowModes.Overflow;
#if UNITY_6000_0_OR_NEWER
            t.textWrappingMode = TextWrappingModes.Normal;
#else
            t.enableWordWrapping = true;
#endif
            t.raycastTarget = false;
            return t;
        }
    }
}
