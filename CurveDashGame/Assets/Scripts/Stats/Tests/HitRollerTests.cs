using NUnit.Framework;

namespace STG.CurveDash.StatEngine.Tests
{
    public class HitRollerTests
    {
        const float Eps = 0.001f;
        static readonly CalcConstants K = new CalcConstants();

        static System.Func<float> Seq(params float[] values)
        {
            int i = 0;
            return () => values[i++ % values.Length];
        }

        static SkillOutput Output()
        {
            var o = new SkillOutput { HitChance = 1f, CritChance = 50f, CritMultiplier = 200f };
            o.Min[(int)DamageType.Physical] = 10; o.Max[(int)DamageType.Physical] = 20;
            o.Min[(int)DamageType.Fire] = 100; o.Max[(int)DamageType.Fire] = 100;
            return o;
        }

        [Test]
        public void RollsWithinRange_AppliesResistAndPenetration()
        {
            var o = Output();
            o.Penetration[(int)DamageType.Fire] = 10;
            var res = new float[DamageTypes.Count];
            res[(int)DamageType.Fire] = 40;

            // crit roll 0.9 (no crit), phys roll 0.5, fire roll anything
            var r = HitRoller.Roll(o, res, 0f, Seq(0.9f, 0.5f, 0f), K);
            Assert.IsTrue(r.Hit);
            Assert.IsFalse(r.Crit);
            Assert.AreEqual(15f, r.PerType[(int)DamageType.Physical], Eps);
            Assert.AreEqual(70f, r.PerType[(int)DamageType.Fire], Eps);
            Assert.AreEqual(85f, r.Damage, Eps);
        }

        [Test]
        public void Crit_MultipliesEveryType()
        {
            var r = HitRoller.Roll(Output(), null, 0f, Seq(0.1f, 0f, 0f), K);
            Assert.IsTrue(r.Crit);
            Assert.AreEqual((10f + 100f) * 2f, r.Damage, Eps);
        }

        [Test]
        public void Miss_DealsNothing_EnemyResistIsCapped()
        {
            var o = Output();
            o.HitChance = 0.5f;
            Assert.IsFalse(HitRoller.Roll(o, null, 0f, Seq(0.7f), K).Hit);

            var res = new float[DamageTypes.Count];
            res[(int)DamageType.Fire] = 200; // capped at 75
            var r = HitRoller.Roll(Output(), res, 0f, Seq(0.9f, 0f, 0f), K);
            Assert.AreEqual(25f, r.PerType[(int)DamageType.Fire], Eps);
        }

        [Test]
        public void Armour_ReducesPhysicalOnly()
        {
            var r = HitRoller.Roll(Output(), null, 100f, Seq(0.9f, 1f, 0f), K);
            float expected = 20f * (1f - 100f / (100f + K.ArmourHitScale * 20f));
            Assert.AreEqual(expected, r.PerType[(int)DamageType.Physical], Eps);
            Assert.AreEqual(100f, r.PerType[(int)DamageType.Fire], Eps);
        }
    }
}
