using System;
using System.Collections.Generic;

namespace STG.CurveDash.StatEngine
{
    /// <summary>Result of linking a skill gem with its supports: the calc input plus runtime-facing info.</summary>
    public sealed class BuiltSkill
    {
        public SkillCalcInput Input;
        /// <summary>Final tags after supports added theirs.</summary>
        public SkillTag Tags;
        /// <summary>Per linked support, in input order: did it apply?</summary>
        public bool[] SupportApplied = Array.Empty<bool>();
        /// <summary>First active trigger among applied supports (None when the skill is auto-cast normally).</summary>
        public TriggerDef Trigger;
    }

    /// <summary>
    /// Turns a <see cref="SkillDefinition"/> + level/quality + linked supports into a <see cref="SkillCalcInput"/>.
    /// Support compatibility is resolved to a fixed point: a support that adds a tag can enable a later one,
    /// and a support never switches off once it applied.
    /// </summary>
    public static class SkillBuilder
    {
        public static BuiltSkill Build(SkillDefinition skill, int level = 1, int quality = 0, IReadOnlyList<LinkedSupport> supports = null)
        {
            if (skill == null) throw new ArgumentNullException(nameof(skill));
            int count = supports?.Count ?? 0;
            var applied = new bool[count];

            // ---- resolve which supports apply
            var tags = skill.Tags;
            bool changed = true;
            while (changed)
            {
                changed = false;
                for (int i = 0; i < count; i++)
                {
                    var sup = supports[i].Support;
                    if (applied[i] || sup == null || !sup.CanSupport(tags)) continue;
                    applied[i] = true;
                    tags |= sup.AddTags & ~SkillTag.MatchAll;
                    changed = true;
                }
            }

            var lvl = skill.GetLevel(level) ?? new SkillLevel();
            var input = new SkillCalcInput
            {
                Id = skill.Id,
                Tags = tags,
                Scope = skill.Scope | ScopeFromTags(tags),
                UsesWeapon = skill.UsesWeapon,
                WeaponDamageMultiplier = lvl.WeaponDamageMultiplier,
                CastTime = skill.CastTime,
                Cooldown = skill.Cooldown,
                BaseCritChance = lvl.CritChance,
                DamageEffectiveness = lvl.DamageEffectiveness,
                BaseRadius = skill.BaseRadius,
                BaseProjectiles = skill.BaseProjectiles,
                BaseDuration = skill.BaseDuration,
            };

            if (lvl.Damage != null)
                foreach (var d in lvl.Damage)
                    input.SetBaseDamage(d.Type, input.BaseMin[(int)d.Type] + d.Min, input.BaseMax[(int)d.Type] + d.Max);

            // ---- gem mods
            var mods = new List<Modifier>();
            AppendFixed(lvl.Mods, mods, 1f);
            if (quality > 0) AppendFixed(skill.QualityMods, mods, quality);
            input.SkillMods.AddRange(mods, skill);

            // ---- supports
            float mana = lvl.ManaCost;
            var result = new BuiltSkill { SupportApplied = applied };
            for (int i = 0; i < count; i++)
            {
                if (!applied[i]) continue;
                var sup = supports[i].Support;
                mana *= sup.ManaMultiplier > 0f ? sup.ManaMultiplier : 1f;
                if (!result.Trigger.IsActive && sup.Trigger.IsActive) result.Trigger = sup.Trigger;

                var sl = sup.GetLevel(supports[i].Level);
                if (sl == null) continue;
                mods.Clear();
                AppendFixed(sl.Mods, mods, 1f);
                input.SkillMods.AddRange(mods, sup);
            }

            input.ManaCost = mana;
            result.Input = input;
            result.Tags = tags;
            return result;
        }

        /// <summary>Scope bits implied by skill tags, so "increased Area Damage" style mods match without extra authoring.</summary>
        public static ModScope ScopeFromTags(SkillTag tags)
        {
            var s = ModScope.None;
            if ((tags & SkillTag.Melee) != 0) s |= ModScope.Melee;
            if ((tags & SkillTag.Area) != 0) s |= ModScope.Area;
            if ((tags & SkillTag.Projectile) != 0) s |= ModScope.Projectile;
            return s;
        }

        static void AppendFixed(List<ModTemplate> templates, List<Modifier> output, float scale)
        {
            if (templates == null) return;
            foreach (var t in templates) output.Add(t.ToModifier(t.Min * scale));
        }
    }
}
