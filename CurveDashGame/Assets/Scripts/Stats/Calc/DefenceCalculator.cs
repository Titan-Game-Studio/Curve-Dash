using System;

namespace STG.CurveDash.StatEngine
{
    /// <summary>
    /// Pools, mitigation and EHP. Expects <see cref="DerivedStats.Apply"/> to have run on the player DB.
    /// EHP = (Life + ES) / taken-multiplier, where the multiplier weights mitigation by the Act's damage mix
    /// and includes evade (attacks only) and block.
    /// </summary>
    public static class DefenceCalculator
    {
        static readonly StatId[] ElementalResistExtra = { StatId.ElementalResist };

        public static DefenceOutput Calculate(ModDB player, DefenceInput input, ActorState actor, CalcConstants k)
        {
            input ??= new DefenceInput();
            var profile = input.Incoming ?? DamageProfile.AllPhysical();
            var q = new CalcQuery(ModScope.None, SkillTag.None, actor);
            var o = new DefenceOutput();

            o.Strength = actor?.GetStat(StatId.Strength) ?? 0f;
            o.Dexterity = actor?.GetStat(StatId.Dexterity) ?? 0f;
            o.Intelligence = actor?.GetStat(StatId.Intelligence) ?? 0f;

            o.Life = Math.Max(1f, player.Calc(q, StatId.Life));
            o.Mana = Math.Max(0f, player.Calc(q, StatId.Mana));
            o.EnergyShield = Math.Max(0f, player.Calc(q, StatId.EnergyShield));
            o.LifeRegen = player.Calc(q, StatId.LifeRegen);
            o.ManaRegen = player.Calc(q, StatId.ManaRegen);
            o.Armour = Math.Max(0f, player.Calc(q, StatId.Armour));
            o.Evasion = Math.Max(0f, player.Calc(q, StatId.Evasion));
            o.BlockChance = Clamp(player.Sum(ModOp.Base, q, StatId.BlockChance), 0f, k.BlockCap);
            o.MovementSpeed = Math.Max(0f, player.Calc(q, StatId.MovementSpeed));
            o.Reflex = player.Calc(q, StatId.Reflex);

            // ---- resists (Physical slot unused)
            for (int t = 1; t < DamageTypes.Count; t++)
            {
                float max = k.ResistMaxDefault;
                if (DamageTypes.IsElemental(t))
                    max += player.Sum(ModOp.Base, q, DamageTypes.ResistMax(t));
                max = Math.Min(max, k.ResistMaxHardCap);

                float res = player.Sum(ModOp.Base, q, DamageTypes.Resist(t));
                if (DamageTypes.IsElemental(t))
                {
                    res += player.Sum(ModOp.Base, q, ElementalResistExtra);
                    res -= input.ResistPenalty;
                }

                o.ResistMax[t] = max;
                o.Resist[t] = Math.Min(res, max);
            }

            // ---- avoidance
            float acc = Math.Max(1f, profile.EnemyAccuracy);
            o.EvadeChance = o.Evasion > 0f ? Math.Min(k.MaxEvadeChance, o.Evasion / (o.Evasion + k.EvadeAccuracyScale * acc)) : 0f;

            // ---- weighted damage taken
            float taken = 0f;
            for (int t = 0; t < DamageTypes.Count; t++)
            {
                float share = profile.Fraction[t];
                if (share <= 0f) continue;
                float mult;
                if (t == (int)DamageType.Physical)
                {
                    float raw = Math.Max(1f, profile.ReferenceHit * share);
                    float reduction = o.Armour > 0f ? Math.Min(k.MaxArmourReduction, o.Armour / (o.Armour + k.ArmourHitScale * raw)) : 0f;
                    mult = 1f - reduction;
                }
                else
                {
                    mult = 1f - o.Resist[t] / 100f;
                }
                taken += share * Math.Max(0f, mult);
            }
            taken *= Math.Max(0f, player.IncMore(q, StatId.DamageTaken));
            taken *= 1f - o.EvadeChance * Clamp(profile.AttackFraction, 0f, 1f);
            taken *= 1f - o.BlockChance / 100f;

            o.DamageTakenMultiplier = Math.Max(k.MinDamageTakenMultiplier, taken);
            o.EffectiveHitPool = (o.Life + o.EnergyShield) / o.DamageTakenMultiplier;
            return o;
        }

        static float Clamp(float v, float min, float max) => v < min ? min : v > max ? max : v;
    }
}
