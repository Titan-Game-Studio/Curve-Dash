using System;
using System.Collections.Generic;

namespace STG.CurveDash.StatEngine
{
    // ------------------------------------------------------------------ auto-cast (GDD §3)

    /// <summary>When an auto-cast slot is allowed to fire. The AI walks slots top-down and casts the first ready one.</summary>
    public enum AutoCastCondition
    {
        Always,
        /// <summary>An elite or boss is within the skill's range.</summary>
        EliteInRange,
        /// <summary>At least <see cref="AutoCastRule.Count"/> enemies within <see cref="AutoCastRule.Radius"/>.</summary>
        EnemiesInRadius,
        /// <summary>Life + energy shield below <see cref="AutoCastRule.Threshold"/> percent.</summary>
        LifeBelow,
        /// <summary>Mana above <see cref="AutoCastRule.Threshold"/> percent.</summary>
        ManaAbove,
        /// <summary>The skill's own buff is missing or about to expire.</summary>
        BuffMissing,
        /// <summary>The chosen target has an ailment (combo setups).</summary>
        TargetHasAilment,
    }

    public enum AutoCastTarget
    {
        Nearest,
        DensestCluster,
        HighestLife,
        LowestLife,
        PreferBoss,
        Self,
    }

    [Serializable]
    public struct AutoCastRule
    {
        public AutoCastCondition Condition;
        public AutoCastTarget Target;
        public float Threshold;
        public float Radius;
        public int Count;

        public AutoCastRule(AutoCastCondition condition, AutoCastTarget target, float threshold = 0f, float radius = 0f, int count = 0)
        {
            Condition = condition;
            Target = target;
            Threshold = threshold;
            Radius = radius;
            Count = count;
        }

        /// <summary>Tag-based preset (Act 1 only has these; the full editor opens in Act 2).</summary>
        public static AutoCastRule DefaultFor(SkillTag tags)
        {
            if ((tags & (SkillTag.Aura | SkillTag.Buff)) != 0) return new AutoCastRule(AutoCastCondition.BuffMissing, AutoCastTarget.Self);
            if ((tags & SkillTag.Guard) != 0) return new AutoCastRule(AutoCastCondition.LifeBelow, AutoCastTarget.Self, threshold: 50f);
            if ((tags & SkillTag.Ultimate) != 0) return new AutoCastRule(AutoCastCondition.EliteInRange, AutoCastTarget.PreferBoss);
            if ((tags & SkillTag.Area) != 0) return new AutoCastRule(AutoCastCondition.EnemiesInRadius, AutoCastTarget.DensestCluster, radius: 4f, count: 3);
            return new AutoCastRule(AutoCastCondition.Always, AutoCastTarget.Nearest);
        }
    }

    // ------------------------------------------------------------------ triggers (support gems)

    public enum TriggerKind
    {
        None,
        OnCrit,
        OnHitTaken,
        OnKill,
        /// <summary>Cast every <see cref="TriggerDef.Seconds"/> seconds.</summary>
        Periodic,
    }

    [Serializable]
    public struct TriggerDef
    {
        public TriggerKind Kind;
        /// <summary>Period for <see cref="TriggerKind.Periodic"/>.</summary>
        public float Seconds;
        /// <summary>Minimum time between two triggers.</summary>
        public float Cooldown;

        public bool IsActive => Kind != TriggerKind.None;
    }

    // ------------------------------------------------------------------ skill gem

    [Serializable]
    public struct TypedDamage
    {
        public DamageType Type;
        public float Min;
        public float Max;

        public TypedDamage(DamageType type, float min, float max)
        {
            Type = type;
            Min = min;
            Max = max;
        }
    }

    /// <summary>Numbers of a skill gem at one gem level.</summary>
    [Serializable]
    public sealed class SkillLevel
    {
        public float ManaCost;
        public float DamageEffectiveness = 1f;
        /// <summary>Attack skills: multiplier on weapon damage (1 = 100%).</summary>
        public float WeaponDamageMultiplier = 1f;
        /// <summary>Spell base crit chance in percent. Attacks use the weapon's crit.</summary>
        public float CritChance = 5f;
        /// <summary>Spell base damage per type. Ignored by attacks.</summary>
        public List<TypedDamage> Damage = new List<TypedDamage>();
        /// <summary>Extra level-scaling mods (fixed values: Min is used).</summary>
        public List<ModTemplate> Mods = new List<ModTemplate>();
    }

    /// <summary>Calc-relevant part of a skill gem. The ScriptableObject adds icon, VFX and executor.</summary>
    [Serializable]
    public sealed class SkillDefinition
    {
        public string Id;
        public string DisplayName;
        public SkillTag Tags;
        /// <summary>Extra scope bits (Melee, Projectile, Area…). Attack/Spell and weapon bits are added during calculation.</summary>
        public ModScope Scope;
        public bool UsesWeapon;
        public float CastTime = 1f;
        public float Cooldown;
        public float BaseRadius;
        public int BaseProjectiles;
        public float BaseDuration;
        /// <summary>Index 0 = gem level 1.</summary>
        public List<SkillLevel> Levels = new List<SkillLevel>();
        /// <summary>Applied once per 1% quality.</summary>
        public List<ModTemplate> QualityMods = new List<ModTemplate>();

        public int MaxLevel => Levels?.Count ?? 0;

        /// <summary>Level data clamped to the authored range (level 1-based). Null when no level is authored.</summary>
        public SkillLevel GetLevel(int level)
        {
            if (Levels == null || Levels.Count == 0) return null;
            int i = level - 1;
            if (i < 0) i = 0;
            if (i >= Levels.Count) i = Levels.Count - 1;
            return Levels[i];
        }
    }

    // ------------------------------------------------------------------ support gem

    [Serializable]
    public sealed class SupportLevel
    {
        /// <summary>Fixed values: Min is used.</summary>
        public List<ModTemplate> Mods = new List<ModTemplate>();
    }

    [Serializable]
    public sealed class SupportDefinition
    {
        public string Id;
        public string DisplayName;
        /// <summary>The supported skill needs at least one of these tags. None = supports anything.</summary>
        public SkillTag RequireAny;
        /// <summary>Second, independent requirement group (e.g. RequireAny = Melee|Projectile AND AlsoRequireAny = Fire). None = ignored.</summary>
        public SkillTag AlsoRequireAny;
        /// <summary>The supported skill must have none of these tags.</summary>
        public SkillTag Exclude;
        /// <summary>Tags granted to the supported skill (may enable further supports).</summary>
        public SkillTag AddTags;
        /// <summary>Mana cost multiplier, 1 = unchanged.</summary>
        public float ManaMultiplier = 1f;
        public TriggerDef Trigger;
        /// <summary>Index 0 = gem level 1.</summary>
        public List<SupportLevel> Levels = new List<SupportLevel>();

        public bool CanSupport(SkillTag skillTags)
        {
            var req = RequireAny & ~SkillTag.MatchAll;
            if (req != SkillTag.None && (skillTags & req) == 0) return false;
            var also = AlsoRequireAny & ~SkillTag.MatchAll;
            if (also != SkillTag.None && (skillTags & also) == 0) return false;
            if ((skillTags & Exclude) != 0) return false;
            return true;
        }

        public SupportLevel GetLevel(int level)
        {
            if (Levels == null || Levels.Count == 0) return null;
            int i = level - 1;
            if (i < 0) i = 0;
            if (i >= Levels.Count) i = Levels.Count - 1;
            return Levels[i];
        }
    }

    /// <summary>A support gem socketed with a skill, at a given level.</summary>
    public readonly struct LinkedSupport
    {
        public readonly SupportDefinition Support;
        public readonly int Level;

        public LinkedSupport(SupportDefinition support, int level = 1)
        {
            Support = support;
            Level = level;
        }
    }
}
