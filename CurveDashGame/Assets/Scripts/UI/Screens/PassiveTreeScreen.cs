using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Passive tree screen (GDD §5). First visit: pick a class start. Then: the tree on the left (drag to pan, pinch or
    /// wheel to zoom), the picked node on the right. Tapping a node shows its stats and the path it would take;
    /// Allocate spends points on that path. Edits stay pending (free to undo) until Confirm; refunding confirmed
    /// nodes costs gold from level 20.
    /// </summary>
    public class PassiveTreeScreen : GameScreen
    {
        static readonly Color ConfirmedColor = new Color(0.96f, 0.78f, 0.36f, 1f);
        static readonly Color PendingColor = new Color(0.45f, 0.9f, 0.5f, 1f);
        static readonly Color PathColor = new Color(0.55f, 0.75f, 1f, 1f);
        static readonly Color ReachableColor = new Color(0.62f, 0.68f, 0.78f, 1f);
        static readonly Color LockedColor = new Color(0.25f, 0.27f, 0.32f, 1f);
        static readonly Color EdgeIdle = new Color(0.2f, 0.22f, 0.27f, 1f);
        static readonly Color ActionColor = new Color(0.22f, 0.42f, 0.3f, 1f);
        static readonly Color NeutralColor = new Color(0.22f, 0.32f, 0.52f, 1f);
        static readonly Color DangerColor = new Color(0.45f, 0.18f, 0.18f, 1f);
        const float TreeExtent = 1900f;

        static PassiveTreeScreen _instance;
        public static PassiveTreeScreen Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[PassiveTreeScreen]");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<PassiveTreeScreen>();
                }
                return _instance;
            }
        }

        protected override string ScreenTitle => "Passive Tree";

        PassiveTreeService _tree;
        int _selected = -1;
        string _message;
        bool _confirmReset;
        float _zoom = -1f;
        Vector2 _pan;
        PanZoomArea _panZoom;
        bool _viewPortrait;
        Sprite _circle;
        readonly List<int> _path = new List<int>();
        readonly List<string> _lines = new List<string>();

        protected override void OnOpened()
        {
            _tree = Resolve<PassiveTreeService>() ?? PassiveTreeService.Current;
            if (_tree != null) _tree.Changed += OnChanged;
            _message = null;
            _confirmReset = false;
            if (_circle == null) _circle = CircleSprite();
        }

        protected override void OnClosed()
        {
            if (_tree != null)
            {
                _tree.Changed -= OnChanged;
                if (_tree.HasPendingChanges) _tree.Cancel(); // leaving without Confirm undoes the edits
            }
            KeepView();
        }

        void OnChanged() { if (IsOpen) Refresh(); }

        void KeepView()
        {
            if (_panZoom == null) return;
            _zoom = _panZoom.Zoom;
            _pan = _panZoom.Pan;
        }

        protected override void Refresh()
        {
            KeepView();
            if (_viewPortrait != Portrait) { _zoom = -1f; _viewPortrait = Portrait; } // re-fit after a rotation
            UIKit.Clear(Body);
            _panZoom = null;
            if (_tree == null || !_tree.HasTree)
            {
                UIKit.Text(Body, "<color=#8a93a3>The passive tree is not available yet.</color>", 28, TextAnchor.MiddleCenter);
                return;
            }
            if (!_tree.HasStart)
            {
                ClassPicker();
                return;
            }

            // Landscape: tree left, info right. Portrait: tree on top, info below (1080 wide fits only one column).
            RectTransform row;
            if (Portrait)
            {
                row = UIKit.Rect(Body, "Columns", typeof(VerticalLayoutGroup));
                UIKit.Vertical(row, 14f);
            }
            else
            {
                row = UIKit.Rect(Body, "Columns", typeof(HorizontalLayoutGroup));
                UIKit.Horizontal(row, 18f, null, false).childForceExpandHeight = true;
            }
            UIKit.Size(row, flexibleHeight: 1f);

            TreeView(row);
            InfoColumn(row);
        }

        // ------------------------------------------------------------------ class picker

        void ClassPicker()
        {
            UIKit.Size(UIKit.Text(Body, "Choose where your character starts on the tree. You can change class later with a full reset.", 26, TextAnchor.MiddleCenter, UITheme.TextColor), minHeight: 80f);
            var row = UIKit.Rect(Body, "Classes", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(row, 24f, new RectOffset(40, 40, 10, 10));
            hl.childForceExpandHeight = true;
            UIKit.Size(row, flexibleHeight: 1f);

            string[] blurbs =
            {
                "Melee, life and armour.\nHits hard up close and shrugs off damage.",
                "Speed, critical strikes and evasion.\nFast attacks and dodging.",
                "Elemental spells, mana and resistances.\nBig elemental damage.",
            };
            var starts = _tree.Tree.Graph.StartNodes;
            for (int i = 0; i < starts.Count && i < 3; i++)
            {
                int id = starts[i];
                var panel = UIKit.Panel(row, PassiveTreeService.StartName(i), 0.85f);
                var rt = panel.rectTransform;
                UIKit.Vertical(rt, 16f, new RectOffset(30, 30, 30, 30));
                UIKit.Size(panel, flexibleWidth: 1f);
                UIKit.Size(UIKit.Header(rt, PassiveTreeService.StartName(i), 40), minHeight: 60f);
                _lines.Clear();
                PassiveTreeService.Describe(_tree.Tree.Graph.Get(id), _lines);
                var t = UIKit.Text(rt, $"{blurbs[i]}\n\n<color=#9bd88f>{string.Join("\n", _lines)}</color>", 24, TextAnchor.UpperCenter, UITheme.TextColor);
                UIKit.Size(t, flexibleHeight: 1f);
                var b = UIKit.Button(rt, $"Play {PassiveTreeService.StartName(i)}", ActionColor, () => _tree.ChooseStart(id), 30, 90f);
                UIKit.Size(b, minHeight: 90f);
            }
        }

        // ------------------------------------------------------------------ tree

        void TreeView(RectTransform parent)
        {
            var viewport = UIKit.Rect(parent, "Tree", typeof(Image), typeof(RectMask2D), typeof(PanZoomArea));
            viewport.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.05f, 0.85f);
            var vle = UIKit.Size(viewport, flexibleWidth: 1f, flexibleHeight: Portrait ? 0.72f : 1f);
            if (Portrait) vle.preferredHeight = 0f; // height split by weight with the info panel

            var content = UIKit.Rect(viewport, "Content");
            content.anchorMin = content.anchorMax = content.pivot = new Vector2(0.5f, 0.5f);
            content.sizeDelta = new Vector2(TreeExtent, TreeExtent);

            var view = _tree.View;
            var graph = _tree.Tree.Graph;
            _path.Clear();
            if (_selected >= 0 && !view.IsAllocated(_selected))
            {
                var p = view.PathTo(_selected);
                if (p != null) _path.AddRange(p);
            }

            var edges = UIKit.Rect(content, "Edges");
            edges.anchorMin = edges.anchorMax = new Vector2(0.5f, 0.5f);
            foreach (var e in _tree.Tree.Edges)
            {
                var a = graph.Get(e.A);
                var b = graph.Get(e.B);
                if (a == null || b == null) continue;
                Edge(edges, a, b, EdgeColor(e.A, e.B));
            }

            var nodes = UIKit.Rect(content, "Nodes");
            nodes.anchorMin = nodes.anchorMax = new Vector2(0.5f, 0.5f);
            var labels = UIKit.Rect(content, "Labels"); // drawn after every node so no node covers a name
            labels.anchorMin = labels.anchorMax = new Vector2(0.5f, 0.5f);
            foreach (var n in graph.Nodes) Node(nodes, labels, n);

            _panZoom = viewport.GetComponent<PanZoomArea>();
            _panZoom.Content = content;
            if (_zoom < 0f)
            {
                // First open: fit the tree and centre on the chosen start.
                Canvas.ForceUpdateCanvases();
                float zoom = Mathf.Max(0.45f, _panZoom.FitZoom(new Vector2(TreeExtent, TreeExtent)));
                var start = graph.Get(view.StartNode);
                _panZoom.Set(zoom, start != null ? -new Vector2(start.X, start.Y) * zoom * 0.6f : Vector2.zero);
            }
            else _panZoom.Set(_zoom, _pan);
        }

        Color EdgeColor(int a, int b)
        {
            bool ia = _tree.IsAllocated(a), ib = _tree.IsAllocated(b);
            if (ia && ib) return _tree.IsPending(a) || _tree.IsPending(b) ? PendingColor : ConfirmedColor;
            bool pa = ia || _path.Contains(a), pb = ib || _path.Contains(b);
            if (pa && pb && (_path.Contains(a) || _path.Contains(b))) return PathColor;
            if (ia || ib) return ReachableColor * new Color(1f, 1f, 1f, 0.7f);
            return EdgeIdle;
        }

        void Edge(RectTransform parent, PassiveNode a, PassiveNode b, Color color)
        {
            var from = new Vector2(a.X, a.Y);
            var to = new Vector2(b.X, b.Y);
            var rt = UIKit.Rect(parent, "Edge", typeof(Image));
            var img = rt.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = (from + to) * 0.5f;
            rt.sizeDelta = new Vector2(Vector2.Distance(from, to), color == EdgeIdle ? 6f : 10f);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg);
        }

        static float NodeSize(PassiveNodeType type)
        {
            switch (type)
            {
                case PassiveNodeType.Start: return 110f;
                case PassiveNodeType.Keystone: return 100f;
                case PassiveNodeType.Notable: return 78f;
                default: return 52f;
            }
        }

        Color NodeColor(int id)
        {
            if (_tree.IsPending(id)) return PendingColor;
            if (_tree.IsConfirmed(id)) return ConfirmedColor;
            if (_path.Contains(id)) return PathColor;
            return _tree.CostTo(id) == 1 ? ReachableColor : LockedColor;
        }

        void Node(RectTransform parent, RectTransform labels, PassiveNode n)
        {
            float size = NodeSize(n.Type);
            int id = n.Id;

            if (id == _selected)
            {
                var ring = UIKit.Rect(parent, "Selected", typeof(Image));
                var ri = ring.GetComponent<Image>();
                ri.sprite = _circle;
                ri.color = Color.white;
                ri.raycastTarget = false;
                ring.anchorMin = ring.anchorMax = new Vector2(0.5f, 0.5f);
                ring.anchoredPosition = new Vector2(n.X, n.Y);
                ring.sizeDelta = Vector2.one * (size + 18f);
            }

            var rt = UIKit.Rect(parent, "Node" + id, typeof(Image), typeof(Button));
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(n.X, n.Y);
            rt.sizeDelta = Vector2.one * size;
            var img = rt.GetComponent<Image>();
            img.sprite = _circle;
            img.color = NodeColor(id);
            rt.GetComponent<Button>().onClick.AddListener(() => Select(id));

            // Inner dot marks node type: keystones and starts get a dark core.
            if (n.Type == PassiveNodeType.Keystone || n.Type == PassiveNodeType.Start || n.Type == PassiveNodeType.Notable)
            {
                var core = UIKit.Rect(rt, "Core", typeof(Image));
                var ci = core.GetComponent<Image>();
                ci.sprite = _circle;
                ci.color = new Color(0.05f, 0.07f, 0.1f, 0.85f);
                ci.raycastTarget = false;
                UIKit.Stretch(core, size * (n.Type == PassiveNodeType.Notable ? 0.3f : 0.22f));
            }

            if (n.Type != PassiveNodeType.Small)
            {
                // The tree is shown zoomed out (~0.45-0.6), so names are drawn large to stay ≥ 18 on screen.
                var label = UIKit.Text(labels, n.Name, n.Type == PassiveNodeType.Start ? 40 : 34, TextAnchor.UpperCenter, UITheme.TextColor);
                label.gameObject.AddComponent<Outline>().effectColor = new Color(0f, 0f, 0f, 0.9f);
                var lt = label.rectTransform;
                lt.anchorMin = lt.anchorMax = new Vector2(0.5f, 0.5f);
                lt.pivot = new Vector2(0.5f, 1f);
                lt.anchoredPosition = new Vector2(n.X, n.Y - size * 0.5f - 4f);
                lt.sizeDelta = new Vector2(300f, 48f);
                label.horizontalOverflow = HorizontalWrapMode.Overflow;
            }
        }

        // Anti-aliased white disc, made once (the built-in UI sprites are editor-only).
        static Sprite CircleSprite()
        {
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n];
            float c = (n - 1) * 0.5f, r = n * 0.5f - 1f;
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    byte a = (byte)(Mathf.Clamp01(r - d + 0.5f) * 255f);
                    px[y * n + x] = new Color32(255, 255, 255, a);
                }
            tex.SetPixels32(px);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 100f);
        }

        void Select(int id)
        {
            _selected = _selected == id ? -1 : id;
            _message = null;
            _confirmReset = false;
            Refresh();
        }

        // ------------------------------------------------------------------ info column

        void InfoColumn(RectTransform parent)
        {
            var panel = UIKit.Panel(parent, "Info", 0.85f);
            var col = panel.rectTransform;
            UIKit.Vertical(col, 10f, new RectOffset(40, 40, 22, 26)); // clear of the frame art
            if (Portrait)
            {
                var ile = UIKit.Size(panel, flexibleWidth: 1f, flexibleHeight: 0.28f);
                ile.preferredHeight = 0f;
            }
            else UIKit.Size(panel, 520f, -1f, 0f, 1f);

            var view = _tree.View;
            int start = System.Math.Max(0, IndexOfStart(view.StartNode));
            UIKit.Size(UIKit.Header(col, PassiveTreeService.StartName(start), 32), minHeight: 44f);
            string pts = _tree.PointsLeft > 0 ? $"<color=#9bd88f>{_tree.PointsLeft}</color>" : "0";
            UIKit.Size(UIKit.Text(col, $"Points left: <b>{pts}</b> / {_tree.TotalPoints}   <size=20><color=#8a93a3>(1 per level)</color></size>", 24, TextAnchor.MiddleLeft, UITheme.TextColor), minHeight: 40f);

            var node = _selected >= 0 ? _tree.Tree.Graph.Get(_selected) : null;
            if (node == null)
            {
                var hint = UIKit.Text(col, "<color=#8a93a3>Tap a node to see what it gives. Drag to move the tree, pinch or use the wheel to zoom.</color>", 22, TextAnchor.UpperLeft);
                UIKit.Size(hint, flexibleHeight: 1f);
            }
            else NodeDetails(col, node);

            if (!string.IsNullOrEmpty(_message))
                UIKit.Size(UIKit.Text(col, $"<color=#ff9a8a>{_message}</color>", 22, TextAnchor.MiddleLeft), minHeight: 36f);

            if (_tree.HasPendingChanges)
            {
                string gold = _tree.PendingGold > 0 ? $"  <size=20>({_tree.PendingGold} gold)</size>" : "";
                var bar = UIKit.Rect(col, "Pending", typeof(HorizontalLayoutGroup));
                UIKit.Horizontal(bar, 10f);
                UIKit.Size(bar, minHeight: 80f);
                UIKit.Button(bar, "Confirm" + gold, ActionColor, OnConfirm, 26, 80f);
                UIKit.Button(bar, "Undo all", NeutralColor, () => _tree.Cancel(), 26, 80f);
            }

            string resetCost = _tree.ResetGold > 0 ? $"{_tree.ResetGold} gold" : "free";
            string resetLabel = _confirmReset ? $"Tap again to refund everything  <size=20>({resetCost})</size>" : $"Reset tree  <size=20>({resetCost})</size>";
            var reset = UIKit.Button(col, resetLabel, DangerColor, OnReset, 24, 64f);
            UIKit.Size(reset, minHeight: 64f);
            if (_tree.RespecIsFree)
                UIKit.Size(UIKit.Text(col, $"<color=#8a93a3>Respec is free until level {PassiveTreeService.FreeRespecBelowLevel}.</color>  Gold: <color=#f5d17f>{_tree.Gold}</color>", 22, TextAnchor.MiddleLeft), minHeight: 30f);
            else
                UIKit.Size(UIKit.Text(col, $"Gold: <color=#f5d17f>{_tree.Gold}</color>", 22, TextAnchor.MiddleLeft), minHeight: 30f);
        }

        void NodeDetails(RectTransform col, PassiveNode node)
        {
            string type = node.Type == PassiveNodeType.Small ? "Passive" : node.Type.ToString();
            UIKit.Size(UIKit.Text(col, $"<b>{node.Name}</b>  <size=20><color=#8a93a3>{type}</color></size>", 30, TextAnchor.MiddleLeft, UITheme.Gold), minHeight: 50f);

            _lines.Clear();
            PassiveTreeService.Describe(node, _lines);
            var mods = UIKit.Text(col, _lines.Count > 0 ? $"<color=#9bd88f>{string.Join("\n", _lines)}</color>" : "<color=#8a93a3>No bonus</color>", 24, TextAnchor.UpperLeft);
            UIKit.Size(mods, flexibleHeight: 1f);

            int id = node.Id;
            if (_tree.IsAllocated(id))
            {
                if (node.Type == PassiveNodeType.Start) return;
                if (!_tree.CanRefund(id))
                {
                    UIKit.Size(UIKit.Text(col, "<color=#8a93a3>Refund the nodes beyond it first.</color>", 20, TextAnchor.MiddleLeft), minHeight: 34f);
                    return;
                }
                int gold = _tree.RefundGold(id);
                string cost = gold > 0 ? $"  <size=20>({gold} gold on confirm)</size>" : "";
                var b = UIKit.Button(col, "Refund" + cost, NeutralColor, () => _tree.Refund(id), 26, 76f);
                UIKit.Size(b, minHeight: 76f);
                return;
            }

            int pointCost = _tree.CostTo(id);
            if (pointCost < 0)
            {
                UIKit.Size(UIKit.Text(col, "<color=#8a93a3>Cannot be reached from your start.</color>", 20, TextAnchor.MiddleLeft), minHeight: 34f);
                return;
            }
            var allocate = UIKit.Button(col, $"Allocate  <size=20>({pointCost} point{(pointCost == 1 ? "" : "s")})</size>", ActionColor, OnAllocate, 26, 76f);
            UIKit.Size(allocate, minHeight: 76f);
            allocate.interactable = pointCost <= _tree.PointsLeft;
            if (pointCost > _tree.PointsLeft)
                UIKit.Size(UIKit.Text(col, $"<color=#8a93a3>Needs {pointCost - _tree.PointsLeft} more point(s). Level up to earn them.</color>", 20, TextAnchor.MiddleLeft), minHeight: 34f);
        }

        int IndexOfStart(int id)
        {
            var starts = _tree.Tree.Graph.StartNodes;
            for (int i = 0; i < starts.Count; i++) if (starts[i] == id) return i;
            return -1;
        }

        void OnAllocate()
        {
            if (_selected < 0) return;
            _message = _tree.Allocate(_selected) ? null : "Not enough points.";
            if (_message != null) Refresh();
        }

        void OnConfirm()
        {
            _message = _tree.Confirm() ? null : $"Not enough gold ({_tree.PendingGold} needed).";
            if (_message != null) Refresh();
        }

        void OnReset()
        {
            if (!_confirmReset)
            {
                _confirmReset = true; // ask once more: a reset goes back to the class picker
                Refresh();
                return;
            }
            _confirmReset = false;
            int cost = _tree.ResetGold;
            if (!_tree.ResetAll(-1)) { _message = $"Not enough gold ({cost} needed)."; Refresh(); return; }
            _selected = -1;
            _zoom = -1f;
        }
    }
}
