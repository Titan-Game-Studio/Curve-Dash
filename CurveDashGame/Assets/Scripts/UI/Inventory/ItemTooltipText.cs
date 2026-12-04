using System.Text;
using STG.CurveDash.Inventory;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>Builds the rich-text item description shown by the inventory tooltip, action sheet and roll popup.</summary>
    public static class ItemTooltipText
    {
        public static Color RarityColor(ItemRarity rarity)
        {
            switch (rarity)
            {
                case ItemRarity.Magic: return new Color(0.35f, 0.55f, 1f);
                case ItemRarity.Rare: return new Color(1f, 0.85f, 0f);
                case ItemRarity.Unique: return new Color(0.68f, 0.38f, 0.16f);
                default: return Color.white;
            }
        }

        /// <summary>The item's own icon, or a Synty item-type icon when it has none (UI_GUIDE §6b).</summary>
        public static Sprite IconOf(ItemData d)
        {
            if (d == null) return null;
            if (d.Icon != null) return d.Icon;
            return UITheme.Icon(TypeIconKey(d)) ?? UITheme.Icon("item");
        }

        static string TypeIconKey(ItemData d)
        {
            string n = (d.name ?? "").ToLowerInvariant();
            switch (d)
            {
                case BowData _: return "bow";
                case OffHandData _: return n.Contains("arrow") || n.Contains("quiver") ? "quiver" : "shield";
                case WeaponData _:
                    if (n.Contains("club") || n.Contains("mace") || n.Contains("hammer") || n.Contains("maul")) return "mace";
                    if (n.Contains("axe")) return "axe";
                    if (n.Contains("dagger") || n.Contains("knife")) return "dagger";
                    if (n.Contains("staff") || n.Contains("wand") || n.Contains("sceptre")) return "staff";
                    return "sword";
                case ArmorItemData a: return a.Slot == EquipmentSlot.Head ? "helmet" : "armor";
                case AmuletItemData _: return "amulet";
                case RingItemData _: return "ring";
                case FlaskItemData _: return "flask";
                case GemItemData _: return "gem";
                default: return "item";
            }
        }

        public static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);

        public static string Escape(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("<", "&lt;").Replace(">", "&gt;");

        public static string Title(CurveDashItem item)
        {
            if (item?.Data == null) return "";
            var name = string.IsNullOrEmpty(item.Data.ItemName) ? item.Data.name : item.Data.ItemName;
            return $"<color=#{Hex(RarityColor(item.EffectiveRarity))}><b>{Escape(name)}</b></color>";
        }

        /// <summary>Full description: title, type line, base properties, sockets, stat modifiers and flavour text.</summary>
        public static string Build(CurveDashItem item)
        {
            if (item?.Data == null) return "";
            var d = item.Data;
            var sb = new StringBuilder(256);
            sb.Append(Title(item)).Append('\n');
            sb.Append("<size=20><color=#8a8f9c>").Append(item.EffectiveRarity).Append(' ').Append(TypeLabel(d))
              .Append("  ·  iLvl ").Append(item.EffectiveItemLevel).Append("</color></size>\n");

            switch (d)
            {
                case WeaponData w:
                    sb.Append($"Damage <color=#ffe28a>{Mathf.RoundToInt(w.BaseMinDamage)}–{Mathf.RoundToInt(w.BaseMaxDamage)}</color>\n");
                    sb.Append($"Attack Speed <color=#8ad8ff>{w.BaseAttackSpeed:0.##}</color>   Range <color=#8ad8ff>{w.BaseAttackRange:0.#}</color>\n");
                    break;
                case BeltItemData belt:
                    sb.Append($"Flask Slots <color=#ffe28a>{(belt.FlaskSlots != null ? belt.FlaskSlots.Count : 0)}</color>\n");
                    break;
                case FlaskItemData flask:
                    sb.Append($"Recovers <color=#ffe28a>{flask.RecoveryAmount:0}</color> over {flask.Duration:0.#}s  ·  {flask.ChargesUsedPerUse:0}/{flask.MaxCharges:0} charges\n");
                    break;
            }

            var baseMods = d.GetStatModifiers();
            if (baseMods != null && baseMods.Count > 0)
            {
                sb.Append("<color=#3a3f4a>────────</color>\n");
                foreach (var m in baseMods) if (m != null) sb.Append("<color=#c8d0dc>").Append(ModLine(m)).Append("</color>\n");
            }
            if (item.HasRolledAffixes)
            {
                sb.Append("<color=#3a3f4a>────────</color>\n");
                foreach (var m in item.RolledAffixes) if (m != null) sb.Append("<color=#8888ff>").Append(ModLine(m)).Append("</color>\n");
            }
            if (!string.IsNullOrEmpty(d.Description))
                sb.Append("\n<i><color=#a08c5a>").Append(Escape(d.Description)).Append("</color></i>");
            return sb.ToString().TrimEnd('\n');
        }

        public static string ModLine(StatModifier m)
        {
            string sign = m.Value >= 0 ? "+" : "";
            string label = Nicify(m.Type.ToString());
            bool percent = label.StartsWith("Increased") || label.Contains("Percent") || label.Contains("Resistance") || label.Contains("Chance");
            return $"{sign}{m.Value:0.##}{(percent ? "%" : "")} {label}";
        }

        /// <summary>"If equipped" block: DPS and EHP change versus the current gear, from the stat engine.</summary>
        public static string CompareText(ItemComparison c)
        {
            if (c == null) return "";
            var sb = new StringBuilder(160);
            sb.Append("<color=#3a3f4a>────────</color>\n<b>If equipped</b>");
            if (c.Replaced == null) sb.Append(" <size=20><color=#8a8f9c>(empty slot)</color></size>");
            sb.Append('\n');
            DeltaRow(sb, "DPS", c.DpsAfter, c.DeltaDps, c.DpsPercent);
            DeltaRow(sb, "Effective HP", c.EhpAfter, c.DeltaEhp, c.EhpPercent);
            if (System.Math.Abs(c.LifeAfter - c.LifeBefore) >= 0.5f)
                DeltaRow(sb, "Life", c.LifeAfter, c.LifeAfter - c.LifeBefore, c.LifeBefore > 0f ? (c.LifeAfter - c.LifeBefore) / c.LifeBefore * 100f : 0f);
            return sb.ToString().TrimEnd('\n');
        }

        private static void DeltaRow(StringBuilder sb, string label, float after, float delta, float percent)
        {
            string color = delta > 0.05f ? "7fdc7f" : delta < -0.05f ? "e07070" : "8a8f9c";
            string sign = delta > 0.05f ? "+" : "";
            sb.Append("<color=#cfd2dc>").Append(label).Append("</color>  ").Append(after.ToString("0.#"))
              .Append("  <color=#").Append(color).Append('>').Append(sign).Append(delta.ToString("0.#"))
              .Append(" (").Append(sign).Append(percent.ToString("0.#")).Append("%)</color>\n");
        }

        public static int MaxSockets(ItemData d)
        {
            switch (d)
            {
                case WeaponData w: return w.MaxSockets;
                case OffHandData o: return o.MaxSockets;
                case ArmorItemData a: return a.MaxSockets;
                default: return 0;
            }
        }

        /// <summary>Key of the logical equipment slot an item competes for (null for non-gear), used for compare tooltips.</summary>
        public static EquipmentSlot? CompareSlot(ItemData d)
        {
            if (d == null || !EquipRules.IsEquippable(d)) return null;
            return EquipRules.PreferredSlot(d);
        }

        public static string TypeLabel(ItemData d)
        {
            switch (d)
            {
                case BowData _: return "Bow";
                case TwoHandedWeaponData _: return "Two-Handed Weapon";
                case OneHandedWeaponData _: return "One-Handed Weapon";
                case OffHandData o: return o.SubType.ToString();
                case ArmorItemData a: return a.Slot.ToString();
                case GemItemData _: return "Gem";
                case CurrencyItemData _: return "Currency";
                case FlaskItemData _: return "Flask";
                case BeltItemData _: return "Belt";
                case AmuletItemData _: return "Amulet";
                case RingItemData _: return "Ring";
                default: return d.Type.ToString();
            }
        }

        private static string Nicify(string s)
        {
            var sb = new StringBuilder(s.Length + 8);
            for (int i = 0; i < s.Length; i++)
            {
                if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) sb.Append(' ');
                sb.Append(s[i]);
            }
            return sb.ToString();
        }
    }
}
