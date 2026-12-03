using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>Player-facing text for stat engine modifiers, e.g. "+12 to maximum Life", "15% increased Physical Damage".</summary>
    public static class ModText
    {
        public static void Describe(IEnumerable<ModTemplate> mods, List<string> lines, int stacks = 1)
        {
            if (mods == null) return;
            foreach (var t in mods) lines.Add(Describe(t.Stat, t.Op, t.Min * stacks, t.Scope));
        }

        public static string Describe(StatId stat, ModOp op, float value, ModScope scope = ModScope.None)
        {
            string name = StatName(stat);
            if (scope == ModScope.Spell) name = "Spell " + name;
            else if (scope == ModScope.Attack) name = "Attack " + name;
            string v = Mathf.Abs(value).ToString("0.#");
            switch (op)
            {
                case ModOp.Inc: return value >= 0 ? $"{v}% increased {name}" : $"{v}% reduced {name}";
                case ModOp.More: return value >= 0 ? $"{v}% more {name}" : $"{v}% less {name}";
                default:
                    bool percent = stat == StatId.FireResist || stat == StatId.ColdResist || stat == StatId.LightningResist
                                   || stat == StatId.ChaosResist || stat == StatId.ElementalResist || stat == StatId.CritMultiplier;
                    string sign = value >= 0 ? "+" : "-";
                    if (stat == StatId.Life || stat == StatId.Mana) return $"{sign}{v} to maximum {name}";
                    return $"{sign}{v}{(percent ? "%" : "")} to {name}";
            }
        }

        public static string StatName(StatId stat)
        {
            switch (stat)
            {
                case StatId.Life: return "Life";
                case StatId.Mana: return "Mana";
                case StatId.AllAttributes: return "all Attributes";
                case StatId.Damage: return "Damage";
                case StatId.PhysicalDamage: return "Physical Damage";
                case StatId.ElementalDamage: return "Elemental Damage";
                case StatId.FireDamage: return "Fire Damage";
                case StatId.ColdDamage: return "Cold Damage";
                case StatId.LightningDamage: return "Lightning Damage";
                case StatId.AttackSpeed: return "Attack Speed";
                case StatId.CastSpeed: return "Cast Speed";
                case StatId.CritChance: return "Critical Strike Chance";
                case StatId.CritMultiplier: return "Critical Strike Multiplier";
                case StatId.ElementalResist: return "all Elemental Resistances";
                case StatId.FireResist: return "Fire Resistance";
                case StatId.ColdResist: return "Cold Resistance";
                case StatId.LightningResist: return "Lightning Resistance";
                case StatId.ChaosResist: return "Chaos Resistance";
                case StatId.LifeRegen: return "Life Regeneration per second";
                default:
                    // Split CamelCase: "MovementSpeed" -> "Movement Speed".
                    var s = stat.ToString();
                    var sb = new System.Text.StringBuilder(s.Length + 4);
                    for (int i = 0; i < s.Length; i++)
                    {
                        if (i > 0 && char.IsUpper(s[i])) sb.Append(' ');
                        sb.Append(s[i]);
                    }
                    return sb.ToString();
            }
        }
    }
}
