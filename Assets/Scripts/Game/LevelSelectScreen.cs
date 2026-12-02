using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using LevelGen.Unity;

namespace LevelGen.Game
{
    /// <summary>
    /// The outer "planet map": a scrolling winding path of level nodes (Figma "Bản đồ hành tinh").
    /// Finished levels can be replayed (same layout, same difficulty, thanks to LevelStore); the current level is the
    /// next one the AI prepared for the player; later levels are locked. Built entirely in code, 390x844 design space.
    /// </summary>
    public class LevelSelectScreen : MonoBehaviour
    {
        public GameScreen Game;
        public InfiniteLevelService Service;

        public Sprite Card12;
        public Sprite Card16;
        public Sprite Card22;
        public Sprite Plate;
        public Sprite Circle;
        public Sprite Pixel;
        public Sprite IconBack;
        public Sprite IconLock;
        public Sprite StarOn;
        public Sprite StarOff;
        public Sprite Heart;
        public Sprite Coin;
        public Sprite Soft;   // soft radial blob (shadows, glow)
        public Sprite Fade;   // vertical gradient, opaque at the top
        public Sprite Tri;    // triangle (mountains)
        public Sprite Sparkle, PlanetBall, PlanetRing, Trail, Rocket, Flame;
        public TMP_FontAsset Font;

        /// <summary>Called when the player starts a level (hide this screen / go to the game screen).</summary>
        public UnityEngine.Events.UnityEvent OnPlay = new UnityEngine.Events.UnityEvent();
        public System.Action ShopRequested;

        private const float NodeSize = 56f;
        private const float Step = 74f;
        private const float MapW = 390f;
        private const float MapH = 576f;   // stop above the bottom navigation dock

        private RectTransform _design;
        private RectTransform _viewport;
        private RectTransform _content;
        private ScrollRect _scroll;
        private TextMeshProUGUI _title;
        private TextMeshProUGUI _sub;
        private TextMeshProUGUI _btnLabel;
        private TextMeshProUGUI _note;
        private Button _btn;
        private Image _btnImg;
        private Image _card;
        private Image _heartIcon;
        private TextMeshProUGUI _heartText;
        private TextMeshProUGUI _heartTimer;
        private float _heartClock;
        private float _coinPunch;
        public Sprite BtnExtra;
        public Sprite BtnHammer;
        public Sprite BtnUndo;
        public int BossEvery = 10;
        private TextMeshProUGUI _coinText;
        private Image _fadeTop;
        private VerticalGradient _cardGrad, _bgGrad;
                private readonly Image[] _bgNeb = new Image[3];
        private readonly System.Collections.Generic.List<Image> _bgTw = new System.Collections.Generic.List<Image>();
        private readonly System.Collections.Generic.List<Vector3> _bgTwInfo = new System.Collections.Generic.List<Vector3>();

        // ---- sky effects: shooting stars and rockets crossing the map now and then
        private class Fly
        {
            public RectTransform Rt; public Image Img; public RectTransform FlameRt;
            public Vector2 Vel; public float Life, Age, Puff; public int Kind;
        }
        private class OrbitSatellite
        {
            public RectTransform Rt;
            public Vector2 Center;
            public float RadiusX, RadiusY, Speed, Phase;
        }
        private RectTransform _fx;
        private readonly System.Collections.Generic.List<Fly> _fly = new System.Collections.Generic.List<Fly>();
        private readonly System.Collections.Generic.List<OrbitSatellite> _satellites = new System.Collections.Generic.List<OrbitSatellite>();
        private float _nextStar = 1.2f, _nextRocket = 5f;
        private readonly System.Collections.Generic.List<Image> _tw = new System.Collections.Generic.List<Image>();
        private readonly System.Collections.Generic.List<Vector3> _twInfo = new System.Collections.Generic.List<Vector3>();   // x=phase y=speed z=base alpha
        private Image _fadeBottom;
        private Image _planetBadge, _planetOrbit, _planetProgress;
        private RectTransform _curNode;
        private RectTransform _halo2;
        private float _curBaseY;
        private Button _prev;
        private Button _next;
        private Image _prevIcon, _nextIcon, _prevBg, _nextBg;
        private RectTransform _halo;
        private bool _built;
        private int _planet;
        private int _selected = -1;
        private bool _subscribed;

        private static readonly Color Route = GameTheme.Hex(0xF3EBD6);

        // ------------------------------------------------------------------ lifecycle

        private void Awake()
        {
            Build();
            Subscribe();
        }

        private void OnEnable()
        {
            Build();
            Subscribe();
            CoinWallet.Changed -= OnCoinsChanged;
            CoinWallet.Changed += OnCoinsChanged;
            CloudSave.Synced -= OnCloudSynced;
            CloudSave.Synced += OnCloudSynced;
            RefreshCoins();
            _planet = Current / GameTheme.LevelsPerPlanet;
            _selected = Current;
            Rebuild(true);
            _lastHearts = -1;
            RefreshHearts();
        }

        private void OnDisable()
        {
            CoinWallet.Changed -= OnCoinsChanged;
            CloudSave.Synced -= OnCloudSynced;
        }

        private void OnCloudSynced()
        {
            _planet = Current / GameTheme.LevelsPerPlanet;
            _selected = Current;
            Rebuild(true);
            _lastHearts = -1;
            RefreshHearts();
            RefreshCoins();
        }

        private void OnCoinsChanged()
        {
            _coinPunch = 1f;
            RefreshCoins();
        }

        private void OnDestroy()
        {
            if (Game != null && _subscribed) Game.Exited -= OnGameExited;
        }

        private void Subscribe()
        {
            if (Game != null && !_subscribed)
            {
                Game.Exited += OnGameExited;
                _subscribed = true;
            }
        }

        private void OnGameExited()
        {
            gameObject.SetActive(true);
        }

        private void Update()
        {
            float t = Time.unscaledTime;
            if (_heartIcon != null)
            {
                float hb = HeartSystem.Hearts > 0 ? 1f + 0.07f * Mathf.Max(0f, Mathf.Sin(t * 5f)) : 1f;
                _heartIcon.rectTransform.localScale = new Vector3(hb, hb, 1f);
            }
            UpdateSky(Time.unscaledDeltaTime);
            Twinkle(_tw, _twInfo, t);
            Twinkle(_bgTw, _bgTwInfo, t);
            for (int i = 0; i < _satellites.Count; i++)
            {
                OrbitSatellite sat = _satellites[i];
                if (sat.Rt == null) continue;
                float a = t * sat.Speed + sat.Phase;
                sat.Rt.anchoredPosition = sat.Center + new Vector2(Mathf.Cos(a) * sat.RadiusX, Mathf.Sin(a) * sat.RadiusY);
                float twinkle = 0.72f + 0.28f * Mathf.Sin(a * 2f);
                sat.Rt.localScale = new Vector3(twinkle, twinkle, 1f);
            }
            if (_coinPunch > 0f)
            {
                _coinPunch = Mathf.Max(0f, _coinPunch - Time.unscaledDeltaTime * 4f);
                float cs = 1f + 0.35f * _coinPunch;
                if (_coinText != null) _coinText.rectTransform.localScale = new Vector3(cs, cs, 1f);
            }
            if (t - _heartClock > 0.5f)
            {
                _heartClock = t;
                RefreshHearts();
            }
            if (_halo != null)
            {
                float s = 1f + 0.10f * Mathf.Sin(t * 3f);
                _halo.localScale = new Vector3(s, s, 1f);
            }
            if (_halo2 != null)
            {
                float k = (t * 0.7f) % 1f;
                float s = 1f + 0.55f * k;
                _halo2.localScale = new Vector3(s, s, 1f);
                Image im = _halo2.GetComponent<Image>();
                if (im != null) im.color = new Color(_theme.Current.r, _theme.Current.g, _theme.Current.b, 0.30f * (1f - k));
            }
            if (_curNode != null)
            {
                _curNode.anchoredPosition = new Vector2(_curNode.anchoredPosition.x, _curBaseY + 2.5f * Mathf.Sin(t * 3f));
            }
        }

        /// <summary>Index of the level the player has reached (the one the AI prepared).</summary>
        private int Current
        {
            get
            {
                if (Service == null) Service = FindFirstObjectByType<InfiniteLevelService>();
                if (Service != null && Service.Profile != null) return Mathf.Max(0, Service.Profile.NextIndex);
                int c = 0;
                while (LevelStore.Stars(c) > 0) c++;
                return c;
            }
        }

        // ------------------------------------------------------------------ build (static part)

        private void Build()
        {
            if (_built) return;
            _built = true;
            RectTransform root = (RectTransform)transform;

            RectTransform bg = Stretch("Background", root);
            Image bgImg = bg.gameObject.AddComponent<Image>();
            bgImg.color = Color.white;
            bgImg.raycastTarget = true;
            _bgGrad = bgImg.gameObject.AddComponent<VerticalGradient>();
            BuildBgSky(bg);
            _design = Rect("Design", root, 0f, 0f, 390f, 844f);
            DesignSpaceFitter fit = bg.gameObject.AddComponent<DesignSpaceFitter>();
            fit.Targets = new RectTransform[] { _design };

            Image("PlanetBadgeShadow", _design, 77f, 90f, 236f, 46f, Card16, new Color(0f, 0.04f, 0.12f, 0.22f));
            Image("PlanetBadge", _design, 76f, 87f, 238f, 46f, Card16, new Color(0.035f, 0.09f, 0.19f, 0.48f));
            _planetBadge = Image("PlanetBadgeBall", _design, 88f, 94f, 31f, 31f,
                PlanetBall != null ? PlanetBall : Circle, GameTheme.Hex(0x78D7CB));
            _planetOrbit = Image("PlanetBadgeOrbit", _design, 84f, 101f, 40f, 17f,
                PlanetRing != null ? PlanetRing : Circle, new Color(1f, 1f, 1f, 0.85f));
            _title = Text("Title", _design, 126f, 88f, 174f, 23f, "Vành đai Terra", 17f, Color.white,
                FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _sub = Text("Sub", _design, 126f, 109f, 174f, 14f, "", 9.5f, new Color(1f, 1f, 1f, 0.72f),
                FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _sub.characterSpacing = 1f;
            Image("PlanetProgressTrack", _design, 126f, 127f, 174f, 3f, Card12, new Color(1f, 1f, 1f, 0.22f));
            _planetProgress = Image("PlanetProgress", _design, 126f, 127f, 0f, 3f, Card12, GameTheme.Hex(0xF4BF54));

            // round arrow buttons left / right of the planet title
            Image("ArrowShadowL", _design, 24f, 94f, 36f, 36f, Circle, new Color(0f, 0f, 0.1f, 0.28f));
            Image("ArrowShadowR", _design, 330f, 94f, 36f, 36f, Circle, new Color(0f, 0f, 0.1f, 0.28f));
            RectTransform pb = Button("Prev", _design, 24f, 92f, 36f, 36f, Circle, Color.white, () => ChangePlanet(-1));
            _prev = pb.GetComponent<UnityEngine.UI.Button>();
            _prevBg = pb.GetComponent<Image>();
            _prevIcon = Image(" ", pb, 9f, 9f, 18f, 18f, IconBack, GameTheme.Hex(0x087B9F));
            RectTransform nb = Button("Next", _design, 330f, 92f, 36f, 36f, Circle, Color.white, () => ChangePlanet(1));
            _next = nb.GetComponent<UnityEngine.UI.Button>();
            _nextBg = nb.GetComponent<Image>();
            _nextIcon = Image(" ", nb, 27f, 9f, 18f, 18f, IconBack, GameTheme.Hex(0x087B9F));
            _nextIcon.rectTransform.localScale = new Vector3(-1f, 1f, 1f);

            // hearts pill (top left)
            Image("PillBorderL", _design, 24f - 1.5f, 48f - 1.5f, 171f, 37f, Card12 != null ? Card12 : Card16, new Color(1f, 1f, 1f, 0.28f));
            Image("PillBorderR", _design, 200f - 1.5f, 48f - 1.5f, 169f, 37f, Card12 != null ? Card12 : Card16, new Color(1f, 1f, 1f, 0.28f));
            Image pill = Image("Hearts", _design, 24f, 48f, 168f, 34f, Card12 != null ? Card12 : Card16, new Color(0.03f, 0.08f, 0.22f, 0.55f));
            _heartIcon = Image("Icon", pill.rectTransform, 11f, 7f, 20f, 20f, Heart != null ? Heart : Circle, GameTheme.Danger);
            _heartText = Text("Count", pill.rectTransform, 36f, 0f, 44f, 34f, "5/5", 15f, Color.white,
                FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _heartTimer = Text("Timer", pill.rectTransform, 76f, 0f, 86f, 34f, "", 12f, new Color(1f, 1f, 1f, 0.7f),
                FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            // coin pill (top right); tapping it opens the shop
            RectTransform cp = Button("Coins", _design, 200f, 48f, 166f, 34f, Card12 != null ? Card12 : Card16, new Color(0.03f, 0.08f, 0.22f, 0.55f), RequestShop);
            Image(" ", cp, 11f, 7f, 20f, 20f, Coin != null ? Coin : Circle, Coin != null ? Color.white : GameTheme.Hex(0xF4BF54));
            _coinText = Text("Count", cp, 36f, 0f, 90f, 34f, "0", 15f, Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            Image plus = Image("Plus", cp, 166f - 30f, 5f, 24f, 24f, Circle, GameTheme.Accent);
            Text("PlusText", plus.rectTransform, 0f, 0f, 24f, 22f, "+", 17f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);

            // map card with a scrolling viewport
            Image("MapShadow", _design, -3f, 146f, 396f, MapH, Card22, new Color(0f, 0.04f, 0.12f, 0.16f));
            Image("MapRim", _design, -2f, 138f, 394f, MapH + 4f, Card22, new Color(1f, 1f, 1f, 0.16f));
            Image card = Image("MapCard", _design, 0f, 140f, MapW, MapH, Card22, Color.clear);
            _card = card;
            _cardGrad = card.gameObject.AddComponent<VerticalGradient>();
            _viewport = Rect("Viewport", card.rectTransform, 0f, 0f, MapW, MapH);
            Image vimg = _viewport.gameObject.AddComponent<UnityEngine.UI.Image>();
            vimg.color = new Color(1f, 1f, 1f, 0f);
            _viewport.gameObject.AddComponent<RectMask2D>();
            _fx = Rect("SkyFX", _viewport, 0f, 0f, MapW, MapH);
            _scroll = _viewport.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.scrollSensitivity = 25f;
            _scroll.viewport = _viewport;

            // soft fades at the top and bottom edge of the map
            _fadeTop = Image("FadeTop", card.rectTransform, 0f, 0f, MapW, 60f, Fade, Color.white);
            _fadeBottom = Image("FadeBottom", card.rectTransform, 0f, MapH - 130f, MapW, 130f, Fade, Color.white);
            _fadeBottom.rectTransform.localScale = new Vector3(1f, -1f, 1f);
            _fadeBottom.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            _fadeBottom.rectTransform.anchoredPosition = new Vector2(MapW * 0.5f, -(MapH - 65f));

            // action button
            Image("StartShadow", _design, 24f, 643f, 342f, 54f, Card16, new Color(0.02f, 0.08f, 0.18f, 0.32f));
            RectTransform b = Button("Start", _design, 24f, 638f, 342f, 54f, Card16, GameTheme.Accent, OnStartClicked);
                        _btn = b.GetComponent<UnityEngine.UI.Button>();
            _btnImg = b.GetComponent<UnityEngine.UI.Image>();
            _btnLabel = Text("Label", b, 0f, 0f, 342f, 54f, "Khởi hành", 17f, Color.white,
                FontStyles.Bold, TextAlignmentOptions.Center);
            _note = Text("Note", _design, 24f, 700f, 342f, 34f, "", 12.5f, new Color(1f, 1f, 1f, 0.75f),
                FontStyles.Normal, TextAlignmentOptions.Center);
        }

        // ------------------------------------------------------------------ dynamic part (map nodes)

        private void Rebuild(bool centerOnSelected)
        {
            int per = GameTheme.LevelsPerPlanet;
            int cur = Current;
            int curPlanet = cur / per;
            _planet = Mathf.Clamp(_planet, 0, curPlanet);

            // clear old content
            if (_content != null) Destroy(_content.gameObject);
            _halo = null;
            _halo2 = null;
            _curNode = null;
            ApplyTheme(_planet);

            float h = per * Step + 200f;   // extra room at the bottom so level 1 is not hidden behind the Start button
            _content = Rect("Content", _viewport, 0f, 0f, MapW, h);
            if (_fx != null) _fx.SetAsLastSibling();
            _scroll.content = _content;

            Decor(h);
            DrawPath(h, cur);

            for (int k = 0; k < per; k++) Node(_planet * per + k, k, h, cur);

            // header
            string name = GameTheme.PlanetName(_planet * per);
            _title.text = "Vành đai " + char.ToUpper(name[0]) + name.Substring(1).ToLower();
            int done = Mathf.Clamp(cur - _planet * per, 0, per);
            _sub.text = "HÀNH TINH " + (_planet + 1).ToString("D2") + " · " + done + " / " + per + " MÀN";
            if (_planetProgress != null)
            {
                RectTransform progress = _planetProgress.rectTransform;
                progress.sizeDelta = new Vector2(174f * done / per, 3f);
            }
            _prev.interactable = _planet > 0;
            _next.interactable = _planet < curPlanet;
            _prevIcon.color = _planet > 0 ? GameTheme.Hex(0x087B9F) : new Color(1f, 1f, 1f, 0.55f);
            _prevBg.color = _planet > 0 ? Color.white : new Color(1f, 1f, 1f, 0.22f);
            _nextIcon.color = _planet < curPlanet ? GameTheme.Hex(0x087B9F) : new Color(1f, 1f, 1f, 0.55f);
            _nextBg.color = _planet < curPlanet ? Color.white : new Color(1f, 1f, 1f, 0.22f);

            if (_selected < _planet * per || _selected >= (_planet + 1) * per) _selected = Mathf.Clamp(cur, _planet * per, (_planet + 1) * per - 1);
            UpdateButton();

            int focus = _selected >= _planet * per && _selected < (_planet + 1) * per ? _selected : cur;
            float y = NodeY(Mathf.Clamp(focus - _planet * per, 0, per - 1), h);
            float target = Mathf.Clamp(y - MapH * 0.5f, 0f, Mathf.Max(0f, h - MapH));
            _content.anchoredPosition = new Vector2(0f, target);
        }

        private static float NodeX(int k)
        {
            return MapW * 0.5f + 98f * (-Mathf.Cos(k * Mathf.PI * 0.5f));
        }

        /// <summary>Top-based y (down is positive) of the node centre. Level 0 is at the bottom.</summary>
        private static float NodeY(int k, float h)
        {
            return h - 180f - k * Step;
        }

        // ---- themes

        private struct Theme
        {
            public Color Top, Card, Neb1, Neb2, P1, P2, P3;
            public Color Dots, Current, Completed, RouteDone;
        }

        private static Theme ThemeOf(int planet)
        {
            Theme t = new Theme();
            switch (((planet % 4) + 4) % 4)
            {
                case 1: // aqua
                    t.Top = GameTheme.Hex(0x0B1F4F); t.Card = GameTheme.Hex(0x2B66B8);
                    t.Neb1 = GameTheme.Hex(0x35C6F4); t.Neb2 = GameTheme.Hex(0x8E6BFF);
                    t.P1 = GameTheme.Hex(0x7FD8FF); t.P2 = GameTheme.Hex(0xB39BFF); t.P3 = GameTheme.Hex(0xFFD27A);
                    t.Current = GameTheme.Hex(0xFFD27A); t.Completed = GameTheme.Hex(0x55C7C8); t.RouteDone = GameTheme.Hex(0x8CEAD8); break;
                case 2: // flora
                    t.Top = GameTheme.Hex(0x0C2F36); t.Card = GameTheme.Hex(0x2E9174);
                    t.Neb1 = GameTheme.Hex(0x7BE0A8); t.Neb2 = GameTheme.Hex(0xF4D35E);
                    t.P1 = GameTheme.Hex(0xA6F0B8); t.P2 = GameTheme.Hex(0xF4D35E); t.P3 = GameTheme.Hex(0x6FD3C0);
                    t.Current = GameTheme.Hex(0xF4D35E); t.Completed = GameTheme.Hex(0x63C997); t.RouteDone = GameTheme.Hex(0xA4F0BC); break;
                case 3: // ignis
                    t.Top = GameTheme.Hex(0x2F0F45); t.Card = GameTheme.Hex(0xC2523F);
                    t.Neb1 = GameTheme.Hex(0xFF8A5B); t.Neb2 = GameTheme.Hex(0xE04BA8);
                    t.P1 = GameTheme.Hex(0xFFB27A); t.P2 = GameTheme.Hex(0xFF6B8B); t.P3 = GameTheme.Hex(0xFFE08A);
                    t.Current = GameTheme.Hex(0xFFE08A); t.Completed = GameTheme.Hex(0xF17E75); t.RouteDone = GameTheme.Hex(0xFFC48F); break;
                default: // terra
                    t.Top = GameTheme.Hex(0x13194A); t.Card = GameTheme.Hex(0x1F7C96);
                    t.Neb1 = GameTheme.Hex(0x4FD1C5); t.Neb2 = GameTheme.Hex(0x8B6CF0);
                    t.P1 = GameTheme.Hex(0x6FE0D0); t.P2 = GameTheme.Hex(0xC79BFF); t.P3 = GameTheme.Hex(0xFFC76B);
                    t.Current = GameTheme.Hex(0xFFC76B); t.Completed = GameTheme.Hex(0x62BAA0); t.RouteDone = GameTheme.Hex(0x7DF0C8); break;
            }
            t.Dots = new Color(1f, 1f, 1f, 0.6f);
            return t;
        }

        private Theme _theme;

        private void ApplyTheme(int planet)
        {
            _theme = ThemeOf(planet);
            if (_bgGrad != null) _bgGrad.Set(_theme.Top, _theme.Card);
            // the map has no panel: its edges fade into the page gradient
            Color fTop = Color.Lerp(_theme.Top, _theme.Card, 0.17f);
            Color fBot = Color.Lerp(_theme.Top, _theme.Card, 0.9f);
            if (_fadeTop != null) _fadeTop.color = new Color(fTop.r, fTop.g, fTop.b, 0.9f);
            if (_fadeBottom != null) _fadeBottom.color = new Color(fBot.r, fBot.g, fBot.b, 0.95f);
            Color[] nc = { _theme.Neb1, _theme.Neb2, _theme.P3 };
            for (int i = 0; i < _bgNeb.Length; i++)
                if (_bgNeb[i] != null) _bgNeb[i].color = new Color(nc[i].r, nc[i].g, nc[i].b, 0.30f);
            if (_planetBadge != null) _planetBadge.color = Color.Lerp(_theme.P1, Color.white, 0.12f);
            if (_planetOrbit != null) _planetOrbit.color = new Color(_theme.P3.r, _theme.P3.g, _theme.P3.b, 0.92f);
            if (_planetProgress != null) _planetProgress.color = _theme.P3;
        }

        /// <summary>Full-screen starfield behind the whole page (anchored by fractions so it fills any aspect ratio).</summary>
        private void BuildBgSky(RectTransform bg)
        {
            RectTransform layer = Stretch("BgSky", bg);
            System.Random rnd = new System.Random(4242);
            float[,] nebPos = { { 0.15f, 0.78f, 520f }, { 0.9f, 0.45f, 460f }, { 0.3f, 0.12f, 500f } };
            for (int i = 0; i < 3; i++)
            {
                Image n = Image("Nebula", layer, 0f, 0f, nebPos[i, 2], nebPos[i, 2] * 0.7f, SoftOr, new Color(1f, 1f, 1f, 0.3f));
                PinFraction(n.rectTransform, nebPos[i, 0], nebPos[i, 1]);
                n.rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 35f - 20f);
                _bgNeb[i] = n;
            }
            for (int i = 0; i < 120; i++)
            {
                float sz = 1.3f + (float)rnd.NextDouble() * 1.8f;
                Image d = Image("Dust", layer, 0f, 0f, sz, sz, Circle, new Color(1f, 1f, 1f, 0.2f + (float)rnd.NextDouble() * 0.5f));
                PinFraction(d.rectTransform, (float)rnd.NextDouble(), (float)rnd.NextDouble());
            }
            for (int i = 0; i < 34; i++)
            {
                float sz = 7f + (float)rnd.NextDouble() * 10f;
                float a = 0.5f + (float)rnd.NextDouble() * 0.5f;
                Image sp = Image("Spark", layer, 0f, 0f, sz, sz, Sparkle != null ? Sparkle : Circle, new Color(1f, 1f, 1f, a));
                PinFraction(sp.rectTransform, (float)rnd.NextDouble(), (float)rnd.NextDouble());
                _bgTw.Add(sp);
                _bgTwInfo.Add(new Vector3((float)rnd.NextDouble() * 6.28f, 1f + (float)rnd.NextDouble() * 2.2f, a));
            }
        }

        private static void PinFraction(RectTransform rt, float fx, float fy)
        {
            rt.anchorMin = new Vector2(fx, fy);
            rt.anchorMax = new Vector2(fx, fy);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }

        private static void Twinkle(System.Collections.Generic.List<Image> list, System.Collections.Generic.List<Vector3> info, float t)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i] == null) continue;
                Vector3 inf = info[i];
                float k = 0.35f + 0.65f * (0.5f + 0.5f * Mathf.Sin(t * inf.y + inf.x));
                Color c = list[i].color;
                c.a = inf.z * k;
                list[i].color = c;
                float sc = 0.8f + 0.3f * k;
                list[i].rectTransform.localScale = new Vector3(sc, sc, 1f);
            }
        }

        private void UpdateSky(float dt)
        {
            if (_fx == null) return;
            _nextStar -= dt;
            if (_nextStar <= 0f)
            {
                SpawnMeteor();
                if (Random.value < 0.3f) SpawnMeteor();
                _nextStar = Random.Range(2.2f, 5.5f);
            }
            _nextRocket -= dt;
            if (_nextRocket <= 0f)
            {
                SpawnRocket();
                _nextRocket = Random.Range(14f, 26f);
            }

            for (int i = _fly.Count - 1; i >= 0; i--)
            {
                Fly f = _fly[i];
                if (f.Rt == null) { _fly.RemoveAt(i); continue; }
                f.Age += dt;
                Vector2 pos = f.Rt.anchoredPosition + f.Vel * dt;
                f.Rt.anchoredPosition = pos;
                float u = Mathf.Clamp01(f.Age / f.Life);
                bool out_ = pos.x < -80f || pos.x > MapW + 80f || pos.y > 80f || pos.y < -MapH - 80f;
                if (f.Kind == 0)
                {
                    Color c = f.Img.color; c.a = Mathf.Sin(u * Mathf.PI); f.Img.color = c;
                }
                else if (f.Kind == 1)
                {
                    if (f.FlameRt != null) f.FlameRt.localScale = new Vector3(0.85f + Random.value * 0.25f, 0.8f + Random.value * 0.5f, 1f);
                    f.Puff -= dt;
                    if (f.Puff <= 0f)
                    {
                        f.Puff = 0.07f;
                        Vector2 back = -f.Vel.normalized * 26f;
                        SpawnPuff(pos + back);
                    }
                    if (out_ && f.Age > 1f) f.Age = f.Life;
                }
                else
                {
                    Color c = f.Img.color; c.a = 0.4f * (1f - u); f.Img.color = c;
                    float sc = 1f + u * 2.6f;
                    f.Rt.localScale = new Vector3(sc, sc, 1f);
                }
                if (f.Age >= f.Life) { Destroy(f.Rt.gameObject); _fly.RemoveAt(i); }
            }
        }

        private Fly NewFly(Sprite sp, float w, float h, Color col, Vector2 pos, float rotZ, int kind)
        {
            Image im = Image(kind == 0 ? "Meteor" : (kind == 1 ? "Rocket" : "Puff"), _fx, 0f, 0f, w, h, sp, col);
            RectTransform rt = im.rectTransform;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            Fly f = new Fly(); f.Rt = rt; f.Img = im; f.Kind = kind;
            _fly.Add(f);
            return f;
        }

        private void SpawnMeteor()
        {
            Vector2 dir = new Vector2(-1f, -Random.Range(0.3f, 0.65f)).normalized;
            Vector2 pos = new Vector2(Random.Range(MapW * 0.3f, MapW + 30f), -Random.Range(-10f, MapH * 0.5f));
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg;
            float len = Random.Range(90f, 150f);
            Fly f = NewFly(Trail != null ? Trail : Pixel, len, 4f, new Color(1f, 1f, 1f, 0f), pos, ang, 0);
            f.Vel = dir * Random.Range(420f, 560f);
            f.Life = Random.Range(0.8f, 1.3f);
        }

        private void SpawnRocket()
        {
            bool fromLeft = Random.value < 0.5f;
            Vector2 dir = new Vector2(fromLeft ? 0.42f : -0.42f, 1f).normalized;
            Vector2 pos = new Vector2(fromLeft ? Random.Range(-20f, 80f) : Random.Range(MapW - 80f, MapW + 20f), -MapH - 40f);
            float ang = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
            Fly f = NewFly(Rocket != null ? Rocket : Circle, 20f, 40f, Color.white, pos, ang, 1);
            f.Vel = dir * Random.Range(55f, 80f);
            f.Life = 40f;
            // flame under the rocket
            Image fl = Image("Flame", f.Rt, 0f, 0f, 11f, 22f, Flame != null ? Flame : Circle, Color.white);
            RectTransform ft = fl.rectTransform;
            ft.anchorMin = new Vector2(0.5f, 0f);
            ft.anchorMax = new Vector2(0.5f, 0f);
            ft.pivot = new Vector2(0.5f, 1f);
            ft.anchoredPosition = new Vector2(0f, 2f);
            ft.sizeDelta = new Vector2(11f, 22f);
            f.FlameRt = ft;
            f.Img.rectTransform.SetAsLastSibling();
        }

        private void SpawnPuff(Vector2 pos)
        {
            Fly f = NewFly(SoftOr, 7f, 7f, new Color(1f, 1f, 1f, 0.4f), pos, 0f, 2);
            f.Vel = new Vector2(Random.Range(-4f, 4f), Random.Range(-4f, 4f));
            f.Life = 0.9f;
        }

        private Color BgAt(float y, float contentH)
        {
            return Color.Lerp(_theme.Top, _theme.Card, Mathf.Clamp01(y / Mathf.Max(1f, contentH)));
        }

        // ---- decor

        /// <summary>Soft drop shadow under a rectangle (x, y, w, h in the parent's coordinates).</summary>
        private void Shadow(Transform parent, float x, float y, float w, float h, float alpha)
        {
            Image sh = Image("Shadow", parent, x - 8f, y - 2f + 5f, w + 16f, h + 12f, SoftOr, new Color(0.09f, 0.24f, 0.31f, alpha));
        }

        /// <summary>A 1.5px border behind a card.</summary>
        private void Border(Transform parent, float x, float y, float w, float h, Sprite sp)
        {
            Image("Border", parent, x - 1.5f, y - 1.5f, w + 3f, h + 3f, sp, GameTheme.Border);
        }

        private Sprite SoftOr { get { return Soft != null ? Soft : Circle; } }
        private Sprite TriOr { get { return Tri != null ? Tri : Circle; } }

        private Image Blob(Transform parent, float cx, float cy, float w, float h, Sprite sp, Color col, float rot)
        {
            Image im = Image("Decor", parent, cx - w * 0.5f, cy - h * 0.5f, w, h, sp, col);
            im.rectTransform.localRotation = Quaternion.Euler(0f, 0f, rot);
            return im;
        }

        private void Decor(float h)
        {
            _tw.Clear();
            _twInfo.Clear();
            _satellites.Clear();
            System.Random rnd = new System.Random(7919 * (_planet + 3));
            Sprite ball = PlanetBall != null ? PlanetBall : Circle;

            // nebula clouds
            int n = 0;
            for (float y = 10f; y < h; y += 140f, n++)
            {
                float x = (n % 2 == 0 ? 70f : MapW - 70f) + ((float)rnd.NextDouble() - 0.5f) * 60f;
                Color c = n % 2 == 0 ? _theme.Neb1 : _theme.Neb2;
                Blob(_content, x, y + (float)rnd.NextDouble() * 60f, 230f + (float)rnd.NextDouble() * 80f, 170f, SoftOr,
                    new Color(c.r, c.g, c.b, 0.34f), (float)rnd.NextDouble() * 60f - 30f);
                Color c2 = n % 2 == 0 ? _theme.Neb2 : _theme.Neb1;
                Blob(_content, MapW - x, y + 60f + (float)rnd.NextDouble() * 60f, 160f, 120f, SoftOr, new Color(c2.r, c2.g, c2.b, 0.22f), 0f);
            }

            // dust: many tiny static dots and a few twinkling sparkles
            int dust = (int)(h / 9f);
            for (int i = 0; i < dust; i++)
            {
                float sz = 1.4f + (float)rnd.NextDouble() * 1.8f;
                float a = 0.25f + (float)rnd.NextDouble() * 0.55f;
                Blob(_content, (float)rnd.NextDouble() * MapW, (float)rnd.NextDouble() * h, sz, sz, Circle, new Color(1f, 1f, 1f, a), 0f);
            }
            int spk = (int)(h / 22f);
            for (int i = 0; i < spk; i++)
            {
                float sz = 6f + (float)rnd.NextDouble() * 9f;
                float a = 0.55f + (float)rnd.NextDouble() * 0.45f;
                Color warm = rnd.Next(3) == 0 ? GameTheme.Hex(0xFFE8A3) : Color.white;
                Image im = Blob(_content, (float)rnd.NextDouble() * MapW, (float)rnd.NextDouble() * h, sz, sz,
                    Sparkle != null ? Sparkle : Circle, new Color(warm.r, warm.g, warm.b, a), 0f);
                _tw.Add(im);
                _twInfo.Add(new Vector3((float)rnd.NextDouble() * 6.28f, 1.2f + (float)rnd.NextDouble() * 2.2f, a));
            }

            // planets on the sides
            Color[] pc = { _theme.P1, _theme.P2, _theme.P3 };
            n = 0;
            for (float y = 40f; y < h - 30f; y += 190f, n++)
            {
                bool left = n % 2 == 0;
                float size = 46f + (float)rnd.NextDouble() * 44f;
                float px = left ? 26f + (float)rnd.NextDouble() * 22f : MapW - 26f - (float)rnd.NextDouble() * 22f;
                float py = y + (float)rnd.NextDouble() * 70f;
                Color col = pc[(n + _planet) % 3];
                Blob(_content, px, py, size * 1.9f, size * 1.9f, SoftOr, new Color(col.r, col.g, col.b, 0.28f), 0f);   // glow
                Blob(_content, px, py, size, size, ball, col, 0f);
                if ((n + _planet) % 2 == 0 && PlanetRing != null)
                {
                    Image ring = Blob(_content, px, py + 2f, size * 1.9f, size * 0.66f, PlanetRing,
                        new Color(1f, 1f, 1f, 0.8f), left ? -18f : 18f);
                }
                // a small moon
                if (n % 3 == 1)
                    Blob(_content, px + (left ? 1f : -1f) * size * 0.85f, py - size * 0.55f, size * 0.26f, size * 0.26f, ball,
                        Color.Lerp(col, Color.white, 0.5f), 0f);

                // a tiny moving probe follows the planet's orbit and makes the map feel alive.
                if (n % 2 == 1)
                {
                    float rx = size * 1.02f;
                    float ry = size * 0.38f;
                    if (PlanetRing != null && (n + _planet) % 2 != 0)
                        Blob(_content, px, py, rx * 2f, ry * 2f, PlanetRing,
                            new Color(_theme.P3.r, _theme.P3.g, _theme.P3.b, 0.48f), left ? -18f : 18f);
                    Image probe = Image("OrbitProbe", _content, px, py, 8f, 8f, Circle,
                        (n + _planet) % 2 == 0 ? GameTheme.Hex(0xFFF0A6) : GameTheme.Hex(0x9CF5F0));
                    probe.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                    OrbitSatellite sat = new OrbitSatellite();
                    sat.Rt = probe.rectTransform;
                    sat.Center = new Vector2(px, -py);
                    sat.RadiusX = rx;
                    sat.RadiusY = ry;
                    sat.Speed = 0.7f + (float)rnd.NextDouble() * 0.5f;
                    sat.Phase = (float)rnd.NextDouble() * Mathf.PI * 2f;
                    _satellites.Add(sat);
                }
            }
        }

        // ---- the route: a dotted, smoothly curving path; the part already walked is green

        private static Vector2 Pt(int k, float h)
        {
            return new Vector2(NodeX(k), NodeY(k, h));
        }

        private static Vector2 Bez(Vector2 a, Vector2 c1, Vector2 c2, Vector2 b, float t)
        {
            float u = 1f - t;
            return u * u * u * a + 3f * u * u * t * c1 + 3f * u * t * t * c2 + t * t * t * b;
        }

        private void DrawPath(float h, int cur)
        {
            int per = GameTheme.LevelsPerPlanet;
            Color done = _theme.RouteDone;
            for (int k = 0; k < per - 1; k++)
            {
                Vector2 a = Pt(k, h);
                Vector2 b = Pt(k + 1, h);
                // control points make the path leave and enter each node vertically: an S-curve
                float dy = (b.y - a.y) * 0.5f;
                Vector2 c1 = new Vector2(a.x, a.y + dy);
                Vector2 c2 = new Vector2(b.x, b.y - dy);
                bool walked = _planet * per + k < cur;
                Color col = walked ? done : _theme.Dots;
                float len = (b - a).magnitude * 1.1f;
                int dots = Mathf.Max(6, Mathf.RoundToInt(len / 11f));
                for (int i = 1; i < dots; i++)
                {
                    Vector2 p = Bez(a, c1, c2, b, i / (float)dots);
                    // keep the dots away from the node discs
                    if ((p - a).magnitude < NodeSize * 0.5f + 3f || (p - b).magnitude < NodeSize * 0.5f + 3f) continue;
                    Image d = Image("Dot", _content, p.x - 3f, p.y - 3f, 6f, 6f, Circle, col);
                }
            }
        }

        // ---- nodes

        private void Node(int g, int k, float h, int cur)
        {
            float cx = NodeX(k);
            float cy = NodeY(k, h);
            float x = cx - NodeSize * 0.5f;
            float y = cy - NodeSize * 0.5f;
            int num = g + 1;
            bool completed = g < cur;
            bool current = g == cur;
            bool selected = g == _selected;

            bool boss = BossEvery > 0 && num % BossEvery == 0;
            if (boss)
            {
                Image bring = Image("Boss", _content, cx - NodeSize * 0.5f - 5f, cy - NodeSize * 0.5f - 5f, NodeSize + 10f, NodeSize + 10f,
                    Circle, GameTheme.Hex(0xF4BF54));
                Image bgap = Image("BossGap", _content, cx - NodeSize * 0.5f - 2.5f, cy - NodeSize * 0.5f - 2.5f, NodeSize + 5f, NodeSize + 5f,
                    Circle, BgAt(cy, h));
                Text("BossTag", _content, cx - 28f, cy - NodeSize * 0.5f - 21f, 56f, 14f, "BOSS", 9f, GameTheme.Hex(0xFFD27A),
                    FontStyles.Bold, TextAlignmentOptions.Center);
            }

            // soft drop shadow
            Blob(_content, cx, cy + 6f, NodeSize + 14f, 22f, SoftOr, new Color(0.09f, 0.24f, 0.31f, completed || current ? 0.22f : 0.10f), 0f);

            if (current)
            {
                Image halo = Image("Halo", _content, cx - 35f, cy - 35f, 70f, 70f, Circle,
                    new Color(_theme.Current.r, _theme.Current.g, _theme.Current.b, 0.22f));
                halo.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                halo.rectTransform.anchoredPosition = new Vector2(cx, -cy);
                _halo = halo.rectTransform;

                Image halo2 = Image("Pulse", _content, cx - 35f, cy - 35f, 70f, 70f, Circle,
                    new Color(_theme.Current.r, _theme.Current.g, _theme.Current.b, 0.2f));
                halo2.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                halo2.rectTransform.anchoredPosition = new Vector2(cx, -cy);
                _halo2 = halo2.rectTransform;
            }
            else if (selected)
            {
                Color rc = g > cur ? GameTheme.Hex(0xFFD27A) : Color.white;
                Image ring = Image("Selected", _content, cx - NodeSize * 0.5f - 7f, cy - NodeSize * 0.5f - 7f,
                    NodeSize + 14f, NodeSize + 14f, Circle, new Color(rc.r, rc.g, rc.b, 0.95f));
                Image gap = Image("SelectedGap", _content, cx - NodeSize * 0.5f - 4f, cy - NodeSize * 0.5f - 4f,
                    NodeSize + 8f, NodeSize + 8f, Circle, BgAt(cy, h));
                // a small tag above the node says which level this is
                string tag = g > cur ? "Màn " + num + " · Đã khoá" : "Màn " + num;
                float tw = g > cur ? 96f : 58f;
                Image pill = Image("SelTag", _content, cx - tw * 0.5f, cy - NodeSize * 0.5f - 34f, tw, 22f, Card12 != null ? Card12 : Card16, rc);
                Text("SelTagText", pill.rectTransform, 0f, 0f, tw, 22f, tag, 11f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            }

            RectTransform btn = Button("Node" + num, _content, x, y, NodeSize, NodeSize, Circle,
                    completed ? _theme.Completed : (current ? _theme.Current : new Color(1f, 1f, 1f, 0.30f)),
                () => Select(g));

            if (completed)
            {
                Image inner = Image("Inner", btn, 3.5f, 3.5f, NodeSize - 7f, NodeSize - 7f, Circle, Color.white);
                Text("Num", btn, 0f, 0f, NodeSize, NodeSize, num.ToString(), 19f, GameTheme.Dark,
                    FontStyles.Bold, TextAlignmentOptions.Center);
                int stars = LevelStore.Stars(g);
                // three stars in a small arc under the node
                for (int s = 0; s < 3; s++)
                {
                    float sz = s == 1 ? 17f : 14f;
                    float sx = NodeSize * 0.5f + (s - 1) * 15f - sz * 0.5f;
                    float sy = NodeSize - 6f + (s == 1 ? 4f : 0f);
                    Image st = Image("Star", btn, sx, sy, sz, sz, s < stars ? StarOn : StarOff, Color.white);
                    st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, (1 - s) * 14f);
                }
            }
            else if (current)
            {
                Image rim = Image("Rim", btn, 4f, 4f, NodeSize - 8f, NodeSize - 8f, Circle, new Color(1f, 1f, 1f, 0.22f));
                Image core = Image("Core", btn, 7f, 7f, NodeSize - 14f, NodeSize - 14f, Circle, Color.Lerp(_theme.Current, Color.white, 0.12f));
                Text("Num", btn, 0f, 9f, NodeSize, 24f, num.ToString(), 21f, GameTheme.Dark,
                    FontStyles.Bold, TextAlignmentOptions.Center);
                Text("Play", btn, 0f, 32f, NodeSize, 12f, "CHƠI", 8.5f, GameTheme.Dark,
                    FontStyles.Bold, TextAlignmentOptions.Center);
                _curNode = btn;
                _curBaseY = btn.anchoredPosition.y;
            }
            else
            {
                Image inner = Image("Inner", btn, 3f, 3f, NodeSize - 6f, NodeSize - 6f, Circle, Color.Lerp(BgAt(cy, h), Color.white, 0.12f));
                Image(" ", btn, NodeSize * 0.5f - 8f, 9f, 16f, 16f, IconLock, new Color(1f, 1f, 1f, 0.55f));
                Text("Num", btn, 0f, 28f, NodeSize, 16f, num.ToString(), 12.5f, new Color(1f, 1f, 1f, 0.7f),
                    FontStyles.Bold, TextAlignmentOptions.Center);
            }
        }

        // ------------------------------------------------------------------ shop navigation

        public int CurrentLevel { get { return Current; } }

        private void RefreshCoins()
        {
            if (_coinText != null) _coinText.text = CoinWallet.Coins.ToString();
        }

        private void RequestShop()
        {
            if (ShopRequested != null) ShopRequested();
        }

        // ------------------------------------------------------------------ interaction

        private void Select(int g)
        {
            int cur = Current;
            _selected = g;
            // keep the map where the player is looking: selecting a level must not make the map jump
            Vector2 keep = _content != null ? _content.anchoredPosition : Vector2.zero;
            Rebuild(false);
            if (_content != null) _content.anchoredPosition = keep;
        }

        private void ChangePlanet(int d)
        {
            _planet += d;
            _selected = -1;
            Rebuild(true);
        }

        private int _lastHearts = -1;

        private void RefreshHearts()
        {
            int h = HeartSystem.Hearts;
            if (_heartText != null) _heartText.text = h + "/" + HeartSystem.Max;
            if (_heartTimer != null)
                _heartTimer.text = h >= HeartSystem.Max ? "" : "+1 sau " + HeartSystem.Format(HeartSystem.SecondsToNext);
            if (_heartIcon != null) _heartIcon.color = h > 0 ? GameTheme.Danger : GameTheme.Hex(0xC4D2D6);
            if (h != _lastHearts)
            {
                _lastHearts = h;
                if (_btn != null && _built) UpdateButton();   // the start button depends on having a heart
            }
        }

        private void UpdateButton()
        {
            int cur = Current;
            bool locked = _selected > cur;
            bool replay = _selected < cur;
            if (_selected < 0) _selected = cur;

            if (locked)
            {
                _btnLabel.text = "Màn " + (_selected + 1) + " đang khoá";
                _btnImg.color = GameTheme.Hex(0xB9C9CE);
                _btnLabel.color = GameTheme.Dark;
                _btn.interactable = false;
                _note.text = _selected == cur + 1 ? "Hoàn thành màn " + (cur + 1) + " để mở khoá màn " + (_selected + 1) + "."
                    : "Còn " + (_selected - cur) + " màn nữa mới tới màn " + (_selected + 1) + ". Hãy qua màn " + (cur + 1) + " trước.";
            }
            else if (replay)
            {
                bool has = LevelStore.Has(_selected);
                _btnLabel.text = (Game != null && Game.HasSaved(_selected) ? "Tiếp tục · Màn " : "Chơi lại · Màn ") + (_selected + 1);
                _btnImg.color = has ? _theme.Completed : GameTheme.Hex(0xB9C9CE);
                _btnLabel.color = has ? Color.white : GameTheme.Dark;
                _btn.interactable = has;
                _note.text = has ? "Giữ nguyên bố cục và độ khó như lần đầu."
                                 : "Màn này được chơi trước khi có tính năng lưu màn nên không thể chơi lại.";
            }
            else if (!HeartSystem.HasHeart && !(Game != null && Game.HasSaved(cur)))
            {
                _btnLabel.text = "Hết tim · hồi sau " + HeartSystem.Format(HeartSystem.SecondsToNext);
                _btnImg.color = GameTheme.Hex(0xB9C9CE);
                _btnLabel.color = GameTheme.Dark;
                _btn.interactable = false;
                _note.text = "Bạn vẫn có thể chơi lại các màn đã qua mà không tốn tim.";
            }
            else
            {
                _btnLabel.text = (Game != null && Game.HasSaved(cur) ? "Tiếp tục · Màn " : "Khởi hành · Màn ") + (cur + 1);
                _btnImg.color = _theme.Current;
                _btnLabel.color = GameTheme.Dark;
                _btn.interactable = true;
                _note.text = "";
            }
        }

        private void OnStartClicked()
        {
            if (Game == null) return;
            int cur = Current;
            if ((_selected < 0 || _selected == cur) && !HeartSystem.HasHeart && !Game.HasSaved(cur)) return;
            if (_selected < 0 || _selected == cur)
            {
                Game.PlayCurrent();
            }
            else if (_selected < cur)
            {
                if (!Game.PlayReplay(_selected)) return;
            }
            else return;

            Game.transform.SetAsLastSibling();
            if (OnPlay != null && OnPlay.GetPersistentEventCount() > 0) OnPlay.Invoke();
            else gameObject.SetActive(false);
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

        private RectTransform Button(string name, Transform parent, float x, float y, float w, float h, Sprite sprite, Color color,
            UnityEngine.Events.UnityAction onClick)
        {
            UnityEngine.UI.Image img = Image(name, parent, x, y, w, h, sprite, color);
            img.raycastTarget = true;
            UnityEngine.UI.Button b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
            b.targetGraphic = img;
            b.transition = Selectable.Transition.None;
            img.gameObject.AddComponent<ButtonPressFeedback>();
            b.onClick.AddListener(onClick);
            return img.rectTransform;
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
