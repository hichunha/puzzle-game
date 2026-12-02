using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>"Nhật ký nhiệm vụ" page (Figma "Nhiệm vụ hằng ngày"). Built by AppShell into its page.</summary>
    public class QuestScreen : MonoBehaviour
    {
        public Sprite IconRoute, IconFlag, IconLoop, IconStar, IconRadar, IconGift, IconArrow;
        public System.Action OpenCheckIn;
        public Sprite IconRocket, IconPlanet, IconCheck, IconTrophy, IconMedal, IconHammer, IconLock;

        private RectTransform _questRoot, _achRoot;
        private readonly AchievementPanel _ach = new AchievementPanel();
        private Image _segQuest, _segAch, _segDot;
        private TextMeshProUGUI _segQuestText, _segAchText;
        private bool _showAch;

        private RectTransform _design;
        private RectTransform _list;
        private TextMeshProUGUI _name, _hearts, _coins, _timer;
        private string _sig = "";
        private RectTransform _view;
        private TextMeshProUGUI _bnTitle, _bnSub;
        private Image _bnDot;
        private float _clock;

        public void Build(RectTransform design)
        {
            _design = design;
            PageKit.Header(design, 52f, out _name, out _hearts, out _coins);
            PageKit.Txt(design, "Title", 24f, 96f, 342f, 34f, "Nhiệm vụ & thành tích", 25f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            BuildTabs(design);
            _questRoot = PageKit.Rect(design, "QuestTab", 0f, 0f, 390f, 844f);
            _achRoot = PageKit.Rect(design, "AchTab", 0f, 0f, 390f, 844f);
            _timer = PageKit.Txt(_questRoot, "Timer", 24f, 190f, 342f, 16f, "", 11f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _timer.characterSpacing = 1.5f;

            PageKit.Img(_questRoot, "BannerBorder", 22.5f, 208.5f, 345f, 63f, PageKit.Card16, GameTheme.Border);
            Image banner = PageKit.Img(_questRoot, "Banner", 24f, 210f, 342f, 60f, PageKit.Card16, GameTheme.Hex(0xD6EEF7));
            PageKit.Btn(banner, delegate { if (OpenCheckIn != null) OpenCheckIn(); });
            PageKit.Img(banner.transform, "Icon", 16f, 14f, 32f, 32f, IconGift != null ? IconGift : IconRadar, GameTheme.Accent);
            _bnTitle = PageKit.Txt(banner.transform, "Title", 62f, 9f, 230f, 22f, "Điểm danh hôm nay", 15f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _bnSub = PageKit.Txt(banner.transform, "Sub", 62f, 31f, 230f, 20f, "", 12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _bnDot = PageKit.Img(banner.transform, "Dot", 302f, 8f, 10f, 10f, PageKit.Circle, GameTheme.Danger);
            PageKit.Img(banner.transform, "Arrow", 304f, 18f, 24f, 24f, IconArrow != null ? IconArrow : PageKit.Circle, GameTheme.Hex(0x087B9F));

            // scrolling list of quests below the banner
            _view = PageKit.Rect(_questRoot, "View", 0f, 286f, 390f, 466f);
            _view.gameObject.AddComponent<RectMask2D>();
            Image catcher = _view.gameObject.AddComponent<Image>();
            catcher.color = new Color(1f, 1f, 1f, 0f);
            catcher.raycastTarget = true;
            _list = PageKit.Rect(_view, "List", 0f, 0f, 390f, 466f);
            ScrollRect sr = _view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = _view;
            sr.content = _list;
            sr.horizontal = false;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30f;
            _ach.IconRocket = IconRocket; _ach.IconPlanet = IconPlanet; _ach.IconLoop = IconLoop; _ach.IconCheck = IconCheck;
            _ach.IconStar = IconStar; _ach.IconRoute = IconRoute; _ach.IconTrophy = IconTrophy; _ach.IconMedal = IconMedal;
            _ach.IconFlag = IconFlag; _ach.IconRadar = IconRadar; _ach.IconHammer = IconHammer; _ach.IconGift = IconGift;
            _ach.CelebrateReward = (title, reward) => RewardCelebration.Play(_design, title, reward);
            _ach.Build(_achRoot);
            ShowTab(false);
            RefreshAll(true);
        }

        private void BuildTabs(RectTransform design)
        {
            PageKit.Card(design, 24f, 138f, 342f, 40f, PageKit.Card12, Color.white);
            _segQuest = PageKit.Img(design, "SegQuest", 27f, 141f, 167f, 34f, PageKit.Card12, GameTheme.Accent);
            _segAch = PageKit.Img(design, "SegAch", 196f, 141f, 167f, 34f, PageKit.Card12, Color.clear);
            _segQuestText = PageKit.Txt(_segQuest.transform, "Label", 0f, 0f, 167f, 34f, "Nhiệm vụ", 14f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            _segAchText = PageKit.Txt(_segAch.transform, "Label", 0f, 0f, 167f, 34f, "Thành tích", 14f, GameTheme.Muted, FontStyles.Bold, TextAlignmentOptions.Center);
            PageKit.Btn(_segQuest, delegate { ShowTab(false); });
            PageKit.Btn(_segAch, delegate { ShowTab(true); });
            _segDot = PageKit.Img(_segAch.transform, "Dot", 128f, 5f, 9f, 9f, PageKit.Circle, GameTheme.Danger);
        }

        private void ShowTab(bool ach)
        {
            _showAch = ach;
            _questRoot.gameObject.SetActive(!ach);
            _achRoot.gameObject.SetActive(ach);
            _segQuest.color = ach ? Color.clear : GameTheme.Accent;
            _segAch.color = ach ? GameTheme.Accent : Color.clear;
            Color inactiveTab = GameTheme.Hex(0xB4C9D7);
            _segQuestText.color = ach ? inactiveTab : Color.white;
            _segAchText.color = ach ? Color.white : inactiveTab;
            if (ach) _ach.Refresh(true);
        }

        private void OnEnable()
        {
            QuestSystem.Changed += OnChanged;
            AchievementSystem.Changed += OnChanged;
            CoinWallet.Changed += OnChanged;
            if (_design != null) RefreshAll(true);
        }

        private void OnDisable()
        {
            QuestSystem.Changed -= OnChanged;
            AchievementSystem.Changed -= OnChanged;
            CoinWallet.Changed -= OnChanged;
        }

        private void OnChanged()
        {
            if (_design != null) RefreshAll(false);
        }

        private void Update()
        {
            _clock += Time.unscaledDeltaTime;
            if (_clock < 0.5f) return;
            _clock = 0f;
            RefreshAll(false);
        }

        private void RefreshAll(bool force)
        {
            if (_design == null) return;
            PageKit.RefreshHeader(_name, _hearts, _coins);
            _segDot.gameObject.SetActive(AchievementSystem.ClaimableCount() > 0);
            if (_showAch) { _ach.Refresh(force); return; }
            int s = QuestSystem.SecondsToReset;
            _timer.text = "LÀM MỚI SAU " + (s / 3600).ToString("D2") + ":" + ((s / 60) % 60).ToString("D2") + ":" + (s % 60).ToString("D2");

            QuestSystem.EnsureDay();
            QuestSystem.Quest[] qs = QuestSystem.Today();
            bool ci = CheckInSystem.CanClaim;
            _bnSub.text = ci ? "Nhận " + CheckInSystem.Next.Label + " · ngày " + (CheckInSystem.NextIndex + 1) + "/7"
                             : "Đã nhận · chuỗi " + CheckInSystem.Streak + "/7 ngày";
            _bnDot.gameObject.SetActive(ci);
            string sig = QuestSystem.CoinsClaimedToday + "|" + CoinWallet.Coins + "|" + QuestSystem.BonusClaimed;
            for (int i = 0; i < qs.Length; i++)
                sig += "|" + QuestSystem.Progress(qs[i]) + (QuestSystem.Claimed(qs[i]) ? "c" : "");
            if (!force && sig == _sig) return;
            _sig = sig;
            BuildCards(qs);
        }

        private Sprite IconOf(QuestSystem.Kind k)
        {
            switch (k)
            {
                case QuestSystem.Kind.Dots: return IconRoute;
                case QuestSystem.Kind.Wins: return IconFlag;
                case QuestSystem.Kind.Loops: return IconLoop;
                default: return IconStar;
            }
        }

        private void BuildCards(QuestSystem.Quest[] qs)
        {
            for (int i = _list.childCount - 1; i >= 0; i--) Destroy(_list.GetChild(i).gameObject);

            float y = 8f;
            for (int i = 0; i < qs.Length; i++)
            {
                QuestSystem.Quest q = qs[i];
                int p = QuestSystem.Progress(q);
                bool claimed = QuestSystem.Claimed(q);
                bool done = p >= q.Target;
                bool claimable = done && !claimed;
                float h = claimable ? 148f : 117f;

                Image card = PageKit.Card(_list, 24f, y, 342f, h, PageKit.Card16, Color.white);
                RectTransform c = card.rectTransform;

                PageKit.Img(c, "Tile", 14f, 14f, 44f, 44f, PageKit.Card12, GameTheme.Hex(0xD8EEF6));
                PageKit.Img(c, "Icon", 22f, 22f, 28f, 28f, IconOf(q.Kind), GameTheme.Accent);
                TextMeshProUGUI titleText = PageKit.Txt(c, "Title", 70f, 14f, 150f, 22f, q.Title, 15.5f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 11f;
                titleText.fontSizeMax = 15.5f;
                PageKit.Txt(c, "Sub", 70f, 38f, 245f, 18f, p + " / " + q.Target + " " + q.Unit, 12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
                PageKit.Img(c, "RewardChip", 226f, 13f, 102f, 27f, PageKit.Card12, GameTheme.Hex(0xE6F5FA));
                TextMeshProUGUI rewardText = PageKit.Txt(c, "Reward", 230f, 14f, 94f, 24f, q.RewardText, 14f, GameTheme.Accent, FontStyles.Bold, TextAlignmentOptions.Center);
                rewardText.enableAutoSizing = true;
                rewardText.fontSizeMin = 10f;
                rewardText.fontSizeMax = 14f;

                // progress bar
                PageKit.Img(c, "Track", 14f, 74f, 314f, 8f, PageKit.Card12, GameTheme.Hex(0xD3DEE3));
                float frac = Mathf.Clamp01(p / (float)q.Target);
                if (frac > 0f) PageKit.Img(c, "Fill", 14f, 74f, Mathf.Max(10f, 314f * frac), 8f, PageKit.Card12, GameTheme.Accent);

                Color green = GameTheme.Hex(0x3E9C80);
                if (claimable)
                {
                    PageKit.Txt(c, "Status", 14f, 107f, 190f, 18f, "Đã hoàn thành", 12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
                    PageKit.Img(c, "BtnShadow", 206f, 99f, 122f, 40f, PageKit.Card12, GameTheme.Hex(0x0F7FA3));
                    Image btn = PageKit.Img(c, "Btn", 206f, 96f, 122f, 40f, PageKit.Card12, GameTheme.Accent);
                    string buttonText = q.HelperAmount > 0 ? q.RewardText : "Nhận " + q.RewardText.TrimStart('+');
                    TextMeshProUGUI label = PageKit.Txt(btn.transform, "Label", 4f, 0f, 114f, 40f, buttonText, 13f, Color.white,
                        FontStyles.Bold, TextAlignmentOptions.Center);
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 9.5f;
                    label.fontSizeMax = 13f;
                    QuestSystem.Quest captured = q;
                    PageKit.Btn(btn, delegate { ClaimQuest(captured); });
                }
                else if (claimed)
                {
                    PageKit.Txt(c, "Status", 14f, 92f, 190f, 18f, "Đã nhận thưởng", 12.5f, green, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
                    PageKit.Txt(c, "Right", 218f, 92f, 110f, 18f, "Hoàn tất", 12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
                }
                else
                {
                    PageKit.Txt(c, "Status", 14f, 92f, 190f, 18f, "Đang thực hiện", 12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
                    PageKit.Txt(c, "Right", 218f, 92f, 110f, 18f, "Cố lên, " + PageKit.PlayerName + "!", 12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
                }
                y += h + 14f;
            }

            // bonus for finishing all three
            int claimedNum = QuestSystem.ClaimedCount();
            bool canBonus = QuestSystem.CanClaimBonus;
            bool bonusDone = QuestSystem.BonusClaimed;
            Image bc = PageKit.Card(_list, 24f, y, 342f, 72f, PageKit.Card16, canBonus ? GameTheme.Hex(0xD6EEF7) : Color.white);
            PageKit.Img(bc.transform, "Icon", 16f, 18f, 36f, 36f, IconGift != null ? IconGift : IconStar, bonusDone ? GameTheme.Hex(0x3E9C80) : GameTheme.Accent);
            PageKit.Txt(bc.transform, "Title", 66f, 12f, 200f, 22f, "Thưởng hoàn thành cả 3", 15f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(bc.transform, "Sub", 66f, 36f, 200f, 20f, bonusDone ? "Đã nhận +" + QuestSystem.BonusCoins + " xu" : claimedNum + " / 3 nhiệm vụ đã nhận", 12.5f,
                bonusDone ? GameTheme.Hex(0x3E9C80) : GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            if (canBonus)
            {
                PageKit.Img(bc.transform, "BtnShadow", 226f, 20f, 100f, 36f, PageKit.Card12, GameTheme.Hex(0x0F7FA3));
                Image bb = PageKit.Img(bc.transform, "Btn", 226f, 17f, 100f, 36f, PageKit.Card12, GameTheme.Accent);
                PageKit.Txt(bb.transform, "Label", 0f, 0f, 100f, 36f, "Nhận +" + QuestSystem.BonusCoins, 13.5f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
                PageKit.Btn(bb, ClaimBonus);
            }
            else if (!bonusDone)
                PageKit.Txt(bc.transform, "Reward", 226f, 24f, 100f, 24f, "+" + QuestSystem.BonusCoins + " xu", 15f, GameTheme.Accent, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            y += 72f + 20f;
            _list.sizeDelta = new Vector2(390f, Mathf.Max(466f, y));
        }

        private void ClaimQuest(QuestSystem.Quest quest)
        {
            if (!QuestSystem.Claim(quest)) return;
            RewardCelebration.Play(_design, "Nhiệm vụ hoàn thành!", quest.RewardText);
        }

        private void ClaimBonus()
        {
            if (!QuestSystem.ClaimBonus()) return;
            RewardCelebration.Play(_design, "Hoàn thành cả 3 nhiệm vụ!", "+" + QuestSystem.BonusCoins + " xu thưởng");
        }
    }
}
