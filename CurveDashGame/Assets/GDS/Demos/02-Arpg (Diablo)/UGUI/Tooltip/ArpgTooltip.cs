using GDS.Core;
using GDS.Core.UGUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Demos.Arpg.UGUI {

    public class ArpgTooltip : BaseTooltipView {
        [SerializeField] TextMeshProUGUI nameText;
        [SerializeField] TextMeshProUGUI affixText;
        [SerializeField] RectTransform affixTransform;

        [SerializeField] Image background;
        [SerializeField] Image border;
        [SerializeField] Image separator;

        [SerializeField, Required] Arpg_StylingSO style;
        Item lastContextItem;

        override public void Render(IItemContext context) {
            if (context == null) return;
            if (context.Item.Equals(lastContextItem)) return;
            lastContextItem = context.Item.Clone();

            if (context.Item is not Arpg_Item item) {
                nameText.text = context.Item.Name;
                affixText.text = "";
                Resize();
                return;
            }

            nameText.text = NameText(item);
            affixText.text = AffixText(item);
            Resize();

            if (style == null) return;
            background.color = style.BackgroundColor(item);
            border.color = style.BorderColor(item);
            separator.color = style.BorderColor(item);
        }

        // Manual resize because Unty layout is a mess
        void Resize() {
            LayoutRebuilder.ForceRebuildLayoutImmediate(affixTransform);
            float width = LayoutUtility.GetPreferredWidth(affixTransform);
            float height = LayoutUtility.GetPreferredHeight(affixTransform);
            var preferredSize = new Vector2(width, height);
            affixTransform.sizeDelta = preferredSize;
            var padding = height == 0 ? 0 : 40;
            rectTransform.sizeDelta = new Vector2(rectTransform.rect.width, 50 + padding + height);
            separator.gameObject.SetActive(padding != 0);
        }

        string AffixText(Item item) => item switch {
            Arpg_Weapon i => WeaponText(i),
            Arpg_Armor i => ArmorText(i),
            Arpg_Shield i => ShieldText(i),
            _ => ""
        };

        string NameText(Arpg_Item i) => i.Rarity() == Rarity.NoRarity ? i.ItemNameWithQuant() : $"{i.Rarity} {i.ItemNameWithQuant()}";
        string WeaponText(Arpg_Weapon i) => $"Physical Damage: {i.ItemBase.PhysicalDamage}\nAttackSpeed: {i.ItemBase.AttackSpeed}/s\nDPS: {i.ItemBase.Dps}/s";
        string ArmorText(Arpg_Armor i) => $"Defense: {i.Armor}";
        string ShieldText(Arpg_Shield i) => $"Block chance: {i.BlockChance}%";

    }
}
