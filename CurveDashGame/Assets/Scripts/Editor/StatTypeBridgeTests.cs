using System;
using System.Collections.Generic;
using NUnit.Framework;
using STG.CurveDash.StatEngine;

namespace STG.CurveDash.Tests
{
    [TestFixture]
    public class StatTypeBridgeTests
    {
        const float Eps = 0.001f;

        [Test]
        public void EveryLegacyStatTypeIsMapped()
        {
            foreach (StatType t in Enum.GetValues(typeof(StatType)))
                Assert.IsTrue(StatTypeBridge.IsMapped(t), t + " has no engine mapping");
        }

        [Test]
        public void AddedDamage_FansOutToMinAndMaxOfAttacks()
        {
            var mods = StatTypeBridge.Convert(new[] { new StatModifier(StatType.AddedFireDamage, 12) });
            Assert.AreEqual(2, mods.Count);
            Assert.AreEqual(StatId.FireMin, mods[0].Stat);
            Assert.AreEqual(StatId.FireMax, mods[1].Stat);
            Assert.AreEqual(12f, mods[1].Value, Eps);
            Assert.AreEqual(ModScope.Attack, mods[0].Scope);
            Assert.AreEqual(ModOp.Base, mods[0].Op);
        }

        [Test]
        public void IncreasedStats_BecomeIncModifiers()
        {
            var mods = StatTypeBridge.Convert(new[]
            {
                new StatModifier(StatType.IncreasedPhysicalDamage, 40),
                new StatModifier(StatType.IncreasedAttackSpeed, 10),
                new StatModifier(StatType.AddedMovementSpeed, 15),
            });
            Assert.AreEqual(ModOp.Inc, mods[0].Op);
            Assert.AreEqual(StatId.PhysicalDamage, mods[0].Stat);
            Assert.AreEqual(StatId.AttackSpeed, mods[1].Stat);
            Assert.AreEqual(StatId.MovementSpeed, mods[2].Stat);
            Assert.AreEqual(ModOp.Inc, mods[2].Op);
        }

        [Test]
        public void AllResistances_CoversElementalAndChaos()
        {
            var db = new ModDB();
            db.AddRange(StatTypeBridge.Convert(new[] { new StatModifier(StatType.AddedAllResistances, 20) }), "ring");
            var o = DefenceCalculator.Calculate(db, new DefenceInput(), new ActorState(), new CalcConstants());
            Assert.AreEqual(20f, o.Resist[(int)DamageType.Fire], Eps);
            Assert.AreEqual(20f, o.Resist[(int)DamageType.Chaos], Eps);
        }

        [Test]
        public void Templates_KeepBandsAndLinkFanOut()
        {
            var list = new List<ModTemplate>();
            StatTypeBridge.AppendTemplates(StatType.AddedPhysicalDamage, 5, 15, list);
            StatTypeBridge.AppendTemplates(StatType.AddedLife, 20, 40, list);

            Assert.AreEqual(3, list.Count);
            Assert.IsFalse(list[0].SameRollAsPrevious);
            Assert.IsTrue(list[1].SameRollAsPrevious);
            Assert.IsFalse(list[2].SameRollAsPrevious);
            Assert.AreEqual(5f, list[1].Min, Eps);
            Assert.AreEqual(15f, list[1].Max, Eps);
            Assert.AreEqual(StatId.Life, list[2].Stat);
            Assert.IsTrue(list[2].Integer);
        }

        [Test]
        public void LegacySupportMods_MapToEngineOps()
        {
            var list = new List<ModTemplate>();
            Assert.IsTrue(LegacyGemConverter.AppendSupportMod(SupportStat.Damage, SupportForm.More, 30, DamageType.Fire, list));
            Assert.IsTrue(LegacyGemConverter.AppendSupportMod(SupportStat.AddedFlatDamage, SupportForm.Flat, 7, DamageType.Fire, list));
            Assert.IsTrue(LegacyGemConverter.AppendSupportMod(SupportStat.Pierce, SupportForm.Flat, 2, DamageType.Fire, list));
            Assert.IsFalse(LegacyGemConverter.AppendSupportMod(SupportStat.Pierce, SupportForm.More, 2, DamageType.Fire, list));

            Assert.AreEqual(4, list.Count);
            Assert.AreEqual(ModOp.More, list[0].Op);
            Assert.AreEqual(StatId.Damage, list[0].Stat);
            Assert.AreEqual(StatId.FireMin, list[1].Stat);
            Assert.AreEqual(StatId.FireMax, list[2].Stat);
            Assert.AreEqual(StatId.Pierce, list[3].Stat);
        }

        [Test]
        public void LegacyTags_MapToSkillTags()
        {
            Assert.AreEqual(SkillTag.Attack | SkillTag.Melee, LegacyGemConverter.TagsFor(PoEAbilityType.Melee));
            Assert.AreEqual(SkillTag.Attack | SkillTag.Projectile, LegacyGemConverter.TagsFor(PoEAbilityType.Ranged));
            Assert.AreEqual(DamageType.Cold, LegacyGemConverter.ToDamageType(PoEElementType.Cold));
        }
    }
}
