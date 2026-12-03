using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Map modifier picker (GDD §6): up to three modifiers that make monsters harder for better rewards. Left: every
    /// modifier as a toggle card. Right: the combined effect of the selection and of the run in progress.
    /// </summary>
    public class MapModsScreen : GameScreen
    {
        static readonly Color OffColor = new Color(0.10f, 0.14f, 0.22f, 1f);
        static readonly Color OnColor = new Color(0.36f, 0.26f, 0.10f, 1f);

        static MapModsScreen _instance;
        public static MapModsScreen Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[MapModsScreen]");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<MapModsScreen>();
                }
                return _instance;
            }
        }

        protected override string ScreenTitle => "Map Modifiers";

        MapModifierService _mods;
        string _message;
        readonly List<string> _monsters = new List<string>();
        readonly List<string> _rewards = new List<string>();

        protected override void OnOpened()
        {
            _mods = Resolve<MapModifierService>() ?? MapModifierService.Current;
            if (_mods != null) _mods.Changed += OnChanged;
            _message = null;
        }

        protected override void OnClosed()
        {
            if (_mods != null) _mods.Changed -= OnChanged;
        }

        void OnChanged() { if (IsOpen) Refresh(); }

        protected override void Refresh()
        {
            UIKit.Clear(Body);
            if (_mods == null || _mods.Catalog == null)
            {
                UIKit.Text(Body, "<color=#8a93a3>Map modifiers are not available yet.</color>", 28, TextAnchor.MiddleCenter);
                return;
            }

            var row = UIKit.Rect(Body, "Columns", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(row, 18f, null, false);
            hl.childForceExpandHeight = true;
            UIKit.Size(row, flexibleHeight: 1f);

            ModList(row);
            Summary(row);
        }

        void ModList(RectTransform parent)
        {
            var panel = UIKit.Panel(parent, "Mods", 0.85f);
            var col = panel.rectTransform;
            UIKit.Vertical(col, 10f, new RectOffset(36, 36, 22, 26));
            UIKit.Size(panel, flexibleWidth: 1f, flexibleHeight: 1f);
            UIKit.Size(UIKit.Header(col, $"Choose up to {MapModifierService.MaxSelected}", 32), minHeight: 44f);

            var grid = UIKit.Rect(col, "Grid", typeof(GridLayoutGroup));
            var g = grid.GetComponent<GridLayoutGroup>();
            g.cellSize = new Vector2(500f, 150f);
            g.spacing = new Vector2(14f, 14f);
            g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            g.constraintCount = 2;
            g.childAlignment = TextAnchor.UpperCenter;
            UIKit.Size(grid, flexibleHeight: 1f);

            foreach (var mod in _mods.Catalog.Mods) Card(grid, mod);
        }

        void Card(RectTransform parent, MapModDef mod)
        {
            bool on = _mods.IsSelected(mod);
            var b = UIKit.Button(parent, "", on ? OnColor : OffColor, () => OnToggle(mod), 22, 150f);
            UIKit.Clear(b.transform);
            var rt = (RectTransform)b.transform;
            UIKit.Vertical(rt, 4f, new RectOffset(22, 22, 14, 14));

            UIKit.Size(UIKit.Text(rt, $"<b>{mod.Name}{(on ? "  <size=18>(on)</size>" : "")}</b>", 26, TextAnchor.MiddleLeft, on ? UITheme.Gold : UITheme.TextColor), minHeight: 36f);
            _monsters.Clear();
            _rewards.Clear();
            MapModifierService.Describe(new[] { mod }, _monsters, _rewards);
            UIKit.Text(rt, $"<color=#ff9a8a>{string.Join(", ", _monsters)}</color>", 19, TextAnchor.UpperLeft);
            UIKit.Text(rt, $"<color=#9bd88f>{string.Join(", ", _rewards)}</color>", 19, TextAnchor.UpperLeft);
        }

        void Summary(RectTransform parent)
        {
            var panel = UIKit.Panel(parent, "Summary", 0.85f);
            var col = panel.rectTransform;
            UIKit.Vertical(col, 10f, new RectOffset(32, 32, 22, 26));
            UIKit.Size(panel, 520f, -1f, 0f, 1f);

            UIKit.Size(UIKit.Header(col, "Next run", 32), minHeight: 44f);
            Effects(col, _mods.Selected, "No modifiers: a normal run.");

            if (_mods.SelectionDiffersFromActive)
            {
                UIKit.Size(UIKit.Header(col, "This run", 28), minHeight: 40f);
                Effects(col, _mods.Active, "No modifiers.");
                UIKit.Size(UIKit.Text(col, "<color=#8a93a3>Changes apply when the next run starts.</color>", 20, TextAnchor.MiddleLeft), minHeight: 30f);
            }

            UIKit.Size(UIKit.Rect(col, "Fill"), flexibleHeight: 1f);
            if (!string.IsNullOrEmpty(_message))
                UIKit.Size(UIKit.Text(col, $"<color=#ff9a8a>{_message}</color>", 22, TextAnchor.MiddleLeft), minHeight: 36f);
            UIKit.Size(UIKit.Text(col, "<color=#8a93a3>Harder monsters, better rewards. Tap a modifier to add or remove it.</color>", 20, TextAnchor.UpperLeft), minHeight: 60f);
        }

        void Effects(RectTransform col, IReadOnlyList<MapModDef> mods, string empty)
        {
            _monsters.Clear();
            _rewards.Clear();
            MapModifierService.Describe(mods, _monsters, _rewards);
            if (_monsters.Count == 0 && _rewards.Count == 0)
            {
                UIKit.Text(col, $"<color=#8a93a3>{empty}</color>", 22, TextAnchor.UpperLeft);
                return;
            }
            if (_monsters.Count > 0) UIKit.Text(col, $"<color=#ff9a8a>{string.Join("\n", _monsters)}</color>", 22, TextAnchor.UpperLeft);
            if (_rewards.Count > 0) UIKit.Text(col, $"<color=#9bd88f>{string.Join("\n", _rewards)}</color>", 22, TextAnchor.UpperLeft);
        }

        void OnToggle(MapModDef mod)
        {
            _message = _mods.Toggle(mod) ? null : $"Up to {MapModifierService.MaxSelected} modifiers. Remove one first.";
            if (_message != null) Refresh();
        }
    }
}
