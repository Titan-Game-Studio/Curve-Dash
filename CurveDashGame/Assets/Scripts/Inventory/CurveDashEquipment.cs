using System.Collections.Generic;
using GDS.Core;

namespace STG.CurveDash.Inventory
{
    /// <summary>An equipment slot that only accepts items valid for its <see cref="EquipmentSlot"/>.</summary>
    [System.Serializable]
    public class EquipSlot : SetSlot
    {
        public EquipmentSlot SlotType;

        public EquipSlot() { }
        public EquipSlot(EquipmentSlot slotType) : base(slotType.ToString()) => SlotType = slotType;

        public override bool Accepts(Item item)
        {
            if (item == null) return true;
            return item is CurveDashItem ci && EquipRules.CanGoInSlot(ci.Data, SlotType);
        }

        public CurveDashItem CurveDashItem => Item as CurveDashItem;
    }

    /// <summary>The player's worn gear: one <see cref="EquipSlot"/> per <see cref="EquipmentSlot"/> value.</summary>
    [System.Serializable]
    public class CurveDashEquipment : SetBag
    {
        public static readonly EquipmentSlot[] AllSlots =
        {
            EquipmentSlot.MainHand, EquipmentSlot.OffHand,
            EquipmentSlot.Head, EquipmentSlot.Body, EquipmentSlot.Hands, EquipmentSlot.Feet,
            EquipmentSlot.Amulet, EquipmentSlot.Ring1, EquipmentSlot.Ring2, EquipmentSlot.Belt,
            EquipmentSlot.Flask1, EquipmentSlot.Flask2, EquipmentSlot.Flask3,
        };

        private readonly Dictionary<EquipmentSlot, EquipSlot> _bySlot = new Dictionary<EquipmentSlot, EquipSlot>();

        public CurveDashEquipment()
        {
            Name = "Equipment";
            var slots = new List<SetSlot>();
            foreach (var s in AllSlots)
            {
                var slot = new EquipSlot(s);
                _bySlot[s] = slot;
                slots.Add(slot);
            }
            Slots.Clear();
            Slots.AddRange(slots);
        }

        public EquipSlot GetSlot(EquipmentSlot slot) => _bySlot.TryGetValue(slot, out var s) ? s : null;

        public CurveDashItem Get(EquipmentSlot slot) => GetSlot(slot)?.Item as CurveDashItem;

        public override bool Accepts(Item item) => item is CurveDashItem ci && EquipRules.IsEquippable(ci.Data);
    }

    /// <summary>Which item types fit which equipment slots (single-slot rules; cross-slot rules live in <see cref="PlayerInventoryService"/>).</summary>
    public static class EquipRules
    {
        public static bool IsEquippable(ItemData data)
        {
            if (data == null) return false;
            foreach (var s in CurveDashEquipment.AllSlots)
                if (CanGoInSlot(data, s)) return true;
            return false;
        }

        public static bool CanGoInSlot(ItemData data, EquipmentSlot slot)
        {
            if (data == null) return false;
            switch (slot)
            {
                case EquipmentSlot.MainHand:
                    return data is WeaponData;
                case EquipmentSlot.OffHand:
                    return data is OffHandData || data is OneHandedWeaponData;
                case EquipmentSlot.Head:
                case EquipmentSlot.Body:
                case EquipmentSlot.Hands:
                case EquipmentSlot.Feet:
                    return data is ArmorItemData a && a.Slot == slot;
                case EquipmentSlot.Amulet:
                    return data is AmuletItemData || (data is ArmorItemData am && am.Slot == EquipmentSlot.Amulet);
                case EquipmentSlot.Ring1:
                case EquipmentSlot.Ring2:
                    return data is RingItemData || (data is ArmorItemData r && (r.Slot == EquipmentSlot.Ring1 || r.Slot == EquipmentSlot.Ring2));
                case EquipmentSlot.Belt:
                    return data is BeltItemData || (data is ArmorItemData b && b.Slot == EquipmentSlot.Belt);
                case EquipmentSlot.Flask1:
                case EquipmentSlot.Flask2:
                case EquipmentSlot.Flask3:
                    return data is FlaskItemData;
                default:
                    return false;
            }
        }

        /// <summary>The slot an item goes to by default when auto-equipped (e.g. double-click / pickup auto-equip).</summary>
        public static EquipmentSlot? PreferredSlot(ItemData data)
        {
            switch (data)
            {
                case WeaponData _: return EquipmentSlot.MainHand;
                case OffHandData _: return EquipmentSlot.OffHand;
                case ArmorItemData a: return a.Slot;
                case AmuletItemData _: return EquipmentSlot.Amulet;
                case RingItemData r: return r.Slot == EquipmentSlot.Ring2 ? EquipmentSlot.Ring2 : EquipmentSlot.Ring1;
                case BeltItemData _: return EquipmentSlot.Belt;
                case FlaskItemData _: return EquipmentSlot.Flask1;
                default: return null;
            }
        }

        public static bool IsFlaskSlot(EquipmentSlot s) => s == EquipmentSlot.Flask1 || s == EquipmentSlot.Flask2 || s == EquipmentSlot.Flask3;
        public static bool IsRingSlot(EquipmentSlot s) => s == EquipmentSlot.Ring1 || s == EquipmentSlot.Ring2;
    }
}
