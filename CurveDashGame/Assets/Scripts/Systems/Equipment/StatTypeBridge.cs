using System.Collections.Generic;
using STG.CurveDash.StatEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Maps the legacy <see cref="StatType"/> vocabulary onto the stat engine (<see cref="StatId"/>, <see cref="ModOp"/>, scope).
    /// Used by the affix migration tool and as a runtime fallback for items that still carry <see cref="StatModifier"/> lists.
    /// One legacy stat can fan out to several modifiers (added damage → min and max, all resistances → elemental + chaos).
    /// </summary>
    public static class StatTypeBridge
    {
        /// <summary>One engine modifier a legacy stat produces. The legacy value is multiplied by <see cref="Scale"/>.</summary>
        public readonly struct Target
        {
            public readonly StatId Stat;
            public readonly ModOp Op;
            public readonly ModScope Scope;
            public readonly float Scale;
            public readonly bool Integer;

            public Target(StatId stat, ModOp op, ModScope scope = ModScope.None, float scale = 1f, bool integer = false)
            {
                Stat = stat;
                Op = op;
                Scope = scope;
                Scale = scale;
                Integer = integer;
            }
        }

        static readonly Dictionary<StatType, Target[]> Map = new Dictionary<StatType, Target[]>
        {
            // Legacy "added X damage" added the same value to min and max of the attack.
            { StatType.AddedPhysicalDamage, AddedDamage(StatId.PhysicalMin, StatId.PhysicalMax) },
            { StatType.AddedFireDamage, AddedDamage(StatId.FireMin, StatId.FireMax) },
            { StatType.AddedColdDamage, AddedDamage(StatId.ColdMin, StatId.ColdMax) },
            { StatType.IncreasedPhysicalDamage, new[] { new Target(StatId.PhysicalDamage, ModOp.Inc, integer: true) } },
            { StatType.IncreasedAttackSpeed, new[] { new Target(StatId.AttackSpeed, ModOp.Inc, integer: true) } },
            { StatType.IncreasedCriticalChance, new[] { new Target(StatId.CritChance, ModOp.Inc, integer: true) } },
            { StatType.LifeStealPercentage, new[] { new Target(StatId.LifeLeech, ModOp.Base, ModScope.Attack) } },
            { StatType.KnockbackForce, new[] { new Target(StatId.Knockback, ModOp.Base) } },

            { StatType.AddedLife, new[] { new Target(StatId.Life, ModOp.Base, integer: true) } },
            { StatType.AddedMana, new[] { new Target(StatId.Mana, ModOp.Base, integer: true) } },
            { StatType.AddedArmour, new[] { new Target(StatId.Armour, ModOp.Base, integer: true) } },
            { StatType.AddedEvasion, new[] { new Target(StatId.Evasion, ModOp.Base, integer: true) } },
            { StatType.AddedAccuracy, new[] { new Target(StatId.Accuracy, ModOp.Base, integer: true) } },
            { StatType.AddedStrength, new[] { new Target(StatId.Strength, ModOp.Base, integer: true) } },
            { StatType.AddedDexterity, new[] { new Target(StatId.Dexterity, ModOp.Base, integer: true) } },
            { StatType.AddedIntelligence, new[] { new Target(StatId.Intelligence, ModOp.Base, integer: true) } },
            { StatType.AddedCriticalMultiplier, new[] { new Target(StatId.CritMultiplier, ModOp.Base, integer: true) } },
            // The engine's movement speed is a multiplier with base 1, so the legacy flat value becomes a percent increase.
            { StatType.AddedMovementSpeed, new[] { new Target(StatId.MovementSpeed, ModOp.Inc, integer: true) } },
            { StatType.AddedLifeRegen, new[] { new Target(StatId.LifeRegen, ModOp.Base) } },
            { StatType.AddedBlockChance, new[] { new Target(StatId.BlockChance, ModOp.Base, integer: true) } },
            { StatType.AddedFireResistance, new[] { new Target(StatId.FireResist, ModOp.Base, integer: true) } },
            { StatType.AddedColdResistance, new[] { new Target(StatId.ColdResist, ModOp.Base, integer: true) } },
            { StatType.AddedLightningResistance, new[] { new Target(StatId.LightningResist, ModOp.Base, integer: true) } },
            { StatType.AddedChaosResistance, new[] { new Target(StatId.ChaosResist, ModOp.Base, integer: true) } },
            // Legacy "all resistances" included chaos; keep that behaviour.
            {
                StatType.AddedAllResistances, new[]
                {
                    new Target(StatId.ElementalResist, ModOp.Base, integer: true),
                    new Target(StatId.ChaosResist, ModOp.Base, integer: true),
                }
            },
        };

        static Target[] AddedDamage(StatId min, StatId max) => new[]
        {
            new Target(min, ModOp.Base, ModScope.Attack),
            new Target(max, ModOp.Base, ModScope.Attack),
        };

        public static IReadOnlyList<Target> GetTargets(StatType type)
            => Map.TryGetValue(type, out var t) ? t : System.Array.Empty<Target>();

        public static bool IsMapped(StatType type) => Map.ContainsKey(type);

        /// <summary>Converts one legacy modifier into engine modifiers.</summary>
        public static void Append(StatModifier legacy, List<Modifier> output)
        {
            if (legacy == null) return;
            foreach (var t in GetTargets(legacy.Type))
                output.Add(new Modifier(t.Stat, t.Op, legacy.Value * t.Scale, t.Scope));
        }

        public static void Append(IEnumerable<StatModifier> legacy, List<Modifier> output)
        {
            if (legacy == null) return;
            foreach (var m in legacy) Append(m, output);
        }

        public static List<Modifier> Convert(IEnumerable<StatModifier> legacy)
        {
            var list = new List<Modifier>();
            Append(legacy, list);
            return list;
        }

        /// <summary>
        /// Templates for one legacy stat with a (min,max) band. Fan-out targets after the first share the first one's roll,
        /// so "added damage" min/max stay equal like the legacy behaviour.
        /// </summary>
        public static void AppendTemplates(StatType type, float min, float max, List<ModTemplate> output)
        {
            var targets = GetTargets(type);
            for (int i = 0; i < targets.Count; i++)
            {
                var t = targets[i];
                output.Add(new ModTemplate(t.Stat, t.Op, min * t.Scale, max * t.Scale, t.Scope,
                    integer: t.Integer, sameRollAsPrevious: i > 0));
            }
        }
    }
}
