using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>Sprites and fonts of the Synty Fantasy Warrior look, at <c>Resources/UI/UITheme</c>. See <see cref="UITheme"/>.</summary>
    [CreateAssetMenu(menuName = "Curve-Dash/UI Theme", fileName = "UITheme")]
    public class UIThemeData : ScriptableObject
    {
        public Font BodyFont;
        public Font HeaderFont;
        public TMPro.TMP_FontAsset HeaderTmpFont; // for TextMeshPro headers (inventory window)
        public Sprite Panel;   // rough-edged gradient box, tinted dark
        public Sprite Frame;   // thin gold 9-slice frame drawn over panels and buttons
        public Sprite Slot;    // light frame for icon cells

        /// <summary>Synty icons by key (stats, elements, menu, item types), see <see cref="UITheme.Icon"/>.</summary>
        public NamedSprite[] Icons;

        [System.Serializable]
        public struct NamedSprite
        {
            public string Key;
            public Sprite Sprite;
        }
    }
}
