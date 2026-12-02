using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>Dedicated shop page for boosters, hearts and refills.</summary>
    public sealed class ShopScreen : MonoBehaviour
    {
        public Sprite Card12, Card16, Card22, Circle, Pixel, Coin, Heart, Rocket;
        public Sprite BoosterExtra, BoosterHammer, BoosterUndo;
        public TMP_FontAsset Font;

        private sealed class Row
        {
            public Shop.Item Item;
            public RectTransform Root;
            public TextMeshProUGUI Owned;
            public TextMeshProUGUI BuyLabel;
            public TextMeshProUGUI Price;
            public TextMeshProUGUI PriceUnit;
            public Image BuyImage;
            public Image BuyShadow;
            public Image BuyRim;
            public Image CoinBadge;
            public Image CoinBadgeRim;
            public Image ActionDivider;
            public VerticalGradient BuyGradient;
            public Button BuyButton;
        }

        private sealed class CoinFlight
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Start, End;
            public float T, Delay;
        }

        private readonly List<Row> _rows = new List<Row>();
        private readonly List<CoinFlight> _coinFlights = new List<CoinFlight>();
        private RectTransform _design, _walletRect;
        private TextMeshProUGUI _coins, _message;
        private Image _messagePlate, _coinIcon;
        private CanvasGroup _messageGroup;
        private Row _lastPurchased;
        private float _coinPulse, _purchasePulse, _messageTimer, _messageIntro;
        private bool _built, _subscribed;

        public void Build(RectTransform design)
        {
            if (_built) return;
            _built = true;
            _design = design;

            BuildBackdrop(design);
            PageKit.Txt(design, "ShopEyebrow", 24f, 31f, 200f, 14f, "TRẠM TIẾP TẾ · KHU VỰC 07", 9f,
                GameTheme.Hex(0x70D8DE), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(design, "ShopTitle", 24f, 47f, 205f, 38f, "Cửa hàng", 28f,
                Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(design, "ShopSubtitle", 24f, 90f, 342f, 20f, "Trang bị cho chuyến thám hiểm tiếp theo", 12f,
                GameTheme.Hex(0xA9C2D2), FontStyles.Normal, TextAlignmentOptions.MidlineLeft);

            PageKit.Img(design, "WalletOutline", 232f, 43f, 134f, 47f, Card12, GameTheme.Hex(0x43647D));
            Image coinPill = PageKit.Img(design, "CoinPill", 234f, 45f, 130f, 43f, Card12, GameTheme.Hex(0x173A57));
            VerticalGradient coinGradient = coinPill.gameObject.AddComponent<VerticalGradient>();
            coinGradient.Set(GameTheme.Hex(0x214C69), GameTheme.Hex(0x122F4B));
            _walletRect = coinPill.rectTransform;
            Image coinGlow = PageKit.Img(coinPill.transform, "CoinGlow", 7f, 5f, 34f, 34f, Circle, new Color(1f, 0.77f, 0.25f, 0.16f));
            _coinIcon = PageKit.Img(coinPill.transform, "CoinIcon", 11f, 8f, 26f, 26f,
                Coin != null ? Coin : Circle, Color.white);
            _coinIcon.preserveAspect = true;
            _coins = PageKit.Txt(coinPill.transform, "CoinCount", 44f, 0f, 55f, 43f, "0", 18f,
                GameTheme.Hex(0xF5FAFF), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            _coins.enableAutoSizing = true;
            _coins.fontSizeMin = 12f;
            _coins.fontSizeMax = 18f;
            PageKit.Txt(coinPill.transform, "CoinUnit", 101f, 0f, 25f, 43f, "xu", 11f,
                GameTheme.Hex(0xFFD875), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

            Image hero = DarkCard(design, "SupplyHero", 24f, 116f, 342f, 104f, Card22,
                GameTheme.Hex(0x1B5A73), GameTheme.Hex(0x102F4D));
            PageKit.Img(hero.transform, "RocketBadge", 264f, 13f, 74f, 74f, Circle, GameTheme.Hex(0x15A9B7));
            PageKit.Img(hero.transform, "SparkleA", 254f, 21f, 4f, 4f, Circle, GameTheme.Hex(0xFFD875));
            PageKit.Img(hero.transform, "SparkleB", 335f, 28f, 3f, 3f, Circle, Color.white);
            PageKit.Img(hero.transform, "SparkleC", 263f, 81f, 3f, 3f, Circle, GameTheme.Hex(0x70D8DE));
            if (Rocket != null)
                PageKit.Img(hero.transform, "Rocket", 275f, 12f, 52f, 68f, Rocket, Color.white).preserveAspect = true;
            PageKit.Img(hero.transform, "Eyebrow", 18f, 11f, 124f, 18f, Card12, new Color(1f, 1f, 1f, 0.12f));
            PageKit.Txt(hero.transform, "EyebrowText", 24f, 11f, 112f, 18f, "KHO VŨ TRỤ", 8.5f,
                GameTheme.Hex(0x8BE8E3), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(hero.transform, "HeroTitle", 18f, 31f, 238f, 26f, "Tiếp tế cho phi hành đoàn", 16f,
                Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(hero.transform, "HeroBody", 18f, 60f, 230f, 29f,
                "Chọn món cần thiết rồi tiếp tục\nhành trình giữa các vì sao.", 11f,
                GameTheme.Hex(0xC7DCE7), FontStyles.Normal, TextAlignmentOptions.TopLeft);

            PageKit.Txt(design, "ItemsTitle", 24f, 236f, 250f, 26f, "Vật phẩm tiếp sức", 18f,
                Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            PageKit.Txt(design, "ItemsHint", 252f, 240f, 114f, 18f, "CHỌN · XEM GIÁ", 9f,
                GameTheme.Hex(0x70D8DE), FontStyles.Bold, TextAlignmentOptions.MidlineRight);
            PageKit.Img(design, "SectionRule", 24f, 266f, 342f, 1f, Pixel, new Color(0.48f, 0.72f, 0.82f, 0.28f));

            string[] descriptions =
            {
                "Thêm 5 lượt trong màn chơi",
                "Đập bỏ một ô bất kỳ",
                "Quay lại nước đi vừa rồi",
                "Hồi phục thêm một tim",
                "Nạp đầy thanh tim"
            };
            for (int i = 0; i < Shop.Items.Length; i++)
            {
                Shop.Item item = Shop.Items[i];
                float y = 280f + i * 84f;
                Image card = DarkCard(design, "Item " + i, 24f, y, 342f, 76f, Card16,
                    GameTheme.Hex(0x173A57), GameTheme.Hex(0x102D48));
                PageKit.Img(card.transform, "Accent", 0f, 12f, 4f, 52f, Pixel, ItemAccent(i));
                Image iconTile = PageKit.Img(card.transform, "IconTile", 10f, 12f, 52f, 52f,
                    Card12 != null ? Card12 : Card16, ItemAccentDark(i));
                Sprite icon = ItemIcon(i);
                if (icon != null)
                    PageKit.Img(iconTile.transform, "Icon", 9f, 9f, 34f, 34f, icon,
                        i >= 3 ? GameTheme.Danger : Color.white).preserveAspect = true;

                TextMeshProUGUI itemName = PageKit.Txt(card.transform, "Name", 72f, 7f, 150f, 23f, item.Name, 15f,
                    Color.white, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                itemName.enableAutoSizing = true;
                itemName.fontSizeMin = 12f;
                itemName.fontSizeMax = 15f;
                PageKit.Txt(card.transform, "Description", 72f, 31f, 150f, 21f, descriptions[i], 11f,
                    GameTheme.Hex(0xB4CAD7), FontStyles.Normal, TextAlignmentOptions.MidlineLeft, true);
                Row row = new Row();
                row.Item = item;
                row.Root = card.rectTransform;
                PageKit.Img(card.transform, "OwnedDot", 72f, 59f, 5f, 5f, Circle, GameTheme.Hex(0x70D8A8));
                row.Owned = PageKit.Txt(card.transform, "Owned", 81f, 52f, 141f, 18f, "", 11.5f,
                    GameTheme.Hex(0x8BE8C0), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);

                Shop.Item captured = item;
                row.BuyShadow = PageKit.Img(card.transform, "BuyShadow", 229f, 22f, 104f, 47f,
                    Card12 != null ? Card12 : Card16, GameTheme.Hex(0x082C48));
                row.BuyRim = PageKit.Img(card.transform, "BuyOutline", 229f, 17f, 104f, 48f,
                    Card12 != null ? Card12 : Card16, GameTheme.Hex(0x49D6D2));
                row.BuyImage = PageKit.Img(card.transform, "Buy", 230f, 18f, 102f, 46f,
                    Card12 != null ? Card12 : Card16, Color.white);
                row.BuyGradient = row.BuyImage.gameObject.AddComponent<VerticalGradient>();
                row.BuyGradient.Set(GameTheme.Hex(0x20C4CB), GameTheme.Hex(0x0C86AE));
                row.BuyButton = PageKit.Btn(row.BuyImage, delegate { Buy(captured); });
                row.CoinBadgeRim = PageKit.Img(row.BuyImage.transform, "CoinBadgeRim", 5f, 13f, 20f, 20f, Circle, GameTheme.Hex(0x7BE5DA));
                row.CoinBadge = PageKit.Img(row.BuyImage.transform, "CoinBadge", 6.5f, 14.5f, 17f, 17f, Circle, GameTheme.Hex(0x173D5B));
                PageKit.Img(row.BuyImage.transform, "CoinIcon", 8f, 16f, 14f, 14f,
                    Coin != null ? Coin : Circle, Color.white).preserveAspect = true;
                row.Price = PageKit.Txt(row.BuyImage.transform, "Price", 27f, 0f, 27f, 46f, item.Price.ToString(), 14.5f,
                    GameTheme.Hex(0xF5FAFF), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                row.Price.enableAutoSizing = true;
                row.Price.fontSizeMin = 11f;
                row.Price.fontSizeMax = 14.5f;
                row.PriceUnit = PageKit.Txt(row.BuyImage.transform, "PriceUnit", 53f, 0f, 13f, 46f, "xu", 8f,
                    GameTheme.Hex(0xD8FFFC), FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
                row.ActionDivider = PageKit.Img(row.BuyImage.transform, "ActionDivider", 67f, 9f, 1f, 28f, Pixel, new Color(1f, 1f, 1f, 0.36f));
                row.BuyLabel = PageKit.Txt(row.BuyImage.transform, "BuyLabel", 69f, 0f, 31f, 46f, "MUA", 9f,
                    GameTheme.Hex(0xE7FFFC), FontStyles.Bold, TextAlignmentOptions.Center);
                row.BuyLabel.enableAutoSizing = true;
                row.BuyLabel.fontSizeMin = 7.5f;
                row.BuyLabel.fontSizeMax = 9f;
                _rows.Add(row);
            }

            _messagePlate = PageKit.Img(design, "ShopMessagePlate", 24f, 704f, 342f, 32f, Card12,
                GameTheme.Hex(0x153754));
            _message = PageKit.Txt(_messagePlate.transform, "ShopMessage", 8f, 0f, 326f, 32f, "", 11.5f,
                Color.white, FontStyles.Bold, TextAlignmentOptions.Center);
            _messageGroup = _messagePlate.gameObject.AddComponent<CanvasGroup>();
            _messagePlate.gameObject.SetActive(false);
            Refresh();
            Subscribe();
        }

        private Sprite ItemIcon(int index)
        {
            switch (index)
            {
                case 0: return BoosterExtra;
                case 1: return BoosterHammer;
                case 2: return BoosterUndo;
                default: return Heart != null ? Heart : Circle;
            }
        }

        private void BuildBackdrop(RectTransform design)
        {
            RectTransform bg = PageKit.Rect(design, "StoreBackdrop", 0f, 0f, 390f, 844f);
            Image image = bg.gameObject.AddComponent<Image>();
            image.sprite = Pixel;
            image.color = Color.white;
            image.raycastTarget = false;
            VerticalGradient gradient = bg.gameObject.AddComponent<VerticalGradient>();
            gradient.Set(GameTheme.Hex(0x08182F), GameTheme.Hex(0x123A56));

            System.Random random = new System.Random(2719);
            for (int i = 0; i < 34; i++)
            {
                float x = 8f + (float)random.NextDouble() * 374f;
                float y = 14f + (float)random.NextDouble() * 810f;
                float size = i % 7 == 0 ? 2.5f : 1.5f;
                Color star = i % 5 == 0 ? GameTheme.Hex(0xFFD875) : GameTheme.Hex(0x9CC8DE);
                star.a = i % 3 == 0 ? 0.48f : 0.24f;
                PageKit.Img(bg, "Star", x, y, size, size, Circle, star);
            }
        }

        private Image DarkCard(Transform parent, string name, float x, float y, float w, float h,
            Sprite sprite, Color top, Color bottom)
        {
            Sprite shape = sprite != null ? sprite : Card16;
            PageKit.Img(parent, name + "Shadow", x, y + 3f, w, h, shape, new Color(0f, 0.035f, 0.09f, 0.55f));
            PageKit.Img(parent, name + "Rim", x - 1.5f, y - 1.5f, w + 3f, h + 3f, shape, GameTheme.Hex(0x31566D));
            Image card = PageKit.Img(parent, name, x, y, w, h, shape, Color.white);
            VerticalGradient gradient = card.gameObject.AddComponent<VerticalGradient>();
            gradient.Set(top, bottom);
            return card;
        }

        private static Color ItemAccent(int index)
        {
            switch (index)
            {
                case 0: return GameTheme.Hex(0x16A9C5);
                case 1: return GameTheme.Hex(0xEF9A48);
                case 2: return GameTheme.Hex(0x8C76D8);
                case 3: return GameTheme.Hex(0xEF796D);
                default: return GameTheme.Hex(0xE9B648);
            }
        }

        private static Color ItemAccentDark(int index)
        {
            return Color.Lerp(GameTheme.Hex(0x102D48), ItemAccent(index), 0.42f);
        }

        private void OnEnable() { Subscribe(); Refresh(); }

        private void OnDisable()
        {
            if (!_subscribed) return;
            CoinWallet.Changed -= Refresh;
            _subscribed = false;
        }

        private void OnDestroy() { OnDisable(); }

        private void Subscribe()
        {
            if (!_built || _subscribed) return;
            CoinWallet.Changed += Refresh;
            _subscribed = true;
        }

        private void Refresh()
        {
            if (_coins == null) return;
            _coins.text = CoinWallet.Coins.ToString();
            int coins = CoinWallet.Coins;
            for (int i = 0; i < _rows.Count; i++)
            {
                Row row = _rows[i];
                row.Owned.text = row.Item.Owned != null
                    ? "Đang có: " + row.Item.Owned()
                    : "Sẵn sàng hồi tim";
                bool canAfford = coins >= row.Item.Price;
                row.BuyImage.color = Color.white;
                row.BuyGradient.Set(
                    canAfford ? GameTheme.Hex(0x20C4CB) : GameTheme.Hex(0xDDE9EE),
                    canAfford ? GameTheme.Hex(0x0C86AE) : GameTheme.Hex(0xB7CAD4));
                row.BuyRim.color = canAfford ? GameTheme.Hex(0x49D6D2) : GameTheme.Hex(0xE3EDF1);
                row.BuyShadow.color = canAfford ? GameTheme.Hex(0x082C48) : GameTheme.Hex(0x637D8D);
                row.CoinBadgeRim.color = canAfford ? GameTheme.Hex(0x7BE5DA) : GameTheme.Hex(0xF3E2AE);
                row.CoinBadge.color = canAfford ? GameTheme.Hex(0x173D5B) : GameTheme.Hex(0x6F8998);
                row.ActionDivider.color = canAfford
                    ? new Color(1f, 1f, 1f, 0.36f)
                    : new Color(0.18f, 0.31f, 0.39f, 0.28f);
                row.BuyButton.interactable = canAfford;
                row.Price.color = canAfford ? GameTheme.Hex(0xF5FAFF) : GameTheme.Hex(0x314A5B);
                row.PriceUnit.color = canAfford ? GameTheme.Hex(0xD8FFFC) : GameTheme.Hex(0x526C7B);
                row.BuyLabel.text = canAfford ? "MUA" : "THIẾU XU";
                row.BuyLabel.color = canAfford ? GameTheme.Hex(0xD8FFFC) : Color.white;
            }
        }

        private void Buy(Shop.Item item)
        {
            string error = Shop.Buy(item);
            bool success = error == null;
            if (success)
            {
                GameAudio.PlayPurchase();
                _coinPulse = 1f;
                for (int i = 0; i < _rows.Count; i++)
                    if (_rows[i].Item == item) { _lastPurchased = _rows[i]; break; }
                _purchasePulse = 1f;
                if (_lastPurchased != null) SpawnCoinFlights(_lastPurchased);
            }
            _message.text = error == null ? "Đã mua " + item.Name + " thành công!" : error;
            _message.color = error == null ? GameTheme.Hex(0x8BE8C0) : GameTheme.Hex(0xFF8A82);
            _messagePlate.gameObject.SetActive(true);
            Refresh();
            _message.color = success ? GameTheme.Hex(0x9CF5D0) : GameTheme.Hex(0xFFAAA4);
            _messagePlate.color = success ? GameTheme.Hex(0x155C63) : GameTheme.Hex(0x633E4B);
            _messageGroup.alpha = 0f;
            _messagePlate.rectTransform.localScale = Vector3.one * 0.88f;
            _messageIntro = 0f;
            _messageTimer = 1.8f;
        }

        private void SpawnCoinFlights(Row row)
        {
            if (_design == null || row == null) return;
            Vector2 from = DesignPoint(row.BuyImage.rectTransform);
            from.x -= 30f;
            for (int i = 0; i < 3; i++)
            {
                float ox = (i - 1) * 8f;
                float oy = (i - 1) * 4f;
                RectTransform rt = PageKit.Rect(_design, "CoinFlight", from.x + ox - 9f, from.y + oy - 9f, 18f, 18f);
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = new Vector2(from.x + ox, -(from.y + oy));
                Image image = rt.gameObject.AddComponent<Image>();
                image.sprite = Coin != null ? Coin : Circle;
                image.preserveAspect = true;
                image.raycastTarget = false;
                CoinFlight flight = new CoinFlight();
                flight.Rect = rt;
                flight.Image = image;
                flight.Start = new Vector2(from.x + ox, from.y + oy);
                flight.End = new Vector2(from.x + ox + (i - 1) * 23f, from.y + 19f + Mathf.Abs(i - 1) * 5f);
                flight.Delay = i * 0.065f;
                _coinFlights.Add(flight);
            }
        }

        private Vector2 DesignPoint(RectTransform target)
        {
            Canvas canvas = _design.GetComponentInParent<Canvas>();
            Camera cam = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            Vector2 screen = RectTransformUtility.WorldToScreenPoint(cam, target.TransformPoint(target.rect.center));
            Vector2 local;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_design, screen, cam, out local)) return Vector2.zero;
            return new Vector2(local.x, -local.y);
        }

        private void Update()
        {
            if (!Application.isPlaying) return;
            float dt = Time.unscaledDeltaTime;

            if (_coinPulse > 0f)
            {
                _coinPulse = Mathf.Max(0f, _coinPulse - dt / 0.62f);
                float t = 1f - _coinPulse;
                float scale = 1f - 0.10f * Mathf.Sin(Mathf.PI * t);
                if (_walletRect != null) _walletRect.localScale = new Vector3(scale, scale, 1f);
                if (_coins != null)
                {
                    float numberScale = 1f - 0.08f * Mathf.Sin(Mathf.PI * t);
                    _coins.rectTransform.localScale = new Vector3(numberScale, numberScale, 1f);
                    _coins.color = Color.Lerp(GameTheme.Hex(0xF5FAFF), GameTheme.Hex(0xFFD875), Mathf.Sin(Mathf.PI * t));
                }
            }
            else
            {
                if (_walletRect != null) _walletRect.localScale = Vector3.one;
                if (_coins != null)
                {
                    _coins.rectTransform.localScale = Vector3.one;
                    _coins.color = GameTheme.Hex(0xF5FAFF);
                }
            }

            if (_purchasePulse > 0f && _lastPurchased != null && _lastPurchased.Root != null)
            {
                _purchasePulse = Mathf.Max(0f, _purchasePulse - dt / 0.48f);
                float t = 1f - _purchasePulse;
                float scale = 1f + 0.035f * Mathf.Sin(Mathf.PI * t);
                _lastPurchased.Root.localScale = new Vector3(scale, scale, 1f);
                if (_purchasePulse <= 0f) _lastPurchased.Root.localScale = Vector3.one;
            }

            for (int i = _coinFlights.Count - 1; i >= 0; i--)
            {
                CoinFlight f = _coinFlights[i];
                if (f.Delay > 0f) { f.Delay -= dt; continue; }
                f.T += dt / 0.48f;
                if (f.T >= 1f)
                {
                    if (f.Rect != null) Destroy(f.Rect.gameObject);
                    _coinFlights.RemoveAt(i);
                    continue;
                }
                float t = f.T * f.T * (3f - 2f * f.T);
                Vector2 p = Vector2.Lerp(f.Start, f.End, t);
                p.y -= Mathf.Sin(f.T * Mathf.PI) * 26f;
                f.Rect.anchoredPosition = new Vector2(p.x, -p.y);
                f.Rect.localRotation = Quaternion.Euler(0f, 0f, 300f * f.T);
                float scale = Mathf.Lerp(1f, 0.12f, f.T);
                f.Rect.localScale = new Vector3(scale, scale, 1f);
                Color color = f.Image.color;
                color = Color.Lerp(GameTheme.Hex(0xFFD875), GameTheme.Hex(0xB86E22), f.T * 0.6f);
                color.a = 1f - f.T;
                f.Image.color = color;
            }

            if (_messageTimer > 0f)
            {
                _messageTimer -= dt;
                _messageIntro = Mathf.Clamp01(_messageIntro + dt / 0.18f);
                _messageGroup.alpha = _messageIntro * Mathf.Clamp01(_messageTimer / 0.28f);
                float scale = Mathf.Lerp(0.88f, 1f, 1f - Mathf.Pow(1f - _messageIntro, 3f));
                _messagePlate.rectTransform.localScale = new Vector3(scale, scale, 1f);
                if (_messageTimer <= 0f) _messagePlate.gameObject.SetActive(false);
            }
        }
    }
}
