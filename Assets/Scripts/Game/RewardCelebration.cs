using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace LevelGen.Game
{
    /// <summary>Short, dismissible reward celebration shared by quest and achievement claims.</summary>
    public sealed class RewardCelebration : MonoBehaviour
    {
        private sealed class Confetti
        {
            public RectTransform Rect;
            public Image Image;
            public float XSpeed, YSpeed, Spin, Phase;
        }

        public static void Play(RectTransform parent, string title, string reward)
        {
            if (parent == null) return;
            GameObject go = new GameObject("RewardCelebration", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            RectTransform root = go.GetComponent<RectTransform>();
            root.anchorMin = Vector2.zero;
            root.anchorMax = Vector2.one;
            root.offsetMin = Vector2.zero;
            root.offsetMax = Vector2.zero;

            Canvas canvas = go.GetComponent<Canvas>();
            canvas.overrideSorting = true;
            canvas.sortingOrder = 120;

            RewardCelebration effect = go.AddComponent<RewardCelebration>();
            effect.Build(root, title, reward);
        }

        private void Build(RectTransform root, string title, string reward)
        {
            CanvasGroup group = GetComponent<CanvasGroup>();
            group.alpha = 0f;

            Image shade = PageKit.Img(root, "Shade", 0f, 0f, 390f, 844f, PageKit.Pixel, new Color(0.04f, 0.16f, 0.23f, 0.62f));
            shade.raycastTarget = true;
            Button dismiss = shade.gameObject.AddComponent<Button>();
            dismiss.targetGraphic = shade;
            dismiss.transition = Selectable.Transition.None;
            dismiss.onClick.AddListener(delegate { Destroy(gameObject); });

            Image glow = PageKit.Img(root, "Glow", 74f, 273f, 242f, 242f, PageKit.Circle, new Color(GameTheme.Hex(0xF4BF54).r, GameTheme.Hex(0xF4BF54).g, GameTheme.Hex(0xF4BF54).b, 0.18f));
            glow.raycastTarget = false;
            RectTransform panel = PageKit.Rect(root, "CelebrationPanel", 24f, 310f, 342f, 190f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.anchoredPosition = new Vector2(195f, -405f);
            PageKit.Card(panel, 0f, 0f, 342f, 190f, PageKit.Card22, Color.white);
            PageKit.Img(panel, "Medal", 133f, 20f, 76f, 76f, PageKit.Circle, GameTheme.Hex(0xFFF0BD));
            TextMeshProUGUI star = PageKit.Txt(panel, "Star", 133f, 21f, 76f, 76f, "★", 48f, GameTheme.Hex(0xE5A629), FontStyles.Bold, TextAlignmentOptions.Center);
            star.raycastTarget = false;
            TextMeshProUGUI heading = PageKit.Txt(panel, "Heading", 16f, 106f, 310f, 32f, title, 21f, GameTheme.Dark, FontStyles.Bold, TextAlignmentOptions.Center);
            heading.enableAutoSizing = true;
            heading.fontSizeMin = 15f;
            heading.fontSizeMax = 21f;
            TextMeshProUGUI prize = PageKit.Txt(panel, "Reward", 16f, 140f, 310f, 28f, reward, 18f, GameTheme.Hex(0x087B9F), FontStyles.Bold, TextAlignmentOptions.Center);
            prize.enableAutoSizing = true;
            prize.fontSizeMin = 14f;
            prize.fontSizeMax = 18f;
            PageKit.Txt(panel, "Hint", 16f, 168f, 310f, 16f, "Chạm để tiếp tục", 10.5f, GameTheme.Muted, FontStyles.Normal, TextAlignmentOptions.Center);

            List<Confetti> pieces = new List<Confetti>();
            Color[] colors = {
                GameTheme.Accent, GameTheme.Hex(0xF4BF54), GameTheme.Hex(0xF17B70),
                GameTheme.Hex(0x68B99D), GameTheme.Hex(0x9B8BD7), Color.white
            };
            for (int i = 0; i < 30; i++)
            {
                float x = Random.Range(8f, 372f);
                float y = Random.Range(150f, 690f);
                float size = Random.Range(5f, 10f);
                Image image = PageKit.Img(root, "Confetti", x, y, size, size * Random.Range(1f, 1.8f), PageKit.Circle, colors[i % colors.Length]);
                RectTransform rect = image.rectTransform;
                rect.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-180f, 180f));
                pieces.Add(new Confetti
                {
                    Rect = rect,
                    Image = image,
                    XSpeed = Random.Range(-38f, 38f),
                    YSpeed = Random.Range(-85f, -28f),
                    Spin = Random.Range(-180f, 180f),
                    Phase = Random.Range(0f, 5f)
                });
            }
            panel.SetAsLastSibling();
            StartCoroutine(Animate(group, panel, pieces));
        }

        private IEnumerator Animate(CanvasGroup group, RectTransform panel, List<Confetti> pieces)
        {
            const float duration = 2.4f;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                float dt = Time.unscaledDeltaTime;
                elapsed += dt;
                float p = Mathf.Clamp01(elapsed / 0.42f);
                float back = 1f + 2.70158f * Mathf.Pow(p - 1f, 3f) + 1.70158f * Mathf.Pow(p - 1f, 2f);
                panel.localScale = Vector3.one * (0.76f + 0.24f * back);
                group.alpha = Mathf.Clamp01(elapsed / 0.16f) * Mathf.Clamp01((duration - elapsed) / 0.35f);

                for (int i = 0; i < pieces.Count; i++)
                {
                    Confetti piece = pieces[i];
                    piece.Rect.anchoredPosition += new Vector2(piece.XSpeed + Mathf.Sin(elapsed * 5f + piece.Phase) * 14f, piece.YSpeed) * dt;
                    piece.Rect.Rotate(0f, 0f, piece.Spin * dt);
                    Color c = piece.Image.color;
                    c.a = Mathf.Clamp01((duration - elapsed) / 0.55f);
                    piece.Image.color = c;
                }
                yield return null;
            }
            Destroy(gameObject);
        }
    }
}
