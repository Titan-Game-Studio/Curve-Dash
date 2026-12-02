using NUnit.Framework;

namespace STG.CurveDash.StatEngine.Tests
{
    public class OffenceCalculatorTests
    {
        const float Eps = 0.01f;
        static CalcConstants K => CalcConstants.Default;

        static SkillCalcInput Spell(DamageType type, float min, float max, float castTime = 1f)
        {
            var s = new SkillCalcInput { Id = "test-spell", Tags = SkillTag.Spell, CastTime = castTime, BaseCritChance = 0f };
            return s.SetBaseDamage(type, min, max);
        }

        static SkillCalcInput Attack() => new SkillCalcInput { Id = "test-attack", Tags = SkillTag.Attack | SkillTag.Melee, Scope = ModScope.Melee, UsesWeapon = true };

        static WeaponStats Weapon(float physMin, float physMax, float aps = 1f) =>
            new WeaponStats { CritChance = 0f, AttacksPerSecond = aps, Scope = ModScope.Sword | ModScope.OneHand }.SetDamage(DamageType.Physical, physMin, physMax);

        [Test]
        public void Spell_BaseDamage_IncreasedAndCastRate()
        {
            var player = new ModDB();
            player.Add(Modifier.Inc(StatId.FireDamage, 50));
            var o = OffenceCalculator.Calculate(player, Spell(DamageType.Fire, 10, 20, 0.5f), null, null, null, K);

            Assert.AreEqual(15f, o.Min[(int)DamageType.Fire], Eps);
            Assert.AreEqual(30f, o.Max[(int)DamageType.Fire], Eps);
            Assert.AreEqual(2f, o.UsesPerSecond, Eps);
            Assert.AreEqual(1f, o.CritEffect, Eps);
            Assert.AreEqual(45f, o.Dps, Eps);
        }

        [Test]
        public void AttackScopedAddedDamage_DoesNotApplyToSpells()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.FireMin, 10, ModScope.Attack));
            player.Add(Modifier.Base(StatId.FireMax, 10, ModScope.Attack));

            var spell = OffenceCalculator.Calculate(player, Spell(DamageType.Cold, 5, 5), null, null, null, K);
            var attack = OffenceCalculator.Calculate(player, Attack(), Weapon(0, 0), null, null, K);

            Assert.AreEqual(0f, spell.Min[(int)DamageType.Fire], Eps);
            Assert.AreEqual(10f, attack.Min[(int)DamageType.Fire], Eps);
        }

        [Test]
        public void Conversion_ConvertedDamageKeepsSourceModifiers()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.PhysicalToFire, 50));
            player.Add(Modifier.Inc(StatId.PhysicalDamage, 100));
            player.Add(Modifier.Inc(StatId.FireDamage, 50));

            var o = OffenceCalculator.Calculate(player, Attack(), Weapon(100, 100), null, null, K);

            // Physical: 100 × (1 + 1.0) × 50% retained = 100
            Assert.AreEqual(100f, o.Min[(int)DamageType.Physical], Eps);
            // Fire: 50% of 100 × (1 + 1.0 phys + 0.5 fire) = 125
            Assert.AreEqual(125f, o.Min[(int)DamageType.Fire], Eps);
            Assert.AreEqual(225f, o.AverageHit, Eps);
        }

        [Test]
        public void Conversion_OverHundredPercent_IsScaledDown()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.PhysicalToFire, 80));
            player.Add(Modifier.Base(StatId.PhysicalToCold, 60));

            var o = OffenceCalculator.Calculate(player, Attack(), Weapon(140, 140), null, null, K);

            Assert.AreEqual(0f, o.Min[(int)DamageType.Physical], Eps);
            Assert.AreEqual(80f, o.Min[(int)DamageType.Fire], Eps);
            Assert.AreEqual(60f, o.Min[(int)DamageType.Cold], Eps);
        }

        [Test]
        public void Conversion_Chains_ThroughSeveralTypes()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.PhysicalToCold, 100));
            player.Add(Modifier.Base(StatId.ColdToFire, 50));
            player.Add(Modifier.Inc(StatId.ColdDamage, 100));

            var o = OffenceCalculator.Calculate(player, Attack(), Weapon(100, 100), null, null, K);

            // Cold keeps 50%: 100 × (1 + 1.0) × 0.5 = 100; Fire gets the other 50% with cold mods: 100 × 2 × 0.5 = 100
            Assert.AreEqual(100f, o.Min[(int)DamageType.Cold], Eps);
            Assert.AreEqual(100f, o.Min[(int)DamageType.Fire], Eps);
        }

        [Test]
        public void Crit_EffectFromChanceAndMultiplier()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.CritMultiplier, 50));
            var skill = Spell(DamageType.Lightning, 100, 100);
            skill.BaseCritChance = 50f;

            var o = OffenceCalculator.Calculate(player, skill, null, null, null, K);

            Assert.AreEqual(50f, o.CritChance, Eps);
            Assert.AreEqual(200f, o.CritMultiplier, Eps);
            Assert.AreEqual(1.5f, o.CritEffect, Eps);
            Assert.AreEqual(150f, o.Dps, Eps);
        }

        [Test]
        public void Crit_IsCapped()
        {
            var player = new ModDB();
            player.Add(Modifier.Inc(StatId.CritChance, 1000));
            var skill = Spell(DamageType.Fire, 1, 1);
            skill.BaseCritChance = 50f;

            Assert.AreEqual(K.CritChanceCap, OffenceCalculator.Calculate(player, skill, null, null, null, K).CritChance, Eps);
        }

        [Test]
        public void Cooldown_CapsUseRate()
        {
            var player = new ModDB();
            player.Add(Modifier.Inc(StatId.CooldownRecovery, 100));
            var skill = Spell(DamageType.Fire, 10, 10, 0.25f);
            skill.Cooldown = 2f;

            var o = OffenceCalculator.Calculate(player, skill, null, null, null, K);

            Assert.AreEqual(1f, o.Cooldown, Eps);
            Assert.AreEqual(1f, o.UsesPerSecond, Eps);
        }

        [Test]
        public void EnemyResist_AndPenetration()
        {
            var enemy = new EnemyProfile();
            enemy.Resist[(int)DamageType.Fire] = 40;
            var player = new ModDB();

            Assert.AreEqual(60f, OffenceCalculator.Calculate(player, Spell(DamageType.Fire, 100, 100), null, enemy, null, K).AverageHitVsEnemy, Eps);

            player.Add(Modifier.Base(StatId.FirePenetration, 10));
            Assert.AreEqual(70f, OffenceCalculator.Calculate(player, Spell(DamageType.Fire, 100, 100), null, enemy, null, K).AverageHitVsEnemy, Eps);
        }

        [Test]
        public void EnemyArmour_ReducesPhysicalHits()
        {
            var enemy = new EnemyProfile { Armour = 600 };
            var o = OffenceCalculator.Calculate(new ModDB(), Attack(), Weapon(100, 100), enemy, null, K);

            // 600 / (600 + 6 × 100) = 50% reduction
            Assert.AreEqual(50f, o.AverageHitVsEnemy, Eps);
        }

        [Test]
        public void Attack_HitChanceFromAccuracyVsEvasion()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.Accuracy, 800));
            var enemy = new EnemyProfile { Evasion = 1000 };

            var o = OffenceCalculator.Calculate(player, Attack(), Weapon(10, 10), enemy, null, K);

            Assert.AreEqual(0.8f, o.HitChance, Eps);
        }

        [Test]
        public void SupportMods_LiveOnTheSkillDb_NotThePlayer()
        {
            var player = new ModDB();
            var withSupport = Spell(DamageType.Fire, 100, 100);
            withSupport.SkillMods.Add(Modifier.More(StatId.Damage, 30));
            var plain = Spell(DamageType.Fire, 100, 100);

            Assert.AreEqual(130f, OffenceCalculator.Calculate(player, withSupport, null, null, null, K).AverageHit, Eps);
            Assert.AreEqual(100f, OffenceCalculator.Calculate(player, plain, null, null, null, K).AverageHit, Eps);
        }

        [Test]
        public void MeleeDamageFromStrength_AppliesToMeleeAttacksOnly()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.Strength, 46)); // 14 base + 46 = 60 Str → +10% melee physical
            var actor = new ActorState();
            DerivedStats.Apply(player, 1, actor, K);

            var melee = OffenceCalculator.Calculate(player, Attack(), Weapon(100, 100), null, actor, K);
            var spell = OffenceCalculator.Calculate(player, Spell(DamageType.Physical, 100, 100), null, null, actor, K);

            Assert.AreEqual(110f, melee.AverageHit, Eps);
            Assert.AreEqual(100f, spell.AverageHit, Eps);
        }
    }

    public class DefenceCalculatorTests
    {
        const float Eps = 0.01f;
        static CalcConstants K => CalcConstants.Default;

        [Test]
        public void DerivedLife_FromLevelAndStrength()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.Strength, 20));
            player.Add(Modifier.Inc(StatId.Life, 10));
            var actor = new ActorState();
            DerivedStats.Apply(player, 10, actor, K);

            var o = DefenceCalculator.Calculate(player, new DefenceInput { Level = 10 }, actor, K);

            Assert.AreEqual(34f, o.Strength, Eps);
            // (50 + 10 × 10 + 0.5 × 34) × 1.1 = 183.7
            Assert.AreEqual(183.7f, o.Life, Eps);
        }

        [Test]
        public void DerivedStats_ReapplyReplacesPreviousSet()
        {
            var player = new ModDB();
            var actor = new ActorState();
            DerivedStats.Apply(player, 1, actor, K);
            int count = player.Count;
            DerivedStats.Apply(player, 5, actor, K);

            Assert.AreEqual(count, player.Count);
        }

        [Test]
        public void Resist_IsCappedByMax_PenaltyApplied()
        {
            var player = new ModDB();
            player.Add(Modifier.Base(StatId.FireResist, 90));
            player.Add(Modifier.Base(StatId.ColdResist, 30));
            player.Add(Modifier.Base(StatId.ElementalResist, 20));
            player.Add(Modifier.Base(StatId.LightningResistMax, 5));
            player.Add(Modifier.Base(StatId.LightningResist, 100));

            var o = DefenceCalculator.Calculate(player, new DefenceInput(), null, K);
            Assert.AreEqual(75f, o.Resist[(int)DamageType.Fire], Eps);
            Assert.AreEqual(50f, o.Resist[(int)DamageType.Cold], Eps);
            Assert.AreEqual(80f, o.Resist[(int)DamageType.Lightning], Eps);

            var penalised = DefenceCalculator.Calculate(player, new DefenceInput { ResistPenalty = 60 }, null, K);
            Assert.AreEqual(50f, penalised.Resist[(int)DamageType.Fire], Eps);
            Assert.AreEqual(-10f, penalised.Resist[(int)DamageType.Cold], Eps);
        }

        [Test]
        public void Ehp_UsesDamageMixAndDamageTaken()
        {
            var player = new ModDB();
            player.Add(Modifier.Override(StatId.Life, 1000));
            player.Add(Modifier.Base(StatId.FireResist, 50));
            var profile = new DamageProfile();
            profile.Fraction[(int)DamageType.Fire] = 1f;
            var input = new DefenceInput { Incoming = profile };

            Assert.AreEqual(2000f, DefenceCalculator.Calculate(player, input, null, K).EffectiveHitPool, 0.5f);

            player.Add(Modifier.More(StatId.DamageTaken, -40));
            Assert.AreEqual(1000f / 0.3f, DefenceCalculator.Calculate(player, input, null, K).EffectiveHitPool, 0.5f);
        }

        [Test]
        public void Ehp_ArmourEvasionAndBlock()
        {
            var player = new ModDB();
            player.Add(Modifier.Override(StatId.Life, 1000));
            player.Add(Modifier.Base(StatId.Armour, 600));
            player.Add(Modifier.Base(StatId.Evasion, 1200));
            player.Add(Modifier.Base(StatId.BlockChance, 20));
            var profile = DamageProfile.AllPhysical();
            profile.ReferenceHit = 100f;
            profile.EnemyAccuracy = 300f;

            var o = DefenceCalculator.Calculate(player, new DefenceInput { Incoming = profile }, null, K);

            // armour 50% reduction; evade 1200 / (1200 + 4 × 300) = 50%; block 20%
            Assert.AreEqual(0.5f, o.EvadeChance, Eps);
            Assert.AreEqual(0.5f * 0.5f * 0.8f, o.DamageTakenMultiplier, 0.001f);
            Assert.AreEqual(1000f / 0.2f, o.EffectiveHitPool, 0.5f);
        }
    }
}
