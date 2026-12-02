using System.Collections.Generic;
using STG.CurveDash.StatEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Converts legacy <see cref="PoEAbility"/> / <see cref="SupportAbilityData"/> numbers into
    /// <see cref="SkillDefinition"/> / <see cref="SupportDefinition"/>. Used by the editor migration tool.
    /// The result is a faithful starting point (one gem level); balance comes later.
    /// </summary>
    public static class LegacyGemConverter
    {
        public static DamageType ToDamageType(PoEElementType e)
        {
            switch (e)
            {
                case PoEElementType.Fire: return DamageType.Fire;
                case PoEElementType.Cold: return DamageType.Cold;
                case PoEElementType.Lightning: return DamageType.Lightning;
                case PoEElementType.Chaos: return DamageType.Chaos;
                default: return DamageType.Physical;
            }
        }

        public static SkillTag TagsFor(PoEAbilityType type)
        {
            switch (type)
            {
                case PoEAbilityType.Melee: return SkillTag.Attack | SkillTag.Melee;
                case PoEAbilityType.Ranged: return SkillTag.Attack | SkillTag.Projectile;
                case PoEAbilityType.Aura: return SkillTag.Spell | SkillTag.Aura | SkillTag.Buff | SkillTag.Area;
                default: return SkillTag.Spell;
            }
        }

        public static SkillExecutorKind ExecutorFor(PoEAbilityType type, int projectiles)
        {
            switch (type)
            {
                case PoEAbilityType.Melee: return SkillExecutorKind.Melee;
                case PoEAbilityType.Ranged: return SkillExecutorKind.Projectile;
                case PoEAbilityType.Aura: return SkillExecutorKind.Aura;
                default: return projectiles > 0 ? SkillExecutorKind.Projectile : SkillExecutorKind.Area;
            }
        }

        public static SkillDefinition ToSkill(PoEAbility a)
        {
            var element = ToDamageType(a.Element);
            var tags = TagsFor(a.SkillType) | DamageTypes.TagOf(element);
            bool attack = a.SkillType == PoEAbilityType.Melee || a.SkillType == PoEAbilityType.Ranged;
            if (!attack && a.ProjectileCount > 1) tags |= SkillTag.Projectile;
            if (a.SkillType == PoEAbilityType.Aura) tags |= SkillTag.Duration;

            var level = new SkillLevel
            {
                ManaCost = a.ManaCost,
                WeaponDamageMultiplier = attack ? a.DamageMultiplier : 1f,
                CritChance = a.CriticalChanceBonus,
            };

            if (attack)
            {
                if (a.AddedFlatDamage > 0f) AppendAddedDamage(element, a.AddedFlatDamage, ModScope.None, level.Mods);
            }
            else
            {
                // Legacy spells scaled weapon damage; give them their own base around the flat value instead.
                float flat = a.AddedFlatDamage > 0f ? a.AddedFlatDamage : 10f;
                float scaled = flat * (a.DamageMultiplier > 0f ? a.DamageMultiplier : 1f);
                level.Damage.Add(new TypedDamage(element, scaled * 0.8f, scaled * 1.2f));
            }

            AppendSupportMods(a.SelfModifiers, element, level.Mods);

            return new SkillDefinition
            {
                Id = a.name,
                DisplayName = string.IsNullOrEmpty(a.AbilityName) ? a.name : a.AbilityName,
                Tags = tags,
                Scope = SkillBuilder.ScopeFromTags(tags),
                UsesWeapon = attack,
                CastTime = attack ? 1f : 0.8f,
                Cooldown = a.Cooldown,
                BaseRadius = a.SkillType == PoEAbilityType.Aura || (!attack && a.ProjectileCount <= 0) ? a.AttackRange : 0f,
                BaseProjectiles = a.ProjectileCount,
                BaseDuration = a.SkillType == PoEAbilityType.Aura ? a.Duration : 0f,
                Levels = new List<SkillLevel> { level },
            };
        }

        public static SupportDefinition ToSupport(SupportAbilityData s)
        {
            var def = new SupportDefinition
            {
                Id = s.name,
                DisplayName = string.IsNullOrEmpty(s.AbilityName) ? s.name : s.AbilityName,
            };

            if (s.SupportedSkillTypes != null)
                foreach (var t in s.SupportedSkillTypes)
                    def.RequireAny |= RequirementTag(t);
            if (s.SupportedElements != null)
                foreach (var e in s.SupportedElements)
                    def.AlsoRequireAny |= DamageTypes.TagOf(ToDamageType(e));

            var level = new SupportLevel();
            // Legacy flat fields first, then the data-driven list (same order the legacy aggregation used).
            if (s.DamageMultiplierPercent != 0f) level.Mods.Add(ModTemplate.Fixed(StatId.Damage, ModOp.More, s.DamageMultiplierPercent));
            if (s.AddedFlatDamageBonus != 0f) AppendAddedDamage(DamageType.Physical, s.AddedFlatDamageBonus, ModScope.None, level.Mods);
            if (s.CriticalChanceBonus != 0f) level.Mods.Add(ModTemplate.Fixed(StatId.CritChance, ModOp.Base, s.CriticalChanceBonus));
            if (s.ExtraProjectiles != 0) level.Mods.Add(ModTemplate.Fixed(StatId.ProjectileCount, ModOp.Base, s.ExtraProjectiles));
            if (s.SpeedMultiplierPercent != 0f) AppendSpeed(ModOp.More, s.SpeedMultiplierPercent, level.Mods);
            AppendSupportMods(s.Modifiers, DamageType.Physical, level.Mods);

            def.Levels.Add(level);
            return def;
        }

        static SkillTag RequirementTag(PoEAbilityType t)
        {
            switch (t)
            {
                case PoEAbilityType.Melee: return SkillTag.Melee;
                case PoEAbilityType.Ranged: return SkillTag.Projectile;
                case PoEAbilityType.Aura: return SkillTag.Aura;
                default: return SkillTag.Spell;
            }
        }

        /// <summary>Legacy <see cref="SupportModifier"/> list → engine templates. Unknown combinations are skipped.</summary>
        public static void AppendSupportMods(IEnumerable<SupportModifier> mods, DamageType element, List<ModTemplate> output)
        {
            if (mods == null) return;
            foreach (var m in mods)
                if (m != null) AppendSupportMod(m.Stat, m.Form, m.Value, element, output);
        }

        public static bool AppendSupportMod(SupportStat stat, SupportForm form, float value, DamageType element, List<ModTemplate> output)
        {
            ModOp op = form == SupportForm.More ? ModOp.More : form == SupportForm.Increased ? ModOp.Inc : ModOp.Base;
            switch (stat)
            {
                case SupportStat.Damage when form != SupportForm.Flat:
                    output.Add(ModTemplate.Fixed(StatId.Damage, op, value)); return true;
                case SupportStat.AddedFlatDamage when form == SupportForm.Flat:
                    AppendAddedDamage(element, value, ModScope.None, output); return true;
                case SupportStat.CriticalChance:
                    output.Add(ModTemplate.Fixed(StatId.CritChance, form == SupportForm.Flat ? ModOp.Base : op, value)); return true;
                case SupportStat.ExtraProjectiles when form == SupportForm.Flat:
                    output.Add(ModTemplate.Fixed(StatId.ProjectileCount, ModOp.Base, value)); return true;
                case SupportStat.Speed when form != SupportForm.Flat:
                    AppendSpeed(op, value, output); return true;
                case SupportStat.AreaOfEffect when form != SupportForm.Flat:
                    output.Add(ModTemplate.Fixed(StatId.AreaOfEffect, op, value)); return true;
                case SupportStat.Pierce when form == SupportForm.Flat:
                    output.Add(ModTemplate.Fixed(StatId.Pierce, ModOp.Base, value)); return true;
                case SupportStat.Chain when form == SupportForm.Flat:
                    output.Add(ModTemplate.Fixed(StatId.Chain, ModOp.Base, value)); return true;
                case SupportStat.Duration when form != SupportForm.Flat:
                    output.Add(ModTemplate.Fixed(StatId.Duration, op, value)); return true;
                default:
                    return false;
            }
        }

        static void AppendAddedDamage(DamageType type, float value, ModScope scope, List<ModTemplate> output)
        {
            output.Add(ModTemplate.Fixed(DamageTypes.Min(type), ModOp.Base, value, scope));
            output.Add(ModTemplate.Fixed(DamageTypes.Max(type), ModOp.Base, value, scope));
        }

        // Legacy "speed" drove both attack/cast rate and projectile speed.
        static void AppendSpeed(ModOp op, float value, List<ModTemplate> output)
        {
            output.Add(ModTemplate.Fixed(StatId.AttackSpeed, op, value));
            output.Add(ModTemplate.Fixed(StatId.CastSpeed, op, value));
            output.Add(ModTemplate.Fixed(StatId.ProjectileSpeed, op, value));
        }
    }
}
