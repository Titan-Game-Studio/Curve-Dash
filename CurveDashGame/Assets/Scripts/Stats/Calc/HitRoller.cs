using System;

namespace STG.CurveDash.StatEngine
{
    /// <summary>Result of one rolled hit against one enemy.</summary>
    public struct HitResult
    {
        public bool Hit;
        public bool Crit;
        public float Damage;
        /// <summary>Damage per <see cref="DamageType"/> after mitigation and crit.</summary>
        public float[] PerType;
    }

    /// <summary>
    /// Turns a cached <see cref="SkillOutput"/> into one concrete hit: roll each type in [Min, Max], mitigate by the
    /// enemy's resist (minus penetration) or armour, then roll hit and crit. Runtime combat calls this; the averages
    /// in <see cref="SkillOutput"/> stay for UI and offline estimates.
    /// </summary>
    public static class HitRoller
    {
        /// <param name="enemyResist">Percent resist per type (Physical slot ignored). Null = no resist.</param>
        /// <param name="next">Uniform [0,1) source.</param>
        public static HitResult Roll(SkillOutput o, float[] enemyResist, float enemyArmour, Func<float> next, CalcConstants k)
        {
            var r = new HitResult { PerType = new float[DamageTypes.Count] };
            if (o == null) return r;

            if (o.HitChance < 1f && next() >= o.HitChance) return r;
            r.Hit = true;
            r.Crit = o.CritChance > 0f && next() * 100f < o.CritChance;
            float critMult = r.Crit ? o.CritMultiplier / 100f : 1f;

            for (int t = 0; t < DamageTypes.Count; t++)
            {
                float max = o.Max[t];
                if (max <= 0f) continue;
                float min = Math.Min(o.Min[t], max);
                float raw = min + (max - min) * next();

                float mult;
                if (t == (int)DamageType.Physical)
                {
                    mult = enemyArmour > 0f ? 1f - Math.Min(k.MaxArmourReduction, enemyArmour / (enemyArmour + k.ArmourHitScale * raw)) : 1f;
                }
                else
                {
                    float res = enemyResist != null && t < enemyResist.Length ? Math.Min(enemyResist[t], k.ResistMaxDefault) : 0f;
                    res -= o.Penetration[t];
                    mult = Math.Max(0f, 1f - res / 100f);
                }

                float dmg = raw * mult * critMult;
                r.PerType[t] = dmg;
                r.Damage += dmg;
            }
            return r;
        }
    }
}
