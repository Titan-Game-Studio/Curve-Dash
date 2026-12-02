using System.Collections.Generic;

namespace STG.CurveDash.StatEngine
{
    /// <summary>Damage types in conversion order: damage only converts towards later entries.</summary>
    public enum DamageType
    {
        Physical = 0,
        Lightning = 1,
        Cold = 2,
        Fire = 3,
        Chaos = 4,
    }

    public static class DamageTypes
    {
        public const int Count = 5;

        static readonly StatId[] IncStat = { StatId.PhysicalDamage, StatId.LightningDamage, StatId.ColdDamage, StatId.FireDamage, StatId.ChaosDamage };
        static readonly StatId[] MinStat = { StatId.PhysicalMin, StatId.LightningMin, StatId.ColdMin, StatId.FireMin, StatId.ChaosMin };
        static readonly StatId[] MaxStat = { StatId.PhysicalMax, StatId.LightningMax, StatId.ColdMax, StatId.FireMax, StatId.ChaosMax };
        static readonly StatId[] ResistStat = { StatId.Armour, StatId.LightningResist, StatId.ColdResist, StatId.FireResist, StatId.ChaosResist };
        static readonly StatId[] ResistMaxStat = { StatId.Armour, StatId.LightningResistMax, StatId.ColdResistMax, StatId.FireResistMax, StatId.ChaosResist };
        static readonly SkillTag[] Tag = { SkillTag.Physical, SkillTag.Lightning, SkillTag.Cold, SkillTag.Fire, SkillTag.Chaos };

        /// <summary>[from, to] → conversion stat, or null when that direction is not allowed.</summary>
        static readonly StatId?[,] Conversion =
        {
            //            Physical  Lightning                    Cold                       Fire                       Chaos
            /* Phys  */ { null,     StatId.PhysicalToLightning,  StatId.PhysicalToCold,     StatId.PhysicalToFire,     StatId.PhysicalToChaos },
            /* Light */ { null,     null,                        StatId.LightningToCold,    StatId.LightningToFire,    StatId.LightningToChaos },
            /* Cold  */ { null,     null,                        null,                      StatId.ColdToFire,         StatId.ColdToChaos },
            /* Fire  */ { null,     null,                        null,                      null,                      StatId.FireToChaos },
            /* Chaos */ { null,     null,                        null,                      null,                      null },
        };

        static readonly StatId[] PenetrationStat = { default, StatId.LightningPenetration, StatId.ColdPenetration, StatId.FirePenetration, default };

        public static bool IsElemental(int type) => type == (int)DamageType.Lightning || type == (int)DamageType.Cold || type == (int)DamageType.Fire;
        public static StatId Inc(int type) => IncStat[type];
        public static StatId Min(int type) => MinStat[type];
        public static StatId Max(int type) => MaxStat[type];
        public static StatId Resist(int type) => ResistStat[type];
        public static StatId ResistMax(int type) => ResistMaxStat[type];
        public static SkillTag TagOf(int type) => Tag[type];
        public static StatId Min(DamageType type) => MinStat[(int)type];
        public static StatId Max(DamageType type) => MaxStat[(int)type];
        public static SkillTag TagOf(DamageType type) => Tag[(int)type];
        public static StatId? ConversionStat(int from, int to) => Conversion[from, to];
        public static bool HasPenetration(int type) => IsElemental(type);
        public static StatId Penetration(int type) => PenetrationStat[type];

        static readonly List<StatId>[] DamageStatsByMask = BuildMaskTable();

        /// <summary>
        /// Stats whose INC/MORE affect damage that has passed through every type in <paramref name="typeMask"/>
        /// (bit per <see cref="DamageType"/>). Converted damage keeps the modifiers of the types it came from.
        /// </summary>
        public static IReadOnlyList<StatId> DamageStatsFor(int typeMask) => DamageStatsByMask[typeMask];

        static List<StatId>[] BuildMaskTable()
        {
            var table = new List<StatId>[1 << Count];
            for (int mask = 0; mask < table.Length; mask++)
            {
                var list = new List<StatId> { StatId.Damage };
                bool elemental = false;
                for (int t = 0; t < Count; t++)
                {
                    if ((mask & (1 << t)) == 0) continue;
                    list.Add(IncStat[t]);
                    elemental |= IsElemental(t);
                }
                if (elemental) list.Add(StatId.ElementalDamage);
                table[mask] = list;
            }
            return table;
        }
    }
}
