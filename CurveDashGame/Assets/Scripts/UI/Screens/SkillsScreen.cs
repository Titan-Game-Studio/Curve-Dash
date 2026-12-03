using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// PoE 2 style skills screen. Left: the skill slots, each an active gem with up to three linked supports (slot 1
    /// is the main attack, the others auto-cast; locked slots open as acts are cleared). Right: every gem learned so
    /// far. Tap a slot cell to pick it, then tap a gem to put it there, or Remove to empty it.
    /// </summary>
    public class SkillsScreen : GameScreen
    {
        static readonly Color CellColor = new Color(0.06f, 0.1f, 0.16f, 0.95f);
        static readonly Color SelectedColor = new Color(0.36f, 0.3f, 0.12f, 1f);
        static readonly Color LockedColor = new Color(0.05f, 0.05f, 0.06f, 0.8f);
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

            var row = UIKit.Rect(Body, "Columns", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(row, 18f);
            hl.childForceExpandHeight = true;
            UIKit.Size(row, flexibleHeight: 1f);

            SlotsColumn(Column(row, "Skill Slots", 1f, 0f));
            GemsColumn(Column(row, "Gems", 0f, 560f));
        }

        // ------------------------------------------------------------------ slots

        void SlotsColumn(RectTransform col)
        {
            for (int i = 0; i < SkillLoadoutService.SlotCount; i++) SlotRow(col, i);
            var hint = UIKit.Text(col, "<color=#8a93a3>Slot 1 is your main attack; the others cast on their own. Clear an act to open a slot.</color>", 20, TextAnchor.UpperLeft);
            UIKit.Size(hint, flexibleHeight: 1f);
        }

        void SlotRow(RectTransform parent, int index)
        {
            bool open = _skills.IsUnlocked(index);
            var slot = _skills.GetSlot(index);

            var row = UIKit.Rect(parent, "Slot" + (index + 1), typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(row, 8f, null, false);
            hl.childForceExpandHeight = true;
            UIKit.Size(row, minHeight: 104f, flexibleHeight: 0f);

            string role = index == 0 ? "Main" : "Auto";
            var label = UIKit.Text(row, $"<b>{index + 1}</b>\n<size=18><color=#8a93a3>{(open ? role : "Locked")}</color></size>", 30, TextAnchor.MiddleCenter);
            UIKit.Size(label, 90f);

            if (!open)
            {
                var locked = Cell(row, "Locked", LockedColor, null);
                UIKit.Size(locked, flexibleWidth: 1f);
                string why = index >= _skills.SlotCap ? "Sealed by a keystone"
                    : $"Opens after {index - SkillLoadoutService.StartingSlots + 1} more act(s)";
                UIKit.Text(locked.transform, $"<color=#6d7480>{why}</color>", 22, TextAnchor.MiddleCenter);
                return;
            }

            int captured = index;
            bool activePicked = _slot == index && _support < 0;
            var active = Cell(row, "Active", activePicked ? SelectedColor : CellColor, () => Pick(captured, -1));
            UIKit.Size(active, 330f, -1f, 2f);
            GemLabel(active.transform, slot.Active, "Empty skill slot", 26);

            for (int s = 0; s < SkillLoadoutService.SupportsPerSkill; s++)
            {
                int sup = s;
                var gem = s < slot.Supports.Count ? slot.Supports[s] : null;
                bool picked = _slot == index && _support == s;
                var cell = Cell(row, "Support" + (s + 1), picked ? SelectedColor : CellColor, () => Pick(captured, sup));
                UIKit.Size(cell, 140f, -1f, 1f);
                GemLabel(cell.transform, gem, "+ support", 18);
            }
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

        RectTransform Column(RectTransform parent, string title, float weight, float width)
        {
            var panel = UIKit.Panel(parent, title, 0.85f);
            var rt = panel.rectTransform;
            UIKit.Vertical(rt, 8f, new RectOffset(40, 40, 22, 30));
            UIKit.Size(panel, width > 0f ? width : -1f, -1f, weight, 1f);
            UIKit.Size(UIKit.Header(rt, title, 32), minHeight: 44f);
            return rt;
        }

        static Image Cell(RectTransform parent, string name, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var rt = UIKit.Rect(parent, name, typeof(Image), typeof(HorizontalLayoutGroup));
            var img = rt.GetComponent<Image>();
            img.color = color;
            UIKit.Horizontal(rt, 8f, new RectOffset(10, 10, 6, 6), false);
            if (onClick != null) rt.gameObject.AddComponent<Button>().onClick.AddListener(onClick);
            return img;
        }

        void GemLabel(Transform cell, GemItemData gem, string empty, int size)
        {
            if (gem == null)
            {
                UIKit.Size(UIKit.Text(cell, $"<color=#6d7480>{empty}</color>", size - 2, TextAnchor.MiddleCenter), flexibleWidth: 1f);
                return;
            }
            if (SkillLoadoutService.IsSupport(gem))
            {
                // Narrow cell: the name alone, centred, so long support names wrap between words.
                UIKit.Size(UIKit.Text(cell, $"<b>{Name(gem)}</b>", size, TextAnchor.MiddleCenter, new Color(0.6f, 0.9f, 0.6f, 1f)), flexibleWidth: 1f);
                return;
            }
            UIKit.Icon(cell, Icon(gem), 64f);
            UIKit.Size(UIKit.Text(cell, $"<b>{Name(gem)}</b>\n<size=18><color=#8a93a3>Lv {Level(gem)}  {Describe(gem)}</color></size>", size), flexibleWidth: 1f);
        }

        /// <summary>Gem name without the " Gem" suffix every gem item carries.</summary>
        public static string Name(GemItemData gem)
        {
            string n = gem != null ? gem.ItemName : "";
            if (string.IsNullOrEmpty(n)) return gem != null ? gem.name : "";
            return n.EndsWith(" Gem") ? n.Substring(0, n.Length - 4) : n;
        }

        static Sprite Icon(GemItemData gem) =>
            gem.Icon != null ? gem.Icon : gem.EmbeddedAbility != null ? gem.EmbeddedAbility.Icon : null;

        int Level(GemItemData gem) => _levels != null && gem.EmbeddedAbility != null ? _levels.GetLevel(gem.EmbeddedAbility) : 1;

        static string Describe(GemItemData gem)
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
