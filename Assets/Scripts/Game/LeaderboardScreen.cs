using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>
    /// "Đội hình dẫn đầu": global leaderboard (Figma "Bảng xếp hạng sự kiện") with two boards, by levels cleared and by stars.
    /// Data comes from the Supabase view leaderboard_ranked (see Supabase/schema.sql).
    /// </summary>
    public class LeaderboardScreen : MonoBehaviour
    {
        public Sprite IconBack, IconMedal, IconCrown;
        public System.Action OnBack;

        private RectTransform _design, _content, _pin;
        private TextMeshProUGUI _hName, _hHearts, _hCoins, _footer;
        private Image _segLevels, _segStars;
        private TextMeshProUGUI _segLevelsText, _segStarsText;
        private bool _byStars;
        private bool _loading;
        private bool _showingOfflineCache;
        private bool _lastNetworkAvailable = true;
        private int _token;
        private float _clock;
        private float _lastReloadTime;

        [Serializable]
        private class CachedBoard
        {
            public CloudSave.LbRow[] rows;
            public CloudSave.LbRow me;
            public int total;
            public string savedAt;
        }

        private static readonly Color Soft = GameTheme.Hex(0xD5F2FA);
        private static readonly Color Gold = GameTheme.Hex(0xE9A62B);
        private static readonly Color Blue = GameTheme.Hex(0x75D8E5);

        public void Build(RectTransform design)
        {
            _design = design;
            PageKit.Header(design, 52f, out _hName, out _hHearts, out _hCoins);

            PageKit.Img(design, "BackBorder", 22.5f, 100.5f, 39f, 39f, PageKit.Circle, GameTheme.Border);
            Image back = PageKit.Img(design, "Back", 24f, 102f, 36f, 36f, PageKit.Circle, Color.white);
            Image bi = PageKit.Img(back.transform, "Icon", 9f, 9f, 18f, 18f, IconBack != null ? IconBack : PageKit.Circle, Blue);
            bi.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            bi.rectTransform.sizeDelta = new Vector2(20f, 20f);
            bi.rectTransform.anchoredPosition = new Vector2(18f, -18f);
            bi.rectTransform.localScale = new Vector3(-1f, 1f, 1f);
            PageKit.Btn(back, delegate { if (OnBack != null) OnBack(); });
            PageKit.Txt(design, "Title", 74f, 98f, 292f, 34f, "Đội hình dẫn đầu", 24f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI sub = PageKit.Txt(design, "Sub", 74f, 130f, 292f, 16f, "XẾP HẠNG TOÀN CẦU · TOP 50", 11.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            sub.characterSpacing = 1.2f;

            // tabs
            PageKit.Img(design, "TabsBg", 24f, 158f, 342f, 46f, PageKit.Card12, GameTheme.Hex(0xD9E5E8));
            _segLevels = PageKit.Img(design, "SegLevels", 28f, 162f, 166f, 38f, PageKit.Card12, Color.white);
            _segStars = PageKit.Img(design, "SegStars", 196f, 162f, 166f, 38f, PageKit.Card12, Color.clear);
            _segLevelsText = PageKit.Txt(_segLevels.transform, "Label", 0f, 0f, 166f, 38f, "Theo ải", 14f, Blue, FontStyles.Bold, TextAlignmentOptions.Center);
            _segStarsText = PageKit.Txt(_segStars.transform, "Label", 0f, 0f, 166f, 38f, "Theo sao", 14f, GameTheme.Muted, FontStyles.Bold, TextAlignmentOptions.Center);
            PageKit.Btn(_segLevels, delegate { SetBoard(false); });
            PageKit.Btn(_segStars, delegate { SetBoard(true); });

            // list
            RectTransform view = PageKit.Rect(design, "View", 0f, 218f, 390f, 462f);
            view.gameObject.AddComponent<RectMask2D>();
            Image catcher = view.gameObject.AddComponent<Image>();
            catcher.color = new Color(1f, 1f, 1f, 0f);
            catcher.raycastTarget = true;
            _content = PageKit.Rect(view, "Content", 0f, 0f, 390f, 462f);
            ScrollRect sr = view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = view;
            sr.content = _content;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30f;

            _pin = PageKit.Rect(design, "Pinned", 0f, 690f, 390f, 80f);
            _footer = PageKit.Txt(design, "Footer", 24f, 756f, 342f, 18f, "", 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);
        }

        public void Open()
        {
            bool wasActive = gameObject.activeSelf;
            gameObject.SetActive(true);
            if (wasActive) Reload();
        }

        private void OnEnable()
        {
            if (_design != null) Reload();
        }

        private void Update()
        {
            _clock += Time.unscaledDeltaTime;
            if (_clock >= 1f)
            {
                _clock = 0f;
                PageKit.RefreshHeader(_hName, _hHearts, _hCoins);
            }

            bool networkAvailable = Application.internetReachability != NetworkReachability.NotReachable;
            if (!networkAvailable && _lastNetworkAvailable)
            {
                _lastNetworkAvailable = false;
                ShowOffline();
            }
            else if (networkAvailable && !_lastNetworkAvailable)
            {
                _lastNetworkAvailable = true;
                Reload();
            }
            else if (networkAvailable && _showingOfflineCache && !_loading && Time.unscaledTime - _lastReloadTime >= 20f)
            {
                Reload();
            }
        }

        private void SetBoard(bool byStars)
        {
            if (_byStars == byStars && !_loading) return;
            _byStars = byStars;
            _segLevels.color = byStars ? Color.clear : Color.white;
            _segStars.color = byStars ? Color.white : Color.clear;
            Color inactiveTab = GameTheme.Hex(0xB4C9D7);
            _segLevelsText.color = byStars ? inactiveTab : Blue;
            _segStarsText.color = byStars ? Blue : inactiveTab;
            Reload();
        }

        private void Reload()
        {
            if (_content == null) return;
            _lastNetworkAvailable = Application.internetReachability != NetworkReachability.NotReachable;
            if (!_lastNetworkAvailable)
            {
                ShowOffline();
                return;
            }
            PageKit.RefreshHeader(_hName, _hHearts, _hCoins);
            _loading = true;
            _lastReloadTime = Time.unscaledTime;
            int token = ++_token;
            CachedBoard cached = ReadCache();
            Clear();
            if (cached != null)
            {
                Rebuild(cached.rows, cached.me, cached.total);
                _footer.text = "Đang kết nối để cập nhật bảng xếp hạng...";
            }
            else Message("Đang kết nối để tải bảng xếp hạng...", false);
            CloudSave.LoadLeaderboard(_byStars, delegate (CloudSave.LbRow[] rows, CloudSave.LbRow me, int total, string err)
            {
                if (token != _token) return;   // a newer request replaced this one
                _loading = false;
                if (err != null)
                {
                    if (ReadCache() != null) ShowOffline();
                    else
                    {
                        _showingOfflineCache = false;
                        Clear();
                        Message("Đang kết nối... Chưa tải được bảng xếp hạng. Hãy thử lại khi mạng ổn định.", true);
                    }
                    return;
                }
                SaveCache(rows, me, total);
                _showingOfflineCache = false;
                Clear();
                Rebuild(rows, me, total);
            });
        }

        private string CacheKey
        {
            get
            {
                string board = _byStars ? "levelai_lb_cache_stars" : "levelai_lb_cache_levels";
                string user = CloudSave.UserId;
                return board + (string.IsNullOrEmpty(user) ? "" : "_" + user);
            }
        }

        private CachedBoard ReadCache()
        {
            string json = PlayerPrefs.GetString(CacheKey, "");
            if (string.IsNullOrEmpty(json)) return null;
            try
            {
                CachedBoard board = JsonUtility.FromJson<CachedBoard>(json);
                return board != null && board.rows != null ? board : null;
            }
            catch { return null; }
        }

        private void SaveCache(CloudSave.LbRow[] rows, CloudSave.LbRow me, int total)
        {
            CachedBoard board = new CachedBoard();
            board.rows = rows ?? new CloudSave.LbRow[0];
            board.me = me;
            board.total = total;
            board.savedAt = DateTime.Now.ToString("dd/MM HH:mm");
            PlayerPrefs.SetString(CacheKey, JsonUtility.ToJson(board));
            PlayerPrefs.Save();
        }

        private void ShowOffline()
        {
            _loading = false;
            ++_token;
            CachedBoard board = ReadCache();
            Clear();
            if (board == null)
            {
                _showingOfflineCache = false;
                Message("Đang kết nối... Bảng xếp hạng sẽ hiện khi có mạng.", false);
                return;
            }
            _showingOfflineCache = true;
            Rebuild(board.rows, board.me, board.total);
            _footer.text = "Ngoại tuyến · bảng lưu lúc " + board.savedAt + " · sẽ cập nhật khi có mạng";
        }

        private void Clear()
        {
            for (int i = _content.childCount - 1; i >= 0; i--) Destroy(_content.GetChild(i).gameObject);
            for (int i = _pin.childCount - 1; i >= 0; i--) Destroy(_pin.GetChild(i).gameObject);
            _footer.text = "";
        }

        private void Message(string text, bool retry)
        {
            PageKit.Txt(_content, "Msg", 24f, 120f, 342f, 44f, text, 13.5f, retry ? GameTheme.Danger : GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center, true);
            if (retry)
            {
                Image b = PageKit.Img(_content, "Retry", 120f, 180f, 150f, 42f, PageKit.Card12, GameTheme.Accent);
                PageKit.Txt(b.transform, "Label", 0f, 0f, 150f, 42f, "Thử lại", 14f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
                PageKit.Btn(b, Reload);
            }
        }

        private string Score(CloudSave.LbRow r) { return _byStars ? r.stars + " sao" : r.levels + " ải"; }
        private int RankOf(CloudSave.LbRow r) { return _byStars ? r.rank_stars : r.rank_levels; }

        private void Rebuild(CloudSave.LbRow[] rows, CloudSave.LbRow me, int total)
        {
            if (rows == null || rows.Length == 0)
            {
                Message("Chưa có ai trên bảng xếp hạng. Hãy là người đầu tiên!", false);
                return;
            }

            // podium: 2nd | 1st | 3rd
            Podium(rows, 1, 24f, 16f, 105f, 112f, false);
            Podium(rows, 0, 141f, 0f, 108f, 128f, true);
            Podium(rows, 2, 261f, 28f, 105f, 100f, false);

            float y = 144f;
            for (int i = 3; i < rows.Length; i++)
            {
                Row(_content, rows[i], y, IsCurrentUser(rows[i]));
                y += 62f;
            }
            _content.sizeDelta = new Vector2(390f, Mathf.Max(462f, y + 12f));

            // my own row stays pinned under the list
            if (me != null)
            {
                Row(_pin, me, 0f, true);
                if (total > 0)
                {
                    int pct = Mathf.Max(1, Mathf.CeilToInt(RankOf(me) * 100f / total));
                    _footer.text = "Bạn đang trong top " + pct + "% · Nối thêm, tiến xa hơn!";
                }
            }
            else
            {
                CloudSave.LbRow mine = new CloudSave.LbRow();
                mine.user_id = CloudSave.UserId;
                mine.name = PageKit.PlayerName;
                mine.avatar = AvatarKit.Choice;
                AchievementSystem.Snapshot s = AchievementSystem.Now();
                mine.levels = s.Levels; mine.stars = s.Stars;
                Row(_pin, mine, 0f, true, "—");
            }
        }

        private void Podium(CloudSave.LbRow[] rows, int i, float x, float y, float w, float h, bool first)
        {
            Image card = PageKit.Card(_content, x, y, w, h, PageKit.Card16, first ? Soft : Color.white);
            if (i >= rows.Length)
            {
                PageKit.Txt(card.transform, "None", 0f, h * 0.5f - 10f, w, 20f, "—", 16f, GameTheme.Muted, FontStyles.Bold, TextAlignmentOptions.Center);
                return;
            }
            CloudSave.LbRow r = rows[i];
            if (first)
            {
                PageKit.Img(card.transform, "Crown", w * 0.5f - 12f, 7f, 24f, 24f,
                    IconCrown != null ? IconCrown : PageKit.Circle, Gold).preserveAspect = true;
            }
            else
            {
                int place = i + 1;
                Color medal = place == 2 ? GameTheme.Hex(0xAAB8C4) : GameTheme.Hex(0xC98558);
                Color rim = place == 2 ? GameTheme.Hex(0xE5EBEF) : GameTheme.Hex(0xF0C5A7);
                float bx = w * 0.5f - 14f;
                PageKit.Img(card.transform, "MedalRim", bx, 5f, 28f, 28f, PageKit.Circle, rim);
                PageKit.Img(card.transform, "Medal", bx + 3f, 8f, 22f, 22f, PageKit.Circle, medal);
                PageKit.Txt(card.transform, "Place", bx + 3f, 8f, 22f, 22f, place.ToString(), 12f, Color.white,
                    FontStyles.Bold, TextAlignmentOptions.Center);
            }
            float avatarSize = first ? 32f : (i == 1 ? 28f : 24f);
            float avatarY = first ? 34f : (i == 1 ? 36f : 35f);
            Avatar(card.transform, (w - avatarSize) * 0.5f, avatarY, avatarSize, r, IsCurrentUser(r), true);
            float nameY = avatarY + avatarSize + 2f;
            TextMeshProUGUI name = PageKit.Txt(card.transform, "Name", 4f, nameY, w - 8f, 18f,
                UserName(r), first ? 12.5f : 11.5f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
#if UNITY_6000_0_OR_NEWER
            name.textWrappingMode = TextWrappingModes.NoWrap;
#else
            name.enableWordWrapping = false;
#endif
            name.overflowMode = TextOverflowModes.Ellipsis;
            PageKit.Txt(card.transform, "Score", 4f, nameY + 19f, w - 8f, 16f, "#" + RankOf(r) + " · " + Score(r), 10.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);
        }

        private void Row(RectTransform parent, CloudSave.LbRow r, float y, bool me, string rankText = null)
        {
            Image card = PageKit.Card(parent, 24f, y, 342f, 54f, PageKit.Card16, me ? Soft : Color.white);
            PageKit.Txt(card.transform, "Rank", 8f, 0f, 40f, 54f, rankText ?? RankOf(r).ToString(), 15f, me ? Blue : GameTheme.Muted, FontStyles.Bold, TextAlignmentOptions.Center);
            Avatar(card.transform, 52f, 10f, 34f, r, me);
            TextMeshProUGUI name = PageKit.Txt(card.transform, "Name", 98f, 0f, 160f, 54f,
                UserName(r) + (me ? " · Bạn" : ""), 14.5f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
#if UNITY_6000_0_OR_NEWER
            name.textWrappingMode = TextWrappingModes.NoWrap;
#else
            name.enableWordWrapping = false;
#endif
            name.overflowMode = TextOverflowModes.Ellipsis;
            PageKit.Txt(card.transform, "Score", 230f, 0f, 100f, 54f, Score(r), 15f, me ? Blue : GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        }

        private static void Avatar(Transform parent, float x, float y, float size, CloudSave.LbRow r, bool me, bool probeStorage = false)
        {
            // Follow AvatarKit changes so a device/Google photo loaded after the board
            // is built replaces the temporary preset avatar automatically.
            if (me) { AvatarView.Create(parent, x, y, size, false, null); return; }
            string a = r.avatar ?? "";
            if (probeStorage)
            {
                string fallback = a.Length > 1 && a[0] == 'p' ? a : "p6";
                AvatarView view = AvatarView.CreateStatic(parent, x, y, size, fallback, null);
                CloudSave.LoadLeaderboardAvatar(r.user_id, view.SetRemotePhoto);
                return;
            }
            if (a.Length > 1 && a[0] == 'p') { AvatarView.CreateStatic(parent, x, y, size, a, null); return; }
            if (a == "c")
            {
                AvatarView view = AvatarView.CreateStatic(parent, x, y, size, "p6", null);
                CloudSave.LoadLeaderboardAvatar(r.user_id, view.SetRemotePhoto);
                return;
            }
            // others who use a photo: a coloured circle with their initial
            string nm = string.IsNullOrEmpty(r.name) ? "?" : r.name.Trim();
            int hash = 0;
            for (int i = 0; i < nm.Length; i++) hash = hash * 31 + nm[i];
            Color[] pal = { GameTheme.Hex(0x7BD6C8), GameTheme.Hex(0xC79BFF), GameTheme.Hex(0xFFB27A), GameTheme.Hex(0x8FB8FF), GameTheme.Hex(0xF4A6C0) };
            Image c = PageKit.Img(parent, "Initial", x, y, size, size, PageKit.Circle, pal[Mathf.Abs(hash) % pal.Length]);
            PageKit.Txt(c.transform, "Letter", 0f, 0f, size, size, nm.Substring(0, 1).ToUpperInvariant(), 15f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
        }

        private static bool IsCurrentUser(CloudSave.LbRow row)
        {
            return row != null && !string.IsNullOrEmpty(row.user_id)
                && string.Equals(row.user_id, CloudSave.UserId, StringComparison.OrdinalIgnoreCase);
        }

        private static string UserName(CloudSave.LbRow row)
        {
            if (row == null) return "User(?)";
            string id = row.user_id;
            string suffix = PageKit.PlayerIdSuffixFor(id);
            string defaultName = "Người chơi " + suffix;
            string name = row.name != null ? row.name.Trim() : "";
            if (string.IsNullOrEmpty(name) || name == "Người chơi" || name == defaultName)
                return "User(QD-" + suffix + ")";
            return name;
        }

        private static string Short(string s, int max)
        {
            if (string.IsNullOrEmpty(s)) return "Người chơi";
            return s.Length <= max ? s : s.Substring(0, max - 1) + "…";
        }
    }
}
