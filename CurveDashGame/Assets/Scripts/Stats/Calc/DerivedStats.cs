namespace STG.CurveDash.StatEngine
{
    /// <summary>
    /// Adds the character baseline (per-level pools) and attribute bonuses to the player DB,
    /// and publishes attribute values to the actor state for "per X" conditions.
    /// Call before the offence/defence calculators whenever the player DB or level changes.
    /// </summary>
    public static class DerivedStats
    {
        /// <summary>Source key for every modifier this class adds, so a re-apply replaces the previous set.</summary>
        public static readonly object Source = new object();

        static readonly StatId[] StrStats = { StatId.Strength, StatId.AllAttributes };
        static readonly StatId[] DexStats = { StatId.Dexterity, StatId.AllAttributes };
        static readonly StatId[] IntStats = { StatId.Intelligence, StatId.AllAttributes };

        public static void Apply(ModDB player, int level, ActorState actor, CalcConstants k)
        {
            player.RemoveBySource(Source);

            var q = new CalcQuery(ModScope.None, SkillTag.None, actor);
            float str = player.Calc(q, StrStats, k.BaseAttribute);
            float dex = player.Calc(q, DexStats, k.BaseAttribute);
            float intel = player.Calc(q, IntStats, k.BaseAttribute);

            if (actor != null)
            {
                actor.SetStat(StatId.Strength, str);
                actor.SetStat(StatId.Dexterity, dex);
                actor.SetStat(StatId.Intelligence, intel);
            }

            player.Add(Modifier.Base(StatId.Life, k.BaseLife + k.LifePerLevel * level + k.LifePerStrength * str), Source);
            player.Add(Modifier.Base(StatId.Mana, k.BaseMana + k.ManaPerLevel * level + k.ManaPerIntelligence * intel), Source);
            player.Add(Modifier.Base(StatId.Accuracy, k.BaseAccuracy + k.AccuracyPerDexterity * dex), Source);
            player.Add(Modifier.Base(StatId.MovementSpeed, k.BaseMovementSpeed), Source);

            if (k.StrengthPerMeleeDamagePercent > 0f)
                player.Add(Modifier.Inc(StatId.PhysicalDamage, str / k.StrengthPerMeleeDamagePercent, ModScope.Melee), Source);
            if (k.DexterityPerEvasionPercent > 0f)
                player.Add(Modifier.Inc(StatId.Evasion, dex / k.DexterityPerEvasionPercent), Source);
            if (k.IntelligencePerEnergyShieldPercent > 0f)
                player.Add(Modifier.Inc(StatId.EnergyShield, intel / k.IntelligencePerEnergyShieldPercent), Source);
        }
    }
}
