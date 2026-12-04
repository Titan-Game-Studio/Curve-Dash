using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Small toolkit for the code-built screens (loot pick, equipment, character, skills): canvases, themed panels,
    /// text, buttons, icons and layout groups, all styled through <see cref="UITheme"/>.
    /// </summary>
    public static class UIKit
    {
        public const float ReferenceWidth = 1920f;
        public const float ReferenceHeight = 1080f;

        /// <summary>Phone held upright: stack columns instead of placing them side by side (UI_GUIDE §7).</summary>
        public static bool Portrait => Screen.height > Screen.width;

        /// <summary>
        /// Centres <paramref name="rt"/> in its parent at up to <paramref name="maxWidth"/> × <paramref name="maxHeight"/>,
        /// shrinking to keep <paramref name="margin"/> on every side (portrait phones are only ~1080 wide).
        /// Use for modals instead of a fixed sizeDelta.
        /// </summary>
        public static FitBox Fit(RectTransform rt, float maxWidth, float maxHeight, float margin = 20f)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            var fit = rt.GetComponent<FitBox>() ?? rt.gameObject.AddComponent<FitBox>();
            fit.MaxWidth = maxWidth;
            fit.MaxHeight = maxHeight;
            fit.Margin = margin;
            fit.Apply();
            return fit;
        }

        public static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            Object.DontDestroyOnLoad(es);
        }

        public static Canvas Canvas(Transform parent, string name, int sortingOrder)
        {
            var go = new GameObject(name, typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = sortingOrder;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.matchWidthOrHeight = 0.5f;
            return canvas;
        }

        public static RectTransform Rect(Transform parent, string name, params System.Type[] components)
        {
            var types = new System.Type[components.Length + 1];
            types[0] = typeof(RectTransform);
            components.CopyTo(types, 1);
            var go = new GameObject(name, types);
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        public static void Stretch(RectTransform rt, float inset = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
        }

        /// <summary>Full-screen dimmer that blocks taps on what is behind.</summary>
        public static RectTransform Dim(Transform parent, float alpha = 0.72f)
        {
            var rt = Rect(parent, "Dim", typeof(Image));
            Stretch(rt);
            rt.GetComponent<Image>().color = new Color(0f, 0f, 0f, alpha);
            return rt;
        }

        public static Image Panel(Transform parent, string name, float alpha = 0.97f)
        {
            var rt = Rect(parent, name, typeof(Image));
            var img = rt.GetComponent<Image>();
            img.color = UITheme.PanelColor;
            UITheme.Panel(img, alpha);
            return img;
        }

        public static Image Slot(Transform parent, string name)
        {
            var rt = Rect(parent, name, typeof(Image));
            var img = rt.GetComponent<Image>();
            img.color = new Color(0.1f, 0.09f, 0.08f, 0.9f);
            UITheme.Slot(img);
            return img;
        }

        public static Text Text(Transform parent, string text, int size, TextAnchor anchor = TextAnchor.MiddleLeft, Color? color = null)
        {
            var rt = Rect(parent, "Text", typeof(Text));
            var t = rt.GetComponent<Text>();
            t.fontSize = size;
            t.color = color ?? Color.white;
            t.supportRichText = true;
            t.alignment = anchor;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.raycastTarget = false;
            t.text = text;
            UITheme.Label(t);
            return t;
        }

        public static Text Header(Transform parent, string text, int size, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            var t = Text(parent, text, size, anchor);
            UITheme.Header(t);
            return t;
        }

        public static Button Button(Transform parent, string label, Color accent, UnityAction onClick, int fontSize = 28, float minHeight = 84f)
        {
            var rt = Rect(parent, "Button", typeof(Image), typeof(Button), typeof(LayoutElement));
            rt.GetComponent<Image>().color = accent;
            rt.GetComponent<LayoutElement>().minHeight = minHeight;
            var button = rt.GetComponent<Button>();
            if (onClick != null) button.onClick.AddListener(onClick);
            var t = Text(rt, label, fontSize, TextAnchor.MiddleCenter);
            t.fontStyle = FontStyle.Bold;
            Stretch(t.rectTransform);
            t.rectTransform.offsetMin = new Vector2(10f, 0f);
            t.rectTransform.offsetMax = new Vector2(-10f, 0f);
            UITheme.Button(rt.GetComponent<Image>(), accent);
            return button;
        }

        public static Image Icon(Transform parent, Sprite sprite, float size)
        {
            var rt = Rect(parent, "Icon", typeof(Image), typeof(LayoutElement));
            var img = rt.GetComponent<Image>();
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.enabled = sprite != null;
            var le = rt.GetComponent<LayoutElement>();
            le.preferredWidth = le.minWidth = size;
            le.preferredHeight = le.minHeight = size;
            rt.sizeDelta = new Vector2(size, size);
            return img;
        }

        public static VerticalLayoutGroup Vertical(RectTransform rt, float spacing, RectOffset padding = null, bool expandWidth = true)
        {
            var vl = rt.GetComponent<VerticalLayoutGroup>() ?? rt.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.spacing = spacing;
            vl.padding = padding ?? new RectOffset(0, 0, 0, 0);
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandWidth = expandWidth;
            vl.childForceExpandHeight = false;
            return vl;
        }

        public static HorizontalLayoutGroup Horizontal(RectTransform rt, float spacing, RectOffset padding = null, bool expandWidth = true)
        {
            var hl = rt.GetComponent<HorizontalLayoutGroup>() ?? rt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = spacing;
            hl.padding = padding ?? new RectOffset(0, 0, 0, 0);
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            hl.childForceExpandWidth = expandWidth;
            hl.childForceExpandHeight = false;
            hl.childAlignment = TextAnchor.MiddleCenter;
            return hl;
        }

        public static LayoutElement Size(Component c, float minWidth = -1f, float minHeight = -1f, float flexibleWidth = -1f, float flexibleHeight = -1f)
        {
            var le = c.GetComponent<LayoutElement>() ?? c.gameObject.AddComponent<LayoutElement>();
            if (minWidth >= 0f) le.minWidth = le.preferredWidth = minWidth;
            if (minHeight >= 0f) le.minHeight = le.preferredHeight = minHeight;
            if (flexibleWidth >= 0f) le.flexibleWidth = flexibleWidth;
            if (flexibleHeight >= 0f) le.flexibleHeight = flexibleHeight;
            return le;
        }

        public static void Clear(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--)
            {
                var child = t.GetChild(i);
                if (child.name == "ThemeBg" || child.name == "ThemeFrame") continue;
                child.gameObject.SetActive(false);
                Object.Destroy(child.gameObject);
            }
        }

        /// <summary>Vertical scroll view; returns the content rect to fill (it grows with its children).</summary>
        public static RectTransform Scroll(Transform parent, string name, float spacing)
        {
            var root = Rect(parent, name, typeof(Image), typeof(ScrollRect), typeof(LayoutElement));
            root.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.01f);
            var viewport = Rect(root, "Viewport", typeof(RectMask2D));
            Stretch(viewport);
            var content = Rect(viewport, "Content", typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = Vector2.zero;
            Vertical(content, spacing);
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var sr = root.GetComponent<ScrollRect>();
            sr.horizontal = false;
            sr.viewport = viewport;
            sr.content = content;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 30f;
            return content;
        }
    }
}
