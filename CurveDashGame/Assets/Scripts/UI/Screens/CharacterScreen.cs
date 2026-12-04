using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using STG.CurveDash.Stats;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// PoE-style character sheet in three columns: the character (level, attributes, pools, active buffs), offence
    /// (the main skill's DPS and hit breakdown) and defence (effective HP, mitigation, resistances, every raw stat).
    /// Numbers come from the stat engine (<see cref="PlayerCalcService"/>) and the live character sheet.
    /// </summary>
    public class CharacterScreen : GameScreen
    {
        static readonly Color LifeColor = new Color(0.78f, 0.22f, 0.22f, 1f);
        static readonly Color ManaColor = new Color(0.25f, 0.45f, 0.9f, 1f);
        static readonly Color ShieldColor = new Color(0.35f, 0.78f, 0.85f, 1f);
        static readonly Color StrColor = new Color(0.85f, 0.35f, 0.3f, 1f);
        static readonly Color DexColor = new Color(0.4f, 0.8f, 0.4f, 1f);
        static readonly Color IntColor = new Color(0.4f, 0.6f, 0.95f, 1f);
        static readonly Color BoxColor = new Color(0.06f, 0.1f, 0.16f, 0.95f);

        static readonly (DamageType type, string name, Color color)[] Resists =
        {
            (DamageType.Fire, "Fire", new Color(0.95f, 0.45f, 0.25f, 1f)),
            (DamageType.Cold, "Cold", new Color(0.45f, 0.75f, 1f, 1f)),
            (DamageType.Lightning, "Lightning", new Color(1f, 0.88f, 0.35f, 1f)),
            (DamageType.Chaos, "Chaos", new Color(0.8f, 0.45f, 0.95f, 1f)),
        };

        static CharacterScreen _instance;
        public static CharacterScreen Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[CharacterScreen]");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<CharacterScreen>();
                }
                return _instance;
            }
        }

        protected override string ScreenTitle => "Character";

        protected override void Refresh()
        {
            UIKit.Clear(Body);
            var calc = PlayerCalcService.Current;
            if (calc == null)
            {
                UIKit.Text(Body, "<color=#8a93a3>Start a run to see your character.</color>", 28, TextAnchor.MiddleCenter);
                return;
            }

            if (Portrait)
            {
                // Portrait: the three sections stacked in one scrolling list (1080 wide is too narrow for columns).
                var list = UIKit.Scroll(Body, "Columns", 18f);
                UIKit.Size(list.parent.parent, flexibleHeight: 1f);
                CharacterColumn(Column(list, "Character", false), calc);
                OffenceColumn(Column(list, "Offence", false), calc);
                DefenceColumn(Column(list, "Defence", false), calc);
                return;
            }

            var row = UIKit.Rect(Body, "Columns", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(row, 18f);
            hl.childForceExpandHeight = true;
            UIKit.Size(row, flexibleHeight: 1f);

            CharacterColumn(Column(row, "Character", true), calc);
            OffenceColumn(Column(row, "Offence", true), calc);
            DefenceColumn(Column(row, "Defence", true), calc);
        }

        // ------------------------------------------------------------------ columns

        void CharacterColumn(RectTransform col, PlayerCalcService calc)
        {
            var d = calc.Defence;
            int level = calc.Level, exp = 0;
            var stats = Resolve<PlayerStatService>();
            if (stats != null)
            {
                try
                {
                    ref var s = ref stats.GetPlayerStat();
                    level = s.Level;
                    exp = s.Exp;
                }
                catch (System.Exception) { } // no player entity yet
            }
            int need = PlayerStatService.ExpToNextLevel(level);

            UIKit.Size(UIKit.Header(col, $"Level {level}", 44), minHeight: 56f);
            UIKit.Text(col, $"<color=#8a93a3>Experience {exp} / {need}</color>", 22, TextAnchor.MiddleCenter);
            Bar(col, need > 0 ? (float)exp / need : 0f, UITheme.Gold);

            var attrs = BoxRow(col);
            Box(attrs, "Strength", d.Strength.ToString("0"), StrColor, icon: "strength");
            Box(attrs, "Dexterity", d.Dexterity.ToString("0"), DexColor, icon: "dexterity");
            Box(attrs, "Intelligence", d.Intelligence.ToString("0"), IntColor, icon: "intelligence");

            var pools = BoxRow(col);
            Box(pools, "Life", d.Life.ToString("0"), LifeColor, d.LifeRegen > 0f ? $"{d.LifeRegen:0.#}/s" : null, "life");
            Box(pools, "Energy Shield", d.EnergyShield.ToString("0"), ShieldColor, icon: "energyshield");
            Box(pools, "Mana", d.Mana.ToString("0"), ManaColor, d.ManaRegen > 0f ? $"{d.ManaRegen:0.#}/s" : null, "mana");

            Section(col, "Run Boons");
            UIKit.Text(col, BoonText(), 22, TextAnchor.UpperLeft);

            Section(col, "Active Buffs");
            var buffs = UIKit.Text(col, BuffText(), 22, TextAnchor.UpperLeft);
            UIKit.Size(buffs, flexibleHeight: 1f);
        }

        static string BoonText()
        {
            var boons = RunBoonService.Current;
            if (boons == null || boons.Taken.Count == 0) return "<color=#8a93a3>None yet. Defeat a boss to choose one.</color>";
            var sb = new System.Text.StringBuilder();
            foreach (var b in boons.Taken)
            {
                if (sb.Length > 0) sb.Append("   ");
                string hex = ColorUtility.ToHtmlStringRGB(BoonCatalog.RarityColor(b.Rarity));
                int n = boons.Stacks(b);
                sb.Append($"<color=#{hex}>{b.Name}</color>{(n > 1 ? $" x{n}" : "")}");
            }
            return sb.ToString();
        }

        void OffenceColumn(RectTransform col, PlayerCalcService calc)
        {
            var o = calc.DisplaySkill();
            string skill = SkillName(o.SkillId);
            UIKit.Text(col, $"<color=#8a93a3>Main skill</color>  <b>{skill}</b>", 26, TextAnchor.MiddleCenter);
            Headline(col, "Damage per second", o.Dps.ToString("0"), UITheme.Gold);

            float min = 0f, max = 0f;
            for (int t = 0; t < DamageTypes.Count; t++) { min += o.Min[t]; max += o.Max[t]; }

            Section(col, "Hit");
            Row(col, "Damage", $"{min:0} – {max:0}", icon: "damage");
            for (int t = 0; t < DamageTypes.Count; t++)
                if (o.Max[t] > 0f) Row(col, ((DamageType)t).ToString(), $"{o.Min[t]:0} – {o.Max[t]:0}", true, ((DamageType)t).ToString().ToLowerInvariant());

            Section(col, "Speed & Crit");
            Row(col, "Uses per second", o.UsesPerSecond.ToString("0.00"), icon: "speed");
            Row(col, "Critical chance", $"{o.CritChance:0.#}%", icon: "critical");
            Row(col, "Critical multiplier", $"{o.CritMultiplier:0}%", icon: "critical");
            Row(col, "Hit chance", $"{o.HitChance * 100f:0}%", icon: "accuracy");

            Section(col, "Cost & Sustain");
            Row(col, "Mana cost", o.ManaCost > 0f ? o.ManaCost.ToString("0.#") : "–", icon: "mana");
            Row(col, "Life leech", o.LifeLeech > 0f ? $"{o.LifeLeech:0.#}%" : "–", icon: "life");

            UIKit.Size(UIKit.Rect(col, "Fill"), flexibleHeight: 1f);
        }

        void DefenceColumn(RectTransform col, PlayerCalcService calc)
        {
            var d = calc.Defence;
            Headline(col, "Effective hit pool", d.EffectiveHitPool.ToString("0"), LifeColor);

            Section(col, "Mitigation");
            Row(col, "Armour", d.Armour.ToString("0"), icon: "armour");
            Row(col, "Evasion", $"{d.Evasion:0}  <color=#8a93a3>({d.EvadeChance * 100f:0}% evade)</color>", icon: "evasion");
            Row(col, "Block chance", $"{d.BlockChance:0}%", icon: "block");
            Row(col, "Damage taken", $"{d.DamageTakenMultiplier * 100f:0}%", icon: "defence");
            if (d.MovementSpeed > 0f) Row(col, "Movement speed", d.MovementSpeed.ToString("0.##"), icon: "speed");

            Section(col, "Resistances");
            var res = BoxRow(col);
            foreach (var (type, name, color) in Resists)
            {
                float v = d.Resist[(int)type], cap = d.ResistMax[(int)type];
                string value = v < 0f ? $"<color=#ff7070>{v:0}%</color>" : $"{v:0}%";
                Box(res, name, value, color, cap > 0f ? $"max {cap:0}%" : null, name.ToLowerInvariant());
            }
        }

        // ------------------------------------------------------------------ widgets

        /// <summary>
        /// A titled panel. <paramref name="scroll"/>: fills the height and scrolls its rows (landscape columns; phones
        /// in landscape are only ~980 tall). Otherwise it grows with its rows (portrait, inside the outer scroll list).
        /// </summary>
        RectTransform Column(RectTransform parent, string title, bool scroll)
        {
            var panel = UIKit.Panel(parent, title, 0.85f);
            var rt = panel.rectTransform;
            UIKit.Vertical(rt, 8f, new RectOffset(40, 40, 22, 30)); // clear of the frame art
            UIKit.Size(panel, flexibleWidth: 1f, flexibleHeight: scroll ? 1f : 0f);
            UIKit.Size(UIKit.Header(rt, title, 32), minHeight: 44f);
            if (!scroll) return rt;
            var content = UIKit.Scroll(rt, title + "Scroll", 8f);
            UIKit.Size(content.parent.parent, flexibleHeight: 1f);
            return content;
        }

        static RectTransform BoxRow(RectTransform parent)
        {
            var row = UIKit.Rect(parent, "Boxes", typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(row, 10f);
            hl.childForceExpandHeight = true;
            // Force-expanding groups report flexible height 1; pin it to 0 so the row keeps its own height.
            UIKit.Size(row, minHeight: 118f, flexibleHeight: 0f);
            return row;
        }

        static void Box(RectTransform parent, string label, string value, Color accent, string note = null, string icon = null)
        {
            var rt = UIKit.Rect(parent, label, typeof(Image), typeof(VerticalLayoutGroup));
            rt.GetComponent<Image>().color = BoxColor;
            UIKit.Vertical(rt, 0f, new RectOffset(6, 6, 6, 6));
            UIKit.Size(rt, flexibleWidth: 1f); // no preferred width: a tiny one makes the labels wrap per letter

            var strip = UIKit.Rect(rt, "Accent", typeof(Image));
            strip.GetComponent<Image>().color = accent;
            UIKit.Size(strip, minHeight: 4f);

            // Synty icon next to the value (UI_GUIDE §6b).
            var top = UIKit.Rect(rt, "Value", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(top, 8f, null, false).childAlignment = TextAnchor.MiddleCenter;
            UIKit.Size(top, minHeight: 46f);
            var sprite = UITheme.Icon(icon);
            if (sprite != null) UIKit.Icon(top, sprite, 34f);
            var v = UIKit.Text(top, $"<b>{value}</b>", 34, TextAnchor.MiddleCenter);
            v.color = Color.Lerp(accent, Color.white, 0.35f);
            v.horizontalOverflow = HorizontalWrapMode.Overflow;
            UIKit.Text(rt, $"<color=#a0a8b8>{label}</color>" + (note != null ? $"\n<size=18><color=#8a93a3>{note}</color></size>" : ""),
                20, TextAnchor.MiddleCenter);
        }

        static void Headline(RectTransform parent, string label, string value, Color color)
        {
            var v = UIKit.Text(parent, $"<b>{value}</b>", 64, TextAnchor.MiddleCenter);
            v.color = color;
            UIKit.Size(v, minHeight: 80f);
            UIKit.Text(parent, $"<color=#8a93a3>{label}</color>", 22, TextAnchor.MiddleCenter);
        }

        static void Section(RectTransform parent, string title)
        {
            var t = UIKit.Text(parent, $"<b>{title}</b>", 24, TextAnchor.LowerLeft, UITheme.Gold);
            UIKit.Size(t, minHeight: 40f);
            var line = UIKit.Rect(parent, "Rule", typeof(Image));
            line.GetComponent<Image>().color = new Color(0.96f, 0.82f, 0.5f, 0.25f);
            UIKit.Size(line, minHeight: 2f);
        }

        static void Row(RectTransform parent, string label, string value, bool small = false, string icon = null)
        {
            var row = UIKit.Rect(parent, label, typeof(HorizontalLayoutGroup));
            var hl = UIKit.Horizontal(row, 10f);
            hl.childForceExpandWidth = false;
            int size = small ? 20 : 24;
            UIKit.Size(row, minHeight: small ? 30f : 36f).preferredHeight = -1f; // grows when a label wraps
            // Every row gets an icon cell (empty when there is no icon) so the labels line up; sub-rows are indented.
            if (small) UIKit.Size(UIKit.Rect(row, "Indent"), 16f);
            var img = UIKit.Icon(row, UITheme.Icon(icon), small ? 24f : 28f);
            img.enabled = img.sprite != null;
            var l = UIKit.Text(row, $"<color=#a0a8b8>{label}</color>", size, TextAnchor.MiddleLeft);
            UIKit.Size(l, flexibleWidth: 1f);
            var v = UIKit.Text(row, $"<b>{value}</b>", size, TextAnchor.MiddleRight);
            UIKit.Size(v, flexibleWidth: 1f);
        }

        static void Bar(RectTransform parent, float fraction, Color color)
        {
            var back = UIKit.Rect(parent, "Bar", typeof(Image));
            back.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
            UIKit.Size(back, minHeight: 12f);
            var fill = UIKit.Rect(back, "Fill", typeof(Image));
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(Mathf.Clamp01(fraction), 1f);
            fill.offsetMin = fill.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = color;
        }

        // ------------------------------------------------------------------ text

        static string BuffText()
        {
            if (!ActiveBuffTracker.HasAny) return "<color=#6f7888>None active</color>";
            var lines = new List<string>();
            foreach (var aura in ActiveBuffTracker.Auras)
                lines.Add($"<b>{aura.Name}</b>  <color=#8a93a3>Aura</color>");
            foreach (var flask in ActiveBuffTracker.Flasks)
            {
                string line = $"<color=#7ad1ff>{flask.Name}</color>";
                if (flask.Remaining > 0f) line += $"  <color=#ffd24d>{flask.Remaining:0.0}s</color>";
                if (flask.Buffs != null && flask.Buffs.Count > 0)
                {
                    var parts = new List<string>();
                    foreach (var mod in flask.Buffs) if (mod != null) parts.Add(StatTypeFormatter.Describe(mod.Type, mod.Value));
                    line += $"\n<size=18><color=#9fe08d>{string.Join(", ", parts)}</color></size>";
                }
                lines.Add(line);
            }
            return string.Join("\n", lines);
        }

        /// <summary>"default_attack" → "Default Attack".</summary>
        static string SkillName(string id)
        {
            if (string.IsNullOrEmpty(id)) return "Attack";
            var words = id.Replace('_', ' ').Split(' ');
            for (int i = 0; i < words.Length; i++)
                if (words[i].Length > 0) words[i] = char.ToUpperInvariant(words[i][0]) + words[i].Substring(1);
            return string.Join(" ", words);
        }
    }
}
