using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Keeps a centred panel as large as <see cref="MaxWidth"/> × <see cref="MaxHeight"/> but never closer than
    /// <see cref="Margin"/> to its parent's edges. Re-fits when the parent changes size (rotation). See <see cref="UIKit.Fit"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public class FitBox : MonoBehaviour
    {
        public float MaxWidth = 1500f;
        public float MaxHeight = 1000f;
        public float Margin = 20f;

        void OnEnable() => Apply();
        void LateUpdate() => Apply();

        public void Apply()
        {
            var rt = (RectTransform)transform;
            var parent = rt.parent as RectTransform;
            if (parent == null) return;
            var area = parent.rect.size;
            var size = new Vector2(
                Mathf.Min(MaxWidth, Mathf.Max(0f, area.x - Margin * 2f)),
                Mathf.Min(MaxHeight, Mathf.Max(0f, area.y - Margin * 2f)));
            if (rt.sizeDelta != size) rt.sizeDelta = size;
        }
    }
}
