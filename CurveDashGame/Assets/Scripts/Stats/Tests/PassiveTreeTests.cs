using System.Collections.Generic;
using NUnit.Framework;

namespace STG.CurveDash.StatEngine.Tests
{
    public class PassiveTreeTests
    {
        //  W(1) - 2 - 3 - 4(Notable, +20% dmg) - 5 - R(9)
        //              \
        //               6 - 7(Keystone)
        static PassiveTreeGraph Graph(out List<PassiveNode> nodes, out List<PassiveEdge> edges)
        {
            nodes = new List<PassiveNode>
            {
                new PassiveNode { Id = 1, Name = "Warrior", Type = PassiveNodeType.Start },
                new PassiveNode { Id = 2, Name = "Life", Mods = { ModTemplate.Fixed(StatId.Life, ModOp.Base, 10) } },
                new PassiveNode { Id = 3, Name = "Life" },
                new PassiveNode { Id = 4, Name = "Brute", Type = PassiveNodeType.Notable, Mods = { ModTemplate.Fixed(StatId.Damage, ModOp.Inc, 20) } },
                new PassiveNode { Id = 5, Name = "Bridge" },
                new PassiveNode { Id = 6, Name = "Path" },
                new PassiveNode { Id = 7, Name = "Iron Will", Type = PassiveNodeType.Keystone, Rule = KeystoneRule.RootedWhileCasting,
                    Mods = { ModTemplate.Fixed(StatId.DamageTaken, ModOp.More, -40) } },
                new PassiveNode { Id = 9, Name = "Ranger", Type = PassiveNodeType.Start },
            };
            edges = new List<PassiveEdge>
            {
                new PassiveEdge(1, 2), new PassiveEdge(2, 3), new PassiveEdge(3, 4), new PassiveEdge(4, 5),
                new PassiveEdge(5, 9), new PassiveEdge(3, 6), new PassiveEdge(6, 7),
            };
            return new PassiveTreeGraph(nodes, edges, new[] { 1, 9 });
        }

        [Test]
        public void PathTo_IsShortestAndCostsOnePointPerNode()
        {
            var a = new PassiveAllocation(Graph(out _, out _), 1);
            CollectionAssert.AreEqual(new[] { 2, 3, 4 }, a.PathTo(4));
            Assert.AreEqual(3, a.CostTo(4));
            Assert.IsTrue(a.AllocatePath(4, 3));
            Assert.AreEqual(3, a.PointsSpent);
            CollectionAssert.AreEqual(new[] { 6, 7 }, a.PathTo(7));
        }

        [Test]
        public void AllocatePath_FailsWithoutEnoughPoints()
        {
            var a = new PassiveAllocation(Graph(out _, out _), 1);
            Assert.IsFalse(a.AllocatePath(4, 2));
            Assert.AreEqual(0, a.PointsSpent);
        }

        [Test]
        public void OtherClassStart_IsNeverWalkedThrough()
        {
            var a = new PassiveAllocation(Graph(out _, out _), 9);
            // From Ranger, node 2 is reached via 5-4-3, not through Warrior's start.
            CollectionAssert.AreEqual(new[] { 5, 4, 3, 2 }, a.PathTo(2));
            Assert.IsNull(a.PathTo(1));
        }

        [Test]
        public void Refund_OnlyLeavesThatKeepTheTreeConnected()
        {
            var a = new PassiveAllocation(Graph(out _, out _), 1);
            a.AllocatePath(4, 10);
            a.AllocatePath(7, 10);

            Assert.IsFalse(a.CanRefund(3)); // 4 and 6-7 hang off it
            Assert.IsFalse(a.CanRefund(1)); // start
            Assert.IsTrue(a.Refund(7));
            Assert.IsTrue(a.Refund(6));
            Assert.IsTrue(a.Refund(4));
            Assert.AreEqual(2, a.PointsSpent);
            Assert.AreEqual(2, a.RefundAll());
            Assert.AreEqual(1, a.Allocated.Count);
        }

        [Test]
        public void Load_DropsUnknownAndDisconnectedIds()
        {
            var a = new PassiveAllocation(Graph(out _, out _), 1);
            int dropped = a.Load(new[] { 2, 3, 4, 7, 999 }); // 7 lost its link (6 missing), 999 unknown
            Assert.AreEqual(2, dropped);
            Assert.AreEqual(3, a.PointsSpent);
            Assert.IsTrue(a.IsAllocated(4));
            Assert.IsFalse(a.IsAllocated(7));
        }

        [Test]
        public void Modifiers_AndKeystoneRules_ComeFromAllocatedNodes()
        {
            var a = new PassiveAllocation(Graph(out _, out _), 1);
            a.AllocatePath(7, 10);
            var mods = new List<Modifier>();
            a.AppendModifiers(mods);

            var db = new ModDB();
            db.AddRange(mods, "tree");
            Assert.AreEqual(10f, db.Calc(new CalcQuery(ModScope.None), StatId.Life), 0.001f);
            Assert.AreEqual(0.6f, db.More(new CalcQuery(ModScope.None), StatId.DamageTaken), 0.001f);
            CollectionAssert.AreEqual(new[] { KeystoneRule.RootedWhileCasting }, new List<KeystoneRule>(a.ActiveRules()));
        }

        [Test]
        public void Validate_ReportsBrokenAuthoring()
        {
            Graph(out var nodes, out var edges);
            Assert.IsEmpty(PassiveTreeGraph.Validate(nodes, edges, new[] { 1, 9 }));

            nodes.Add(new PassiveNode { Id = 20, Name = "Island" });
            nodes.Add(new PassiveNode { Id = 2, Name = "Dup" });
            edges.Add(new PassiveEdge(7, 77));
            var issues = PassiveTreeGraph.Validate(nodes, edges, new[] { 1, 3 });
            Assert.IsTrue(issues.Exists(i => i.Contains("Duplicate node id 2")));
            Assert.IsTrue(issues.Exists(i => i.Contains("missing node")));
            Assert.IsTrue(issues.Exists(i => i.Contains("Node 20")));
            Assert.IsTrue(issues.Exists(i => i.Contains("Start node 3 is not of type Start")));
        }
    }
}
