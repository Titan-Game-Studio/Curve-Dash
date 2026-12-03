using System.Collections.Generic;
using NUnit.Framework;

namespace STG.CurveDash.StatEngine.Tests
{
    public class DataTests
    {
        const float Eps = 0.001f;

        static System.Func<float> Seq(params float[] values)
        {
            int i = 0;
            return () => values[i++ % values.Length];
        }

        // ------------------------------------------------------------------ ModTemplate

        [Test]
        public void ModTemplate_ValueAt_LerpsClampsAndRounds()
        {
            var t = new ModTemplate(StatId.Life, ModOp.Base, 10, 20);
            Assert.AreEqual(10f, t.ValueAt(0f), Eps);
            Assert.AreEqual(15f, t.ValueAt(0.5f), Eps);
            Assert.AreEqual(20f, t.ValueAt(2f), Eps);

            var round = new ModTemplate(StatId.Life, ModOp.Base, 10, 20, integer: true);
            Assert.AreEqual(13f, round.ValueAt(0.25f), Eps); // 12.5 rounds away from zero
        }

        [Test]
        public void ModTemplate_Roll_LinkedTemplatesShareTheFraction()
        {
            var templates = new List<ModTemplate>
            {
                new ModTemplate(StatId.PhysicalMin, ModOp.Base, 0, 10),
                new ModTemplate(StatId.PhysicalMax, ModOp.Base, 0, 100, sameRollAsPrevious: true),
                new ModTemplate(StatId.Life, ModOp.Base, 0, 10),
            };
            var values = ModTemplate.Roll(templates, Seq(0.2f, 0.9f));

            Assert.AreEqual(2f, values[0], Eps);
            Assert.AreEqual(20f, values[1], Eps);
            Assert.AreEqual(9f, values[2], Eps);
        }

        [Test]
        public void ModTemplate_AppendModifiers_MissingValuesUseMidpoint()
        {
            var templates = new List<ModTemplate>
            {
                new ModTemplate(StatId.Life, ModOp.Base, 10, 20),
                new ModTemplate(StatId.Damage, ModOp.Inc, 30, 50, ModScope.Spell, SkillTag.Fire),
            };
            var mods = new List<Modifier>();
            ModTemplate.AppendModifiers(templates, new[] { 12f }, mods);

            Assert.AreEqual(2, mods.Count);
            Assert.AreEqual(12f, mods[0].Value, Eps);
            Assert.AreEqual(40f, mods[1].Value, Eps);
            Assert.AreEqual(ModScope.Spell, mods[1].Scope);
            Assert.AreEqual(SkillTag.Fire, mods[1].Tags);
        }

        // ------------------------------------------------------------------ SkillBuilder

        static SkillDefinition Firebolt()
        {
            var lvl1 = new SkillLevel { ManaCost = 10, CritChance = 6, DamageEffectiveness = 1.2f };
            lvl1.Damage.Add(new TypedDamage(DamageType.Fire, 10, 20));
            var lvl2 = new SkillLevel { ManaCost = 12, CritChance = 6 };
            lvl2.Damage.Add(new TypedDamage(DamageType.Fire, 15, 30));
            lvl2.Mods.Add(ModTemplate.Fixed(StatId.Damage, ModOp.Inc, 5));
            return new SkillDefinition
            {
                Id = "firebolt",
                Tags = SkillTag.Spell | SkillTag.Projectile | SkillTag.Fire,
                CastTime = 0.8f,
                BaseProjectiles = 1,
                Levels = new List<SkillLevel> { lvl1, lvl2 },
                QualityMods = new List<ModTemplate> { ModTemplate.Fixed(StatId.Damage, ModOp.Inc, 1) },
            };
        }

        [Test]
        public void SkillBuilder_UsesLevelDataAndClampsLevel()
        {
            var b = SkillBuilder.Build(Firebolt(), level: 9);
            Assert.AreEqual(15f, b.Input.BaseMin[(int)DamageType.Fire], Eps);
            Assert.AreEqual(30f, b.Input.BaseMax[(int)DamageType.Fire], Eps);
            Assert.AreEqual(12f, b.Input.ManaCost, Eps);
            Assert.AreEqual(ModScope.Projectile, b.Input.Scope);

            var q = new CalcQuery(ModScope.Spell | ModScope.Projectile, b.Tags);
            Assert.AreEqual(5f, b.Input.SkillMods.Sum(ModOp.Inc, q, StatId.Damage), Eps);
        }

        [Test]
        public void SkillBuilder_QualityScalesQualityMods()
        {
            var b = SkillBuilder.Build(Firebolt(), level: 1, quality: 20);
            Assert.AreEqual(20f, b.Input.SkillMods.Sum(ModOp.Inc, new CalcQuery(ModScope.Spell, b.Tags), StatId.Damage), Eps);
        }

        [Test]
        public void SkillBuilder_SupportCompatibility_ManaAndTrigger()
        {
            var meleeOnly = new SupportDefinition { Id = "melee", RequireAny = SkillTag.Melee, ManaMultiplier = 2f };
            meleeOnly.Levels.Add(new SupportLevel { Mods = { ModTemplate.Fixed(StatId.Damage, ModOp.More, 100) } });

            var addArea = new SupportDefinition { Id = "burst", RequireAny = SkillTag.Spell, AddTags = SkillTag.Area, ManaMultiplier = 1.5f };
            addArea.Levels.Add(new SupportLevel { Mods = { ModTemplate.Fixed(StatId.Damage, ModOp.More, 20) } });

            // Listed before addArea but only becomes valid once Area is added -> fixed-point resolution.
            var areaOnly = new SupportDefinition { Id = "area", RequireAny = SkillTag.Area, Trigger = new TriggerDef { Kind = TriggerKind.OnCrit, Cooldown = 0.25f } };
            areaOnly.Levels.Add(new SupportLevel { Mods = { ModTemplate.Fixed(StatId.AreaOfEffect, ModOp.Inc, 30) } });

            var b = SkillBuilder.Build(Firebolt(), 1, 0, new[]
            {
                new LinkedSupport(meleeOnly), new LinkedSupport(areaOnly), new LinkedSupport(addArea),
            });

            CollectionAssert.AreEqual(new[] { false, true, true }, b.SupportApplied);
            Assert.IsTrue((b.Tags & SkillTag.Area) != 0);
            Assert.IsTrue((b.Input.Scope & ModScope.Area) != 0);
            Assert.AreEqual(15f, b.Input.ManaCost, Eps);
            Assert.AreEqual(TriggerKind.OnCrit, b.Trigger.Kind);

            var q = new CalcQuery(ModScope.Spell | ModScope.Area | ModScope.Projectile, b.Tags);
            Assert.AreEqual(1.2f, b.Input.SkillMods.More(q, StatId.Damage), Eps);
            Assert.AreEqual(30f, b.Input.SkillMods.Sum(ModOp.Inc, q, StatId.AreaOfEffect), Eps);
        }

        [Test]
        public void SupportDefinition_ExcludeAndSecondRequirementGroup()
        {
            var s = new SupportDefinition { RequireAny = SkillTag.Melee | SkillTag.Projectile, AlsoRequireAny = SkillTag.Fire, Exclude = SkillTag.Aura };
            Assert.IsTrue(s.CanSupport(SkillTag.Attack | SkillTag.Melee | SkillTag.Fire));
            Assert.IsFalse(s.CanSupport(SkillTag.Attack | SkillTag.Melee | SkillTag.Cold));
            Assert.IsFalse(s.CanSupport(SkillTag.Spell | SkillTag.Fire));
            Assert.IsFalse(s.CanSupport(SkillTag.Melee | SkillTag.Fire | SkillTag.Aura));
        }

        [Test]
        public void SkillBuilder_FeedsOffenceCalculator()
        {
            var b = SkillBuilder.Build(Firebolt(), 1);
            var player = new ModDB();
            var o = OffenceCalculator.Calculate(player, b.Input, WeaponStats.Unarmed(), EnemyProfile.None(), new ActorState(), new CalcConstants());

            Assert.AreEqual(10f, o.Min[(int)DamageType.Fire], Eps);
            Assert.AreEqual(20f, o.Max[(int)DamageType.Fire], Eps);
            Assert.AreEqual(1f / 0.8f, o.UsesPerSecond, Eps);
            Assert.Greater(o.Dps, 0f);
        }

        [Test]
        public void AutoCastRule_PresetsFollowTags()
        {
            Assert.AreEqual(AutoCastCondition.BuffMissing, AutoCastRule.DefaultFor(SkillTag.Aura | SkillTag.Spell).Condition);
            Assert.AreEqual(AutoCastCondition.LifeBelow, AutoCastRule.DefaultFor(SkillTag.Guard).Condition);
            Assert.AreEqual(AutoCastTarget.DensestCluster, AutoCastRule.DefaultFor(SkillTag.Spell | SkillTag.Area).Target);
            Assert.AreEqual(AutoCastCondition.Always, AutoCastRule.DefaultFor(SkillTag.Attack | SkillTag.Melee).Condition);
        }
    }
}
