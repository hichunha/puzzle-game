using UnityEngine;
using UnityEngine.EventSystems;

namespace LevelGen.Game
{
    /// <summary>Small unscaled press/release motion shared by the game's code-built buttons.</summary>
    public sealed class ButtonPressFeedback : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        private RectTransform _rect;
        private Vector3 _restScale;
        private float _target = 1f;

        private void Awake()
        {
            _rect = transform as RectTransform;
            if (_rect != null) _restScale = _rect.localScale;
        }

        private void OnEnable()
        {
            if (_rect == null) _rect = transform as RectTransform;
            if (_rect != null) _restScale = _rect.localScale;
            _target = 1f;
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            _target = 0.94f;
            if (_rect != null) _rect.localScale = _restScale * _target;
        }
        public void OnPointerUp(PointerEventData eventData) { _target = 1f; }
        public void OnPointerExit(PointerEventData eventData) { _target = 1f; }

        private void Update()
        {
            if (_rect == null) return;
            float blend = 1f - Mathf.Exp(-28f * Time.unscaledDeltaTime);
            _rect.localScale = Vector3.Lerp(_rect.localScale, _restScale * _target, blend);
        }

        private void OnDisable()
        {
            if (_rect != null) _rect.localScale = _restScale;
            _target = 1f;
        }
    }
}
