using NUnit.Framework;

namespace STG.CurveDash.StatEngine.Tests
{
    public class ModDBTests
    {
        const float Eps = 0.001f;
        static readonly CalcQuery Global = new CalcQuery(ModScope.None);

        [Test]
        public void Inc_IsAdditive_More_IsMultiplicative()
        {
            var db = new ModDB();
            db.Add(Modifier.Base(StatId.Life, 100));
            db.Add(Modifier.Inc(StatId.Life, 20));
            db.Add(Modifier.Inc(StatId.Life, 30));
            db.Add(Modifier.More(StatId.Life, 10));
            db.Add(Modifier.More(StatId.Life, 20));

            Assert.AreEqual(100f * 1.5f * 1.1f * 1.2f, db.Calc(Global, StatId.Life), Eps);
        }

        [Test]
        public void Scope_RequiresAllBitsOfTheModifier()
        {
            var db = new ModDB();
            db.Add(Modifier.Inc(StatId.Damage, 25, ModScope.Spell | ModScope.Area));

            Assert.AreEqual(0f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.Spell), StatId.Damage), Eps);
            Assert.AreEqual(25f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.Spell | ModScope.Area | ModScope.Hit), StatId.Damage), Eps);
        }

        [Test]
        public void GlobalModifier_AppliesToEveryQuery()
        {
            var db = new ModDB();
            db.Add(Modifier.Inc(StatId.Damage, 10));

            Assert.AreEqual(10f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.Attack | ModScope.Melee, SkillTag.Fire), StatId.Damage), Eps);
        }

        [Test]
        public void Tags_MatchAnyByDefault_AllWithMatchAll()
        {
            var db = new ModDB();
            db.Add(Modifier.Inc(StatId.Damage, 10, tags: SkillTag.Fire | SkillTag.Cold));
            db.Add(Modifier.Inc(StatId.Damage, 5, tags: SkillTag.Fire | SkillTag.Projectile | SkillTag.MatchAll));

            Assert.AreEqual(10f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.Spell, SkillTag.Fire), StatId.Damage), Eps);
            Assert.AreEqual(15f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.Spell, SkillTag.Fire | SkillTag.Projectile | SkillTag.Spell), StatId.Damage), Eps);
            Assert.AreEqual(0f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.Spell, SkillTag.Lightning), StatId.Damage), Eps);
        }

        [Test]
        public void ParentChain_IsIncluded()
        {
            var player = new ModDB();
            player.Add(Modifier.Inc(StatId.Damage, 10));
            var skill = new ModDB(player);
            skill.Add(Modifier.Inc(StatId.Damage, 20));
            skill.Add(Modifier.More(StatId.Damage, 50));
            player.Add(Modifier.More(StatId.Damage, 10));

            Assert.AreEqual(30f, skill.Sum(ModOp.Inc, Global, StatId.Damage), Eps);
            Assert.AreEqual(1.5f * 1.1f, skill.More(Global, StatId.Damage), Eps);
            Assert.AreEqual(10f, player.Sum(ModOp.Inc, Global, StatId.Damage), Eps);
        }

        [Test]
        public void FlagCondition_AppliesOnlyWhileFlagIsSet()
        {
            var db = new ModDB();
            db.Add(Modifier.Inc(StatId.Damage, 40).WithConditions(ModCondition.When(ActorFlag.LowLife)));
            db.Add(Modifier.Inc(StatId.Damage, 5).WithConditions(ModCondition.Unless(ActorFlag.LowLife)));
            var actor = new ActorState();

            Assert.AreEqual(5f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.None, actor: actor), StatId.Damage), Eps);
            actor.Flags |= ActorFlag.LowLife;
            Assert.AreEqual(40f, db.Sum(ModOp.Inc, new CalcQuery(ModScope.None, actor: actor), StatId.Damage), Eps);
        }

        [Test]
        public void PerAmountCondition_ScalesByWholeSteps()
        {
            var db = new ModDB();
            db.Add(Modifier.Inc(StatId.Damage, 2).WithConditions(ModCondition.Per(StatId.Strength, 10)));
            db.Add(Modifier.More(StatId.Damage, 1).WithConditions(ModCondition.Per(StatId.Strength, 10)));
            var actor = new ActorState();
            actor.SetStat(StatId.Strength, 35);
            var q = new CalcQuery(ModScope.None, actor: actor);

            Assert.AreEqual(6f, db.Sum(ModOp.Inc, q, StatId.Damage), Eps);
            Assert.AreEqual(1.03f, db.More(q, StatId.Damage), Eps);
        }

        [Test]
        public void StatAtLeastCondition()
        {
            var db = new ModDB();
            db.Add(Modifier.Base(StatId.Armour, 50).WithConditions(ModCondition.AtLeast(StatId.Strength, 30)));
            var actor = new ActorState();
            actor.SetStat(StatId.Strength, 29);

            Assert.AreEqual(0f, db.Calc(new CalcQuery(ModScope.None, actor: actor), StatId.Armour), Eps);
            actor.SetStat(StatId.Strength, 30);
            Assert.AreEqual(50f, db.Calc(new CalcQuery(ModScope.None, actor: actor), StatId.Armour), Eps);
        }

        [Test]
        public void Override_WinsOverEverythingElse()
        {
            var db = new ModDB();
            db.Add(Modifier.Base(StatId.Life, 500));
            db.Add(Modifier.Inc(StatId.Life, 100));
            db.Add(Modifier.Override(StatId.Life, 1));

            Assert.AreEqual(1f, db.Calc(Global, StatId.Life), Eps);
        }

        [Test]
        public void Flag_IsTrueWhenAnyMatchingFlagModifierExists()
        {
            var db = new ModDB();
            db.Add(Modifier.Flag(StatId.Reflex, ModScope.Spell));

            Assert.IsFalse(db.Flag(Global, StatId.Reflex));
            Assert.IsTrue(db.Flag(new CalcQuery(ModScope.Spell), StatId.Reflex));
        }

        [Test]
        public void RemoveBySource_RemovesOnlyThatSource()
        {
            var db = new ModDB();
            var ring = new object();
            db.Add(Modifier.Base(StatId.Life, 30), ring);
            db.Add(Modifier.Base(StatId.Life, 20), "tree-node-7");
            db.AddRange(new[] { Modifier.Inc(StatId.Life, 10), Modifier.Base(StatId.Mana, 15) }, ring);

            Assert.AreEqual(3, db.RemoveBySource(ring));
            Assert.AreEqual(1, db.Count);
            Assert.AreEqual(20f, db.Calc(Global, StatId.Life), Eps);
            Assert.AreEqual(1, db.RemoveBySource("tree-node-7"));
            Assert.AreEqual(0, db.Count);
        }
    }
}
