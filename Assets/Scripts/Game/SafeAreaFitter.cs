using UnityEngine;

namespace LevelGen.Game
{
    /// <summary>Fits a full-screen UI region inside the device's safe area.</summary>
    [DisallowMultipleComponent]
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        [Tooltip("Keep the region below the device status bar and camera cutout.")]
        public bool RespectTop = true;
        [Tooltip("Keep the region above the device gesture area.")]
        public bool RespectBottom = true;

        private RectTransform _rectTransform;
        private Rect _lastSafeArea;
        private int _lastWidth;
        private int _lastHeight;

        private void Awake()
        {
            _rectTransform = transform as RectTransform;
            Apply();
        }

        private void OnEnable() => Apply();

        private void Update()
        {
            if (_lastSafeArea != Screen.safeArea || _lastWidth != Screen.width || _lastHeight != Screen.height)
                Apply();
        }

        private void Apply()
        {
            if (_rectTransform == null) _rectTransform = transform as RectTransform;
            if (_rectTransform == null || Screen.width <= 0 || Screen.height <= 0) return;

            Rect safe = Screen.safeArea;
            _lastSafeArea = safe;
            _lastWidth = Screen.width;
            _lastHeight = Screen.height;
            float minY = RespectBottom ? safe.yMin / Screen.height : 0f;
            float maxY = RespectTop ? safe.yMax / Screen.height : 1f;
            _rectTransform.anchorMin = new Vector2(safe.xMin / Screen.width, minY);
            _rectTransform.anchorMax = new Vector2(safe.xMax / Screen.width, maxY);
            _rectTransform.offsetMin = Vector2.zero;
            _rectTransform.offsetMax = Vector2.zero;
        }
    }
}
