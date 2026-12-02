using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>The "Thành tích" tab (Figma "Bộ sưu tập thành tựu"): unlocked badges as cards, the closest locked ones with progress.</summary>
    public class AchievementPanel
    {
        public Sprite IconRocket, IconPlanet, IconLoop, IconCheck, IconStar, IconRoute, IconTrophy, IconMedal, IconFlag, IconRadar, IconHammer, IconGift, IconLock;

        public bool Full;   // detail page: every badge as a row (done and still to do)
        public System.Action<string, string> CelebrateReward;
        private float _viewH = 538f;
        private RectTransform _root, _content;
        private TextMeshProUGUI _summary;
        private string _sig = "";

        private static readonly Color Soft = GameTheme.Hex(0xD5F2FA);
        private static readonly Color Green = GameTheme.Hex(0x3E9C80);
        private static readonly Color Gold = GameTheme.Hex(0xE9A62B);

        public void Build(RectTransform root)
        {
            Build(root, 190f, 214f, 538f);
        }

        public void Build(RectTransform root, float summaryY, float viewY, float viewH)
        {
            _root = root;
            _viewH = viewH;
            _summary = PageKit.Txt(root, "Summary", 24f, summaryY, 342f, 16f, "", 11.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _summary.characterSpacing = 1.2f;

            RectTransform view = PageKit.Rect(root, "View", 0f, viewY, 390f, viewH);
            view.gameObject.AddComponent<RectMask2D>();
            Image catcher = view.gameObject.AddComponent<Image>();
            catcher.color = new Color(1f, 1f, 1f, 0f);
            catcher.raycastTarget = true;
            _content = PageKit.Rect(view, "Content", 0f, 0f, 390f, viewH);
            ScrollRect sr = view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = view;
            sr.content = _content;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30f;
            Refresh(true);
        }

        private Sprite IconOf(AchievementSystem.Icon k)
        {
            switch (k)
            {
                case AchievementSystem.Icon.Rocket: return IconRocket;
                case AchievementSystem.Icon.Loop: return IconLoop;
                case AchievementSystem.Icon.Check: return IconCheck;
                case AchievementSystem.Icon.Star: return IconStar;
                case AchievementSystem.Icon.Planet: return IconPlanet;
                case AchievementSystem.Icon.Route: return IconRoute;
                case AchievementSystem.Icon.Trophy: return IconTrophy;
                case AchievementSystem.Icon.Medal: return IconMedal;
                case AchievementSystem.Icon.Flag: return IconFlag;
                case AchievementSystem.Icon.Radar: return IconRadar;
                case AchievementSystem.Icon.Hammer: return IconHammer;
                default: return IconGift;
            }
        }

        public void Refresh(bool force)
        {
            if (_root == null) return;
            AchievementSystem.Snapshot s = AchievementSystem.Now();
            int unlocked = AchievementSystem.UnlockedCount(s);
            _summary.text = unlocked + " / " + AchievementSystem.All.Length + " HUY HIỆU ĐÃ MỞ";

            string sig = "";
            for (int i = 0; i < AchievementSystem.All.Length; i++)
                sig += AchievementSystem.Progress(AchievementSystem.All[i], s) + (AchievementSystem.Claimed(i) ? "c" : "") + "|";
            if (!force && sig == _sig) return;
            _sig = sig;
            Rebuild(s);
        }

        private void Rebuild(AchievementSystem.Snapshot s)
        {
            for (int i = _content.childCount - 1; i >= 0; i--) Object.Destroy(_content.GetChild(i).gameObject);
            if (Full) { RebuildFull(s); return; }

            List<int> done = new List<int>();
            List<int> todo = new List<int>();
            for (int i = 0; i < AchievementSystem.All.Length; i++)
            {
                if (AchievementSystem.Unlocked(AchievementSystem.All[i], s)) done.Add(i); else todo.Add(i);
            }
            // closest to done first
            todo.Sort((a, b) =>
            {
                float pa = AchievementSystem.Progress(AchievementSystem.All[a], s) / (float)AchievementSystem.All[a].Target;
                float pb = AchievementSystem.Progress(AchievementSystem.All[b], s) / (float)AchievementSystem.All[b].Target;
                return pb.CompareTo(pa);
            });
            // claimable first among the unlocked
            done.Sort((a, b) => AchievementSystem.CanClaim(b, s).CompareTo(AchievementSystem.CanClaim(a, s)));

            float y = 6f;
            PageKit.Txt(_content, "H1", 24f, y, 220f, 28f, "Đã chinh phục", 19f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(_content, "H1r", 226f, y, 140f, 28f, done.Count + " huy hiệu", 12.5f, GameTheme.Hex(0x087B9F), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            y += 38f;

            if (done.Count == 0)
            {
                PageKit.Txt(_content, "Empty", 24f, y, 342f, 40f, "Chưa có huy hiệu nào. Chơi vài màn để mở huy hiệu đầu tiên!", 13f,
                    GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.TopLeft, true);
                y += 52f;
            }
            else
            {
                float cw = 167f, ch = 164f;
                for (int n = 0; n < done.Count; n++)
                {
                    int idx = done[n];
                    AchievementSystem.Def d = AchievementSystem.All[idx];
                    float x = 24f + (n % 2) * (cw + 8f);
                    float cy = y + (n / 2) * (ch + 12f);
                    bool claimed = AchievementSystem.Claimed(idx);
                    Image card = PageKit.Card(_content, x, cy, cw, ch, PageKit.Card16, claimed ? Color.white : GameTheme.Hex(0xF1FAFD));
                    PageKit.Img(card.transform, "Circle", cw * 0.5f - 30f, 14f, 60f, 60f, PageKit.Circle, Soft);
                    Sprite ic = IconOf(d.Icon);
                    bool multi = d.Icon == AchievementSystem.Icon.Rocket;
                    PageKit.Img(card.transform, "Icon", cw * 0.5f - 17f, 27f, 34f, 34f, ic != null ? ic : PageKit.Circle, multi ? Color.white : GameTheme.Accent).preserveAspect = true;
                    PageKit.Txt(card.transform, "Name", 6f, 80f, cw - 12f, 22f, d.Title, 14.5f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
                    PageKit.Txt(card.transform, "Desc", 8f, 102f, cw - 16f, 18f, d.Desc, 11f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Top, true);
                    if (claimed)
                        PageKit.Txt(card.transform, "Got", 6f, 134f, cw - 12f, 20f, "Đã nhận +" + d.Coins + " xu", 12f, Green, FontStyles.Bold, TextAlignmentOptions.Center);
                    else
                    {
                        PageKit.Img(card.transform, "BtnShadow", 20f, 134f + 3f, cw - 40f, 26f, PageKit.Card12, GameTheme.Hex(0x0F7FA3));
                        Image b = PageKit.Img(card.transform, "Btn", 20f, 134f, cw - 40f, 26f, PageKit.Card12, GameTheme.Accent);
                        PageKit.Txt(b.transform, "Label", 0f, 0f, cw - 40f, 26f, "Nhận +" + d.Coins + " xu", 12f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
                        int captured = idx;
                        PageKit.Btn(b, delegate { Claim(captured); });
                    }
                }
                y += ((done.Count + 1) / 2) * (ch + 12f);
            }

            y += 8f;
            PageKit.Txt(_content, "H2", 24f, y, 342f, 28f, "Sắp đạt được", 19f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            y += 38f;
            int shown = Mathf.Min(4, todo.Count);
            for (int n = 0; n < shown; n++)
            {
                AchievementSystem.Def d = AchievementSystem.All[todo[n]];
                int p = AchievementSystem.Progress(d, s);
                Image card = PageKit.Card(_content, 24f, y, 342f, 92f, PageKit.Card16, Color.white);
                PageKit.Txt(card.transform, "Name", 16f, 12f, 220f, 22f, d.Title, 15f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                PageKit.Txt(card.transform, "Count", 226f, 12f, 100f, 22f, p + " / " + d.Target, 13f, GameTheme.Hex(0x087B9F), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
                PageKit.Img(card.transform, "Track", 16f, 42f, 310f, 8f, PageKit.Card12, GameTheme.Hex(0xD3DEE3));
                float frac = Mathf.Clamp01(p / (float)d.Target);
                if (frac > 0f) PageKit.Img(card.transform, "Fill", 16f, 42f, Mathf.Max(10f, 310f * frac), 8f, PageKit.Card12, GameTheme.Accent);
                PageKit.Txt(card.transform, "Desc", 16f, 58f, 230f, 20f, d.Desc, 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
                PageKit.Txt(card.transform, "Reward", 226f, 58f, 100f, 20f, "+" + d.Coins + " xu", 12.5f, Gold, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
                y += 92f + 12f;
            }
            if (todo.Count > shown)
            {
                PageKit.Txt(_content, "More", 24f, y + 4f, 342f, 18f, (todo.Count - shown) + " huy hiệu khác đang chờ được khám phá.", 12f,
                    GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);
                y += 30f;
            }
            _content.sizeDelta = new Vector2(390f, Mathf.Max(_viewH, y + 24f));
        }

        // ---- detail page: every badge, the ones to do first
        private void RebuildFull(AchievementSystem.Snapshot s)
        {
            List<int> done = new List<int>();
            List<int> todo = new List<int>();
            for (int i = 0; i < AchievementSystem.All.Length; i++)
            {
                if (AchievementSystem.Unlocked(AchievementSystem.All[i], s)) done.Add(i); else todo.Add(i);
            }
            todo.Sort((a, b) =>
            {
                float pa = AchievementSystem.Progress(AchievementSystem.All[a], s) / (float)AchievementSystem.All[a].Target;
                float pb = AchievementSystem.Progress(AchievementSystem.All[b], s) / (float)AchievementSystem.All[b].Target;
                return pb.CompareTo(pa);
            });
            done.Sort((a, b) => AchievementSystem.CanClaim(b, s).CompareTo(AchievementSystem.CanClaim(a, s)));

            float y = 6f;
            y = Section(y, "Đã đạt được", done.Count, done, s, true);
            y = Section(y + 6f, "Cần hoàn thành", todo.Count, todo, s, false);
            _content.sizeDelta = new Vector2(390f, Mathf.Max(_viewH, y + 24f));
        }

        private float Section(float y, string title, int count, List<int> items, AchievementSystem.Snapshot s, bool done)
        {
            PageKit.Txt(_content, "H", 24f, y, 220f, 28f, title, 19f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(_content, "Hr", 226f, y, 140f, 28f, count + " huy hiệu", 12.5f, done ? Green : GameTheme.Hex(0x087B9F), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            y += 36f;
            if (items.Count == 0)
            {
                PageKit.Txt(_content, "Empty", 24f, y, 342f, 20f, done ? "Chưa có huy hiệu nào, cố lên!" : "Bạn đã hoàn thành tất cả. Tuyệt vời!", 12.5f,
                    GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
                return y + 30f;
            }
            for (int n = 0; n < items.Count; n++)
            {
                int idx = items[n];
                AchievementSystem.Def d = AchievementSystem.All[idx];
                int p = AchievementSystem.Progress(d, s);
                bool claimed = AchievementSystem.Claimed(idx);
                Image card = PageKit.Card(_content, 24f, y, 342f, 80f, PageKit.Card16, done ? Color.white : Color.white);
                Transform c = card.transform;
                PageKit.Img(c, "Circle", 14f, 16f, 48f, 48f, PageKit.Circle, done ? Soft : GameTheme.Hex(0xE3EAED));
                Sprite ic = done ? IconOf(d.Icon) : IconLock;
                bool multi = done && d.Icon == AchievementSystem.Icon.Rocket;
                Color tint = multi ? Color.white : (done ? GameTheme.Accent : GameTheme.Hex(0x9BB0B6));
                PageKit.Img(c, "Icon", 25f, 27f, 26f, 26f, ic != null ? ic : PageKit.Circle, tint).preserveAspect = true;
                PageKit.Txt(c, "Name", 74f, 12f, 170f, 22f, d.Title, 15f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                PageKit.Txt(c, "Desc", 74f, 34f, 250f, 18f, d.Desc, 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
                if (done)
                {
                    if (claimed)
                        PageKit.Txt(c, "Got", 236f, 12f, 92f, 22f, "Đã nhận", 12.5f, Green, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
                    else
                    {
                        PageKit.Img(c, "BtnShadow", 232f, 13f + 3f, 96f, 26f, PageKit.Card12, GameTheme.Hex(0x0F7FA3));
                        Image b = PageKit.Img(c, "Btn", 232f, 13f, 96f, 26f, PageKit.Card12, GameTheme.Accent);
                        PageKit.Txt(b.transform, "Label", 0f, 0f, 96f, 26f, "Nhận +" + d.Coins, 12f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
                        int captured = idx;
                        PageKit.Btn(b, delegate { Claim(captured); });
                    }
                    PageKit.Txt(c, "Reward", 74f, 56f, 250f, 18f, claimed ? "Đã hoàn thành" : "Hoàn thành · thưởng +" + d.Coins + " xu", 11.5f,
                        claimed ? Green : Gold, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                }
                else
                {
                    PageKit.Txt(c, "Count", 236f, 12f, 92f, 22f, p + " / " + d.Target, 12.5f, GameTheme.Hex(0x087B9F), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
                    PageKit.Img(c, "Track", 74f, 60f, 254f, 7f, PageKit.Card12, GameTheme.Hex(0xD3DEE3));
                    float frac = Mathf.Clamp01(p / (float)d.Target);
                    if (frac > 0f) PageKit.Img(c, "Fill", 74f, 60f, Mathf.Max(9f, 254f * frac), 7f, PageKit.Card12, GameTheme.Accent);
                }
                y += 80f + 10f;
            }
            return y;
        }

        private void Claim(int index)
        {
            if (!AchievementSystem.Claim(index)) return;
            AchievementSystem.Def d = AchievementSystem.All[index];
            if (CelebrateReward != null) CelebrateReward("Huy hiệu mới được nhận!", "+" + d.Coins + " xu");
        }
    }
}
