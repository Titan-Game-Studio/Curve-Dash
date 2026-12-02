using NUnit.Framework;
using STG.CurveDash.StatEngine;

namespace STG.CurveDash.Tests
{
    [TestFixture]
    public class PlayerCalcServiceTests
    {
        [Test]
        public void Unarmed_DefaultAttack_HasDpsAndDefence()
        {
            var calc = new PlayerCalcService(null, null);
            var o = calc.GetSkill(null, null);

            Assert.AreEqual(PlayerCalcService.DefaultAttack.Id, o.SkillId);
            Assert.Greater(o.Dps, 0f);
            Assert.Greater(calc.Defence.Life, 0f);
            Assert.Greater(calc.Defence.EffectiveHitPool, 0f);
        }

        [Test]
        public void LevelUp_RebuildsAndRaisesDamageAndLife()
        {
            var calc = new PlayerCalcService(null, null);
            var lvl1 = calc.GetSkill(null, null);
            float life1 = calc.Defence.Life;
            int v1 = calc.Version;

            calc.SetLevel(10);
            var lvl10 = calc.GetSkill(null, null);

            Assert.Greater(calc.Version, v1);
            Assert.Greater(lvl10.AverageHit, lvl1.AverageHit);
            Assert.Greater(calc.Defence.Life, life1);
        }

        static PlayerCalcService.EquipEntry Ring(EquipmentSlot slot, string id, params Modifier[] mods)
            => new PlayerCalcService.EquipEntry(slot, id, mods);

        static PlayerCalcService.EquipEntry Weapon(EquipmentSlot slot, string id, float min, float max, bool twoHanded)
            => new PlayerCalcService.EquipEntry(slot, id, new Modifier[0],
                new WeaponStats { AttacksPerSecond = 1.2f, CritChance = 5f, Scope = twoHanded ? ModScope.TwoHand : ModScope.OneHand }
                    .SetDamage(DamageType.Physical, min, max), twoHanded);

        [Test]
        public void Compare_BetterRing_RaisesDpsAndKeepsCurrentStateUntouched()
        {
            var calc = new PlayerCalcService(null, null);
            var current = new System.Collections.Generic.List<PlayerCalcService.EquipEntry>
            {
                Ring(EquipmentSlot.Ring1, "old ring", Modifier.Base(StatId.Life, 20)),
            };
            calc.EquipmentProvider = () => current;
            calc.GetPrimarySkill(null);
            float lifeNow = calc.Defence.Life;

            var c = calc.CompareWith(Ring(EquipmentSlot.Ring1, "new ring", Modifier.Inc(StatId.Damage, 50)));

            Assert.AreEqual("old ring", c.Replaced);
            Assert.Greater(c.DeltaDps, 0f);
            // +50% increased stacks additively with the small melee bonus from base Strength, so slightly under 50%.
            Assert.That(c.DpsPercent, Is.InRange(45f, 50f));
            Assert.AreEqual(-20f, c.LifeAfter - c.LifeBefore, 0.01f);
            Assert.Less(c.DeltaEhp, 0f);
            Assert.AreEqual(lifeNow, calc.Defence.Life, 0.001f); // compare is a what-if only
        }

        [Test]
        public void Compare_TwoHander_EmptiesOffHand_AndEmptySlotHasNoReplaced()
        {
            var calc = new PlayerCalcService(null, null);
            var current = new System.Collections.Generic.List<PlayerCalcService.EquipEntry>
            {
                Weapon(EquipmentSlot.MainHand, "sword", 10, 20, false),
                Ring(EquipmentSlot.OffHand, "shield", Modifier.Base(StatId.Armour, 500)),
            };
            calc.EquipmentProvider = () => current;
            calc.GetPrimarySkill(null);

            var c = calc.CompareWith(Weapon(EquipmentSlot.MainHand, "greatsword", 30, 60, true));
            Assert.AreEqual("sword", c.Replaced);
            Assert.AreEqual(3f, c.DpsAfter / c.DpsBefore, 0.01f);
            Assert.Less(c.DeltaEhp, 0f); // lost the shield's armour

            var empty = calc.CompareWith(Ring(EquipmentSlot.Amulet, "amulet", Modifier.Base(StatId.Life, 30)));
            Assert.IsNull(empty.Replaced);
            Assert.AreEqual(30f, empty.LifeAfter - empty.LifeBefore, 0.01f);
        }

        [Test]
        public void Passives_AddTheirModifiers()
        {
            var nodes = new System.Collections.Generic.List<PassiveNode>
            {
                new PassiveNode { Id = 1, Type = PassiveNodeType.Start },
                new PassiveNode { Id = 2, Mods = { ModTemplate.Fixed(StatId.Life, ModOp.Base, 25) } },
            };
            var graph = new PassiveTreeGraph(nodes, new[] { new PassiveEdge(1, 2) }, new[] { 1 });
            var alloc = new PassiveAllocation(graph, 1);

            var calc = new PlayerCalcService(null, null);
            calc.Refresh();
            float before = calc.Defence.Life;

            alloc.AllocatePath(2, 1);
            calc.SetPassives(alloc);
            calc.Refresh();
            Assert.AreEqual(before + 25f, calc.Defence.Life, 0.01f);
        }

        [Test]
        public void SameInputs_AreCached()
        {
            var calc = new PlayerCalcService(null, null);
            Assert.AreSame(calc.GetSkill(null, null), calc.GetSkill(null, null));
        }
    }
}
