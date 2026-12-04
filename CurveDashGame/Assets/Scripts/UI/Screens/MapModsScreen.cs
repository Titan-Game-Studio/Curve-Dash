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

            if (Portrait)
            {
                // Portrait: the effect of the selection on top, the modifier list below it in one column.
                Summary(Body);
                ModList(Body);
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
            int chosen = _mods.Selected.Count;
            UIKit.Size(UIKit.Header(col, $"Choose up to {MapModifierService.MaxSelected}   <size=24><color=#8a93a3>{chosen} / {MapModifierService.MaxSelected} chosen</color></size>", 32), minHeight: 44f);

            // Cards size to their text (no fixed cell): two per row in landscape, one in portrait; the list scrolls.
            var list = UIKit.Scroll(col, "List", 14f);
            UIKit.Size(list.parent.parent, flexibleHeight: 1f);
            int perRow = Portrait ? 1 : 2;
            RectTransform line = null;
            var mods = _mods.Catalog.Mods;
            for (int i = 0; i < mods.Count; i++)
            {
                if (i % perRow == 0)
                {
                    line = UIKit.Rect(list, "Row", typeof(HorizontalLayoutGroup));
                    UIKit.Horizontal(line, 14f).childForceExpandHeight = true;
                }
                Card(line, mods[i]);
            }
            for (int i = mods.Count % perRow; i > 0 && i < perRow; i++) // keep the last card half width
                UIKit.Size(UIKit.Rect(line, "Spacer"), flexibleWidth: 1f).preferredWidth = 0f;
        }

        void Card(RectTransform parent, MapModDef mod)
        {
            bool on = _mods.IsSelected(mod);
            var b = UIKit.Button(parent, "", on ? OnColor : OffColor, () => OnToggle(mod), 22, 120f);
            UIKit.Clear(b.transform);
            var rt = (RectTransform)b.transform;
            var le = UIKit.Size(b, flexibleWidth: 1f);
            le.minWidth = le.preferredWidth = 0f; // equal widths in a row
            UIKit.Vertical(rt, 4f, new RectOffset(28, 28, 22, 22)); // clear of the frame art

            // Chosen: gold frame, gold name and a star; the header counts the picks.
            var titleRow = UIKit.Rect(rt, "Title", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(titleRow, 10f, null, false).childAlignment = TextAnchor.MiddleLeft;
            var title = UIKit.Text(titleRow, $"<b>{mod.Name}</b>", 26, TextAnchor.MiddleLeft, on ? UITheme.Gold : UITheme.TextColor);
            UIKit.Size(title, minHeight: 36f, flexibleWidth: 1f);
            if (on)
            {
                UIKit.Text(titleRow, "<b>CHOSEN</b>", 18, TextAnchor.MiddleRight, UITheme.Gold);
                UIKit.Icon(titleRow, UITheme.Icon("chosen"), 34f);
                var frame = b.transform.Find("ThemeFrame")?.GetComponent<Image>();
                if (frame != null) frame.color = UITheme.Gold;
            }
            _monsters.Clear();
            _rewards.Clear();
            MapModifierService.Describe(new[] { mod }, _monsters, _rewards);
            UIKit.Text(rt, $"<color=#ff9a8a>{string.Join(", ", _monsters)}</color>", 22, TextAnchor.UpperLeft);
            UIKit.Text(rt, $"<color=#9bd88f>{string.Join(", ", _rewards)}</color>", 22, TextAnchor.UpperLeft);
        }

        void Summary(RectTransform parent)
        {
            var panel = UIKit.Panel(parent, "Summary", 0.85f);
            var col = panel.rectTransform;
            UIKit.Vertical(col, 10f, new RectOffset(40, 40, 22, 26)); // clear of the frame art
            if (Portrait) UIKit.Size(panel, flexibleWidth: 1f, flexibleHeight: 0f); // sized to its lines
            else UIKit.Size(panel, 520f, -1f, 0f, 1f);

            UIKit.Size(UIKit.Header(col, "Next run", 32), minHeight: 44f);
            UIKit.Size(UIKit.Text(col, "<color=#8a93a3>Harder monsters, better rewards. Tap a modifier to add or remove it.</color>", 20, TextAnchor.UpperLeft), minHeight: 30f).preferredHeight = -1f;
            Effects(col, _mods.Selected, "No modifiers: a normal run.");

            if (_mods.SelectionDiffersFromActive)
            {
                UIKit.Size(UIKit.Header(col, "This run", 28), minHeight: 40f);
                Effects(col, _mods.Active, "No modifiers.");
                UIKit.Size(UIKit.Text(col, "<color=#8a93a3>Changes apply when the next run starts.</color>", 20, TextAnchor.MiddleLeft), minHeight: 30f);
            }

            if (!Portrait) UIKit.Size(UIKit.Rect(col, "Fill"), flexibleHeight: 1f);
            if (!string.IsNullOrEmpty(_message))
                UIKit.Size(UIKit.Text(col, $"<color=#ff9a8a>{_message}</color>", 22, TextAnchor.MiddleLeft), minHeight: 36f);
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
