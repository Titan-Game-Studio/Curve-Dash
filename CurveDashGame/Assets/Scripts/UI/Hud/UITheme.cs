using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Applies the Synty Fantasy Warrior look to code-built UI (character sheet, item sheet, roll and socket
    /// popups): themed fonts, framed panels and buttons. Falls back to the plain look when the theme asset is
    /// missing, so callers never need to check.
    /// </summary>
    public static class UITheme
    {
        public const string ResourcePath = "UI/UITheme";

        public static readonly Color PanelColor = new Color(0.05f, 0.08f, 0.13f, 0.97f); // ARPGBar02 navy
        public static readonly Color TextColor = new Color(0.97f, 0.93f, 0.84f, 1f);
        public static readonly Color SlotColor = new Color(0.03f, 0.07f, 0.13f, 0.95f);
        public static readonly Color Gold = new Color(0.96f, 0.82f, 0.50f, 1f);

        static UIThemeData _data;
        static bool _loaded;
        static Font _builtin;

        static UIThemeData Data
        {
            get
            {
                if (!_loaded) { _loaded = true; _data = Resources.Load<UIThemeData>(ResourcePath); }
                return _data;
            }
        }

        static Font Builtin
        {
            get
            {
                if (_builtin == null) _builtin = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
                if (_builtin == null) _builtin = Resources.GetBuiltinResource<Font>("Arial.ttf");
                return _builtin;
            }
        }

        static System.Collections.Generic.Dictionary<string, Sprite> _icons;

        /// <summary>
        /// A Synty icon by key (UI_GUIDE §6b), e.g. "life", "fire", "lock", "sword". Null when the key is unknown or
        /// the theme has not been rebuilt (Curve-Dash/UI/Build UI Theme); callers hide the icon then.
        /// </summary>
        public static Sprite Icon(string key)
        {
            if (_icons == null)
            {
                _icons = new System.Collections.Generic.Dictionary<string, Sprite>();
                if (Data != null && Data.Icons != null)
                    foreach (var i in Data.Icons) if (!string.IsNullOrEmpty(i.Key) && i.Sprite != null) _icons[i.Key] = i.Sprite;
            }
            return key != null && _icons.TryGetValue(key, out var s) ? s : null;
        }

        public static Font Font => Data != null && Data.BodyFont != null ? Data.BodyFont : Builtin;
        public static Font HeaderFont => Data != null && Data.HeaderFont != null ? Data.HeaderFont : Font;

        /// <summary>
        /// Themed font for <paramref name="text"/>, or the built-in font when the text uses symbols the Synty
        /// fonts lack (✕, ↻, ＋, ‹ …).
        /// </summary>
        public static Font FontFor(string text)
        {
            var font = Font;
            if (font == Builtin || string.IsNullOrEmpty(text)) return font;
            bool inTag = false;
            foreach (char c in text)
            {
                if (c == '<') inTag = true;
                else if (c == '>') inTag = false;
                else if (!inTag && c > '\u007F' && !font.HasCharacter(c)) return Builtin;
            }
            return font;
        }

        /// <summary>Dark framed panel. <paramref name="alpha"/> sets the background opacity.</summary>
        public static void Panel(Image image, float alpha = 0.97f)
        {
            if (image == null || Data == null || Data.Panel == null) return;
            var c = PanelColor;
            c.a = alpha;
            Decorate(image, Data.Panel, 2.5f, c, Data.Frame, 3f, 1.2f);
        }

        /// <summary>Framed button tinted with its accent colour (meaning is kept: equip, destroy, ...).</summary>
        public static void Button(Image image, Color accent)
        {
            if (image == null || Data == null || Data.Panel == null) return;
            Decorate(image, Data.Panel, 4.5f, Color.Lerp(accent, Color.black, 0.08f), Data.Frame, 2f, 1.8f);
            var label = image.GetComponentInChildren<Text>();
            if (label != null) Label(label);
        }

        /// <summary>Icon cell (orbs, gems).</summary>
        public static void Slot(Image image)
        {
            if (image == null || Data == null || Data.Slot == null) return;
            // Navy fill with the skill bar's gold slot frame on top.
            Decorate(image, null, 1f, SlotColor, Data.Slot, 0f, 1.6f);
        }

        /// <summary>Themed font and warm text colour on an existing label.</summary>
        public static void Label(Text text)
        {
            if (text == null) return;
            text.font = FontFor(text.text);
            if (text.color == Color.white) text.color = TextColor;
        }

        /// <summary>Header style: header font in gold.</summary>
        public static void Header(Text text)
        {
            if (text == null) return;
            text.font = HeaderFont;
            text.color = Gold;
        }

        /// <summary>Header style for TextMeshPro labels.</summary>
        public static void Header(TMPro.TMP_Text text)
        {
            if (text == null) return;
            if (Data != null && Data.HeaderTmpFont != null) text.font = Data.HeaderTmpFont;
            text.color = Gold;
        }

        /// <summary>
        /// Draws the themed background and frame on children that layout ignores, and leaves the owner image
        /// transparent (it still catches taps). A sliced sprite on the owner itself would report its border size
        /// to layout groups and stretch buttons and rows.
        /// </summary>
        static void Decorate(Image owner, Sprite background, float backgroundPpu, Color color, Sprite frameSprite, float frameInset, float framePpu)
        {
            if (owner.transform.Find("ThemeBg") != null) return;
            var bg = Child(owner, "ThemeBg", 0f);
            Sliced(bg, background, backgroundPpu);
            bg.color = color;
            owner.sprite = null;
            owner.color = new Color(0f, 0f, 0f, 0f);
            var button = owner.GetComponent<UnityEngine.UI.Button>();
            if (button != null && button.targetGraphic == owner) button.targetGraphic = bg;

            if (frameSprite == null) return;
            var frame = Child(owner, "ThemeFrame", frameInset);
            frame.transform.SetSiblingIndex(1);
            Sliced(frame, frameSprite, framePpu);
            frame.fillCenter = false;
        }

        static Image Child(Image owner, string name, float inset)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            var rt = (RectTransform)go.transform;
            rt.SetParent(owner.transform, false);
            rt.SetAsFirstSibling();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset);
            rt.offsetMax = new Vector2(-inset, -inset);
            go.GetComponent<LayoutElement>().ignoreLayout = true;
            var img = go.GetComponent<Image>();
            img.raycastTarget = false;
            return img;
        }

        static void Sliced(Image image, Sprite sprite, float pixelsPerUnit)
        {
            image.sprite = sprite;
            image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.pixelsPerUnitMultiplier = pixelsPerUnit;
            image.fillCenter = true;
        }
    }
}
