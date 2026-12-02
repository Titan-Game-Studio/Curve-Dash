using System;
using System.Collections.Generic;

namespace STG.CurveDash.StatEngine
{
    public enum PassiveNodeType
    {
        Small,
        Notable,
        Keystone,
        JewelSocket,
        /// <summary>Class start (Warrior / Ranger / Mage). Always allocated for the chosen start, costs no point.</summary>
        Start,
    }

    /// <summary>
    /// Rule changes a keystone makes beyond plain stats (stats go in <see cref="PassiveNode.Mods"/>).
    /// Read by the auto-cast AI and runtime systems. Append only: saves and assets store the number.
    /// </summary>
    public enum KeystoneRule
    {
        None = 0,
        /// <summary>Cast speed is doubled (via mods) but only the first 2 skill slots are used.</summary>
        TwoSlotsOnly = 1,
        /// <summary>No natural mana regeneration; mana is recovered on kill (via mods).</summary>
        ManaOnlyFromKills = 2,
        /// <summary>The character cannot move while casting; takes less damage (via mods).</summary>
        RootedWhileCasting = 3,
    }

    [Serializable]
    public sealed class PassiveNode
    {
        /// <summary>Stable id stored in saves. Never reuse an id after deleting a node.</summary>
        public int Id;
        public string Name;
        public PassiveNodeType Type;
        /// <summary>Layout position in tree units (the UI scales it).</summary>
        public float X;
        public float Y;
        public string IconId;
        /// <summary>Fixed-value modifiers (Min is used).</summary>
        public List<ModTemplate> Mods = new List<ModTemplate>();
        public KeystoneRule Rule;

        /// <summary>Start nodes are free; every other node costs one point.</summary>
        public int Cost => Type == PassiveNodeType.Start ? 0 : 1;
    }

    /// <summary>Undirected connection between two node ids.</summary>
    [Serializable]
    public struct PassiveEdge
    {
        public int A;
        public int B;

        public PassiveEdge(int a, int b)
        {
            A = a;
            B = b;
        }

        public bool Connects(int x, int y) => (A == x && B == y) || (A == y && B == x);
    }

    /// <summary>Read-only adjacency view of a tree, built once from the authored node and edge lists.</summary>
    public sealed class PassiveTreeGraph
    {
        readonly Dictionary<int, PassiveNode> _nodes = new Dictionary<int, PassiveNode>();
        readonly Dictionary<int, List<int>> _adjacent = new Dictionary<int, List<int>>();
        static readonly List<int> NoNeighbours = new List<int>();

        public IReadOnlyCollection<PassiveNode> Nodes => _nodes.Values;
        public IReadOnlyList<int> StartNodes { get; }

        public PassiveTreeGraph(IEnumerable<PassiveNode> nodes, IEnumerable<PassiveEdge> edges, IEnumerable<int> startNodes)
        {
            if (nodes != null)
                foreach (var n in nodes)
                    if (n != null && !_nodes.ContainsKey(n.Id))
                    {
                        _nodes[n.Id] = n;
                        _adjacent[n.Id] = new List<int>();
                    }

            if (edges != null)
                foreach (var e in edges)
                {
                    if (e.A == e.B || !_nodes.ContainsKey(e.A) || !_nodes.ContainsKey(e.B)) continue;
                    if (!_adjacent[e.A].Contains(e.B)) _adjacent[e.A].Add(e.B);
                    if (!_adjacent[e.B].Contains(e.A)) _adjacent[e.B].Add(e.A);
                }

            var starts = new List<int>();
            if (startNodes != null)
                foreach (var s in startNodes)
                    if (_nodes.ContainsKey(s) && !starts.Contains(s)) starts.Add(s);
            StartNodes = starts;
        }

        public bool Contains(int id) => _nodes.ContainsKey(id);
        public PassiveNode Get(int id) => _nodes.TryGetValue(id, out var n) ? n : null;
        public IReadOnlyList<int> Neighbours(int id) => _adjacent.TryGetValue(id, out var l) ? l : NoNeighbours;

        /// <summary>
        /// Shortest path (fewest new nodes) from any node in <paramref name="from"/> to <paramref name="target"/>.
        /// Returns the nodes to add in order, excluding nodes already in <paramref name="from"/>. Empty if the
        /// target is already in the set; null if unreachable. Start nodes of other classes are never walked through.
        /// </summary>
        public List<int> PathTo(ICollection<int> from, int target, int ownStart)
        {
            if (!Contains(target) || from == null || from.Count == 0) return null;
            if (from.Contains(target)) return new List<int>();

            var prev = new Dictionary<int, int>();
            var queue = new Queue<int>();
            foreach (var f in from) { prev[f] = f; queue.Enqueue(f); }

            while (queue.Count > 0)
            {
                int cur = queue.Dequeue();
                foreach (var nb in Neighbours(cur))
                {
                    if (prev.ContainsKey(nb)) continue;
                    if (nb != ownStart && Get(nb).Type == PassiveNodeType.Start) continue;
                    prev[nb] = cur;
                    if (nb == target)
                    {
                        var path = new List<int>();
                        for (int n = target; !from.Contains(n); n = prev[n]) path.Add(n);
                        path.Reverse();
                        return path;
                    }
                    queue.Enqueue(nb);
                }
            }
            return null;
        }

        /// <summary>Nodes reachable from <paramref name="start"/> using only nodes in <paramref name="allowed"/>.</summary>
        public HashSet<int> ReachableWithin(int start, ICollection<int> allowed, int skip = int.MinValue)
        {
            var seen = new HashSet<int>();
            if (!allowed.Contains(start) || start == skip) return seen;
            var stack = new Stack<int>();
            stack.Push(start);
            seen.Add(start);
            while (stack.Count > 0)
            {
                int cur = stack.Pop();
                foreach (var nb in Neighbours(cur))
                    if (nb != skip && allowed.Contains(nb) && seen.Add(nb)) stack.Push(nb);
            }
            return seen;
        }

        /// <summary>Authoring problems: missing starts, edges to unknown ids, nodes no start can reach.</summary>
        public static List<string> Validate(IEnumerable<PassiveNode> nodes, IEnumerable<PassiveEdge> edges, IEnumerable<int> startNodes)
        {
            var issues = new List<string>();
            var ids = new HashSet<int>();
            if (nodes != null)
                foreach (var n in nodes)
                {
                    if (n == null) { issues.Add("Null node entry."); continue; }
                    if (!ids.Add(n.Id)) issues.Add($"Duplicate node id {n.Id}.");
                }

            if (edges != null)
                foreach (var e in edges)
                {
                    if (e.A == e.B) issues.Add($"Edge {e.A}-{e.B} connects a node to itself.");
                    else if (!ids.Contains(e.A) || !ids.Contains(e.B)) issues.Add($"Edge {e.A}-{e.B} points to a missing node.");
                }

            var graph = new PassiveTreeGraph(nodes, edges, startNodes);
            if (graph.StartNodes.Count == 0) issues.Add("No valid start node.");
            foreach (var s in graph.StartNodes)
                if (graph.Get(s).Type != PassiveNodeType.Start) issues.Add($"Start node {s} is not of type Start.");

            var reached = new HashSet<int>();
            var all = new HashSet<int>(ids);
            foreach (var s in graph.StartNodes) reached.UnionWith(graph.ReachableWithin(s, all));
            foreach (var n in graph.Nodes)
                if (!reached.Contains(n.Id)) issues.Add($"Node {n.Id} '{n.Name}' cannot be reached from any start.");
            return issues;
        }
    }

    /// <summary>
    /// A character's allocated passives. Invariant: every allocated node is connected to the chosen start through
    /// allocated nodes. Saves store <see cref="StartNode"/> and <see cref="Allocated"/>.
    /// </summary>
    public sealed class PassiveAllocation
    {
        readonly PassiveTreeGraph _graph;
        readonly HashSet<int> _allocated = new HashSet<int>();

        public int StartNode { get; }
        public IReadOnlyCollection<int> Allocated => _allocated;
        /// <summary>Points spent (start node excluded).</summary>
        public int PointsSpent { get; private set; }

        public PassiveAllocation(PassiveTreeGraph graph, int startNode)
        {
            _graph = graph ?? throw new ArgumentNullException(nameof(graph));
            if (!graph.Contains(startNode) || graph.Get(startNode).Type != PassiveNodeType.Start)
                throw new ArgumentException($"Node {startNode} is not a start node.", nameof(startNode));
            StartNode = startNode;
            _allocated.Add(startNode);
        }

        public bool IsAllocated(int id) => _allocated.Contains(id);

        /// <summary>Nodes (in order) that allocating <paramref name="target"/> would add; null if unreachable.</summary>
        public List<int> PathTo(int target) => _graph.PathTo(_allocated, target, StartNode);

        /// <summary>Points needed to reach and allocate <paramref name="target"/> (-1 if unreachable).</summary>
        public int CostTo(int target)
        {
            var path = PathTo(target);
            if (path == null) return -1;
            int cost = 0;
            foreach (var id in path) cost += _graph.Get(id).Cost;
            return cost;
        }

        /// <summary>Allocates the shortest path to <paramref name="target"/> if it fits in <paramref name="pointsAvailable"/>.</summary>
        public bool AllocatePath(int target, int pointsAvailable)
        {
            var path = PathTo(target);
            if (path == null || path.Count == 0) return false;
            int cost = 0;
            foreach (var id in path) cost += _graph.Get(id).Cost;
            if (cost > pointsAvailable) return false;
            foreach (var id in path) _allocated.Add(id);
            PointsSpent += cost;
            return true;
        }

        /// <summary>True if <paramref name="id"/> is allocated, not the start, and removing it keeps the rest connected.</summary>
        public bool CanRefund(int id)
        {
            if (id == StartNode || !_allocated.Contains(id)) return false;
            var reach = _graph.ReachableWithin(StartNode, _allocated, skip: id);
            return reach.Count == _allocated.Count - 1;
        }

        public bool Refund(int id)
        {
            if (!CanRefund(id)) return false;
            _allocated.Remove(id);
            PointsSpent -= _graph.Get(id).Cost;
            return true;
        }

        /// <summary>Clears everything except the start node. Returns the points given back.</summary>
        public int RefundAll()
        {
            int back = PointsSpent;
            _allocated.Clear();
            _allocated.Add(StartNode);
            PointsSpent = 0;
            return back;
        }

        /// <summary>
        /// Restores a saved allocation. Unknown ids and nodes no longer connected (after a tree update) are dropped;
        /// returns how many saved ids were dropped so the caller can refund those points.
        /// </summary>
        public int Load(IEnumerable<int> savedIds)
        {
            RefundAll();
            var wanted = new HashSet<int> { StartNode };
            int dropped = 0;
            if (savedIds != null)
                foreach (var id in savedIds)
                {
                    if (id == StartNode) continue;
                    if (_graph.Contains(id) && _graph.Get(id).Type != PassiveNodeType.Start) wanted.Add(id);
                    else dropped++;
                }

            var connected = _graph.ReachableWithin(StartNode, wanted);
            foreach (var id in connected)
            {
                if (id == StartNode) continue;
                _allocated.Add(id);
                PointsSpent += _graph.Get(id).Cost;
            }
            dropped += wanted.Count - connected.Count;
            return dropped;
        }

        /// <summary>Modifiers of every allocated node, each tagged with its node as the source.</summary>
        public void AppendModifiers(List<Modifier> output)
        {
            foreach (var id in _allocated)
            {
                var node = _graph.Get(id);
                if (node?.Mods == null) continue;
                foreach (var t in node.Mods) output.Add(t.ToModifier(t.Min).WithSource(node));
            }
        }

        /// <summary>Keystone rules currently active.</summary>
        public IEnumerable<KeystoneRule> ActiveRules()
        {
            foreach (var id in _allocated)
            {
                var node = _graph.Get(id);
                if (node != null && node.Rule != KeystoneRule.None) yield return node.Rule;
            }
        }
    }
}
