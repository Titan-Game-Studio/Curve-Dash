using System;

namespace STG.CurveDash.StatEngine
{
    /// <summary>
    /// Hit damage pipeline for one skill:
    /// base → conversion (converted damage keeps its source types' modifiers) → INC/MORE per type
    /// → crit → hit chance → use rate (cooldown capped) → enemy resist/armour → DPS.
    /// </summary>
    public static class OffenceCalculator
    {
        public static SkillOutput Calculate(ModDB player, SkillCalcInput skill, WeaponStats weapon, EnemyProfile enemy, ActorState actor, CalcConstants k)
        {
            weapon ??= WeaponStats.Unarmed();
            enemy ??= EnemyProfile.None();

            var db = skill.SkillMods ?? new ModDB();
            db.Parent = player;

            var scope = skill.Scope | ModScope.Hit | (skill.UsesWeapon ? ModScope.Attack | weapon.Scope : ModScope.Spell);
            var q = new CalcQuery(scope, skill.Tags, actor);
            var output = new SkillOutput { SkillId = skill.Id };

            // ---- base damage per type
            var baseMin = new float[DamageTypes.Count];
            var baseMax = new float[DamageTypes.Count];
            for (int t = 0; t < DamageTypes.Count; t++)
            {
                float addedMin = db.Sum(ModOp.Base, q, DamageTypes.Min(t)) * skill.DamageEffectiveness;
                float addedMax = db.Sum(ModOp.Base, q, DamageTypes.Max(t)) * skill.DamageEffectiveness;
                if (skill.UsesWeapon)
                {
                    baseMin[t] = (weapon.Min[t] + skill.BaseMin[t]) * skill.WeaponDamageMultiplier + addedMin;
                    baseMax[t] = (weapon.Max[t] + skill.BaseMax[t]) * skill.WeaponDamageMultiplier + addedMax;
                }
                else
                {
                    baseMin[t] = skill.BaseMin[t] + addedMin;
                    baseMax[t] = skill.BaseMax[t] + addedMax;
                }
            }

            // ---- conversion table (per source, scaled down when the total exceeds 100%)
            var conv = new float[DamageTypes.Count, DamageTypes.Count];
            var retained = new float[DamageTypes.Count];
            for (int from = 0; from < DamageTypes.Count; from++)
            {
                float total = 0f;
                for (int to = from + 1; to < DamageTypes.Count; to++)
                {
                    var stat = DamageTypes.ConversionStat(from, to);
                    if (stat == null) continue;
                    float v = Math.Max(0f, db.Sum(ModOp.Base, q, stat.Value)) / 100f;
                    conv[from, to] = v;
                    total += v;
                }
                if (total > 1f)
                {
                    for (int to = from + 1; to < DamageTypes.Count; to++) conv[from, to] /= total;
                    total = 1f;
                }
                retained[from] = 1f - total;
            }

            // ---- modifiers per type mask, then final per-type damage
            var incMoreCache = new float[1 << DamageTypes.Count];
            for (int i = 0; i < incMoreCache.Length; i++) incMoreCache[i] = float.NaN;

            float IncMore(int mask)
            {
                if (float.IsNaN(incMoreCache[mask]))
                    incMoreCache[mask] = Math.Max(0f, db.IncMore(q, DamageTypes.DamageStatsFor(mask)));
                return incMoreCache[mask];
            }

            float Full(int type, int mask, float[] bases)
            {
                int m = mask | (1 << type);
                float v = bases[type] * IncMore(m);
                for (int from = 0; from < type; from++)
                {
                    if (conv[from, type] > 0f)
                        v += conv[from, type] * Full(from, m, bases);
                }
                return v;
            }

            float avgHit = 0f, avgVsEnemy = 0f;
            for (int t = 0; t < DamageTypes.Count; t++)
            {
                output.Min[t] = Full(t, 0, baseMin) * retained[t];
                output.Max[t] = Full(t, 0, baseMax) * retained[t];
                float avg = (output.Min[t] + output.Max[t]) * 0.5f;
                avgHit += avg;
                avgVsEnemy += avg * MitigationMultiplier(t, avg, db, q, enemy, k);
            }
            output.AverageHit = avgHit;
            output.AverageHitVsEnemy = avgVsEnemy;

            // ---- crit
            float baseCrit = skill.UsesWeapon ? weapon.CritChance : skill.BaseCritChance;
            float critChance = (baseCrit + db.Sum(ModOp.Base, q, StatId.CritChance)) * db.IncMore(q, StatId.CritChance);
            output.CritChance = Clamp(critChance, 0f, k.CritChanceCap);
            output.CritMultiplier = Math.Max(100f, k.BaseCritMultiplier + db.Sum(ModOp.Base, q, StatId.CritMultiplier));
            output.CritEffect = 1f + output.CritChance / 100f * (output.CritMultiplier / 100f - 1f);

            // ---- hit chance (spells always hit)
            if (skill.UsesWeapon && enemy.Evasion > 0f)
            {
                float acc = Math.Max(0f, db.Calc(q, StatId.Accuracy));
                output.HitChance = Clamp(acc / (acc + k.EvasionWeight * enemy.Evasion), k.MinHitChance, 1f);
            }
            else
            {
                output.HitChance = 1f;
            }

            // ---- use rate
            float rate;
            if (skill.UsesWeapon)
                rate = weapon.AttacksPerSecond * Math.Max(0f, db.IncMore(q, StatId.AttackSpeed));
            else
                rate = (skill.CastTime > 0f ? 1f / skill.CastTime : 1f / k.MinActionTime) * Math.Max(0f, db.IncMore(q, StatId.CastSpeed));
            rate = Math.Min(rate, 1f / k.MinActionTime);

            if (skill.Cooldown > 0f)
            {
                float recovery = Math.Max(0.01f, 1f + db.Sum(ModOp.Inc, q, StatId.CooldownRecovery) / 100f);
                output.Cooldown = skill.Cooldown / recovery;
                rate = Math.Min(rate, 1f / output.Cooldown);
            }
            output.UsesPerSecond = rate;

            // ---- cost and shape
            output.ManaCost = Math.Max(0f, (skill.ManaCost + db.Sum(ModOp.Base, q, StatId.ManaCost)) * db.IncMore(q, StatId.ManaCost));
            output.ManaPerSecond = output.ManaCost * rate;
            output.AreaRadius = skill.BaseRadius * (float)Math.Sqrt(Math.Max(0f, db.IncMore(q, StatId.AreaOfEffect)));
            output.ProjectileCount = (skill.Tags & SkillTag.Projectile) != 0
                ? Math.Max(1, (int)Math.Round(skill.BaseProjectiles + db.Sum(ModOp.Base, q, StatId.ProjectileCount)))
                : 0;
            output.Duration = skill.BaseDuration * Math.Max(0f, db.IncMore(q, StatId.Duration));
            output.Range = skill.UsesWeapon ? weapon.Range : 0f;
            output.LifeLeech = Math.Max(0f, db.Sum(ModOp.Base, q, StatId.LifeLeech));
            output.Pierce = Math.Max(0f, db.Sum(ModOp.Base, q, StatId.Pierce));
            output.Chain = Math.Max(0f, db.Sum(ModOp.Base, q, StatId.Chain));
            output.Knockback = Math.Max(0f, db.Sum(ModOp.Base, q, StatId.Knockback));
            for (int t = 0; t < DamageTypes.Count; t++)
                output.Penetration[t] = DamageTypes.HasPenetration(t) ? db.Sum(ModOp.Base, q, DamageTypes.Penetration(t)) : 0f;

            output.Dps = output.AverageHitVsEnemy * output.CritEffect * output.HitChance * output.UsesPerSecond;
            return output;
        }

        static float MitigationMultiplier(int type, float rawHit, ModDB db, in CalcQuery q, EnemyProfile enemy, CalcConstants k)
        {
            if (type == (int)DamageType.Physical)
            {
                if (enemy.Armour <= 0f || rawHit <= 0f) return 1f;
                float reduction = Math.Min(k.MaxArmourReduction, enemy.Armour / (enemy.Armour + k.ArmourHitScale * rawHit));
                return 1f - reduction;
            }

            float resist = enemy.Resist[type];
            if (DamageTypes.HasPenetration(type))
                resist -= db.Sum(ModOp.Base, q, DamageTypes.Penetration(type));
            return Math.Max(0f, 1f - resist / 100f);
        }

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
