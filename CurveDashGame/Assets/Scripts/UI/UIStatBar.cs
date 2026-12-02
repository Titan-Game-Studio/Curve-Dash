using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// HUD vital bar (Life / Mana / Energy Shield) bound to an <see cref="Stats.Attribute"/> of the player's character
    /// sheet: fills <see cref="bar"/> with CurrentValue / Value, with an optional trailing "fade" bar that catches up.
    /// </summary>
    public class UIStatBar : MonoBehaviour
    {
        [SerializeField] private string statName = Stats.CharacterStatDefinitions.Life;
        [SerializeField] private Image bar;
        [SerializeField] private Image fadeBar;
        [SerializeField] private Text valueText;
        [SerializeField] private float fadeSpeed = 0.6f;

        private Stats.Attribute _attribute;

        public void Configure(string stat, Image fill, Image fade)
        {
            statName = stat; bar = fill; fadeBar = fade;
            _attribute = null;
        }

        private void LateUpdate()
        {
            if (_attribute == null)
            {
                _attribute = Stats.StatsManager.Player?.GetAttribute(statName);
                if (_attribute == null) return;
            }

            float max = _attribute.Value;
            float fraction = max > 0f ? Mathf.Clamp01(_attribute.CurrentValue / max) : 0f;
            if (bar != null) bar.fillAmount = fraction;
            if (fadeBar != null)
                fadeBar.fillAmount = fadeBar.fillAmount > fraction
                    ? Mathf.MoveTowards(fadeBar.fillAmount, fraction, fadeSpeed * Time.deltaTime)
                    : fraction;
            if (valueText != null) valueText.text = $"{Mathf.CeilToInt(_attribute.CurrentValue)} / {Mathf.CeilToInt(max)}";
        }
    }
}
