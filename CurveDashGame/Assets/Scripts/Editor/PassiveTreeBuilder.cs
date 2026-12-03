using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEditor;
using UnityEngine;

namespace STG.CurveDash.EditorTools
{
    /// <summary>
    /// Builds the starter passive tree (Phase 4): one shared tree with three class starts (Warrior, Ranger, Mage)
    /// 120° apart. Each class has two 5-node branches ending in a notable and a 5-node path to a keystone; hybrid
    /// chains link neighbouring starts and meet a central notable. 58 nodes. Rebuilding keeps the same ids as long
    /// as the layout code keeps its order, so saves stay valid. Fine-tune afterwards in Curve-Dash/Passive Tree Editor.
    /// </summary>
    public static class PassiveTreeBuilder
    {
        const string AssetPath = "Assets/Resources/" + PassiveTreeService.ResourcePath + ".asset";

        static ModTemplate M(StatId stat, ModOp op, float v, ModScope scope = ModScope.None) => ModTemplate.Fixed(stat, op, v, scope);
        static ModTemplate Inc(StatId stat, float v) => M(stat, ModOp.Inc, v);
        static ModTemplate More(StatId stat, float v) => M(stat, ModOp.More, v);
        static ModTemplate Flat(StatId stat, float v) => M(stat, ModOp.Base, v);

        sealed class ClassSpec
        {
            public string Name;
            public float Angle;
            public StatId Attribute;
            public string BranchA, NotableA, BranchB, NotableB, Keystone;
            public ModTemplate[][] SmallA, SmallB;
            public ModTemplate[] NotableAMods, NotableBMods, KeystoneMods;
            public KeystoneRule Rule;
        }

        [MenuItem("Curve-Dash/Passive Tree/Build Starter Tree")]
        public static void Build()
        {
            var tree = AssetDatabase.LoadAssetAtPath<PassiveTreeData>(AssetPath);
            if (tree == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                tree = ScriptableObject.CreateInstance<PassiveTreeData>();
                AssetDatabase.CreateAsset(tree, AssetPath);
            }
            Fill(tree);
            EditorUtility.SetDirty(tree);
            AssetDatabase.SaveAssets();

            var issues = tree.Validate();
            if (issues.Count == 0) Debug.Log($"[PassiveTreeBuilder] Built {tree.Nodes.Count} nodes, {tree.Edges.Count} edges at {AssetPath}.");
            else Debug.LogWarning("[PassiveTreeBuilder] Tree issues:\n" + string.Join("\n", issues));
            Selection.activeObject = tree;
        }

        public static void Fill(PassiveTreeData tree)
        {
            tree.Nodes.Clear();
            tree.Edges.Clear();
            tree.StartNodes.Clear();
            tree.NextId = 1;

            var classes = new[]
            {
                new ClassSpec
                {
                    Name = "Warrior", Angle = 210f, Attribute = StatId.Strength,
                    BranchA = "Might", NotableA = "Crushing Blows", BranchB = "Bulwark", NotableB = "Stone Skin", Keystone = "Narrow Path",
                    SmallA = new[] { new[] { Inc(StatId.PhysicalDamage, 10) }, new[] { Flat(StatId.Life, 12) } },
                    NotableAMods = new[] { Inc(StatId.PhysicalDamage, 20), Inc(StatId.AttackSpeed, 8) },
                    SmallB = new[] { new[] { Flat(StatId.Armour, 40) }, new[] { Flat(StatId.Life, 15) } },
                    NotableBMods = new[] { Flat(StatId.Armour, 120), Flat(StatId.Life, 30) },
                    KeystoneMods = new[] { More(StatId.AttackSpeed, 25), More(StatId.CastSpeed, 25), More(StatId.Damage, 20) },
                    Rule = KeystoneRule.TwoSlotsOnly,
                },
                new ClassSpec
                {
                    Name = "Ranger", Angle = 330f, Attribute = StatId.Dexterity,
                    BranchA = "Precision", NotableA = "Quick Draw", BranchB = "Windstep", NotableB = "Fleet Shadow", Keystone = "Glass Arrow",
                    SmallA = new[] { new[] { Inc(StatId.AttackSpeed, 6) }, new[] { Inc(StatId.CritChance, 15) } },
                    NotableAMods = new[] { Inc(StatId.AttackSpeed, 12), Inc(StatId.CritChance, 30) },
                    SmallB = new[] { new[] { Flat(StatId.Evasion, 40) }, new[] { Flat(StatId.Life, 12) } },
                    NotableBMods = new[] { Flat(StatId.Evasion, 120), Flat(StatId.Life, 25) },
                    KeystoneMods = new[] { More(StatId.Damage, 35), Flat(StatId.Life, -40) },
                },
                new ClassSpec
                {
                    Name = "Mage", Angle = 90f, Attribute = StatId.Intelligence,
                    BranchA = "Arcana", NotableA = "Wild Current", BranchB = "Inner Will", NotableB = "Inner Ward", Keystone = "Overcharge",
                    SmallA = new[] { new[] { Inc(StatId.ElementalDamage, 10) }, new[] { Inc(StatId.CastSpeed, 5) } },
                    NotableAMods = new[] { Inc(StatId.ElementalDamage, 25), Inc(StatId.CastSpeed, 8) },
                    SmallB = new[] { new[] { Flat(StatId.Mana, 20) }, new[] { Flat(StatId.ElementalResist, 6) } },
                    NotableBMods = new[] { Flat(StatId.ElementalResist, 12), Flat(StatId.Mana, 40), Flat(StatId.Life, 15) },
                    KeystoneMods = new[] { More(StatId.Damage, 25), Inc(StatId.CritChance, 25), Flat(StatId.Life, -30) },
                },
            };

            // Starts first so StartNodes is ordered Warrior, Ranger, Mage.
            var starts = new int[classes.Length];
            for (int i = 0; i < classes.Length; i++)
            {
                var s = Node(tree, PassiveNodeType.Start, Polar(classes[i].Angle, 210f), classes[i].Name);
                s.Mods.Add(Flat(classes[i].Attribute, 10));
                starts[i] = s.Id;
            }

            for (int i = 0; i < classes.Length; i++) BuildClass(tree, classes[i], starts[i]);

            // Hybrid chains between neighbouring starts, meeting a central notable.
            var hub = Node(tree, PassiveNodeType.Notable, Vector2.zero, "Heart of the Grove");
            hub.Mods.Add(Flat(StatId.AllAttributes, 5));
            hub.Mods.Add(Flat(StatId.Life, 20));

            var hybrids = new[]
            {
                (a: 0, b: 1, name: "Skirmisher", small: new[] { Flat(StatId.Strength, 6), Flat(StatId.Dexterity, 6) },
                    notable: new[] { Inc(StatId.AttackSpeed, 10), Flat(StatId.Armour, 60), Flat(StatId.Evasion, 60) }),
                (a: 1, b: 2, name: "Charged Shots", small: new[] { Flat(StatId.Dexterity, 6), Flat(StatId.Intelligence, 6) },
                    notable: new[] { Inc(StatId.ElementalDamage, 15), Inc(StatId.CritChance, 15) }),
                (a: 2, b: 0, name: "Spellblade", small: new[] { Flat(StatId.Intelligence, 6), Flat(StatId.Strength, 6) },
                    notable: new[] { Inc(StatId.Damage, 15), Flat(StatId.Life, 15) }),
            };
            foreach (var h in hybrids)
            {
                float a1 = classes[h.a].Angle, a2 = classes[h.b].Angle;
                float mid = MidAngle(a1, a2);
                float toward2 = Mathf.DeltaAngle(a1, a2) > 0 ? 1f : -1f;

                var n1 = Node(tree, PassiveNodeType.Small, Polar(a1 + 30f * toward2, 290f), "Versatility");
                n1.Mods.AddRange(h.small);
                var n2 = Node(tree, PassiveNodeType.Notable, Polar(mid, 340f), h.name);
                n2.Mods.AddRange(h.notable);
                var n3 = Node(tree, PassiveNodeType.Small, Polar(a2 - 30f * toward2, 290f), "Versatility");
                n3.Mods.AddRange(h.small);

                Link(tree, starts[h.a], n1.Id);
                Link(tree, n1.Id, n2.Id);
                Link(tree, n2.Id, n3.Id);
                Link(tree, n3.Id, starts[h.b]);
                Link(tree, n2.Id, hub.Id);
            }
            tree.Invalidate();
        }

        static void BuildClass(PassiveTreeData tree, ClassSpec c, int start)
        {
            Branch(tree, start, c.Angle - 17f, c.BranchA, c.SmallA, c.NotableA, c.NotableAMods);
            Branch(tree, start, c.Angle + 17f, c.BranchB, c.SmallB, c.NotableB, c.NotableBMods);

            // Keystone path straight out from the start.
            int prev = start;
            for (int k = 0; k < 4; k++)
            {
                var n = Node(tree, PassiveNodeType.Small, Polar(c.Angle, 340f + 130f * k), c.Attribute.ToString());
                n.Mods.Add(Flat(c.Attribute, 8));
                Link(tree, prev, n.Id);
                prev = n.Id;
            }
            var key = Node(tree, PassiveNodeType.Keystone, Polar(c.Angle, 900f), c.Keystone);
            key.Mods.AddRange(c.KeystoneMods);
            key.Rule = c.Rule;
            Link(tree, prev, key.Id);
        }

        // Four smalls alternating between two mod sets, then a notable.
        static void Branch(PassiveTreeData tree, int start, float angle, string smallName, ModTemplate[][] smalls, string notableName, ModTemplate[] notableMods)
        {
            int prev = start;
            for (int k = 0; k < 4; k++)
            {
                var n = Node(tree, PassiveNodeType.Small, Polar(angle, 300f + 120f * k), smallName);
                n.Mods.AddRange(smalls[k % smalls.Length]);
                Link(tree, prev, n.Id);
                prev = n.Id;
            }
            var notable = Node(tree, PassiveNodeType.Notable, Polar(angle, 300f + 120f * 4 + 20f), notableName);
            notable.Mods.AddRange(notableMods);
            Link(tree, prev, notable.Id);
        }

        static PassiveNode Node(PassiveTreeData tree, PassiveNodeType type, Vector2 pos, string name) =>
            tree.AddNode(type, new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y)), name);

        static void Link(PassiveTreeData tree, int a, int b)
        {
            if (!tree.AreConnected(a, b)) tree.Edges.Add(new PassiveEdge(a, b));
        }

        // Tree units, y up (the UI flips nothing: positive y is drawn upwards).
        static Vector2 Polar(float degrees, float radius)
        {
            float r = degrees * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(r) * radius, Mathf.Sin(r) * radius);
        }

        static float MidAngle(float a, float b) => a + Mathf.DeltaAngle(a, b) * 0.5f;
    }
}
