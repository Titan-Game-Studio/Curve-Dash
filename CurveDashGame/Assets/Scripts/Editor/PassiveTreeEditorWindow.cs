using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEditor;
using UnityEngine;

namespace STG.CurveDash.EditorTools
{
    /// <summary>
    /// Node-graph editor for <see cref="PassiveTreeData"/>.
    /// Left click: select / drag a node. Shift + click: connect or disconnect with the selected node.
    /// Right click: add a node here, delete, toggle link. Middle drag or Alt + left drag: pan. Wheel: zoom.
    /// Delete key removes the selected node. Everything is undoable.
    /// </summary>
    public class PassiveTreeEditorWindow : EditorWindow
    {
        const float InspectorWidth = 320f;
        const float ToolbarHeight = 22f;
        const float PixelsPerUnit = 40f;

        PassiveTreeData _tree;
        Vector2 _pan;
        float _zoom = 1f;
        int _selected = -1;
        bool _dragging;
        string _search = "";
        List<string> _issues;
        Vector2 _inspectorScroll;
        SerializedObject _so;

        [MenuItem("Curve-Dash/Passive Tree Editor")]
        public static void Open() => GetWindow<PassiveTreeEditorWindow>("Passive Tree");

        public static void Open(PassiveTreeData tree)
        {
            var w = GetWindow<PassiveTreeEditorWindow>("Passive Tree");
            w.SetTree(tree);
        }

        void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
            if (_tree == null && Selection.activeObject is PassiveTreeData t) SetTree(t);
        }

        void OnDisable() => Undo.undoRedoPerformed -= OnUndoRedo;

        void OnUndoRedo()
        {
            if (_tree != null) _tree.Invalidate();
            _so?.Update();
            Repaint();
        }

        void SetTree(PassiveTreeData tree)
        {
            _tree = tree;
            _so = tree != null ? new SerializedObject(tree) : null;
            _selected = -1;
            _issues = null;
            FrameAll();
        }

        // ------------------------------------------------------------------ layout

        void OnGUI()
        {
            DrawToolbar();
            if (_tree == null)
            {
                EditorGUILayout.HelpBox("Pick a PassiveTreeData asset or create a new one.", MessageType.Info);
                return;
            }

            var canvas = new Rect(0, ToolbarHeight, position.width - InspectorWidth, position.height - ToolbarHeight);
            var inspector = new Rect(canvas.xMax, ToolbarHeight, InspectorWidth, canvas.height);

            HandleCanvasInput(canvas);
            DrawCanvas(canvas);
            DrawInspector(inspector);
        }

        void DrawToolbar()
        {
            using (new EditorGUILayout.HorizontalScope(EditorStyles.toolbar))
            {
                var picked = (PassiveTreeData)EditorGUILayout.ObjectField(_tree, typeof(PassiveTreeData), false, GUILayout.Width(220));
                if (picked != _tree) SetTree(picked);

                if (GUILayout.Button("New", EditorStyles.toolbarButton, GUILayout.Width(40))) CreateTreeAsset();
                using (new EditorGUI.DisabledScope(_tree == null))
                {
                    if (GUILayout.Button("Starter Layout", EditorStyles.toolbarButton, GUILayout.Width(95))) GenerateStarterLayout();
                    if (GUILayout.Button("Validate", EditorStyles.toolbarButton, GUILayout.Width(60))) _issues = _tree.Validate();
                    if (GUILayout.Button("Frame", EditorStyles.toolbarButton, GUILayout.Width(50))) FrameAll();
                }
                GUILayout.FlexibleSpace();
                GUILayout.Label("Search", GUILayout.Width(45));
                _search = GUILayout.TextField(_search, EditorStyles.toolbarSearchField, GUILayout.Width(160));
            }
        }

        // ------------------------------------------------------------------ canvas

        Vector2 ToScreen(PassiveNode n, Rect canvas) =>
            canvas.center + _pan + new Vector2(n.X, n.Y) * PixelsPerUnit * _zoom;

        Vector2 ToTree(Vector2 screen, Rect canvas) =>
            (screen - canvas.center - _pan) / (PixelsPerUnit * _zoom);

        static float Radius(PassiveNodeType t)
        {
            switch (t)
            {
                case PassiveNodeType.Start: return 16f;
                case PassiveNodeType.Keystone: return 14f;
                case PassiveNodeType.Notable: return 11f;
                case PassiveNodeType.JewelSocket: return 10f;
                default: return 7f;
            }
        }

        static Color Fill(PassiveNodeType t)
        {
            switch (t)
            {
                case PassiveNodeType.Start: return new Color(0.95f, 0.78f, 0.3f);
                case PassiveNodeType.Keystone: return new Color(0.85f, 0.35f, 0.35f);
                case PassiveNodeType.Notable: return new Color(0.45f, 0.7f, 0.95f);
                case PassiveNodeType.JewelSocket: return new Color(0.55f, 0.9f, 0.6f);
                default: return new Color(0.75f, 0.75f, 0.78f);
            }
        }

        void DrawCanvas(Rect canvas)
        {
            EditorGUI.DrawRect(canvas, new Color(0.11f, 0.12f, 0.14f));
            GUI.BeginClip(canvas);
            var local = new Rect(0, 0, canvas.width, canvas.height);

            // grid
            Handles.color = new Color(1f, 1f, 1f, 0.04f);
            float step = PixelsPerUnit * _zoom;
            if (step > 6f)
            {
                var origin = local.center + _pan;
                for (float x = origin.x % step; x < local.width; x += step) Handles.DrawLine(new Vector3(x, 0), new Vector3(x, local.height));
                for (float y = origin.y % step; y < local.height; y += step) Handles.DrawLine(new Vector3(0, y), new Vector3(local.width, y));
            }

            // edges
            foreach (var e in _tree.Edges)
            {
                var a = _tree.Find(e.A);
                var b = _tree.Find(e.B);
                if (a == null || b == null) continue;
                bool hot = e.A == _selected || e.B == _selected;
                Handles.color = hot ? new Color(1f, 0.85f, 0.4f) : new Color(0.55f, 0.58f, 0.65f);
                Handles.DrawAAPolyLine(hot ? 4f : 2.5f, ToScreen(a, local), ToScreen(b, local));
            }

            // nodes
            bool searching = !string.IsNullOrEmpty(_search);
            var labelStyle = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, normal = { textColor = new Color(0.85f, 0.87f, 0.9f) } };
            foreach (var n in _tree.Nodes)
            {
                if (n == null) continue;
                var p = ToScreen(n, local);
                float r = Radius(n.Type) * Mathf.Clamp(_zoom, 0.5f, 2f);
                bool match = searching && Matches(n, _search);

                if (n.Id == _selected || match)
                {
                    Handles.color = n.Id == _selected ? Color.white : new Color(1f, 0.9f, 0.2f);
                    Handles.DrawSolidDisc(p, Vector3.forward, r + 3f);
                }
                Handles.color = searching && !match ? Fill(n.Type) * 0.45f : Fill(n.Type);
                Handles.DrawSolidDisc(p, Vector3.forward, r);
                if (n.Rule != KeystoneRule.None)
                {
                    Handles.color = Color.black;
                    Handles.DrawWireDisc(p, Vector3.forward, r * 0.6f);
                }

                if (_zoom >= 0.7f || n.Type != PassiveNodeType.Small || n.Id == _selected)
                    GUI.Label(new Rect(p.x - 70f, p.y + r + 1f, 140f, 16f), n.Name, labelStyle);
            }

            GUI.EndClip();

            var hint = new Rect(canvas.x + 6, canvas.yMax - 20, canvas.width - 12, 18);
            GUI.Label(hint, $"Nodes {_tree.Nodes.Count}  ·  Links {_tree.Edges.Count}  ·  Shift+click: link  ·  Right click: add/delete  ·  Middle/Alt drag: pan  ·  Wheel: zoom", EditorStyles.miniLabel);
        }

        static bool Matches(PassiveNode n, string q)
        {
            if (!string.IsNullOrEmpty(n.Name) && n.Name.IndexOf(q, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (n.Mods != null)
                foreach (var m in n.Mods)
                    if (m.Stat.ToString().IndexOf(q, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        PassiveNode HitTest(Vector2 mouse, Rect canvas)
        {
            PassiveNode best = null;
            float bestDist = float.MaxValue;
            foreach (var n in _tree.Nodes)
            {
                if (n == null) continue;
                float r = Radius(n.Type) * Mathf.Clamp(_zoom, 0.5f, 2f) + 3f;
                float d = Vector2.Distance(ToScreen(n, canvas), mouse);
                if (d <= r && d < bestDist) { best = n; bestDist = d; }
            }
            return best;
        }

        void HandleCanvasInput(Rect canvas)
        {
            var e = Event.current;
            if (!canvas.Contains(e.mousePosition) && e.type != EventType.MouseUp && e.type != EventType.MouseDrag) return;

            switch (e.type)
            {
                case EventType.ScrollWheel:
                {
                    float old = _zoom;
                    _zoom = Mathf.Clamp(_zoom * (e.delta.y > 0 ? 0.9f : 1.1f), 0.2f, 3f);
                    // keep the point under the mouse fixed
                    var fromCenter = e.mousePosition - canvas.center - _pan;
                    _pan -= fromCenter * (_zoom / old - 1f);
                    e.Use();
                    break;
                }
                case EventType.MouseDown when e.button == 2 || (e.button == 0 && e.alt):
                    e.Use();
                    break;
                case EventType.MouseDrag when e.button == 2 || (e.button == 0 && e.alt):
                    _pan += e.delta;
                    e.Use();
                    break;
                case EventType.MouseDown when e.button == 0:
                {
                    var hit = HitTest(e.mousePosition, canvas);
                    if (hit != null && e.shift && _selected >= 0 && hit.Id != _selected)
                    {
                        Undo.RecordObject(_tree, "Toggle passive link");
                        _tree.ToggleEdge(_selected, hit.Id);
                        Dirty();
                    }
                    else
                    {
                        _selected = hit != null ? hit.Id : -1;
                        _dragging = hit != null;
                        if (_dragging) Undo.RecordObject(_tree, "Move passive node");
                        GUI.FocusControl(null);
                    }
                    e.Use();
                    break;
                }
                case EventType.MouseDrag when e.button == 0 && _dragging && _selected >= 0:
                {
                    var n = _tree.Find(_selected);
                    if (n != null)
                    {
                        n.X += e.delta.x / (PixelsPerUnit * _zoom);
                        n.Y += e.delta.y / (PixelsPerUnit * _zoom);
                        Dirty();
                    }
                    e.Use();
                    break;
                }
                case EventType.MouseUp when e.button == 0 && _dragging:
                {
                    _dragging = false;
                    var n = _tree.Find(_selected);
                    if (n != null && !e.control) { n.X = Mathf.Round(n.X * 4f) / 4f; n.Y = Mathf.Round(n.Y * 4f) / 4f; Dirty(); }
                    e.Use();
                    break;
                }
                case EventType.ContextClick:
                    ShowContextMenu(e.mousePosition, canvas);
                    e.Use();
                    break;
                case EventType.KeyDown when (e.keyCode == KeyCode.Delete || e.keyCode == KeyCode.Backspace) && _selected >= 0
                                           && GUIUtility.keyboardControl == 0:
                    DeleteSelected();
                    e.Use();
                    break;
            }
        }

        void ShowContextMenu(Vector2 mouse, Rect canvas)
        {
            var hit = HitTest(mouse, canvas);
            var pos = ToTree(mouse, canvas);
            var menu = new GenericMenu();
            foreach (PassiveNodeType t in System.Enum.GetValues(typeof(PassiveNodeType)))
            {
                var type = t;
                menu.AddItem(new GUIContent("Add/" + type), false, () => AddNodeAt(type, pos, linkTo: _selected));
            }
            if (hit != null)
            {
                menu.AddSeparator("");
                int id = hit.Id;
                menu.AddItem(new GUIContent("Delete '" + hit.Name + "'"), false, () => { _selected = id; DeleteSelected(); });
                if (_selected >= 0 && _selected != id)
                {
                    int sel = _selected;
                    menu.AddItem(new GUIContent(_tree.AreConnected(sel, id) ? "Unlink from selected" : "Link to selected"), false, () =>
                    {
                        Undo.RecordObject(_tree, "Toggle passive link");
                        _tree.ToggleEdge(sel, id);
                        Dirty();
                    });
                }
            }
            menu.ShowAsContext();
        }

        void AddNodeAt(PassiveNodeType type, Vector2 treePos, int linkTo)
        {
            Undo.RecordObject(_tree, "Add passive node");
            var node = _tree.AddNode(type, new Vector2(Mathf.Round(treePos.x * 4f) / 4f, Mathf.Round(treePos.y * 4f) / 4f));
            if (linkTo >= 0 && _tree.Find(linkTo) != null) _tree.ToggleEdge(linkTo, node.Id);
            _selected = node.Id;
            Dirty();
        }

        void DeleteSelected()
        {
            if (_selected < 0) return;
            Undo.RecordObject(_tree, "Delete passive node");
            _tree.RemoveNode(_selected);
            _selected = -1;
            Dirty();
        }

        void Dirty()
        {
            _tree.Invalidate();
            EditorUtility.SetDirty(_tree);
            _so?.Update();
            Repaint();
        }

        // ------------------------------------------------------------------ inspector

        void DrawInspector(Rect rect)
        {
            EditorGUI.DrawRect(rect, new Color(0.17f, 0.17f, 0.19f));
            GUILayout.BeginArea(new Rect(rect.x + 8, rect.y + 6, rect.width - 16, rect.height - 12));
            _inspectorScroll = GUILayout.BeginScrollView(_inspectorScroll);

            DrawSummary();

            var node = _selected >= 0 ? _tree.Find(_selected) : null;
            if (node == null)
            {
                EditorGUILayout.HelpBox("Select a node to edit it.", MessageType.None);
            }
            else
            {
                DrawNodeInspector(node);
            }

            if (_issues != null)
            {
                EditorGUILayout.Space();
                EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
                if (_issues.Count == 0) EditorGUILayout.HelpBox("No problems found.", MessageType.Info);
                foreach (var issue in _issues) EditorGUILayout.HelpBox(issue, MessageType.Warning);
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        void DrawSummary()
        {
            int small = 0, notable = 0, keystone = 0, jewel = 0, start = 0;
            foreach (var n in _tree.Nodes)
            {
                if (n == null) continue;
                switch (n.Type)
                {
                    case PassiveNodeType.Small: small++; break;
                    case PassiveNodeType.Notable: notable++; break;
                    case PassiveNodeType.Keystone: keystone++; break;
                    case PassiveNodeType.JewelSocket: jewel++; break;
                    case PassiveNodeType.Start: start++; break;
                }
            }
            EditorGUILayout.LabelField("Tree", EditorStyles.boldLabel);
            EditorGUILayout.LabelField($"Start {start}  ·  Small {small}  ·  Notable {notable}");
            EditorGUILayout.LabelField($"Keystone {keystone}  ·  Jewel {jewel}  ·  Target ≈ 200 nodes");
            EditorGUILayout.Space();
        }

        void DrawNodeInspector(PassiveNode node)
        {
            int index = _tree.Nodes.IndexOf(node);
            _so.Update();
            var prop = _so.FindProperty("Nodes").GetArrayElementAtIndex(index);

            EditorGUILayout.LabelField($"Node #{node.Id}", EditorStyles.boldLabel);
            EditorGUILayout.PropertyField(prop.FindPropertyRelative("Name"));

            var newType = (PassiveNodeType)EditorGUILayout.EnumPopup("Type", node.Type);
            if (newType != node.Type)
            {
                Undo.RecordObject(_tree, "Change passive node type");
                _tree.SetType(node, newType);
                Dirty();
                _so.Update();
                prop = _so.FindProperty("Nodes").GetArrayElementAtIndex(index);
            }

            EditorGUILayout.PropertyField(prop.FindPropertyRelative("X"));
            EditorGUILayout.PropertyField(prop.FindPropertyRelative("Y"));
            EditorGUILayout.PropertyField(prop.FindPropertyRelative("IconId"));
            if (node.Type == PassiveNodeType.Keystone || node.Rule != KeystoneRule.None)
                EditorGUILayout.PropertyField(prop.FindPropertyRelative("Rule"));
            EditorGUILayout.PropertyField(prop.FindPropertyRelative("Mods"), true);

            if (_so.ApplyModifiedProperties()) _tree.Invalidate();

            if (node.Mods != null && node.Mods.Count > 0)
            {
                EditorGUILayout.LabelField("Grants", EditorStyles.miniBoldLabel);
                foreach (var m in node.Mods) EditorGUILayout.LabelField("  " + Describe(m), EditorStyles.miniLabel);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Links", EditorStyles.boldLabel);
            foreach (var nb in _tree.Graph.Neighbours(node.Id))
            {
                var other = _tree.Find(nb);
                using (new EditorGUILayout.HorizontalScope())
                {
                    if (GUILayout.Button($"#{nb} {other?.Name}", EditorStyles.linkLabel)) _selected = nb;
                    if (GUILayout.Button("Unlink", GUILayout.Width(55)))
                    {
                        Undo.RecordObject(_tree, "Unlink passive nodes");
                        _tree.ToggleEdge(node.Id, nb);
                        Dirty();
                        GUIUtility.ExitGUI();
                    }
                }
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Delete node")) { DeleteSelected(); GUIUtility.ExitGUI(); }
        }

        /// <summary>Plain English line for a fixed modifier, e.g. "+10 Life" or "20% increased Damage [Spell]".</summary>
        public static string Describe(ModTemplate m)
        {
            string scope = m.Scope != ModScope.None ? $" [{m.Scope}]" : "";
            string tags = m.Tags != SkillTag.None ? $" <{m.Tags}>" : "";
            switch (m.Op)
            {
                case ModOp.Base: return $"{(m.Min >= 0 ? "+" : "")}{m.Min:0.##} {m.Stat}{scope}{tags}";
                case ModOp.Inc: return $"{Mathf.Abs(m.Min):0.##}% {(m.Min >= 0 ? "increased" : "reduced")} {m.Stat}{scope}{tags}";
                case ModOp.More: return $"{Mathf.Abs(m.Min):0.##}% {(m.Min >= 0 ? "more" : "less")} {m.Stat}{scope}{tags}";
                case ModOp.Flag: return $"{m.Stat}{scope}{tags}";
                default: return $"{m.Stat} is {m.Min:0.##}{scope}{tags}";
            }
        }

        // ------------------------------------------------------------------ actions

        void FrameAll()
        {
            _pan = Vector2.zero;
            _zoom = 1f;
            if (_tree == null || _tree.Nodes.Count == 0) return;
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var n in _tree.Nodes)
            {
                if (n == null) continue;
                min = Vector2.Min(min, new Vector2(n.X, n.Y));
                max = Vector2.Max(max, new Vector2(n.X, n.Y));
            }
            var size = (max - min) * PixelsPerUnit;
            float w = Mathf.Max(100f, position.width - InspectorWidth - 80f);
            float h = Mathf.Max(100f, position.height - ToolbarHeight - 80f);
            _zoom = Mathf.Clamp(Mathf.Min(w / Mathf.Max(size.x, 1f), h / Mathf.Max(size.y, 1f)), 0.2f, 2f);
            _pan = -(min + max) * 0.5f * PixelsPerUnit * _zoom;
            Repaint();
        }

        void CreateTreeAsset()
        {
            var path = EditorUtility.SaveFilePanelInProject("New Passive Tree", "PassiveTree", "asset", "Where to save the passive tree?", "Assets/Data");
            if (string.IsNullOrEmpty(path)) return;
            var tree = CreateInstance<PassiveTreeData>();
            AssetDatabase.CreateAsset(tree, path);
            AssetDatabase.SaveAssets();
            SetTree(tree);
            GenerateStarterLayout();
        }

        /// <summary>
        /// Three class starts on a triangle (Warrior top-left, Ranger top-right, Mage bottom) with a short spoke of
        /// small nodes ending in a notable, plus a shared hub in the middle. A scaffold to build the real tree on.
        /// </summary>
        void GenerateStarterLayout()
        {
            if (_tree.Nodes.Count > 0 &&
                !EditorUtility.DisplayDialog("Starter layout", "Add a starter layout to the existing nodes?", "Add", "Cancel"))
                return;

            Undo.RecordObject(_tree, "Starter passive layout");
            var hub = _tree.AddNode(PassiveNodeType.JewelSocket, Vector2.zero, "Central Socket");
            var classes = new[]
            {
                ("Warrior", new Vector2(-6f, -4f), StatId.Life, StatId.Armour),
                ("Ranger", new Vector2(6f, -4f), StatId.Evasion, StatId.AttackSpeed),
                ("Mage", new Vector2(0f, 7f), StatId.EnergyShield, StatId.CastSpeed),
            };
            foreach (var (name, pos, defStat, offStat) in classes)
            {
                var start = _tree.AddNode(PassiveNodeType.Start, pos, name);
                var prev = start;
                for (int i = 1; i <= 3; i++)
                {
                    var p = Vector2.Lerp(pos, Vector2.zero, i / 4f);
                    var small = _tree.AddNode(PassiveNodeType.Small, p, i % 2 == 1 ? defStat.ToString() : offStat.ToString());
                    small.Mods.Add(i % 2 == 1
                        ? ModTemplate.Fixed(defStat, defStat == StatId.Life || defStat == StatId.EnergyShield ? ModOp.Base : ModOp.Inc, 10)
                        : ModTemplate.Fixed(offStat, ModOp.Inc, 4));
                    _tree.ToggleEdge(prev.Id, small.Id);
                    prev = small;
                }
                _tree.ToggleEdge(prev.Id, hub.Id);

                var notable = _tree.AddNode(PassiveNodeType.Notable, pos + (pos.normalized * 2.5f), name + " Notable");
                notable.Mods.Add(ModTemplate.Fixed(StatId.Damage, ModOp.Inc, 20));
                _tree.ToggleEdge(start.Id, notable.Id);
            }
            Dirty();
            FrameAll();
        }
    }
}
