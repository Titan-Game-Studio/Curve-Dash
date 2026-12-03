using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.EnhancedTouch;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;

namespace STG.CurveDash
{
    /// <summary>
    /// Pan and zoom for a large content rect inside a masked viewport: drag with one finger or the mouse, pinch with
    /// two fingers, or use the mouse wheel. Buttons inside the content still get taps; a drag cancels the tap.
    /// Put it on the viewport (it needs a raycast target) and assign <see cref="Content"/>.
    /// </summary>
    public class PanZoomArea : MonoBehaviour, IBeginDragHandler, IDragHandler, IScrollHandler
    {
        public RectTransform Content;
        public float MinZoom = 0.3f;
        public float MaxZoom = 1.6f;

        public float Zoom { get; private set; } = 1f;
        public Vector2 Pan { get; private set; }

        RectTransform _viewport;
        float _pinchStart;
        float _zoomAtPinchStart;
        bool _pinching;

        void Awake() => _viewport = (RectTransform)transform;

        void OnEnable()
        {
            if (!EnhancedTouchSupport.enabled) EnhancedTouchSupport.Enable();
        }

        public void Set(float zoom, Vector2 pan)
        {
            Zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            Pan = pan;
            Apply();
        }

        /// <summary>Zoom that fits a content of <paramref name="size"/> (tree units) in the viewport.</summary>
        public float FitZoom(Vector2 size)
        {
            if (_viewport == null) _viewport = (RectTransform)transform;
            var r = _viewport.rect;
            if (size.x <= 0f || size.y <= 0f || r.width <= 0f) return 1f;
            return Mathf.Clamp(Mathf.Min(r.width / size.x, r.height / size.y), MinZoom, MaxZoom);
        }

        public void OnBeginDrag(PointerEventData e) { }

        public void OnDrag(PointerEventData e)
        {
            if (_pinching || Content == null) return;
            Pan += e.delta / CanvasScale();
            Apply();
        }

        public void OnScroll(PointerEventData e)
        {
            float factor = e.scrollDelta.y > 0 ? 1.1f : e.scrollDelta.y < 0 ? 1f / 1.1f : 1f;
            ZoomAround(Zoom * factor, e.position);
        }

        void Update()
        {
            var touches = Touch.activeTouches;
            if (touches.Count >= 2)
            {
                var a = touches[0].screenPosition;
                var b = touches[1].screenPosition;
                float dist = Vector2.Distance(a, b);
                if (!_pinching)
                {
                    _pinching = true;
                    _pinchStart = Mathf.Max(1f, dist);
                    _zoomAtPinchStart = Zoom;
                }
                else ZoomAround(_zoomAtPinchStart * dist / _pinchStart, (a + b) * 0.5f);
            }
            else _pinching = false;
        }

        // Keeps the content point under the screen position fixed while zooming.
        void ZoomAround(float zoom, Vector2 screenPos)
        {
            zoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
            if (Content == null || Mathf.Approximately(zoom, Zoom)) return;
            Camera cam = null;
            var canvas = GetComponentInParent<Canvas>();
            if (canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay) cam = canvas.worldCamera;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_viewport, screenPos, cam, out var local))
            {
                // local = Pan + p * Zoom  →  keep p fixed.
                var p = (local - Pan) / Zoom;
                Pan = local - p * zoom;
            }
            Zoom = zoom;
            Apply();
        }

        float CanvasScale()
        {
            var canvas = GetComponentInParent<Canvas>();
            return canvas != null && canvas.scaleFactor > 0f ? canvas.scaleFactor : 1f;
        }

        void Apply()
        {
            if (Content == null) return;
            Content.localScale = new Vector3(Zoom, Zoom, 1f);
            Content.anchoredPosition = Pan;
        }
    }
}
