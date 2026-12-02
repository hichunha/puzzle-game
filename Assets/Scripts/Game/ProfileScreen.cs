using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>
    /// "Hồ sơ thuyền trưởng": avatar, name, stats, planet progress, Google account (login keeps the progress in the cloud),
    /// shortcuts to achievements / ranking and a name editor. Built in code, 390x844 design space, scrolls vertically.
    /// </summary>
    public class ProfileScreen : MonoBehaviour
    {
        public LevelSelectScreen Map;
        public AchievementPanel Detail;
        private RectTransform _detailRoot;
        private TextMeshProUGUI _achSub;
        public System.Action OpenLeaderboard;
        public Sprite IconAvatar, IconMedal, IconTrophy, IconGoogle, IconArrow, IconEdit, IconPlus;

        private const float ViewTop = 96f, ViewBottom = 752f;

        private RectTransform _content;
        private TextMeshProUGUI _hName, _hHearts, _hCoins;
        private TextMeshProUGUI _name, _sub;
        private TextMeshProUGUI[] _statValue = new TextMeshProUGUI[3];
        private TextMeshProUGUI _planetTitle, _planetRight, _planetNote;
        private Image _planetFill;
        private TextMeshProUGUI _accTitle, _accSub, _accMsg, _btnLabel;
        private Image _accIcon, _accBtn, _accBtnBorder, _googleG;
        private string _msg = "";
        private float _tick;

        // dialog
        private RectTransform _overlay;
        private RectTransform _deleteDataDialog;
        private TextMeshProUGUI _dTitle, _dBody, _dOkLabel, _dCancelLabel;
        private Image _dOk, _dCancel;
        private TMP_InputField _input;
        private Action<bool> _dialogDone;
        private bool _dialogInput;

        // music settings
        private RectTransform _musicDialog;
        private Slider _musicSlider;
        private TextMeshProUGUI _musicPercent;
        private RectTransform _helpDialog, _helpPagesRoot;
        private RectTransform[] _tutorialPages = new RectTransform[4];
        private TextMeshProUGUI _helpPageIndicator, _helpNextLabel;
        private Image _helpPrevButton;
        private TextMeshProUGUI _helpPrevLabel;
        private Button _helpPrevControl;
        private readonly List<TutorialDemo> _tutorialDemos = new List<TutorialDemo>();
        private float _tutorialClock;
        private int _tutorialPage;
        private HammerTutorial _hammerTutorial;
        private UndoTutorial _undoTutorial;

        private sealed class TutorialDemo
        {
            public sealed class Segment
            {
                public RectTransform Rect;
                public bool Horizontal;
                public float Length;
                public float Thickness;
            }

            public readonly List<Segment> Segments = new List<Segment>();
            public readonly List<Vector2> Points = new List<Vector2>();
            public readonly List<Image> Dots = new List<Image>();
            public readonly List<Color> DotColors = new List<Color>();
            public RectTransform Cursor;
            public float Delay;

            public void Animate(float clock)
            {
                if (Segments.Count == 0 || Points.Count < 2) return;
                const float segmentTime = 0.48f, drawTime = 0.41f, clearTime = 0.38f;
                float drawing = Segments.Count * segmentTime;
                float cycle = drawing + clearTime + 0.48f;
                float time = (clock + Delay) % cycle;

                for (int i = 0; i < Segments.Count; i++)
                {
                    Segment segment = Segments[i];
                    float local = time - i * segmentTime;
                    float progress = local <= 0f ? 0f : Mathf.Clamp01(local / drawTime);
                    segment.Rect.sizeDelta = segment.Horizontal
                        ? new Vector2(segment.Length * progress, segment.Thickness)
                        : new Vector2(segment.Thickness, segment.Length * progress);
                }

                float clear = Mathf.Clamp01((time - drawing) / clearTime);
                for (int i = 0; i < Dots.Count; i++)
                {
                    float scale = Mathf.Lerp(1f, 0.24f, clear);
                    Dots[i].rectTransform.localScale = new Vector3(scale, scale, 1f);
                    Color c = DotColors[i];
                    c.a = 1f - clear;
                    Dots[i].color = c;
                }

                Vector2 point;
                if (time < drawing)
                {
                    int segmentIndex = Mathf.Min(Segments.Count - 1, Mathf.FloorToInt(time / segmentTime));
                    float local = Mathf.Clamp01((time - segmentIndex * segmentTime) / drawTime);
                    point = Vector2.Lerp(Points[segmentIndex], Points[segmentIndex + 1], local);
                }
                else point = Points[Points.Count - 1];
                Cursor.anchoredPosition = new Vector2(point.x - 16f, -(point.y - 1f));
                float pulse = 1f + 0.10f * Mathf.Sin(time * 12f);
                Cursor.localScale = new Vector3(pulse, pulse, 1f);
                Cursor.gameObject.SetActive(time < drawing + 0.12f);
            }
        }

        private sealed class HammerTutorial
        {
            public RectTransform Hand;
            public Vector2 HammerPoint;
            public Vector2[] Targets;
            public CanvasGroup[] TargetGroups;

            public void Animate(float time)
            {
                const float actionTime = 1.7f;
                int action = Mathf.FloorToInt(time / actionTime) % TargetGroups.Length;
                float t = time % actionTime;
                Vector2 target = Targets[action];
                Vector2 point;
                if (t < 0.3f) point = HammerPoint;
                else if (t < 0.7f) point = Vector2.Lerp(HammerPoint, target, (t - 0.3f) / 0.4f);
                else if (t < 1.3f) point = target;
                else point = Vector2.Lerp(target, HammerPoint, Mathf.Clamp01((t - 1.3f) / 0.4f));

                Hand.anchoredPosition = new Vector2(point.x - 16f, -(point.y - 1f));
                bool pressing = (t >= 0.18f && t < 0.3f) || (t >= 0.7f && t < 0.92f);
                Hand.localScale = Vector3.one * (pressing ? 0.88f : 1f);

                for (int i = 0; i < TargetGroups.Length; i++)
                {
                    float alpha = 1f;
                    if (i == action && t >= 0.92f && t < 1.3f)
                        alpha = 1f - Mathf.Clamp01((t - 0.92f) / 0.22f);
                    TargetGroups[i].alpha = alpha;
                    float scale = Mathf.Lerp(1f, 0.15f, 1f - alpha);
                    TargetGroups[i].transform.localScale = Vector3.one * scale;
                }
            }
        }

        private sealed class UndoTutorial
        {
            public RectTransform Hand;
            public Vector2 LastMovePoint, UndoPoint;
            public Image[] RestoredDots, LastMoveLines;

            public void Animate(float time)
            {
                const float cycle = 3.4f;
                float t = time % cycle;
                Vector2 point;
                if (t < 0.45f) point = LastMovePoint;
                else if (t < 0.9f) point = Vector2.Lerp(LastMovePoint, UndoPoint, (t - 0.45f) / 0.45f);
                else point = UndoPoint;

                Hand.anchoredPosition = new Vector2(point.x - 16f, -(point.y - 1f));
                bool pressing = t >= 0.9f && t < 1.25f;
                Hand.localScale = Vector3.one * (pressing ? 0.88f : 1f);

                float restored = t >= 1.1f && t < 2.85f ? Mathf.Clamp01((t - 1.1f) / 0.2f) : 0f;
                if (t >= 2.85f) restored = 1f - Mathf.Clamp01((t - 2.85f) / 0.2f);
                for (int i = 0; i < RestoredDots.Length; i++) SetImageAlpha(RestoredDots[i], restored);
                for (int i = 0; i < LastMoveLines.Length; i++) SetImageAlpha(LastMoveLines[i], 1f - restored);
            }
        }

        private static void SetImageAlpha(Image image, float alpha)
        {
            Color color = image.color;
            color.a = alpha;
            image.color = color;
        }

        private static readonly Color Soft = GameTheme.Hex(0xD5F2FA);
        private static readonly Color DeepAccent = GameTheme.Hex(0x087B9F);

        // ------------------------------------------------------------------ build

        public void Build(RectTransform design)
        {
            PageKit.Header(design, 52f, out _hName, out _hHearts, out _hCoins);

            RectTransform view = PageKit.Rect(design, "Viewport", 0f, ViewTop, 390f, ViewBottom - ViewTop);
            view.gameObject.AddComponent<RectMask2D>();
            Image catcher = view.gameObject.AddComponent<Image>();
            catcher.color = new Color(1f, 1f, 1f, 0f);
            catcher.raycastTarget = true;
            // Leave room below the last action so it can scroll fully clear of the viewport edge.
            const float contentH = 1080f;
            _content = PageKit.Rect(view, "Content", 0f, 0f, 390f, contentH);
            ScrollRect sr = view.gameObject.AddComponent<ScrollRect>();
            sr.viewport = view;
            sr.content = _content;
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Elastic;
            sr.scrollSensitivity = 30f;
            sr.inertia = true;

            Transform c = _content;
            PageKit.Txt(c, "Title", 24f, 8f, 342f, 36f, "Hồ sơ thuyền trưởng", 26f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            // identity
            AvatarView.Create(c, 153f, 55f, 84f, true, OpenEditSheet);
            // little pencil badge: tap the picture to edit name and avatar
            PageKit.Img(c, "EditBadge", 207f, 109f, 28f, 28f, PageKit.Circle, Color.white);
            PageKit.Img(c, "EditBadgeBg", 209f, 111f, 24f, 24f, PageKit.Circle, GameTheme.Accent);
            PageKit.Img(c, "EditBadgeIcon", 213f, 115f, 16f, 16f, IconEdit != null ? IconEdit : PageKit.Circle, Color.white);
            _name = PageKit.Txt(c, "Name", 24f, 150f, 342f, 34f, "", 25f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            Image nameHit = PageKit.Img(c, "NameHit", 24f, 150f, 342f, 34f, PageKit.Pixel, Color.clear);
            PageKit.Btn(nameHit, OpenEditSheet);
            _sub = PageKit.Txt(c, "Sub", 24f, 186f, 342f, 18f, "", 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);

            // stats
            string[] labels = { "Màn đã thắng", "Sao thu thập", "Vòng vuông" };
            float cw = (342f - 16f) / 3f;
            for (int i = 0; i < 3; i++)
            {
                float x = 24f + i * (cw + 8f);
                PageKit.Card(c, x, 218f, cw, 74f, PageKit.Card16, Color.white);
                _statValue[i] = PageKit.Txt(c, "Value", x, 230f, cw, 30f, "0", 24f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
                PageKit.Txt(c, "Label", x, 262f, cw, 16f, labels[i], 11f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);
            }

            // planet
            PageKit.Card(c, 24f, 308f, 342f, 104f, PageKit.Card22, Color.white);
            _planetTitle = PageKit.Txt(c, "PlanetTitle", 40f, 322f, 200f, 20f, "", 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _planetRight = PageKit.Txt(c, "PlanetRight", 226f, 322f, 124f, 20f, "", 12f, DeepAccent, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            PageKit.Img(c, "Track", 40f, 354f, 310f, 8f, PageKit.Card12, GameTheme.Border);
            _planetFill = PageKit.Img(c, "Fill", 40f, 354f, 310f, 8f, PageKit.Card12, GameTheme.Accent);
            _planetNote = PageKit.Txt(c, "PlanetNote", 40f, 372f, 310f, 22f, "", 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            // account
            PageKit.Card(c, 24f, 428f, 342f, 160f, PageKit.Card22, Color.white);
            PageKit.Img(c, "AccIconBg", 40f, 444f, 44f, 44f, PageKit.Card12, Soft);
            _accIcon = PageKit.Img(c, "AccIcon", 52f, 456f, 20f, 20f, IconGoogle != null ? IconGoogle : PageKit.Circle, Color.white);
            _accTitle = PageKit.Txt(c, "AccTitle", 96f, 444f, 254f, 22f, "", 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _accSub = PageKit.Txt(c, "AccSub", 96f, 466f, 254f, 36f, "", 11.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.TopLeft, true);
            _accBtnBorder = PageKit.Img(c, "BtnBorder", 38.5f, 508.5f, 313f, 54f, PageKit.Card12, GameTheme.Border);
            _accBtn = PageKit.Img(c, "Btn", 40f, 510f, 310f, 48f, PageKit.Card12, Color.white);
            PageKit.Btn(_accBtn, OnAccountButton);
            _googleG = PageKit.Img(_accBtn.transform, "G", 20f, 14f, 20f, 20f, IconGoogle != null ? IconGoogle : PageKit.Circle, Color.white);
            _btnLabel = PageKit.Txt(_accBtn.transform, "Label", 0f, 0f, 310f, 48f, "", 15f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            _accMsg = PageKit.Txt(c, "Msg", 40f, 566f, 310f, 16f, "", 11f, GameTheme.Danger, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            // shortcuts
            PageKit.Card(c, 24f, 604f, 342f, 136f, PageKit.Card22, Color.white);
            _achSub = Row(c, 604f, IconMedal, "Bộ sưu tập thành tựu", "");
            Image achHit = PageKit.Img(c, "AchHit", 24f, 604f, 342f, 68f, PageKit.Pixel, Color.clear);
            PageKit.Btn(achHit, OpenAchievements);
            PageKit.Img(c, "Divider", 40f, 672f, 310f, 1f, PageKit.Pixel, GameTheme.Border);
            Row(c, 672f, IconTrophy, "Xếp hạng sự kiện", "Theo ải & theo sao");
            Image lbHit = PageKit.Img(c, "LbHit", 24f, 672f, 342f, 68f, PageKit.Pixel, Color.clear);
            PageKit.Btn(lbHit, delegate { if (OpenLeaderboard != null) OpenLeaderboard(); });

            // edit name
            PageKit.Img(c, "EditBorder", 22.5f, 750.5f, 345f, 57f, PageKit.Card12, GameTheme.Border);
            Image edit = PageKit.Img(c, "Edit", 24f, 752f, 342f, 50f, PageKit.Card12, Color.white);
            PageKit.Btn(edit, OpenEditSheet);
            PageKit.Txt(edit.transform, "Label", 0f, 0f, 342f, 50f, "Chỉnh sửa tên & ảnh đại diện", 16f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);

            PageKit.Img(c, "MusicBorder", 22.5f, 816.5f, 345f, 57f, PageKit.Card12, GameTheme.Border);
            Image music = PageKit.Img(c, "Music", 24f, 818f, 342f, 50f, PageKit.Card12, Color.white);
            PageKit.Btn(music, OpenMusicDialog);
            PageKit.Txt(music.transform, "Label", 0f, 0f, 342f, 50f, "Nhạc", 16f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);

            PageKit.Card(c, 24f, 884f, 342f, 72f, PageKit.Card16, Color.white);
            PageKit.Img(c, "HelpIconBg", 40f, 898f, 44f, 44f, PageKit.Circle, Soft);
            PageKit.Txt(c, "HelpIcon", 40f, 898f, 44f, 44f, "?", 24f, DeepAccent, FontStyles.Bold, TextAlignmentOptions.Center);
            PageKit.Txt(c, "HelpTitle", 96f, 895f, 220f, 22f, "Hướng dẫn chơi", 14f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(c, "HelpSub", 96f, 918f, 220f, 20f, "Cách nối chấm & dùng trợ giúp", 11.5f,
                GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            PageKit.Img(c, "HelpArrow", 326f, 908f, 24f, 24f,
                IconArrow != null ? IconArrow : PageKit.Circle, DeepAccent);
            Image helpHit = PageKit.Img(c, "HelpHit", 24f, 884f, 342f, 72f, PageKit.Pixel, Color.clear);
            PageKit.Btn(helpHit, OpenHelpDialog);

            PageKit.Img(c, "DeleteDataBorder", 22.5f, 970.5f, 345f, 57f, PageKit.Card12, GameTheme.Hex(0xF1C5C1));
            Image deleteData = PageKit.Img(c, "DeleteData", 24f, 972f, 342f, 50f, PageKit.Card12, Color.white);
            PageKit.Btn(deleteData, OpenDeleteDataDialog);
            PageKit.Txt(deleteData.transform, "Label", 0f, 0f, 342f, 50f, "Xóa dữ liệu", 16f,
                GameTheme.Hex(0xC8463D), FontStyles.Bold, TextAlignmentOptions.Center);

            BuildDetail(design);
            BuildDialog(design);
            BuildSheet(design);
            BuildMusicDialog(design);
            BuildHelpDialog(design);
            BuildDeleteDataDialog(design);
        }

        private void BuildDeleteDataDialog(RectTransform design)
        {
            _deleteDataDialog = PageKit.Rect(design, "DeleteDataConfirmation", 0f, 0f, 390f, 844f);
            Canvas cv = _deleteDataDialog.gameObject.AddComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = 66;
            _deleteDataDialog.gameObject.AddComponent<GraphicRaycaster>();
            Image dim = _deleteDataDialog.gameObject.AddComponent<Image>();
            dim.color = GameTheme.Dim;
            dim.raycastTarget = true;

            Color danger = GameTheme.Hex(0xC8463D);
            PageKit.Img(_deleteDataDialog, "ShadowBorder", 31f, 257f, 328f, 330f, PageKit.Card22, GameTheme.Hex(0xCBDCE0));
            PageKit.Img(_deleteDataDialog, "Panel", 34f, 260f, 322f, 324f, PageKit.Card22, Color.white);
            PageKit.Img(_deleteDataDialog, "IconBg", 158f, 276f, 74f, 74f, PageKit.Circle, GameTheme.Hex(0xFCE9E6));
            PageKit.Txt(_deleteDataDialog, "WarningIcon", 158f, 276f, 74f, 74f, "!", 40f, danger,
                FontStyles.Bold, TextAlignmentOptions.Center);
            PageKit.Txt(_deleteDataDialog, "Title", 52f, 360f, 286f, 34f, "Xóa dữ liệu người chơi?", 19f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            string scope = CloudSave.IsGoogle
                ? "Dữ liệu của tài khoản Google đang đăng nhập sẽ bị xóa. Tài khoản khách trên thiết bị này vẫn được giữ nguyên."
                : "Dữ liệu của tài khoản khách đang dùng sẽ bị xóa. Tài khoản Google đã lưu trên thiết bị này vẫn được giữ nguyên.";
            PageKit.Txt(_deleteDataDialog, "Body", 56f, 402f, 278f, 92f,
                "Bạn có chắc chắn muốn xóa không? Tiến trình, sao, xu, vật phẩm và hồ sơ sẽ mất.\n\n" + scope,
                12.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.TopLeft, true);

            Image cancel = PageKit.Img(_deleteDataDialog, "Cancel", 52f, 518f, 134f, 48f, PageKit.Card12, GameTheme.Background);
            PageKit.Btn(cancel, CloseDeleteDataDialog);
            PageKit.Txt(cancel.transform, "Label", 0f, 0f, 134f, 48f, "Giữ lại", 14f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            Image confirm = PageKit.Img(_deleteDataDialog, "Confirm", 200f, 518f, 138f, 48f, PageKit.Card12, danger);
            PageKit.Btn(confirm, ConfirmDeletePlayerData);
            PageKit.Txt(confirm.transform, "Label", 0f, 0f, 138f, 48f, "Xóa dữ liệu", 14f,
                Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            _deleteDataDialog.gameObject.SetActive(false);
        }

        private void OpenDeleteDataDialog()
        {
            // Update account-specific wording each time the dialog opens.
            TextMeshProUGUI body = _deleteDataDialog.Find("Body").GetComponent<TextMeshProUGUI>();
            string scope = CloudSave.IsGoogle
                ? "Dữ liệu của tài khoản Google đang đăng nhập sẽ bị xóa. Tài khoản khách trên thiết bị này vẫn được giữ nguyên."
                : "Dữ liệu của tài khoản khách đang dùng sẽ bị xóa. Tài khoản Google đã lưu trên thiết bị này vẫn được giữ nguyên.";
            body.text = "Bạn có chắc chắn muốn xóa không? Tiến trình, sao, xu, vật phẩm và hồ sơ sẽ mất.\n\n" + scope;
            _deleteDataDialog.gameObject.SetActive(true);
            _deleteDataDialog.SetAsLastSibling();
        }

        private void CloseDeleteDataDialog()
        {
            _deleteDataDialog.gameObject.SetActive(false);
        }

        private void ConfirmDeletePlayerData()
        {
            string accountId = CloudSave.UserId;
            CloudSave.WipeCurrentPlayerCloudData();
            LocalData.Wipe(Map != null ? Map.Service : null, accountId);
            _deleteDataDialog.gameObject.SetActive(false);
            Refresh();
        }

        private TextMeshProUGUI Row(Transform c, float y, Sprite icon, string title, string sub)
        {
            PageKit.Img(c, "Emblem", 40f, y + 12f, 44f, 44f, PageKit.Card12, Soft);
            PageKit.Img(c, "EmblemIcon", 50f, y + 22f, 24f, 24f, icon != null ? icon : PageKit.Circle, GameTheme.Accent);
            PageKit.Txt(c, "Title", 96f, y + 14f, 220f, 20f, title, 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI subText = PageKit.Txt(c, "Sub", 96f, y + 34f, 220f, 18f, sub, 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            PageKit.Img(c, "Arrow", 326f, y + 22f, 24f, 24f, IconArrow != null ? IconArrow : PageKit.Circle, DeepAccent);
            return subText;
        }

        // ------------------------------------------------------------------ dialog (confirm or name input)

        private void BuildDialog(RectTransform design)
        {
            _overlay = PageKit.Rect(design, "Dialog", 0f, 0f, 390f, 844f);
            Canvas cv = _overlay.gameObject.AddComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = 60;
            _overlay.gameObject.AddComponent<GraphicRaycaster>();
            Image dim = _overlay.gameObject.AddComponent<Image>();
            dim.color = GameTheme.Dim;
            dim.raycastTarget = true;

            PageKit.Img(_overlay, "Border", 34.5f, 258.5f, 321f, 223f, PageKit.Card22, GameTheme.Border);
            PageKit.Img(_overlay, "Panel", 36f, 260f, 318f, 220f, PageKit.Card22, Color.white);
            _dTitle = PageKit.Txt(_overlay, "Title", 56f, 278f, 278f, 28f, "", 18f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _dBody = PageKit.Txt(_overlay, "Body", 56f, 314f, 278f, 96f, "", 13f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.TopLeft, true);

            // text field
            Image fieldBg = PageKit.Img(_overlay, "Field", 56f, 320f, 278f, 48f, PageKit.Card12, GameTheme.Background);
            fieldBg.raycastTarget = true;
            RectTransform vp = PageKit.Rect(fieldBg.transform, "Viewport", 12f, 0f, 254f, 48f);
            vp.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI text = PageKit.Txt(vp, "Text", 0f, 0f, 254f, 48f, "", 16f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI ph = PageKit.Txt(vp, "Placeholder", 0f, 0f, 254f, 48f, "Nhập tên của bạn", 16f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _input = fieldBg.gameObject.AddComponent<TMP_InputField>();
            _input.targetGraphic = fieldBg;
            _input.textViewport = vp;
            _input.textComponent = text;
            _input.placeholder = ph;
            _input.characterLimit = 16;
            _input.lineType = TMP_InputField.LineType.SingleLine;

            _dCancel = PageKit.Img(_overlay, "Cancel", 56f, 418f, 134f, 46f, PageKit.Card12, GameTheme.Background);
            PageKit.Btn(_dCancel, delegate { CloseDialog(false); });
            _dCancelLabel = PageKit.Txt(_dCancel.transform, "Label", 0f, 0f, 134f, 46f, "Huỷ", 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            _dOk = PageKit.Img(_overlay, "Ok", 200f, 418f, 134f, 46f, PageKit.Card12, GameTheme.Accent);
            PageKit.Btn(_dOk, delegate { CloseDialog(true); });
            _dOkLabel = PageKit.Txt(_dOk.transform, "Label", 0f, 0f, 134f, 46f, "Đồng ý", 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            _dOkLabel.color = Color.white;
            _overlay.gameObject.SetActive(false);
        }

        private void OpenDialog(string title, string body, string ok, string cancel, bool input, Action<bool> done)
        {
            _dialogDone = done;
            _dialogInput = input;
            _dTitle.text = title;
            _dBody.text = body;
            _dBody.gameObject.SetActive(!input);
            _input.gameObject.SetActive(input);
            _dOkLabel.text = ok;
            _dCancelLabel.text = cancel;
            if (input) _input.text = PageKit.PlayerName;
            _overlay.gameObject.SetActive(true);
            _overlay.SetAsLastSibling();
        }

        private void CloseDialog(bool ok)
        {
            Action<bool> d = _dialogDone;
            _dialogDone = null;
            _overlay.gameObject.SetActive(false);
            if (d != null) d(ok);
        }

        // ------------------------------------------------------------------ actions

        // ------------------------------------------------------------------ edit name + avatar

        private RectTransform _sheet, _tiles;
        private TMP_InputField _sheetInput;
        private TextMeshProUGUI _sheetMsg;
        private string _sel = "";
        private readonly System.Collections.Generic.List<Image> _tileRings = new System.Collections.Generic.List<Image>();
        private readonly System.Collections.Generic.List<string> _tileChoices = new System.Collections.Generic.List<string>();

        private void BuildSheet(RectTransform design)
        {
            _sheet = PageKit.Rect(design, "EditSheet", 0f, 0f, 390f, 844f);
            Canvas cv = _sheet.gameObject.AddComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = 61;
            _sheet.gameObject.AddComponent<GraphicRaycaster>();
            Image dim = _sheet.gameObject.AddComponent<Image>();
            dim.color = GameTheme.Dim;
            dim.raycastTarget = true;

            PageKit.Img(_sheet, "Border", 22.5f, 148.5f, 345f, 443f, PageKit.Card22, GameTheme.Border);
            PageKit.Img(_sheet, "Panel", 24f, 150f, 342f, 440f, PageKit.Card22, Color.white);
            PageKit.Txt(_sheet, "Title", 44f, 166f, 302f, 28f, "Chỉnh sửa hồ sơ", 18f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(_sheet, "NameLbl", 44f, 204f, 302f, 16f, "Tên hiển thị", 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            Image fieldBg = PageKit.Img(_sheet, "Field", 44f, 224f, 302f, 48f, PageKit.Card12, GameTheme.Background);
            fieldBg.raycastTarget = true;
            RectTransform vp = PageKit.Rect(fieldBg.transform, "Viewport", 12f, 0f, 278f, 48f);
            vp.gameObject.AddComponent<RectMask2D>();
            TextMeshProUGUI text = PageKit.Txt(vp, "Text", 0f, 0f, 278f, 48f, "", 16f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            TextMeshProUGUI ph = PageKit.Txt(vp, "Placeholder", 0f, 0f, 278f, 48f, "Nhập tên của bạn", 16f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _sheetInput = fieldBg.gameObject.AddComponent<TMP_InputField>();
            _sheetInput.targetGraphic = fieldBg;
            _sheetInput.textViewport = vp;
            _sheetInput.textComponent = text;
            _sheetInput.placeholder = ph;
            _sheetInput.characterLimit = 16;
            _sheetInput.lineType = TMP_InputField.LineType.SingleLine;

            PageKit.Txt(_sheet, "AvLbl", 44f, 286f, 302f, 16f, "Ảnh đại diện (chạm để chọn)", 12f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            _tiles = PageKit.Rect(_sheet, "Tiles", 44f, 312f, 302f, 180f);
            _sheetMsg = PageKit.Txt(_sheet, "Msg", 44f, 496f, 302f, 16f, "", 11.5f, GameTheme.Danger, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            Image cancel = PageKit.Img(_sheet, "Cancel", 44f, 520f, 144f, 46f, PageKit.Card12, GameTheme.Background);
            PageKit.Btn(cancel, delegate { _sheet.gameObject.SetActive(false); });
            PageKit.Txt(cancel.transform, "Label", 0f, 0f, 144f, 46f, "Huỷ", 14f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            Image save = PageKit.Img(_sheet, "Save", 202f, 520f, 144f, 46f, PageKit.Card12, GameTheme.Accent);
            PageKit.Btn(save, SaveSheet);
            PageKit.Txt(save.transform, "Label", 0f, 0f, 144f, 46f, "Lưu", 14f, Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            _sheet.gameObject.SetActive(false);
        }

        private void BuildMusicDialog(RectTransform design)
        {
            _musicDialog = PageKit.Rect(design, "MusicSettings", 0f, 0f, 390f, 844f);
            Canvas canvas = _musicDialog.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 62;
            _musicDialog.gameObject.AddComponent<GraphicRaycaster>();
            Image dim = _musicDialog.gameObject.AddComponent<Image>();
            dim.color = GameTheme.Dim;
            dim.raycastTarget = true;

            PageKit.Img(_musicDialog, "Border", 34.5f, 296.5f, 321f, 251f, PageKit.Card22, GameTheme.Border);
            PageKit.Img(_musicDialog, "Panel", 36f, 298f, 318f, 248f, PageKit.Card22, Color.white);
            PageKit.Txt(_musicDialog, "Title", 56f, 318f, 278f, 30f, "Nhạc & âm thanh", 19f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            PageKit.Txt(_musicDialog, "Description", 56f, 355f, 278f, 34f, "Điều chỉnh âm lượng trong game", 13f,
                GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);

            PageKit.Img(_musicDialog, "SpeakerBody", 70f, 415f, 10f, 14f, PageKit.Pixel, DeepAccent);
            PageKit.Img(_musicDialog, "SpeakerHorn", 79f, 411f, 5f, 22f, PageKit.Pixel, DeepAccent);
            PageKit.Txt(_musicDialog, "SpeakerWaves", 85f, 412f, 30f, 20f, "))", 15f,
                DeepAccent, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _musicPercent = PageKit.Txt(_musicDialog, "Percent", 278f, 410f, 42f, 22f, "80%", 13f,
                GameTheme.Muted, FontStyles.Bold, TextAlignmentOptions.MidlineRight);

            RectTransform sliderRoot = PageKit.Rect(_musicDialog, "VolumeSlider", 116f, 410f, 156f, 24f);
            Image track = PageKit.Img(sliderRoot, "Track", 0f, 8f, 150f, 8f, PageKit.Card12, GameTheme.Border);
            track.raycastTarget = true;
            Image fill = PageKit.Img(track.transform, "Fill", 0f, 0f, 150f, 8f, PageKit.Card12, GameTheme.Accent);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = Vector2.one;
            fill.rectTransform.offsetMin = Vector2.zero;
            fill.rectTransform.offsetMax = Vector2.zero;
            RectTransform handleArea = PageKit.Rect(sliderRoot, "HandleArea", 0f, 0f, 150f, 24f);
            Image handle = PageKit.Img(handleArea, "Handle", 0f, 0f, 18f, 18f, PageKit.Circle, GameTheme.Accent);
            handle.raycastTarget = true;
            handle.type = Image.Type.Simple;
            handle.preserveAspect = true;
            handle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            handle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            handle.rectTransform.pivot = new Vector2(0.5f, 0.5f);

            _musicSlider = sliderRoot.gameObject.AddComponent<Slider>();
            _musicSlider.minValue = 0f;
            _musicSlider.maxValue = 1f;
            _musicSlider.direction = Slider.Direction.LeftToRight;
            _musicSlider.fillRect = fill.rectTransform;
            _musicSlider.handleRect = handle.rectTransform;
            _musicSlider.targetGraphic = handle;
            _musicSlider.value = GameAudio.Volume;
            _musicSlider.onValueChanged.AddListener(OnMusicVolumeChanged);

            Image close = PageKit.Img(_musicDialog, "Close", 112f, 480f, 166f, 46f, PageKit.Card12, GameTheme.Accent);
            PageKit.Btn(close, delegate { _musicDialog.gameObject.SetActive(false); });
            PageKit.Txt(close.transform, "Label", 0f, 0f, 166f, 46f, "Đóng", 14f, Color.white,
                FontStyles.Bold, TextAlignmentOptions.Center);
            _musicDialog.gameObject.SetActive(false);
        }

        private void BuildHelpDialog(RectTransform design)
        {
            _helpDialog = PageKit.Rect(design, "HowToPlay", 0f, 0f, 390f, 844f);
            Canvas canvas = _helpDialog.gameObject.AddComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 64;
            _helpDialog.gameObject.AddComponent<GraphicRaycaster>();
            Image dim = _helpDialog.gameObject.AddComponent<Image>();
            dim.color = GameTheme.Dim;
            dim.raycastTarget = true;

            PageKit.Img(_helpDialog, "Border", 16.5f, 42.5f, 357f, 759f, PageKit.Card22, GameTheme.Border);
            PageKit.Img(_helpDialog, "Panel", 18f, 44f, 354f, 756f, PageKit.Card22, Color.white);
            PageKit.Txt(_helpDialog, "Title", 34f, 61f, 224f, 28f, "Hướng dẫn chơi", 19f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            Image close = PageKit.Img(_helpDialog, "Close", 286f, 57f, 68f, 38f, PageKit.Card12, GameTheme.Hex(0xEAF5F8));
            PageKit.Txt(close.transform, "Label", 0f, 0f, 68f, 38f, "Đóng", 12f,
                DeepAccent, FontStyles.Bold, TextAlignmentOptions.Center);
            PageKit.Btn(close, delegate { _helpDialog.gameObject.SetActive(false); });

            _helpPagesRoot = PageKit.Rect(_helpDialog, "TutorialPages", 24f, 116f, 342f, 614f);
            _tutorialDemos.Clear();
            _tutorialPages = new RectTransform[4];
            for (int i = 0; i < _tutorialPages.Length; i++)
                _tutorialPages[i] = PageKit.Rect(_helpPagesRoot, "Page" + (i + 1), 0f, 0f, 342f, 614f);

            PageKit.Txt(_tutorialPages[0], "Step", 16f, 62f, 310f, 28f, "Nối 3 chấm cùng màu", 16f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            TutorialBoard(_tutorialPages[0], 46f, 150f, false, 0f);

            PageKit.Txt(_tutorialPages[1], "Step", 16f, 62f, 310f, 28f, "Khép đường thành hình vuông", 16f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            TutorialBoard(_tutorialPages[1], 46f, 150f, true, 0f);

            BuildHammerTutorial(_tutorialPages[2]);
            BuildUndoTutorial(_tutorialPages[3]);

            _helpPrevButton = PageKit.Img(_helpDialog, "Previous", 34f, 744f, 112f, 42f, PageKit.Card12, GameTheme.Hex(0xEAF5F8));
            _helpPrevLabel = PageKit.Txt(_helpPrevButton.transform, "Label", 0f, 0f, 112f, 42f, "Trước", 14f,
                DeepAccent, FontStyles.Bold, TextAlignmentOptions.Center);
            _helpPrevControl = PageKit.Btn(_helpPrevButton, delegate { SetTutorialPage(_tutorialPage - 1); });
            _helpPageIndicator = PageKit.Txt(_helpDialog, "PageIndicator", 150f, 744f, 86f, 42f, "1 / 4", 13f,
                GameTheme.Muted, FontStyles.Bold, TextAlignmentOptions.Center);
            Image next = PageKit.Img(_helpDialog, "Next", 244f, 744f, 112f, 42f, PageKit.Card12, GameTheme.Accent);
            _helpNextLabel = PageKit.Txt(next.transform, "Label", 0f, 0f, 112f, 42f, "Tiếp", 14f,
                Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            PageKit.Btn(next, NextTutorialPage);
            SetTutorialPage(0);
            _helpDialog.gameObject.SetActive(false);
        }

        private void SetTutorialPage(int page)
        {
            _tutorialPage = Mathf.Clamp(page, 0, 3);
            for (int i = 0; i < _tutorialPages.Length; i++) _tutorialPages[i].gameObject.SetActive(i == _tutorialPage);
            _helpPageIndicator.text = (_tutorialPage + 1) + " / " + _tutorialPages.Length;
            _helpPrevButton.color = _tutorialPage == 0 ? GameTheme.Hex(0xF2F5F6) : GameTheme.Hex(0xEAF5F8);
            _helpPrevLabel.color = _tutorialPage == 0 ? GameTheme.Hex(0xA8B8BD) : DeepAccent;
            _helpPrevControl.interactable = _tutorialPage > 0;
            _helpNextLabel.text = _tutorialPage == _tutorialPages.Length - 1 ? "Xong" : "Tiếp";
            _tutorialClock = 0f;
        }

        private void NextTutorialPage()
        {
            if (_tutorialPage >= _tutorialPages.Length - 1)
            {
                _helpDialog.gameObject.SetActive(false);
                return;
            }
            SetTutorialPage(_tutorialPage + 1);
        }

        private void BuildHammerTutorial(Transform page)
        {
            PageKit.Txt(page, "Step", 8f, 24f, 326f, 28f, "Búa phá nhiều loại ô", 16f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);

            const float boardX = 46f, boardY = 150f, size = 250f, start = 15f, step = 66f, dot = 22f;
            PageKit.Card(page, boardX, boardY, size, size, PageKit.Card16, Color.white);
            int[] targets = { 5, 6, 10 };
            CanvasGroup[] targetGroups = new CanvasGroup[targets.Length];
            Color[] colors = { GameTheme.Hex(0x55B69A), GameTheme.Hex(0xF2BB4D), GameTheme.Hex(0x9A86D4), GameTheme.Hex(0xEF786B) };
            Sprite block = Map != null && Map.Game != null ? Map.Game.Block : null;
            Sprite bomb = Map != null && Map.Game != null ? Map.Game.Bomb : null;
            for (int i = 0; i < 16; i++)
            {
                int row = i / 4, col = i % 4;
                int targetIndex = System.Array.IndexOf(targets, i);
                float x = boardX + start + col * step;
                float y = boardY + start + row * step;
                if (targetIndex < 0)
                {
                    PageKit.Img(page, "HammerCell", x, y, dot, dot, PageKit.Circle, colors[(i * 3 + row) % colors.Length]);
                    continue;
                }

                RectTransform group = PageKit.Rect(page, "HammerTarget", x, y, dot, dot);
                targetGroups[targetIndex] = group.gameObject.AddComponent<CanvasGroup>();
                if (targetIndex == 0)
                {
                    PageKit.Img(group, "Dot", 0f, 0f, dot, dot, PageKit.Circle, GameTheme.Hex(0xEF786B));
                }
                else if (targetIndex == 1)
                {
                    if (block != null)
                    {
                        Image obstacle = PageKit.Img(group, "Block", 0f, 0f, dot, dot, block, Color.white);
                        obstacle.preserveAspect = true;
                    }
                    else PageKit.Img(group, "Block", 1f, 1f, dot - 2f, dot - 2f, PageKit.Card12, GameTheme.Hex(0x8B9FA8));
                }
                else
                {
                    PageKit.Img(group, "BombDot", 0f, 0f, dot, dot, PageKit.Circle, GameTheme.Hex(0xEF786B));
                    if (bomb != null)
                    {
                        Image bombRing = PageKit.Img(group, "BombRing", -5f, -5f, dot + 10f, dot + 10f, bomb, GameTheme.Hex(0xE5483B));
                        bombRing.preserveAspect = true;
                    }
                    else
                    {
                        PageKit.Img(group, "BombRing", -5f, -5f, dot + 10f, dot + 10f, PageKit.Circle, GameTheme.Hex(0xE5483B));
                        PageKit.Img(group, "BombCore", 2f, 2f, dot - 4f, dot - 4f, PageKit.Circle, GameTheme.Hex(0xEF786B));
                    }
                    PageKit.Txt(group, "BombFuse", 0f, 0f, dot, dot, "3", 10f,
                        Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
                }
            }

            RectTransform hammer = BoosterButton(page, 105f, 76f, "Búa", Map != null ? Map.BtnHammer : null, GameTheme.Hex(0xF1B24A));
            Vector2[] points = new Vector2[targets.Length];
            for (int i = 0; i < targets.Length; i++)
            {
                int row = targets[i] / 4, col = targets[i] % 4;
                points[i] = new Vector2(boardX + start + col * step + dot * 0.5f,
                    boardY + start + row * step + dot * 0.5f);
            }
            _hammerTutorial = new HammerTutorial();
            _hammerTutorial.Hand = CreateHand(page, 0f, 0f);
            _hammerTutorial.HammerPoint = ButtonCenter(hammer);
            _hammerTutorial.Targets = points;
            _hammerTutorial.TargetGroups = targetGroups;
        }

        private void BuildUndoTutorial(Transform page)
        {
            PageKit.Txt(page, "Step", 8f, 24f, 326f, 28f, "Hoàn tác thao tác vừa rồi", 16f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);

            const float boardX = 61f, boardY = 145f, start = 15f, step = 58f, dot = 20f, thick = 8f;
            PageKit.Card(page, boardX, boardY, 220f, 220f, PageKit.Card16, Color.white);
            int[] path = { 5, 6, 10 };
            Image[] lines = new Image[2];
            float ax = start + step + dot * 0.5f, ay = start + step + dot * 0.5f;
            float bx = start + step * 2f + dot * 0.5f;
            lines[0] = PageKit.Img(page, "LastMoveLine", boardX + ax + dot * 0.5f, boardY + ay - thick * 0.5f,
                step - dot, thick, PageKit.Card12, GameTheme.Accent);
            float by = start + step * 2f + dot * 0.5f;
            lines[1] = PageKit.Img(page, "LastMoveLine", boardX + bx - thick * 0.5f, boardY + ay + dot * 0.5f,
                thick, by - ay - dot, PageKit.Card12, GameTheme.Accent);

            Color[] colors = { GameTheme.Hex(0x55B69A), GameTheme.Hex(0xF2BB4D), GameTheme.Hex(0x9A86D4), GameTheme.Hex(0xEF786B) };
            List<Image> restoredDots = new List<Image>();
            for (int i = 0; i < 16; i++)
            {
                int row = i / 4, col = i % 4;
                bool wasCleared = System.Array.IndexOf(path, i) >= 0;
                Image cell = PageKit.Img(page, "UndoCell", boardX + start + col * step, boardY + start + row * step,
                    dot, dot, PageKit.Circle, wasCleared ? GameTheme.Accent : colors[(i * 3 + row) % colors.Length]);
                if (wasCleared)
                {
                    SetImageAlpha(cell, 0f);
                    restoredDots.Add(cell);
                }
            }

            RectTransform undo = BoosterButton(page, 105f, 410f, "Hoàn tác", Map != null ? Map.BtnUndo : null, GameTheme.Hex(0x159FC6));

            int last = path[path.Length - 1];
            Vector2 lastPoint = new Vector2(boardX + start + (last % 4) * step + dot * 0.5f,
                boardY + start + (last / 4) * step + dot * 0.5f);
            _undoTutorial = new UndoTutorial();
            _undoTutorial.Hand = CreateHand(page, 0f, 0f);
            _undoTutorial.LastMovePoint = lastPoint;
            _undoTutorial.UndoPoint = ButtonCenter(undo);
            _undoTutorial.RestoredDots = restoredDots.ToArray();
            _undoTutorial.LastMoveLines = lines;
            _undoTutorial.Animate(0f);
        }

        private RectTransform BoosterButton(Transform parent, float x, float y, string title, Sprite icon, Color tint)
        {
            Image card = PageKit.Card(parent, x, y, 132f, 52f, PageKit.Card12, Color.white);
            if (icon != null)
            {
                Image image = PageKit.Img(card.transform, "Icon", 7f, 8f, 38f, 36f, icon, Color.white);
                image.preserveAspect = true;
            }
            else
            {
                PageKit.Img(card.transform, "FallbackIcon", 8f, 9f, 34f, 34f, PageKit.Circle, tint);
                string fallback = title == "Thêm lượt" ? "+5" : (title == "Hoàn tác" ? "↶" : "B");
                PageKit.Txt(card.transform, "IconLabel", 8f, 9f, 34f, 34f, fallback, 14f,
                    Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            }
            PageKit.Txt(card.transform, "Label", 50f, 0f, 78f, 52f, title, 11.5f,
                GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            return card.rectTransform;
        }

        private static Vector2 ButtonCenter(RectTransform button)
        {
            return new Vector2(button.anchoredPosition.x + button.rect.width * 0.5f,
                -button.anchoredPosition.y - button.rect.height * 0.5f);
        }

        private RectTransform CreateHand(Transform parent, float x, float y)
        {
            RectTransform hand = PageKit.Rect(parent, "HandPointer", x, y, 32f, 42f);
            Color skin = GameTheme.Hex(0xF2C69B);
            PageKit.Img(hand, "Palm", 5f, 16f, 22f, 23f, PageKit.Circle, skin);
            PageKit.Img(hand, "IndexFinger", 12f, 1f, 8f, 23f, PageKit.Card12, skin);
            PageKit.Img(hand, "MiddleFinger", 20f, 8f, 7f, 16f, PageKit.Card12, skin);
            Image thumb = PageKit.Img(hand, "Thumb", 0f, 19f, 12f, 8f, PageKit.Card12, skin);
            thumb.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -35f);
            return hand;
        }

        private void TutorialBoard(Transform parent, float x, float y, bool loop, float delay)
        {
            const float size = 250f, start = 15f, step = 66f, dot = 22f, thick = 8f;
            PageKit.Card(parent, x, y, size, size, PageKit.Card16, Color.white);
            int[] path = loop ? new int[] { 5, 6, 10, 9 } : new int[] { 5, 6, 10 };
            int edgeCount = loop ? 4 : 2;
            TutorialDemo demo = new TutorialDemo();
            demo.Delay = delay;
            for (int i = 0; i < edgeCount; i++)
            {
                int a = path[i], b = path[(i + 1) % path.Length];
                int ar = a / 4, ac = a % 4, br = b / 4, bc = b % 4;
                float ax = start + ac * step + dot * 0.5f;
                float ay = start + ar * step + dot * 0.5f;
                float bx = start + bc * step + dot * 0.5f;
                float by = start + br * step + dot * 0.5f;
                if (i == 0) demo.Points.Add(new Vector2(x + ax, y + ay));
                demo.Points.Add(new Vector2(x + bx, y + by));

                TutorialDemo.Segment segment = new TutorialDemo.Segment();
                Image line;
                if (ar == br)
                {
                    float length = Mathf.Abs(bx - ax) - dot;
                    line = PageKit.Img(parent, "Path", x + Mathf.Min(ax, bx) + dot * 0.5f, y + ay - thick * 0.5f,
                        length, thick, PageKit.Card12, GameTheme.Accent);
                    segment.Horizontal = true;
                    segment.Length = length;
                }
                else
                {
                    float length = Mathf.Abs(by - ay) - dot;
                    line = PageKit.Img(parent, "Path", x + ax - thick * 0.5f, y + Mathf.Min(ay, by) + dot * 0.5f,
                        thick, length, PageKit.Card12, GameTheme.Accent);
                    segment.Horizontal = false;
                    segment.Length = length;
                }
                segment.Rect = line.rectTransform;
                segment.Thickness = thick;
                segment.Rect.sizeDelta = segment.Horizontal ? new Vector2(0f, thick) : new Vector2(thick, 0f);
                demo.Segments.Add(segment);
            }

            Color[] palette = { GameTheme.Hex(0x55B69A), GameTheme.Hex(0xF2BB4D), GameTheme.Hex(0x9A86D4), GameTheme.Hex(0xEF786B) };
            for (int cell = 0; cell < 16; cell++)
            {
                int row = cell / 4, col = cell % 4;
                bool selected = false;
                for (int p = 0; p < path.Length; p++) if (cell == path[p]) { selected = true; break; }
                Color color = selected ? GameTheme.Accent : palette[(cell * 3 + row) % palette.Length];
                Image node = PageKit.Img(parent, "Dot", x + start + col * step, y + start + row * step,
                    dot, dot, PageKit.Circle, color);
                if (selected)
                {
                    demo.Dots.Add(node);
                    demo.DotColors.Add(color);
                }
            }

            Vector2 firstPoint = demo.Points[0];
            demo.Cursor = CreateHand(parent, firstPoint.x - 16f, firstPoint.y - 1f);
            demo.Cursor.SetAsLastSibling();
            _tutorialDemos.Add(demo);
            demo.Animate(_tutorialClock);
        }

        private void OpenHelpDialog()
        {
            SetTutorialPage(0);
            _tutorialClock = 0f;
            _helpDialog.gameObject.SetActive(true);
            _helpDialog.SetAsLastSibling();
        }

        private void OpenMusicDialog()
        {
            GameAudio.Ensure();
            _musicSlider.SetValueWithoutNotify(GameAudio.Volume);
            UpdateMusicPercent(GameAudio.Volume);
            _musicDialog.gameObject.SetActive(true);
            _musicDialog.SetAsLastSibling();
        }

        private void OnMusicVolumeChanged(float value)
        {
            GameAudio.SetVolume(value);
            UpdateMusicPercent(value);
        }

        private void UpdateMusicPercent(float value)
        {
            if (_musicPercent != null) _musicPercent.text = Mathf.RoundToInt(value * 100f) + "%";
        }

        private void OpenEditSheet()
        {
            _sel = AvatarKit.Choice;
            _sheetMsg.text = "";
            _sheetInput.text = PageKit.PlayerName;
            RebuildTiles();
            _sheet.gameObject.SetActive(true);
            _sheet.SetAsLastSibling();
        }

        private void RebuildTiles()
        {
            for (int i = _tiles.childCount - 1; i >= 0; i--) Destroy(_tiles.GetChild(i).gameObject);
            _tileRings.Clear();
            _tileChoices.Clear();
            _tileChoices.Add("pick");
            if (AvatarKit.Custom != null) _tileChoices.Add("c");
            if (AvatarKit.Google != null) _tileChoices.Add("g");
            for (int i = 0; i < AvatarKit.PresetCount; i++) _tileChoices.Add("p" + i);

            const float size = 50f, gap = 13f;
            for (int i = 0; i < _tileChoices.Count; i++)
            {
                float x = (i % 5) * (size + gap);
                float y = (i / 5) * (size + 14f);
                Image ring = PageKit.Img(_tiles, "Ring", x - 3f, y - 3f, size + 6f, size + 6f, PageKit.Circle, Color.clear);
                _tileRings.Add(ring);
                string choice = _tileChoices[i];
                if (choice == "pick")
                {
                    Image pb = PageKit.Img(_tiles, "Pick", x, y, size, size, PageKit.Circle, GameTheme.Hex(0xD5F2FA));
                    PageKit.Img(pb.transform, "Plus", 13f, 13f, 24f, 24f, IconPlus != null ? IconPlus : PageKit.Circle, GameTheme.Accent);
                    PageKit.Btn(pb, PickFromDevice);
                    ring.color = Color.clear;
                    continue;
                }
                AvatarView.CreateStatic(_tiles, x, y, size, choice, delegate { _sel = choice; PaintRings(); });
            }
            PaintRings();
        }

        private void PaintRings()
        {
            for (int i = 0; i < _tileRings.Count; i++)
                _tileRings[i].color = _tileChoices[i] == _sel ? GameTheme.Accent : Color.clear;
        }

        private void PickFromDevice()
        {
            _sheetMsg.text = "";
            ImagePicker.Pick(OnPicked, err => { if (!string.IsNullOrEmpty(err)) _sheetMsg.text = err; });
        }

        private void OnPicked(byte[] raw)
        {
            byte[] png = ImagePicker.ToAvatarPng(raw);
            if (png == null) { _sheetMsg.text = "Tệp này không phải ảnh hợp lệ (dùng PNG hoặc JPG)."; return; }
            try { System.IO.File.WriteAllBytes(AvatarKit.CustomFile, png); } catch (System.Exception) { }
            Sprite sp = AvatarKit.SpriteFromPng(png);
            if (sp == null) { _sheetMsg.text = "Không mở được ảnh."; return; }
            AvatarKit.SetCustom(sp);
            CloudSave.UploadAvatar(png);
            _sel = "c";
            RebuildTiles();
        }

        private void SaveSheet()
        {
            string n = _sheetInput.text.Trim();
            if (n.Length > 0) PlayerPrefs.SetString("levelai_name", n);
            PlayerPrefs.Save();
            AvatarKit.SetChoice(_sel);   // also marks the cloud save dirty
            CloudSave.MarkDirty();
            _sheet.gameObject.SetActive(false);
            Refresh();
        }

        // ------------------------------------------------------------------ achievements detail page

       private void BuildDetail(RectTransform design)
        {
            _detailRoot = PageKit.Rect(design, "AchievementsPage", 0f, 0f, 390f, 844f);
            Canvas cv = _detailRoot.gameObject.AddComponent<Canvas>();
            cv.overrideSorting = true;
            cv.sortingOrder = 55;
            _detailRoot.gameObject.AddComponent<GraphicRaycaster>();
            Image bg = _detailRoot.gameObject.AddComponent<Image>();
            bg.color = Color.white;
            bg.raycastTarget = true;
            VerticalGradient detailGradient = bg.gameObject.AddComponent<VerticalGradient>();
            detailGradient.Set(GameTheme.Hex(0x08182F), GameTheme.Hex(0x123A56));

            PageKit.Img(_detailRoot, "BackBorder", 22.5f, 50.5f, 39f, 39f, PageKit.Circle, GameTheme.Border);
            Image back = PageKit.Img(_detailRoot, "Back", 24f, 52f, 36f, 36f, PageKit.Circle, Color.white);
            Image bi = PageKit.Img(back.transform, "Icon", 9f, 9f, 18f, 18f, IconArrow != null ? IconArrow : PageKit.Circle, DeepAccent);

            // mũi tên nằm đúng giữa vòng tròn, lật ngang như cũ
            RectTransform ir = bi.rectTransform;
            ir.anchorMin = new Vector2(0.5f, 0.5f);
            ir.anchorMax = new Vector2(0.5f, 0.5f);
            ir.pivot = new Vector2(0.5f, 0.5f);
            ir.sizeDelta = new Vector2(20f, 20f);
            ir.anchoredPosition = Vector2.zero;
            ir.localScale = new Vector3(-1f, 1f, 1f);

            PageKit.Btn(back, delegate { _detailRoot.gameObject.SetActive(false); });
            PageKit.Txt(_detailRoot, "Title", 74f, 52f, 292f, 36f, "Dấu ấn hành trình", 24f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            if (Detail != null)
            {
                Detail.Full = true;
                Detail.CelebrateReward = (title, reward) => RewardCelebration.Play(_detailRoot, title, reward);
                Detail.Build(_detailRoot, 104f, 132f, 700f);
            }
            _detailRoot.gameObject.SetActive(false);
        }

        private void OpenAchievements()
        {
            if (Detail != null) Detail.Refresh(true);
            _detailRoot.gameObject.SetActive(true);
            _detailRoot.SetAsLastSibling();
            if (_sheet != null) _sheet.SetAsLastSibling();
        }

        private void OnAccountButton()
        {
            if (CloudSave.IsGoogle)
            {
                if (Application.internetReachability == NetworkReachability.NotReachable || !CloudSave.Online)
                {
                    _msg = "Đợi mạng để đăng xuất Google.";
                    Refresh();
                    return;
                }
                if (CloudSave.LoginBusy)
                {
                    _msg = "Đang xử lý đăng xuất. Vui lòng chờ một chút.";
                    Refresh();
                    return;
                }
                OpenDialog("Đăng xuất?",
                    "Bạn sẽ quay lại tài khoản khách đã lưu trên thiết bị này. Tiến trình của tài khoản Google vẫn được giữ để dùng khi đăng nhập lại.",
                    "Đăng xuất", "Ở lại", false, ok =>
                    {
                        if (!ok) return;
                        if (!CloudSave.SignOut(error =>
                        {
                            _msg = error ?? "";
                            Refresh();
                        }))
                        {
                            _msg = "Đợi mạng để đăng xuất Google.";
                            Refresh();
                        }
                        else _msg = "";
                    });
                return;
            }
            if (CloudSave.LoginBusy) return;
            if (Application.internetReachability == NetworkReachability.NotReachable || !CloudSave.Online)
            {
                _msg = "Đợi kết nối mạng để đăng nhập Google.";
                Refresh();
                return;
            }
            _msg = "";
            CloudSave.BeginGoogleLogin(OnLoginDone);
            Refresh();
        }

        private void OnLoginDone(string error)
        {
            _msg = error ?? "";
            Refresh();
        }

        // ------------------------------------------------------------------ refresh

        private void OnEnable()
        {
            CloudSave.Synced += Refresh;
            CloudSave.AccountChanged += Refresh;
            CoinWallet.Changed += Refresh;
            AchievementSystem.Changed += Refresh;
            if (_content != null) Refresh();
        }

        private void OnDisable()
        {
            CloudSave.Synced -= Refresh;
            CloudSave.AccountChanged -= Refresh;
            CoinWallet.Changed -= Refresh;
            AchievementSystem.Changed -= Refresh;
        }

        private void Update()
        {
            if (_helpDialog != null && _helpDialog.gameObject.activeInHierarchy)
            {
                _tutorialClock += Time.unscaledDeltaTime;
                if (_tutorialPage < 2 && _tutorialPage < _tutorialDemos.Count)
                    _tutorialDemos[_tutorialPage].Animate(_tutorialClock);
                if (_tutorialPage == 2 && _hammerTutorial != null)
                    _hammerTutorial.Animate(_tutorialClock);
                if (_tutorialPage == 3 && _undoTutorial != null)
                    _undoTutorial.Animate(_tutorialClock);
            }
            _tick -= Time.unscaledDeltaTime;
            if (_tick > 0f) return;
            _tick = 1f;
            Refresh();
        }

        private static string Rank(int done)
        {
            if (done < 10) return "Nhà thám hiểm tập sự";
            if (done < 30) return "Nhà thám hiểm";
            if (done < 60) return "Thuyền trưởng";
            return "Đô đốc";
        }

        private static string ShortId()
        {
            return "QD-" + PageKit.PlayerIdSuffix;
        }

        public void Refresh()
        {
            if (_content == null) return;
            PageKit.RefreshHeader(_hName, _hHearts, _hCoins);

            int cur = Map != null ? Map.CurrentLevel : 0;
            // Current is the next level index, so it is also the number of levels cleared.
            // Count stars separately: cloud/local star records can be missing for an otherwise completed level.
            int done = cur, stars = 0;
            for (int i = 0; i < cur; i++)
            {
                int s = LevelStore.Stars(i);
                if (s > 0) stars += s;
            }
            _name.text = PageKit.PlayerName;
            if (_achSub != null) _achSub.text = AchievementSystem.UnlockedCount(AchievementSystem.Now()) + " / " + AchievementSystem.All.Length + " huy hiệu đã mở";
            if (Detail != null && _detailRoot != null && _detailRoot.gameObject.activeSelf) Detail.Refresh(false);
            _sub.text = Rank(done) + "  ·  ID " + ShortId();
            _statValue[0].text = done.ToString();
            _statValue[1].text = stars.ToString();
            _statValue[2].text = QuestSystem.LifetimeLoops.ToString();

            int per = GameTheme.LevelsPerPlanet;
            int inPlanet = cur % per;
            string pn = GameTheme.PlanetName(cur);
            pn = pn.Substring(0, 1) + pn.Substring(1).ToLowerInvariant();
            _planetTitle.text = "Hành tinh " + pn;
            _planetRight.text = inPlanet + " / " + per + " màn";
            _planetNote.text = "Màn hiện tại: " + (cur + 1) + "  ·  Còn " + (per - inPlanet) + " màn đến hành tinh mới";
            _planetFill.rectTransform.sizeDelta = new Vector2(Mathf.Max(8f, 310f * inPlanet / per), 8f);

            bool online = CloudSave.Online;
            bool networkReachable = Application.internetReachability != NetworkReachability.NotReachable;
            bool google = CloudSave.IsGoogle;
            bool busy = CloudSave.LoginBusy;
            bool waitingForNetwork = google && !networkReachable && _msg.StartsWith("Đợi ");
            if (networkReachable && _msg.StartsWith("Đợi ")) _msg = "";
            _accIcon.color = Color.white;
            if (google)
            {
                _accTitle.text = "Đã đăng nhập Google";
                _accSub.text = !networkReachable ? "Cần kết nối mạng để đăng xuất và quay lại tài khoản khách trên thiết bị này."
                    : (string.IsNullOrEmpty(CloudSave.Email) ? "Tiến trình đang được lưu trên tài khoản." : CloudSave.Email);
                _btnLabel.text = waitingForNetwork ? "Đợi kết nối mạng..." : (busy ? "Đang đăng xuất..." : "Đăng xuất");
                _googleG.gameObject.SetActive(false);
            }
            else
            {
                _accTitle.text = "Tiến trình lưu theo thiết bị";
                _accSub.text = online ? "Đăng nhập Google để giữ tiến trình khi đổi máy hoặc cài lại game."
                                      : "Chưa kết nối máy chủ nên chưa thể đăng nhập.";
                _btnLabel.text = busy ? "Đang chờ trình duyệt..." : "Đăng nhập bằng Google";
                _googleG.gameObject.SetActive(!busy);
            }
            _accBtn.color = google || (online && !busy) ? Color.white : GameTheme.Background;
            if (_btnLabel != null) _btnLabel.color = GameTheme.Dark;
            _accMsg.text = waitingForNetwork ? _msg : (busy ? (google ? "Đang lưu dữ liệu và đăng xuất..." : "Hoàn tất đăng nhập trên trình duyệt rồi quay lại game.") : _msg);
            _accMsg.color = waitingForNetwork ? GameTheme.Danger : (busy ? GameTheme.Hex(0xB4C9D7) : GameTheme.Danger);
        }
    }
}
