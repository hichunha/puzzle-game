using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>"7 ngày giữa các vì sao": daily check-in calendar (Figma "Lịch quà đăng nhập"). Shown in the Sự kiện tab.</summary>
    public class CheckInScreen : MonoBehaviour
    {
        public Sprite IconCheck, IconGift, IconHammer, IconUndo, IconMoves, IconLock, IconTrophy, IconArrow;
        public System.Action OpenLeaderboard;

        private RectTransform _design;
        private RectTransform _grid;
        private TextMeshProUGUI _hName, _hHearts, _hCoins, _sub, _footer;
        private string _sig = "";
        private float _clock;
        private float _pop;
        private int _popIndex = -1;

        private static readonly Color Green = GameTheme.Hex(0x3E9C80);
    private static readonly Color Soft = GameTheme.Hex(0xD6EEF7);

        public void Build(RectTransform design)
        {
            _design = design;
            PageKit.Header(design, 52f, out _hName, out _hHearts, out _hCoins);
            PageKit.Txt(design, "Title", 24f, 100f, 342f, 34f, "7 ngày giữa các vì sao", 24f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _sub = PageKit.Txt(design, "Sub", 24f, 134f, 342f, 16f, "", 11.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _sub.characterSpacing = 1.2f;
            PageKit.Txt(design, "Desc", 24f, 160f, 342f, 44f, "Mỗi lần ghé trạm là một món quà. Điểm danh đủ 7 ngày để mở khoang đặc biệt!",
                13.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.TopLeft, true);
            _grid = PageKit.Rect(design, "Grid", 0f, 0f, 390f, 844f);

            // leaderboard banner
            PageKit.Img(design, "LbBorder", 22.5f, 662.5f, 345f, 63f, PageKit.Card16, GameTheme.Border);
            Image lb = PageKit.Img(design, "LbBanner", 24f, 664f, 342f, 60f, PageKit.Card16, GameTheme.Hex(0xFFF1D1));
            PageKit.Btn(lb, delegate { if (OpenLeaderboard != null) OpenLeaderboard(); });
            PageKit.Img(lb.transform, "Badge", 12f, 10f, 40f, 40f, PageKit.Circle, Color.white);
            PageKit.Img(lb.transform, "Icon", 20f, 18f, 24f, 24f, IconTrophy != null ? IconTrophy : PageKit.Circle, GameTheme.Hex(0xE9A62B));
            PageKit.Txt(lb.transform, "T", 62f, 8f, 230f, 22f, "Bảng xếp hạng sự kiện", 14.5f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(lb.transform, "S", 62f, 30f, 230f, 20f, "Xem bạn đứng thứ mấy theo ải & sao", 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            PageKit.Img(lb.transform, "Arr", 300f, 18f, 24f, 24f, IconArrow != null ? IconArrow : PageKit.Circle, GameTheme.Hex(0x087B9F));
            Refresh(true);
        }

        private void OnEnable()
        {
            CheckInSystem.Changed += OnChanged;
            if (_design != null) Refresh(true);
        }

        private void OnDisable()
        {
            CheckInSystem.Changed -= OnChanged;
        }

        private void OnChanged()
        {
            _popIndex = CheckInSystem.NextIndex - 1;
            _pop = 1f;
            if (_design != null) Refresh(true);
        }

        private void Update()
        {
            _clock += Time.unscaledDeltaTime;
            if (_clock >= 0.5f)
            {
                _clock = 0f;
                Refresh(false);
            }
        }

        private Sprite IconOf(CheckInSystem.Reward r)
        {
            if (r.Coins > 0 && r.HelperAmount > 0) return IconGift;
            if (r.Coins > 0) return PageKit.Coin;
            switch (r.Helper)
            {
                case LevelGen.Core.Booster.Hammer: return IconHammer;
                case LevelGen.Core.Booster.Undo: return IconUndo;
                default: return IconMoves;
            }
        }

        private void Refresh(bool force)
        {
            if (_design == null) return;
            PageKit.RefreshHeader(_hName, _hHearts, _hCoins);
            int streak = CheckInSystem.Streak;
            bool can = CheckInSystem.CanClaim;
            int idx = CheckInSystem.NextIndex;
            int s = CheckInSystem.SecondsToNext;
            _sub.text = "CHUỖI ĐĂNG NHẬP · NGÀY " + Mathf.Max(1, can ? idx + 1 : streak);
            string sig = streak + "|" + can + "|" + CoinWallet.Coins;
            if (_footer != null)
            {
                string tail = can ? "Quà hôm nay đang chờ bạn" : "Quà mới sau " + (s / 3600).ToString("D2") + ":" + ((s / 60) % 60).ToString("D2") + ":" + (s % 60).ToString("D2");
                _footer.text = "Số dư " + CoinWallet.Coins + " xu · " + tail;
            }
            if (!force && sig == _sig) return;
            _sig = sig;
            BuildGrid(streak, can, idx);
        }

        private void BuildGrid(int streak, bool can, int idx)
        {
            for (int i = _grid.childCount - 1; i >= 0; i--) Destroy(_grid.GetChild(i).gameObject);
            _footer = null;

            float cw = 107f, ch = 100f, gap = 10.5f;
            for (int d = 0; d < 6; d++)
            {
                int col = d % 3, row = d / 3;
                float x = 24f + col * (cw + gap);
                float y = 222f + row * (ch + 12f);
                bool claimed = d < streak && !(can && d >= idx);
                bool today = can && d == idx;
                DayCell(x, y, cw, ch, d, claimed, today);
            }

            // day 7: the special compartment
            CheckInSystem.Reward r7 = CheckInSystem.Rewards[6];
            bool c7 = 6 < streak && !(can && idx == 6);
            bool t7 = can && idx == 6;
            float y7 = 450f;
            Image b7 = PageKit.Card(_grid, 24f, y7, 342f, 72f, PageKit.Card16, t7 ? Soft : (c7 ? Color.white : Soft), true);
            PageKit.Img(b7.transform, "Icon", 18f, 18f, 36f, 36f, c7 ? IconCheck : IconGift, c7 ? Green : GameTheme.Dark);
            PageKit.Txt(b7.transform, "Title", 70f, 12f, 220f, 22f, "Ngày 7 · Khoang bí mật", 15f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(b7.transform, "Sub", 70f, 36f, 220f, 20f, r7.Detail, 12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            if (!c7 && !t7) PageKit.Img(b7.transform, "Lock", 300f, 24f, 24f, 24f, IconLock != null ? IconLock : PageKit.Circle, GameTheme.Hex(0xB4CAD7));
            if (t7) PageKit.Txt(b7.transform, "Today", 250f, 26f, 76f, 20f, "HÔM NAY", 11f, GameTheme.Hex(0x75D8E5), FontStyles.Bold, TextAlignmentOptions.MidlineRight);

            // claim button
            CheckInSystem.Reward nr = CheckInSystem.Next;
            Color shadow = can ? GameTheme.Hex(0x0F7FA3) : GameTheme.Hex(0xA9BBC1);
            PageKit.Img(_grid, "BtnShadow", 24f, y7 + 72f + 21f + 4f, 342f, 54f, PageKit.Card16, shadow);
            Image btn = PageKit.Img(_grid, "Btn", 24f, y7 + 72f + 21f, 342f, 54f, PageKit.Card16, can ? GameTheme.Accent : GameTheme.Hex(0xBFD0D6));
            string label = can ? "Nhận quà ngày " + (idx + 1) + " · " + nr.Label : "Hẹn gặp lại ngày mai";
            PageKit.Txt(btn.transform, "Label", 0f, 0f, 342f, 54f, label, 16f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            if (can) PageKit.Btn(btn, delegate { CheckInSystem.Claim(); });

            _footer = PageKit.Txt(_grid, "Footer", 24f, y7 + 72f + 21f + 72f, 342f, 18f, "", 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);
            Refresh(false);
        }

        private void DayCell(float x, float y, float w, float h, int d, bool claimed, bool today)
        {
            CheckInSystem.Reward r = CheckInSystem.Rewards[d];
            Image card;
            if (today)
            {
                PageKit.Img(_grid, "Glow", x - 3f, y - 3f, w + 6f, h + 6f, PageKit.Card16, new Color(0.12f, 0.72f, 0.82f, 0.55f));
                card = PageKit.Img(_grid, "Card", x, y, w, h, PageKit.Card16, GameTheme.Hex(0x1A5269));
                PageKit.Img(card.transform, "Inset", 1.5f, 1.5f, w - 3f, h - 3f, PageKit.Card16, GameTheme.Hex(0x204E68));
            }
            else card = PageKit.Card(_grid, x, y, w, h, PageKit.Card16, Color.white);
            Transform c = card.transform;
            Color head = today ? GameTheme.Hex(0x75D8E5) : GameTheme.Muted;
            PageKit.Txt(c, "Day", 0f, 10f, w, 18f, "Ngày " + (d + 1), 12f, head, FontStyles.Bold, TextAlignmentOptions.Center);

            float scale = (_pop > 0f && d == _popIndex) ? 1f + 0.25f * _pop : 1f;
            Sprite ico = claimed ? IconCheck : IconOf(r);
            Color ic = claimed ? Green : (r.Coins > 0 && r.HelperAmount == 0 ? Color.white : (today ? GameTheme.Accent : GameTheme.Muted));
            if (claimed)
            {
                PageKit.Img(c, "CheckBg", w * 0.5f - 15f, 34f, 30f, 30f, PageKit.Circle, new Color(Green.r, Green.g, Green.b, 0.22f));
                PageKit.Img(c, "Check", w * 0.5f - 10f, 39f, 20f, 20f, ico, GameTheme.Hex(0x70D8A8));
            }
            else
            {
                float s = 30f * scale;
                PageKit.Img(c, "Icon", w * 0.5f - s * 0.5f, 49f - s * 0.5f, s, s, ico, ic);
            }
            PageKit.Txt(c, "Label", 4f, 68f, w - 8f, 22f, claimed ? "Đã nhận" : r.Label, 13f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
        }
    }
}
