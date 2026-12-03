using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Fits a RectTransform to <see cref="Screen.safeArea"/> so HUD and menus stay clear of notches, punch holes and
    /// rounded corners (landscape phones lose the notch side). Re-applies when the safe area or screen size changes,
    /// e.g. on rotation between landscape left and right.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class SafeArea : MonoBehaviour
    {
        RectTransform _rt;
        Rect _lastArea;
        Vector2Int _lastSize;

        /// <summary>Adds a full-screen child under <paramref name="parent"/> that follows the safe area.</summary>
        public static RectTransform Create(Transform parent, string name = "SafeArea")
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            go.AddComponent<SafeArea>(); // after parenting: its Awake sets the anchors
            return rt;
        }

        void Awake()
        {
            _rt = (RectTransform)transform;
            Apply();
        }

        void Update()
        {
            if (Screen.safeArea != _lastArea || Screen.width != _lastSize.x || Screen.height != _lastSize.y) Apply();
        }

        void Apply()
        {
            _lastArea = Screen.safeArea;
            _lastSize = new Vector2Int(Screen.width, Screen.height);
            if (_rt == null || Screen.width <= 0 || Screen.height <= 0) return;

            var area = Screen.safeArea;
            // Some editor game views report a safe area larger than the screen: treat that as no inset.
            if (area.xMin < 0f || area.yMin < 0f || area.xMax > Screen.width + 1f || area.yMax > Screen.height + 1f)
                area = new Rect(0f, 0f, Screen.width, Screen.height);

            _rt.anchorMin = new Vector2(area.xMin / Screen.width, area.yMin / Screen.height);
            _rt.anchorMax = new Vector2(area.xMax / Screen.width, area.yMax / Screen.height);
            _rt.offsetMin = _rt.offsetMax = Vector2.zero;
        }
    }
}
