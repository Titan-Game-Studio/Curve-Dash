using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// The shared passive tree (GDD §5): nodes with structured modifiers, undirected edges and the class start nodes.
    /// Edit with Curve-Dash/Passive Tree Editor. Node ids are stable save keys: never reuse one.
    /// </summary>
    [CreateAssetMenu(fileName = "PassiveTree", menuName = "Curve-Dash/Passive Tree")]
    public class PassiveTreeData : ScriptableObject
    {
        public List<PassiveNode> Nodes = new List<PassiveNode>();
        public List<PassiveEdge> Edges = new List<PassiveEdge>();
        [Tooltip("Class start nodes in order: Warrior, Ranger, Mage.")]
        public List<int> StartNodes = new List<int>();
        [Tooltip("Next id handed out by the editor. Only ever grows, so deleted ids are never reused.")]
        public int NextId = 1;

        [System.NonSerialized] PassiveTreeGraph _graph;

        /// <summary>Adjacency view, rebuilt lazily after edits.</summary>
        public PassiveTreeGraph Graph => _graph ??= new PassiveTreeGraph(Nodes, Edges, StartNodes);

        public void Invalidate() => _graph = null;

        void OnValidate() => Invalidate();

        public PassiveNode Find(int id)
        {
            foreach (var n in Nodes) if (n != null && n.Id == id) return n;
            return null;
        }

        public List<string> Validate() => PassiveTreeGraph.Validate(Nodes, Edges, StartNodes);

        /// <summary>New allocation for a character starting at <paramref name="startNode"/>, restored from saved ids.</summary>
        public PassiveAllocation CreateAllocation(int startNode, IEnumerable<int> savedIds = null)
        {
            var a = new PassiveAllocation(Graph, startNode);
            if (savedIds != null) a.Load(savedIds);
            return a;
        }

        // ------------------------------------------------------------------ authoring helpers (editor)

        public PassiveNode AddNode(PassiveNodeType type, Vector2 position, string name = null)
        {
            int id = NextId;
            foreach (var n in Nodes) if (n != null && n.Id >= id) id = n.Id + 1;
            NextId = id + 1;

            var node = new PassiveNode { Id = id, Type = type, X = position.x, Y = position.y, Name = name ?? DefaultName(type) };
            Nodes.Add(node);
            if (type == PassiveNodeType.Start) StartNodes.Add(id);
            Invalidate();
            return node;
        }

        public void RemoveNode(int id)
        {
            Nodes.RemoveAll(n => n == null || n.Id == id);
            Edges.RemoveAll(e => e.A == id || e.B == id);
            StartNodes.Remove(id);
            Invalidate();
        }

        public bool AreConnected(int a, int b)
        {
            foreach (var e in Edges) if (e.Connects(a, b)) return true;
            return false;
        }

        /// <summary>Connects two nodes, or disconnects them when already connected. Returns true if now connected.</summary>
        public bool ToggleEdge(int a, int b)
        {
            if (a == b) return false;
            int removed = Edges.RemoveAll(e => e.Connects(a, b));
            if (removed == 0) Edges.Add(new PassiveEdge(a, b));
            Invalidate();
            return removed == 0;
        }

        public void SetType(PassiveNode node, PassiveNodeType type)
        {
            if (node == null || node.Type == type) return;
            if (node.Type == PassiveNodeType.Start) StartNodes.Remove(node.Id);
            node.Type = type;
            if (type == PassiveNodeType.Start && !StartNodes.Contains(node.Id)) StartNodes.Add(node.Id);
            Invalidate();
        }

        static string DefaultName(PassiveNodeType type)
        {
            switch (type)
            {
                case PassiveNodeType.Notable: return "New Notable";
                case PassiveNodeType.Keystone: return "New Keystone";
                case PassiveNodeType.JewelSocket: return "Jewel Socket";
                case PassiveNodeType.Start: return "Start";
                default: return "Passive";
            }
        }
    }
}
