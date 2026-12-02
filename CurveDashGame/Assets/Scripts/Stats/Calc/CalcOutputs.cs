namespace STG.CurveDash.StatEngine
{
    /// <summary>Cached result for one skill. Runtime combat rolls within Min/Max per type and applies crit.</summary>
    public sealed class SkillOutput
    {
        public string SkillId;

        /// <summary>Per-type hit damage after conversion and modifiers, before enemy mitigation.</summary>
        public readonly float[] Min = new float[DamageTypes.Count];
        public readonly float[] Max = new float[DamageTypes.Count];

        public float AverageHit;            // before mitigation, no crit
        public float AverageHitVsEnemy;     // after enemy resist/armour, no crit
        public float CritChance;            // percent
        public float CritMultiplier;        // percent (150 = ×1.5)
        public float CritEffect;            // average multiplier from crits
        public float HitChance;             // 0..1
        public float UsesPerSecond;
        public float Cooldown;
        public float Dps;
        public float ManaCost;
        public float ManaPerSecond;
        public float AreaRadius;
        public int ProjectileCount;
        public float Duration;
        public float Range;

        /// <summary>Penetration per type in percent (elemental only), applied against the enemy resist per hit.</summary>
        public readonly float[] Penetration = new float[DamageTypes.Count];
        /// <summary>Percent of damage dealt recovered as life.</summary>
        public float LifeLeech;
        public float Pierce;
        public float Chain;
        public float Knockback;
    }

    public sealed class DefenceOutput
    {
        public float Strength, Dexterity, Intelligence;
        public float Life, Mana, EnergyShield;
        public float LifeRegen, ManaRegen;
        public float Armour, Evasion;
        public float BlockChance;           // percent
        public float EvadeChance;           // 0..1 against the profile's accuracy

        /// <summary>Percent resist per <see cref="DamageType"/> after cap and penalty. Physical slot unused.</summary>
        public readonly float[] Resist = new float[DamageTypes.Count];
        public readonly float[] ResistMax = new float[DamageTypes.Count];

        /// <summary>Weighted share of a raw incoming hit that is actually taken (after mitigation and avoidance).</summary>
        public float DamageTakenMultiplier;
        public float EffectiveHitPool;
        public float MovementSpeed;
        public float Reflex;
    }
}
