namespace STG.CurveDash.StatEngine
{
    /// <summary>
    /// Every stat the engine knows about. Assets store these by number:
    /// once content ships, only APPEND new values and never renumber.
    /// </summary>
    public enum StatId : ushort
    {
        // Pools
        Life = 0,
        Mana = 1,
        EnergyShield = 2,
        LifeRegen = 3,
        ManaRegen = 4,
        LifeOnKill = 5,
        ManaOnKill = 6,

        // Attributes
        Strength = 20,
        Dexterity = 21,
        Intelligence = 22,
        AllAttributes = 23,

        // Generic / typed damage (INC and MORE)
        Damage = 40,
        PhysicalDamage = 41,
        LightningDamage = 42,
        ColdDamage = 43,
        FireDamage = 44,
        ChaosDamage = 45,
        ElementalDamage = 46,

        // Added flat damage (BASE)
        PhysicalMin = 60,
        PhysicalMax = 61,
        LightningMin = 62,
        LightningMax = 63,
        ColdMin = 64,
        ColdMax = 65,
        FireMin = 66,
        FireMax = 67,
        ChaosMin = 68,
        ChaosMax = 69,

        // Conversion (BASE, percent). Only towards later types in the conversion order.
        PhysicalToLightning = 80,
        PhysicalToCold = 81,
        PhysicalToFire = 82,
        PhysicalToChaos = 83,
        LightningToCold = 84,
        LightningToFire = 85,
        LightningToChaos = 86,
        ColdToFire = 87,
        ColdToChaos = 88,
        FireToChaos = 89,

        // Penetration (BASE, percent)
        LightningPenetration = 100,
        ColdPenetration = 101,
        FirePenetration = 102,

        // Speed / crit / accuracy
        AttackSpeed = 120,
        CastSpeed = 121,
        CritChance = 122,
        CritMultiplier = 123,
        Accuracy = 124,
        /// <summary>Percent of hit damage recovered as Life.</summary>
        LifeLeech = 125,
        /// <summary>Push-back force applied on hit (gameplay only, not part of DPS).</summary>
        Knockback = 126,

        // Skill shape
        AreaOfEffect = 140,
        ProjectileCount = 141,
        ProjectileSpeed = 142,
        Duration = 143,
        CooldownRecovery = 144,
        ManaCost = 145,
        /// <summary>Extra enemies a projectile passes through.</summary>
        Pierce = 146,
        /// <summary>Extra enemies a hit bounces to.</summary>
        Chain = 147,

        // Defence
        Armour = 160,
        Evasion = 161,
        BlockChance = 162,
        LightningResist = 163,
        ColdResist = 164,
        FireResist = 165,
        ChaosResist = 166,
        ElementalResist = 167,
        LightningResistMax = 168,
        ColdResistMax = 169,
        FireResistMax = 170,
        DamageTaken = 171,

        // Movement / AI
        MovementSpeed = 190,
        Reflex = 191,

        // Loot / meta
        ItemQuantity = 210,
        ItemRarity = 211,
        GoldFind = 212,
        ExperienceGain = 213,

        // Ailments (later phases)
        IgniteChance = 230,
        FreezeChance = 231,
        ShockChance = 232,
        BleedChance = 233,
        PoisonChance = 234,
    }
}
