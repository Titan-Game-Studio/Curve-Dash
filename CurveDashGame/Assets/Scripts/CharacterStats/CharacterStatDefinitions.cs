using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash.Stats
{
    /// <summary>
    /// The player's character sheet. Ported 1:1 from the former Devion database
    /// (Assets/Data/DTOS/CurveDash_Character_Stats.asset): same names, base values, caps and formulas.
    /// </summary>
    public static class CharacterStatDefinitions
    {
        public const string Level = "Level";
        public const string Exp = "Exp";
        public const string FreePoints = "Free Points";
        public const string Strength = "Strength";
        public const string Dexterity = "Dexterity";
        public const string Intelligence = "Intelligence";
        public const string Life = "Heart";
        public const string Mana = "Mana";
        public const string EnergyShield = "Shield";
        public const string Armor = "Armor";
        public const string Evasion = "Evasion Rating";
        public const string Accuracy = "Accuracy Rating";
        public const string MinDamage = "Min Damage";
        public const string MaxDamage = "Max Damage";
        public const string MeleeAttack = "Melee Attack";
        public const string RangedAttack = "Ranged Attack";
        public const string MagicAttack = "Magic Attack";
        public const string CritChance = "Critical Strike";
        public const string CritMultiplier = "Critical Multiplier";
        public const string FireRes = "Fire Resistance";
        public const string ColdRes = "Cold Resistance";
        public const string LightningRes = "Lightning Resistance";
        public const string ChaosRes = "Chaos Resistance";
        public const string MoveSpeed = "Movement Speed";
        public const string LifeRegen = "Life Regeneration";
        public const string BlockChance = "Block Chance";

        /// <summary>Stats whose BaseValue the player owns (allocated points) and which must persist between sessions.</summary>
        public static readonly string[] PersistentBaseStats = { FreePoints, Strength, Dexterity, Intelligence };

        public static List<Stat> CreatePlayerStats()
        {
            float V(StatsHandler h, string n) => h.GetValue(n);

            return new List<Stat>
            {
                new Stat(Level, 1f, 99f),
                new Stat(Exp, 0f),
                new Stat(FreePoints, 1f),
                new Stat(Strength, 14f),
                new Stat(Dexterity, 14f),
                new Stat(Intelligence, 14f),

                new Attribute(Life, 50f, 1f, -1f, h => V(h, Level) * 10f + V(h, Strength) / 2f, Level, Strength),
                new Attribute(Mana, 40f, 1f, -1f, h => V(h, Level) * 6f + V(h, Intelligence) / 2f, Level, Intelligence),
                new Attribute(EnergyShield, 0f, 1f, -1f, h => V(h, Intelligence) * 2f, Intelligence),

                new Stat(Armor, 0f, -1f, h => V(h, Strength) * 5f, Strength),
                new Stat(Evasion, 0f, -1f, h => V(h, Dexterity) * 5f, Dexterity),
                new Stat(Accuracy, 100f, -1f, h => V(h, Dexterity) * 2f, Dexterity),

                new Stat(MinDamage, 1f),
                new Stat(MaxDamage, 2f),
                new Stat(MeleeAttack, 0f, -1f,
                    h => (V(h, MinDamage) + V(h, MaxDamage)) / 2f * ((V(h, Strength) + 1f) / 100f) * 1.5f,
                    MinDamage, MaxDamage, Strength),
                new Stat(RangedAttack, 0f, -1f,
                    h => (V(h, MinDamage) + V(h, MaxDamage)) / 2f * ((V(h, Dexterity) + 1f) / 100f) * 1.5f,
                    MinDamage, MaxDamage, Dexterity),
                new Stat(MagicAttack, 0f, -1f, h => (V(h, Intelligence) + 1f) * 3.84f, Intelligence),

                new Stat(CritChance, 5f, 95f),
                new Stat(CritMultiplier, 150f),
                new Stat(FireRes, 0f, 75f),
                new Stat(ColdRes, 0f, 75f),
                new Stat(LightningRes, 0f, 75f),
                // Devion clamps capped stats at >= 0, which made -60 chaos res read as 0. Preserve that behaviour.
                new Stat(ChaosRes, -60f, 75f),
                new Stat(MoveSpeed, 100f, 200f),
                new Stat(LifeRegen, 0f),
                new Stat(BlockChance, 0f, 75f),
            };
        }
    }
}
