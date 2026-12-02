using System;

namespace STG.CurveDash.StatEngine
{
    /// <summary>Calc-ready description of one equipped skill (built from SkillGemData + supports at a higher level).</summary>
    public sealed class SkillCalcInput
    {
        public string Id;
        public SkillTag Tags;
        public ModScope Scope;

        /// <summary>Attacks use the weapon's damage and speed; spells use the gem's base damage and cast time.</summary>
        public bool UsesWeapon;
        /// <summary>Attack skills: multiplier on weapon base damage (1 = 100%).</summary>
        public float WeaponDamageMultiplier = 1f;

        public float CastTime = 1f;
        public float Cooldown;
        public float ManaCost;
        public float BaseCritChance = 5f;
        /// <summary>Scales added flat damage from modifiers (gems with fast or slow hits use different values).</summary>
        public float DamageEffectiveness = 1f;

        public readonly float[] BaseMin = new float[DamageTypes.Count];
        public readonly float[] BaseMax = new float[DamageTypes.Count];

        public float BaseRadius;
        public int BaseProjectiles;
        public float BaseDuration;

        /// <summary>Gem, quality and support modifiers. Its parent is set to the player DB during calculation.</summary>
        public ModDB SkillMods = new ModDB();

        public SkillCalcInput SetBaseDamage(DamageType type, float min, float max)
        {
            BaseMin[(int)type] = min;
            BaseMax[(int)type] = max;
            return this;
        }
    }

    [Serializable]
    public sealed class WeaponStats
    {
        public readonly float[] Min = new float[DamageTypes.Count];
        public readonly float[] Max = new float[DamageTypes.Count];
        public float CritChance = 5f;
        public float AttacksPerSecond = 1.2f;
        public float Range = 1.5f;
        public ModScope Scope = ModScope.Unarmed;

        public static WeaponStats Unarmed()
        {
            var w = new WeaponStats { CritChance = 0f, AttacksPerSecond = 1.2f, Scope = ModScope.Unarmed };
            w.Min[(int)DamageType.Physical] = 2f;
            w.Max[(int)DamageType.Physical] = 6f;
            return w;
        }

        public WeaponStats SetDamage(DamageType type, float min, float max)
        {
            Min[(int)type] = min;
            Max[(int)type] = max;
            return this;
        }
    }

    /// <summary>Defensive profile of the monster a skill is evaluated against (per Act and difficulty tier).</summary>
    [Serializable]
    public sealed class EnemyProfile
    {
        /// <summary>Percent resist per <see cref="DamageType"/>. The Physical slot is unused (armour covers it).</summary>
        public readonly float[] Resist = new float[DamageTypes.Count];
        public float Armour;
        public float Evasion;

        public static EnemyProfile None() => new EnemyProfile();
    }

    /// <summary>The incoming damage mix used for EHP, per Act.</summary>
    [Serializable]
    public sealed class DamageProfile
    {
        /// <summary>Share of incoming damage per <see cref="DamageType"/> (should sum to 1).</summary>
        public readonly float[] Fraction = new float[DamageTypes.Count];
        /// <summary>Share of incoming hits that are attacks (can be evaded).</summary>
        public float AttackFraction = 1f;
        /// <summary>Typical raw hit size, used for the armour curve.</summary>
        public float ReferenceHit = 100f;
        public float EnemyAccuracy = 300f;

        public static DamageProfile AllPhysical()
        {
            var p = new DamageProfile();
            p.Fraction[(int)DamageType.Physical] = 1f;
            return p;
        }
    }

    public sealed class DefenceInput
    {
        public int Level = 1;
        /// <summary>Elemental resistance penalty of the current difficulty tier.</summary>
        public float ResistPenalty;
        public DamageProfile Incoming = DamageProfile.AllPhysical();
    }
}
