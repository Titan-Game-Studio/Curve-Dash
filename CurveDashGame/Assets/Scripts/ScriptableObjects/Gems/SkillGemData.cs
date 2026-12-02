using STG.CurveDash.StatEngine;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>How a skill is carried out in the world once the calc says what it does.</summary>
    public enum SkillExecutorKind
    {
        Melee,
        Projectile,
        Area,
        Aura,
        Buff,
        Movement,
    }

    /// <summary>
    /// Active skill gem: calc numbers (<see cref="Definition"/>), auto-cast default and presentation.
    /// Replaces <see cref="PoEAbility"/>; build calc input with <see cref="Build"/>.
    /// </summary>
    [CreateAssetMenu(fileName = "NewSkillGem", menuName = "Curve-Dash/Gems/Skill Gem")]
    public class SkillGemData : ScriptableObject
    {
        public SkillDefinition Definition = new SkillDefinition();

        [Header("Auto-cast")]
        [Tooltip("Tick to author the rule by hand; otherwise the preset comes from the skill tags.")]
        public bool OverridePreset;
        public AutoCastRule DefaultPreset;

        [Header("Execution")]
        public SkillExecutorKind Executor = SkillExecutorKind.Projectile;
        [Tooltip("Max distance to the target before the character moves closer.")]
        public float Range = 8f;
        public float ProjectileSpeed = 12f;
        public string AnimationTriggerName;

        [Header("Presentation")]
        public Sprite Icon;
        public Color SocketColor = Color.green;
        [TextArea] public string Description;
        public GameObject CastVFX;
        public GameObject ImpactVFX;

        [Header("Migration")]
        [Tooltip("Legacy ability this gem was converted from. Kept until combat reads the new data.")]
        public AbilityData LegacyAbility;

        public string Id => string.IsNullOrEmpty(Definition?.Id) ? name : Definition.Id;

        public AutoCastRule Preset => OverridePreset ? DefaultPreset : AutoCastRule.DefaultFor(Definition != null ? Definition.Tags : SkillTag.None);

        public BuiltSkill Build(int level = 1, int quality = 0, System.Collections.Generic.IReadOnlyList<LinkedSupport> supports = null)
        {
            if (Definition != null && string.IsNullOrEmpty(Definition.Id)) Definition.Id = name;
            return SkillBuilder.Build(Definition, level, quality, supports);
        }
    }
}
