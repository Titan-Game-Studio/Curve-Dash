using System;
using System.Collections.Generic;
using STG.CurveDash.StatEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Life, mana and defences still live on the legacy character sheet (<see cref="Stats.StatsManager.Player"/>),
    /// while damage comes from the stat engine. Mirrors the flat (Base) engine modifiers of one source, such as the
    /// passive tree or the run boons, onto the matching sheet stats so both stay in step.
    /// </summary>
    public static class LegacySheetBridge
    {
        static readonly string[] AllSheetStats =
            { "Heart", "Mana", "Armor", "Evasion Rating", "Fire Resistance", "Cold Resistance", "Lightning Resistance", "Chaos Resistance", "Life Regeneration" };

        static readonly string[] None = Array.Empty<string>();
        static readonly string[] Elemental = { "Fire Resistance", "Cold Resistance", "Lightning Resistance" };

        /// <summary>Replaces everything <paramref name="source"/> added to the sheet with the flat values in <paramref name="mods"/>.</summary>
        public static void Apply(Stats.StatsHandler handler, object source, IReadOnlyList<Modifier> mods)
        {
            if (handler == null) return;
            Remove(handler, source);
            if (mods != null)
                foreach (var m in mods)
                {
                    if (m.Op != ModOp.Base) continue;
                    foreach (var name in SheetStats(m.Stat))
                        handler.GetStat(name)?.AddModifier(new Stats.StatMod(m.Value, Stats.StatModType.Flat, source));
                }
            handler.onUpdate?.Invoke();
        }

        public static void Remove(Stats.StatsHandler handler, object source)
        {
            if (handler == null) return;
            foreach (var name in AllSheetStats) handler.GetStat(name)?.RemoveModifiersFromSource(source);
        }

        /// <summary>Legacy sheet stats a flat value of <paramref name="stat"/> goes to.</summary>
        static string[] SheetStats(StatId stat)
        {
            switch (stat)
            {
                case StatId.Life: return new[] { "Heart" };
                case StatId.Mana: return new[] { "Mana" };
                case StatId.Armour: return new[] { "Armor" };
                case StatId.Evasion: return new[] { "Evasion Rating" };
                case StatId.LifeRegen: return new[] { "Life Regeneration" };
                case StatId.FireResist: return new[] { "Fire Resistance" };
                case StatId.ColdResist: return new[] { "Cold Resistance" };
                case StatId.LightningResist: return new[] { "Lightning Resistance" };
                case StatId.ChaosResist: return new[] { "Chaos Resistance" };
                case StatId.ElementalResist: return Elemental;
                default: return None;
            }
        }
    }
}
