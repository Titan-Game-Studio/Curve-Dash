using System.Text;
using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Worn gear only (there is no bag): a paper doll of the equipment slots. Tapping a slot shows the item's mods
    /// and lets the player craft it with wallet currency.
    /// </summary>
    public class EquipmentScreen : GameScreen
    {
        const float Cell = 150f;
        const float DollWidth = 960f, DollHeight = 900f, DollScale = 0.86f;
        static readonly Color CraftColor = new Color(0.16f, 0.22f, 0.34f, 1f);

        // Paper-doll layout: slot, centre position and size in cells (doll area is 960 x 900).
        static readonly (EquipmentSlot slot, Vector2 pos, Vector2 size)[] Layout =
        {
            (EquipmentSlot.MainHand, new Vector2(-300f, 120f), new Vector2(1.3f, 2.6f)),
            (EquipmentSlot.OffHand, new Vector2(300f, 120f), new Vector2(1.3f, 2.6f)),
            (EquipmentSlot.Head, new Vector2(0f, 330f), new Vector2(1f, 1f)),
            (EquipmentSlot.Amulet, new Vector2(150f, 250f), new Vector2(0.7f, 0.7f)),
            (EquipmentSlot.Body, new Vector2(0f, 110f), new Vector2(1.3f, 1.8f)),
            (EquipmentSlot.Ring1, new Vector2(-165f, 110f), new Vector2(0.7f, 0.7f)),
            (EquipmentSlot.Ring2, new Vector2(165f, 110f), new Vector2(0.7f, 0.7f)),
            (EquipmentSlot.Belt, new Vector2(0f, -110f), new Vector2(1.3f, 0.6f)),
            (EquipmentSlot.Hands, new Vector2(-300f, -150f), new Vector2(1f, 1f)),
            (EquipmentSlot.Feet, new Vector2(300f, -150f), new Vector2(1f, 1f)),
            (EquipmentSlot.Flask1, new Vector2(-125f, -300f), new Vector2(0.72f, 0.9f)),
            (EquipmentSlot.Flask2, new Vector2(0f, -300f), new Vector2(0.72f, 0.9f)),
            (EquipmentSlot.Flask3, new Vector2(125f, -300f), new Vector2(0.72f, 0.9f)),
        };

        static EquipmentScreen _instance;
        public static EquipmentScreen Instance
        {
            get
            {
                if (_instance == null)
                {
                    var go = new GameObject("[EquipmentScreen]");
                    DontDestroyOnLoad(go);
                    _instance = go.AddComponent<EquipmentScreen>();
                }
                return _instance;
            }
        }

        PlayerInventoryService _inventory;
        CurrencyWallet _wallet;
        ItemRollService _craft;
        EquipmentSlot? _selected;
        string _message;

        protected override string ScreenTitle => "Equipment";

        protected override void OnOpened()
        {
            _inventory = Resolve<PlayerInventoryService>();
            _wallet = Resolve<CurrencyWallet>();
            _craft = Resolve<ItemRollService>();
            _message = null;
            if (_selected.HasValue && _inventory?.GetEquipped(_selected.Value) == null) _selected = null;
        }

        protected override void Refresh()
        {
            UIKit.Clear(Body);
            if (_inventory == null) return;

            // Landscape: paper doll on the left, the selected item on the right, the wallet underneath.
            // Portrait: the doll on top at full width, the selected item below it.
            RectTransform row;
            if (Portrait)
            {
                row = UIKit.Rect(Body, "Column", typeof(VerticalLayoutGroup));
                UIKit.Vertical(row, 14f);
            }
            else
            {
                row = UIKit.Rect(Body, "Row", typeof(HorizontalLayoutGroup));
                UIKit.Horizontal(row, 20f, null, false).childForceExpandHeight = true; // the details panel takes the spare width
            }
            UIKit.Size(row, flexibleHeight: 1f);

            var dollArea = UIKit.Rect(row, "DollArea");
            if (Portrait) UIKit.Size(dollArea, minHeight: DollHeight, flexibleWidth: 1f);
            else UIKit.Size(dollArea, DollWidth * DollScale, flexibleWidth: 0f, flexibleHeight: 1f);
            var doll = UIKit.Rect(dollArea, "Doll");
            doll.anchorMin = doll.anchorMax = doll.pivot = new Vector2(0.5f, 0.5f);
            doll.sizeDelta = new Vector2(DollWidth, DollHeight);
            doll.localScale = Vector3.one * (Portrait ? 1f : DollScale); // portrait: the doll gets the full width
            foreach (var (slot, pos, size) in Layout) SlotCell(doll, slot, pos, size * Cell);

            var details = UIKit.Panel(row, "Details", 0.85f);
            UIKit.Vertical(details.rectTransform, 10f, new RectOffset(32, 32, 24, 24)); // clear of the frame art
            var dle = UIKit.Size(details, flexibleWidth: 1f, flexibleHeight: 1f);
            dle.minWidth = dle.preferredWidth = 0f;
            FillDetails(details.rectTransform);

            CurrencyBar(Body, _wallet); // full width under both columns
        }

        void SlotCell(RectTransform parent, EquipmentSlot slot, Vector2 pos, Vector2 size)
        {
            var item = _inventory.GetEquipped(slot);
            var frame = UIKit.Slot(parent, slot.ToString());
            var rt = frame.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            if (_selected == slot) frame.transform.Find("ThemeBg").GetComponent<Image>().color = new Color(0.12f, 0.2f, 0.32f, 0.95f);

            var button = frame.gameObject.AddComponent<Button>();
            button.targetGraphic = frame;
            var s = slot;
            button.onClick.AddListener(() => { _selected = s; _message = null; Refresh(); });

            var sprite = item != null ? ItemTooltipText.IconOf(item.Data) : null;
            if (sprite != null)
            {
                var icon = UIKit.Icon(rt, sprite, Mathf.Min(size.x, size.y) * 0.8f);
                icon.rectTransform.anchorMin = icon.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                icon.rectTransform.sizeDelta = size * 0.82f;
            }
            else
            {
                var label = UIKit.Text(rt, item != null ? ItemTooltipText.Title(item) : $"<color=#5d6b80>{SlotLabel(slot)}</color>", 18, TextAnchor.MiddleCenter);
                UIKit.Stretch(label.rectTransform, 6f);
            }

            // Rarity strip along the bottom edge.
            if (item != null)
            {
                var strip = UIKit.Rect(rt, "Rarity", typeof(Image));
                strip.anchorMin = new Vector2(0.15f, 0f);
                strip.anchorMax = new Vector2(0.85f, 0f);
                strip.sizeDelta = new Vector2(0f, 5f);
                strip.anchoredPosition = new Vector2(0f, 8f);
                var img = strip.GetComponent<Image>();
                img.color = ItemTooltipText.RarityColor(item.EffectiveRarity);
                img.raycastTarget = false;
            }
        }

        void FillDetails(RectTransform parent)
        {
            var item = _selected.HasValue ? _inventory.GetEquipped(_selected.Value) : null;
            if (item == null)
            {
                string hint = _selected.HasValue ? $"{SlotLabel(_selected.Value)} is empty. Pick up gear to fill it." : "Tap a slot to see the item and craft it.";
                UIKit.Text(parent, $"<color=#8a93a3>{hint}</color>", 26, TextAnchor.MiddleCenter);
                return;
            }

            UIKit.Size(UIKit.Text(parent, ItemTooltipText.Title(item), 32, TextAnchor.MiddleCenter), minHeight: 44f);
            UIKit.Text(parent, $"<color=#8a93a3>{item.EffectiveRarity} {ItemTooltipText.TypeLabel(item.Data)}  ·  iLvl {item.EffectiveItemLevel}</color>", 22, TextAnchor.MiddleCenter);
            var modList = UIKit.Scroll(parent, "Mods", 0f); // long mod lists scroll above the craft row
            UIKit.Size(modList.parent.parent, flexibleHeight: 1f).minHeight = 80f;
            UIKit.Text(modList, ModText(item), 24, TextAnchor.UpperCenter);

            if (!string.IsNullOrEmpty(_message)) UIKit.Text(parent, $"<color=#e07070>{_message}</color>", 22, TextAnchor.MiddleCenter);

            if (!ItemRollService.CanRoll(item)) return;
            var row = UIKit.Rect(parent, "Craft", typeof(HorizontalLayoutGroup));
            UIKit.Horizontal(row, 12f);
            UIKit.Size(row, minHeight: 84f);
            foreach (var c in ItemRollService.CraftActions)
            {
                bool ok = _craft != null && _craft.IsEligible(item, c, out _);
                var currency = c;
                var b = UIKit.Button(row, $"{CurrencyWallet.DisplayName(c)}  <size=20>({_wallet?.Get(c) ?? 0})</size>", CraftColor, () => Craft(item, currency), 24, 84f);
                b.interactable = ok;
            }
        }

        void Craft(CurveDashItem item, CraftCurrency c)
        {
            var result = _craft.Roll(item, c);
            _message = result.Success ? null : result.Message;
            Refresh();
        }

        static string ModText(CurveDashItem item)
        {
            var sb = new StringBuilder(200);
            if (item.Data is WeaponData w)
                sb.Append($"<color=#ffe28a>{Mathf.RoundToInt(w.BaseMinDamage)}–{Mathf.RoundToInt(w.BaseMaxDamage)}</color> damage  ·  {w.BaseAttackSpeed:0.##} attacks/s\n");
            if (item.Data is FlaskItemData f)
                sb.Append($"Recovers <color=#ffe28a>{f.RecoveryAmount:0}</color> over {f.Duration:0.#}s\n");
            var baseMods = item.Data.GetStatModifiers();
            if (baseMods != null)
                foreach (var m in baseMods) if (m != null) sb.Append("<color=#c8d0dc>").Append(ItemTooltipText.ModLine(m)).Append("</color>\n");
            if (item.HasRolledAffixes)
                foreach (var m in item.RolledAffixes) if (m != null) sb.Append("<color=#8f9cff>").Append(ItemTooltipText.ModLine(m)).Append("</color>\n");
            return sb.ToString().TrimEnd('\n');
        }

        static string SlotLabel(EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.MainHand: return "Main Hand";
                case EquipmentSlot.OffHand: return "Off Hand";
                case EquipmentSlot.Head: return "Helmet";
                case EquipmentSlot.Body: return "Body Armour";
                case EquipmentSlot.Hands: return "Gloves";
                case EquipmentSlot.Feet: return "Boots";
                case EquipmentSlot.Ring1:
                case EquipmentSlot.Ring2: return "Ring";
                case EquipmentSlot.Flask1:
                case EquipmentSlot.Flask2:
                case EquipmentSlot.Flask3: return "Flask";
                default: return slot.ToString();
            }
        }
    }
}
