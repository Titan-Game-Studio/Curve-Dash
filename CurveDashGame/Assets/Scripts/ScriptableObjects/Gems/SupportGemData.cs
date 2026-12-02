using STG.CurveDash.StatEngine;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>Support gem: tag rules, mana multiplier, per-level modifiers and an optional trigger. Replaces <see cref="SupportAbilityData"/>.</summary>
    [CreateAssetMenu(fileName = "NewSupportGem", menuName = "Curve-Dash/Gems/Support Gem")]
    public class SupportGemData : ScriptableObject
    {
        public SupportDefinition Definition = new SupportDefinition();

        [Header("Presentation")]
        public Sprite Icon;
        public Color SocketColor = Color.white;
        [TextArea] public string Description;
        public GameObject ExtraCastVFX;
        public GameObject ExtraImpactVFX;

        [Header("Migration")]
        public AbilityData LegacyAbility;

        public string Id => string.IsNullOrEmpty(Definition?.Id) ? name : Definition.Id;

        public LinkedSupport Link(int level = 1)
        {
            if (Definition != null && string.IsNullOrEmpty(Definition.Id)) Definition.Id = name;
            return new LinkedSupport(Definition, level);
        }
    }
}
