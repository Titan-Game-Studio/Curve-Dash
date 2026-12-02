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

        [Test]
        public void SameInputs_AreCached()
        {
            var calc = new PlayerCalcService(null, null);
            Assert.AreSame(calc.GetSkill(null, null), calc.GetSkill(null, null));
        }
    }
}
