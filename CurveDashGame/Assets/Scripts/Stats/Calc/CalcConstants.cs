using System;

namespace STG.CurveDash.StatEngine
{
    /// <summary>
    /// Tunable numbers for the calc engine. These are Curve-Dash's own starting values (the pool numbers
    /// come from the old character sheet), to be balanced with the simulation sheet and playtests.
    /// </summary>
    [Serializable]
    public sealed class CalcConstants
    {
        // Character baseline
        public float BaseAttribute = 14f;
        public float BaseLife = 50f;
        public float LifePerLevel = 10f;
        public float BaseMana = 40f;
        public float ManaPerLevel = 6f;
        public float BaseAccuracy = 100f;
        public float BaseMovementSpeed = 1f;

        // Attribute bonuses (bonus only; there are no hard attribute requirements)
        public float LifePerStrength = 0.5f;
        public float StrengthPerMeleeDamagePercent = 6f;   // +1% increased melee physical damage per N Strength
        public float AccuracyPerDexterity = 3f;
        public float DexterityPerEvasionPercent = 6f;      // +1% increased evasion per N Dexterity
        public float ManaPerIntelligence = 0.5f;
        public float IntelligencePerEnergyShieldPercent = 6f; // +1% increased energy shield per N Intelligence

        // Offence
        public float BaseCritMultiplier = 150f;
        public float CritChanceCap = 95f;
        public float MinHitChance = 0.05f;
        public float EvasionWeight = 0.2f;         // attacker hit chance = acc / (acc + EvasionWeight × evasion)
        public float MinActionTime = 0.1f;         // fastest allowed use time (seconds)

        // Mitigation
        public float ArmourHitScale = 6f;          // reduction = armour / (armour + ArmourHitScale × rawHit)
        public float MaxArmourReduction = 0.9f;
        public float ResistMaxDefault = 75f;
        public float ResistMaxHardCap = 90f;
        public float BlockCap = 75f;
        public float EvadeAccuracyScale = 4f;      // evade chance = evasion / (evasion + scale × enemy accuracy)
        public float MaxEvadeChance = 0.75f;
        public float MinDamageTakenMultiplier = 0.01f;

        public static CalcConstants Default => new CalcConstants();
    }
}
