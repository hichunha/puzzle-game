using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>
    /// Lets the screen be built in the Figma design size (390 x 844) and still fit any canvas or resolution:
    /// every target rect gets that size and a uniform scale so that the design fits inside this object's rect
    /// (anchored to the top centre). Works with any CanvasScaler setting of the project.
    /// </summary>
    public class DesignSpaceFitter : MonoBehaviour
    {
        public Vector2 DesignSize = new Vector2(390f, 844f);
        public RectTransform[] Targets;
        [Tooltip("Anchor the targets to the bottom edge (for a navigation bar) with this height in design units.")]
        public bool BottomAligned;
        public float BarHeight = 92f;

        private RectTransform _rt;

        private void OnEnable()
        {
            Apply();
        }

        private void Start()
        {
            Apply();
        }

        private void OnRectTransformDimensionsChange()
        {
            Apply();
        }

        public void Apply()
        {
            if (_rt == null) _rt = transform as RectTransform;
            if (_rt == null || Targets == null) return;

            Rect r = _rt.rect;
            if (r.width < 1f || r.height < 1f) return;

            float s = Mathf.Min(r.width / DesignSize.x, r.height / DesignSize.y);
            for (int i = 0; i < Targets.Length; i++)
            {
                RectTransform t = Targets[i];
                if (t == null) continue;
                if (BottomAligned)
                {
                    t.anchorMin = new Vector2(0.5f, 0f);
                    t.anchorMax = new Vector2(0.5f, 0f);
                    t.pivot = new Vector2(0.5f, 0f);
                    t.anchoredPosition = Vector2.zero;
                    t.sizeDelta = new Vector2(DesignSize.x, BarHeight);
                    t.localScale = new Vector3(s, s, 1f);
                    continue;
                }
                t.anchorMin = new Vector2(0.5f, 1f);
                t.anchorMax = new Vector2(0.5f, 1f);
                t.pivot = new Vector2(0.5f, 1f);
                t.anchoredPosition = Vector2.zero;
                t.sizeDelta = DesignSize;
                t.localScale = new Vector3(s, s, 1f);
            }
        }
    }
}
