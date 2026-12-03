using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// A diamond gem socket from the Synty Hotbar03 slot (<c>Resources/UI/GemSlot</c>, built by Curve-Dash/UI/Build
    /// Gem Slot). Sized by a wrapper so it fits any layout; falls back to a plain theme slot if the prefab is missing.
    /// </summary>
    public static class GemSlotWidget
    {
        public const string ResourcePath = "UI/GemSlot";

        static GameObject _prefab;
        static bool _looked;

        static GameObject Prefab
        {
            get
            {
                if (!_looked) { _prefab = Resources.Load<GameObject>(ResourcePath); _looked = true; }
                return _prefab;
            }
        }

        public sealed class Handle
        {
            public RectTransform Root;
            public Image Icon;
            public Button Button;
            public GameObject Selected;
        }

        /// <summary>
        /// Adds a socket of <paramref name="size"/> pixels showing <paramref name="icon"/> (empty socket when null).
        /// <paramref name="dim"/> greys it out for locked sockets; <paramref name="selected"/> lights its gold frame.
        /// </summary>
        public static Handle Create(Transform parent, float size, Sprite icon, UnityAction onClick = null,
            bool selected = false, bool dim = false)
        {
            var wrap = UIKit.Rect(parent, "Socket", typeof(LayoutElement));
            var le = wrap.GetComponent<LayoutElement>();
            le.minWidth = le.preferredWidth = size;
            le.minHeight = le.preferredHeight = size;
            le.flexibleWidth = le.flexibleHeight = 0f;
            wrap.sizeDelta = new Vector2(size, size);

            var h = new Handle { Root = wrap };
            var prefab = Prefab;
            if (prefab != null)
            {
                var go = Object.Instantiate(prefab, wrap, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                float w = Mathf.Max(1f, Mathf.Max(rt.rect.width, rt.rect.height));
                rt.localScale = Vector3.one * (size / w);
                h.Button = go.GetComponent<Button>();
                foreach (var img in go.GetComponentsInChildren<Image>(true))
                    if (img.name == "ICON") { h.Icon = img; break; }
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Selected") { h.Selected = t.gameObject; break; }
            }
            else
            {
                var slot = UIKit.Slot(wrap, "Slot");
                UIKit.Stretch(slot.rectTransform);
                h.Button = slot.gameObject.AddComponent<Button>();
                h.Icon = UIKit.Icon(slot.transform, null, size * 0.7f);
                h.Icon.rectTransform.anchorMin = h.Icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                h.Icon.GetComponent<LayoutElement>().ignoreLayout = true;
            }

            if (h.Icon != null)
            {
                h.Icon.sprite = icon;
                h.Icon.enabled = icon != null;
                h.Icon.preserveAspect = true;
                h.Icon.color = dim ? new Color(1f, 1f, 1f, 0.35f) : Color.white;
            }
            if (h.Selected != null) h.Selected.SetActive(selected);
            if (h.Button != null)
            {
                h.Button.onClick.RemoveAllListeners();
                if (onClick != null) h.Button.onClick.AddListener(onClick);
                h.Button.interactable = onClick != null && !dim;
            }
            if (dim)
                foreach (var g in wrap.GetComponentsInChildren<Graphic>(true))
                    if (g != h.Icon) g.color *= new Color(0.55f, 0.55f, 0.6f, 1f);
            return h;
        }

        public static Sprite IconOf(GemItemData gem) =>
            gem == null ? null : gem.Icon != null ? gem.Icon : gem.EmbeddedAbility != null ? gem.EmbeddedAbility.Icon : null;
    }
}
