using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// PoE style skill gem panel. Left: one row per skill slot with a header bar and diamond sockets (Synty Hotbar03
    /// slots via <see cref="GemSlotWidget"/>): the big socket holds the active skill, the small ones its linked
    /// supports, which open only once the slot has a skill. Slot 1 is the main attack, the others auto-cast; locked
    /// slots open as acts are cleared. Right: every gem learned so far. Tap a socket, then a gem to put it there.
    /// </summary>
    public class SkillsScreen : GameScreen
    {
        static readonly Color GemColor = new Color(0.10f, 0.16f, 0.27f, 1f);
        static readonly Color RemoveColor = new Color(0.45f, 0.18f, 0.18f, 1f);

        static SkillsScreen _instance;
        public static SkillsScreen Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[SkillsScreen]");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<SkillsScreen>();
                }
                return _instance;
            }
        }

        protected override string ScreenTitle => "Skills";

        SkillLoadoutService _skills;
        GemLevelService _levels;

        // The picked cell: a slot, and -1 for its active gem or 0..2 for a support.
        int _slot = -1;
        int _support = -1;

        protected override void OnOpened()
        {
            _skills = Resolve<SkillLoadoutService>();
            _levels = Resolve<GemLevelService>();
            if (_skills != null) _skills.Changed += OnChanged;
            _slot = _support = -1;
        }

        protected override void OnClosed()
        {
            if (_skills != null) _skills.Changed -= OnChanged;
        }

        void OnChanged() { if (IsOpen) Refresh(); }

        protected override void Refresh()
        {
            UIKit.Clear(Body);
            if (_skills == null)
            {
                UIKit.Text(Body, "<color=#8a93a3>Start a run to manage your skills.</color>", 28, TextAnchor.MiddleCenter);
                return;
            }

            // Landscape: slots and gems side by side. Portrait phones: slots on top, gems below.
            bool portrait = Screen.height > Screen.width;
            RectTransform row;
            if (portrait)
            {
                row = UIKit.Rect(Body, "Columns", typeof(VerticalLayoutGroup));
                UIKit.Vertical(row, 14f).childForceExpandHeight = true;
            }
            else
            {
                row = UIKit.Rect(Body, "Columns", typeof(HorizontalLayoutGroup));
                UIKit.Horizontal(row, 18f).childForceExpandHeight = true;
            }
            UIKit.Size(row, flexibleHeight: 1f);

            if (portrait)
            {
                SlotsColumn(Column(row, "Skill Slots", 1f, 0f, 1.25f));
                GemsColumn(Column(row, "Gems", 1f, 0f, 1f));
            }
            else
            {
                SlotsColumn(Column(row, "Skill Slots", 1f, 0f));
                GemsColumn(Column(row, "Gems", 0f, 560f));
            }
        }

        // ------------------------------------------------------------------ slots

        const float ActiveSize = 132f;
        const float SupportSize = 104f;

        void SlotsColumn(RectTransform col)
        {
            var list = UIKit.Scroll(col, "Slots", 10f);
            UIKit.Size(list.parent.parent.GetComponent<RectTransform>(), flexibleHeight: 1f);
            for (int i = 0; i < SkillLoadoutService.SlotCount; i++) SlotRow(list, i);
            var hint = UIKit.Text(col, "<color=#8a93a3>The big socket holds the skill; the small ones link supports to it. Slot 1 is your main attack, the others cast on their own.</color>", 20, TextAnchor.UpperLeft);
            UIKit.Size(hint, minHeight: 56f).preferredHeight = -1f;
        }

        // One row per skill slot, PoE style: a header bar (number, skill, level, role), then the skill socket
        // followed by its support sockets.
        void SlotRow(RectTransform parent, int index)
        {
            bool open = _skills.IsUnlocked(index);
            var slot = _skills.GetSlot(index);
            bool hasActive = open && slot.Active != null;

            if (!open)
            {
                LockedRow(parent, index);
                return;
            }

            var row = UIKit.Panel(parent, "Slot" + (index + 1), 0.55f);
            var rrt = row.rectTransform;
            UIKit.Vertical(rrt, 6f, new RectOffset(28, 28, 12, 14)); // clear of the frame art
            UIKit.Size(row, minHeight: 60f + ActiveSize);

            // Header bar.
            string title = slot.Active == null
                ? "<color=#8a93a3>Empty: tap the big socket to choose a skill</color>"
                : $"<b>{Name(slot.Active)}</b>  <size=20><color=#8a93a3>Lv {Level(slot.Active)}  ·  {Describe(slot.Active)}</color></size>";
            string role = index == 0 ? "Main attack" : "Auto-cast";
            var header = UIKit.Text(rrt, $"<color=#f5d17f><b>{index + 1}</b></color>   {title}   <size=18><color=#8a93a3>{role}</color></size>", 26, TextAnchor.MiddleLeft);
            UIKit.Size(header, minHeight: 40f);

            // Sockets.
            var sockets = UIKit.Rect(rrt, "Sockets", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(sockets, 14f, new RectOffset(6, 6, 0, 0), false);
            hl.childAlignment = TextAnchor.MiddleLeft;
            hl.childForceExpandHeight = false;
            UIKit.Size(sockets, minHeight: ActiveSize);

            int captured = index;
            bool activePicked = _slot == index && _support < 0;
            GemSlotWidget.Create(sockets, ActiveSize, GemSlotWidget.IconOf(open ? slot.Active : null),
                open ? () => Pick(captured, -1) : (UnityEngine.Events.UnityAction)null, activePicked, !open);

            for (int s = 0; s < SkillLoadoutService.SupportsPerSkill; s++)
            {
                int sup = s;
                var gem = open && s < slot.Supports.Count ? slot.Supports[s] : null;
                bool picked = _slot == index && _support == s;
                // Supports only link to a skill: no active skill, no support sockets.
                GemSlotWidget.Create(sockets, SupportSize, GemSlotWidget.IconOf(gem),
                    hasActive ? () => Pick(captured, sup) : (UnityEngine.Events.UnityAction)null, picked, !hasActive);
            }

            if (hasActive && slot.Supports.Count > 0)
            {
                var names = new System.Collections.Generic.List<string>();
                foreach (var g in slot.Supports) names.Add(Name(g));
                var t = UIKit.Text(sockets, $"<size=18><color=#9bd88f>{string.Join("\n", names)}</color></size>", 18, TextAnchor.MiddleLeft);
                UIKit.Size(t, flexibleWidth: 1f);
            }
        }

        /// <summary>A locked slot as one short line with a lock icon: which slot, and why / when it opens (UI_GUIDE §8).</summary>
        void LockedRow(RectTransform parent, int index)
        {
            var row = UIKit.Panel(parent, "Slot" + (index + 1), 0.4f);
            var rrt = row.rectTransform;
            UIKit.Horizontal(rrt, 14f, new RectOffset(28, 28, 10, 10), false).childAlignment = TextAnchor.MiddleLeft;
            UIKit.Size(row, minHeight: 64f, flexibleHeight: 0f);
            UIKit.Icon(rrt, UITheme.Icon("lock"), 36f).color = new Color(0.62f, 0.66f, 0.74f, 1f);
            string why = index >= _skills.SlotCap
                ? "Sealed by a keystone"
                : $"Opens after {index - SkillLoadoutService.StartingSlots + 1} more act(s)";
            var t = UIKit.Text(rrt, $"<color=#f5d17f><b>{index + 1}</b></color>   <color=#c8d0dc>{why}</color>", 24, TextAnchor.MiddleLeft);
            UIKit.Size(t, flexibleWidth: 1f);
        }

        void Pick(int slot, int support)
        {
            if (_slot == slot && _support == support) _slot = _support = -1; // tap again to unpick
            else { _slot = slot; _support = support; }
            Refresh();
        }

        // ------------------------------------------------------------------ gems

        void GemsColumn(RectTransform col)
        {
            bool picking = _slot >= 0;
            var slot = picking ? _skills.GetSlot(_slot) : null;
            var current = !picking ? null : _support < 0 ? slot.Active : _support < slot.Supports.Count ? slot.Supports[_support] : null;

            string prompt = !picking ? "Tap a slot to change it."
                : _support < 0 ? $"Choose a skill for slot {_slot + 1}."
                : $"Choose a support for slot {_slot + 1}.";
            UIKit.Size(UIKit.Text(col, $"<color=#c8d0dc>{prompt}</color>", 22, TextAnchor.MiddleLeft), minHeight: 40f);

            if (current != null)
            {
                var remove = UIKit.Button(col, $"Remove {Name(current)}", RemoveColor, () => Remove(current), 24, 64f);
                UIKit.Size(remove, minHeight: 64f);
            }

            var list = UIKit.Scroll(col, "Known", 8f);
            UIKit.Size(list.parent.parent.GetComponent<RectTransform>(), flexibleHeight: 1f);

            int shown = 0;
            foreach (var gem in _skills.Known)
            {
                if (picking && !Fits(gem)) continue;
                GemRow(list, gem, picking);
                shown++;
            }
            if (shown == 0)
            {
                string none = _skills.Known.Count == 0 ? "No gems yet. Monsters drop them: pick one up to learn it."
                    : picking ? "No learned gem fits here." : "";
                UIKit.Text(list, $"<color=#8a93a3>{none}</color>", 22, TextAnchor.UpperLeft);
            }
        }

        bool Fits(GemItemData gem)
        {
            bool support = SkillLoadoutService.IsSupport(gem);
            if (_support < 0) return !support && !(_slot == 0 && SkillLoadoutService.IsAura(gem));
            return support && _skills.Fits(gem, _slot);
        }

        void GemRow(RectTransform parent, GemItemData gem, bool picking)
        {
            int at = _skills.SlotOf(gem);
            var button = UIKit.Button(parent, "", GemColor, picking ? () => Assign(gem) : (UnityEngine.Events.UnityAction)null, 22, 84f);
            UIKit.Clear(button.transform);
            button.interactable = picking;
            var rt = (RectTransform)button.transform;
            UIKit.Horizontal(rt, 10f, new RectOffset(16, 16, 12, 14), false);
            var le = rt.GetComponent<LayoutElement>();
            le.minHeight = 96f;
            le.preferredHeight = -1f; // grow with the description

            UIKit.Icon(rt, Icon(gem), 64f);
            string where = at >= 0 ? $"  <color=#f5d17f>slot {at + 1}</color>" : "";
            var t = UIKit.Text(rt, $"<b>{Name(gem)}</b>  <size=18><color=#8a93a3>Lv {Level(gem)}</color></size>{where}\n<size=17><color=#9bb0c4>{Describe(gem)}</color></size>", 22);
            UIKit.Size(t, flexibleWidth: 1f);
        }

        void Assign(GemItemData gem)
        {
            if (_slot < 0) return;
            bool ok = _support < 0 ? _skills.SetActive(_slot, gem) : ReplaceSupport(gem);
            if (ok) _slot = _support = -1;
            Refresh();
        }

        bool ReplaceSupport(GemItemData gem)
        {
            var slot = _skills.GetSlot(_slot);
            if (_support < slot.Supports.Count && slot.Supports[_support] != gem) _skills.RemoveSupport(_slot, slot.Supports[_support]);
            return _skills.AddSupport(_slot, gem);
        }

        void Remove(GemItemData gem)
        {
            if (_support < 0) _skills.ClearActive(_slot);
            else _skills.RemoveSupport(_slot, gem);
            _slot = _support = -1;
            Refresh();
        }

        // ------------------------------------------------------------------ widgets

        RectTransform Column(RectTransform parent, string title, float weight, float width, float heightWeight = 1f)
        {
            var panel = UIKit.Panel(parent, title, 0.85f);
            var rt = panel.rectTransform;
            UIKit.Vertical(rt, 8f, new RectOffset(40, 40, 22, 30));
            var le = UIKit.Size(panel, width > 0f ? width : -1f, -1f, weight, heightWeight);
            le.preferredHeight = 0f; // share the height by weight, not by content
            UIKit.Size(UIKit.Header(rt, title, 32), minHeight: 44f);
            return rt;
        }

        /// <summary>Gem name without the " Gem" suffix every gem item carries.</summary>
        public static string Name(GemItemData gem)
        {
            string n = gem != null ? gem.ItemName : "";
            if (string.IsNullOrEmpty(n)) return gem != null ? gem.name : "";
            return n.EndsWith(" Gem") ? n.Substring(0, n.Length - 4) : n;
        }

        static Sprite Icon(GemItemData gem) => GemSlotWidget.IconOf(gem);

        int Level(GemItemData gem) => _levels != null && gem.EmbeddedAbility != null ? _levels.GetLevel(gem.EmbeddedAbility) : 1;

        public static string Describe(GemItemData gem)
        {
            switch (gem.EmbeddedAbility)
            {
                case SupportAbilityData s:
                    return !string.IsNullOrEmpty(s.SupportDescription) ? s.SupportDescription : "Support";
                case PoEAbility p:
                    return p.SkillType == PoEAbilityType.Aura ? $"Aura · {p.Element}" : $"{p.SkillType} · {p.Element}";
                default:
                    return "";
            }
        }
    }
}
