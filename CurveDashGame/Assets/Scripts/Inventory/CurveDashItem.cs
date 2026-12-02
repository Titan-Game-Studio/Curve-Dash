using System.Collections.Generic;
using GDS.Core;
using UnityEngine;

namespace STG.CurveDash.Inventory
{
    /// <summary>
    /// GDS item base generated at runtime for one <see cref="ItemData"/> asset, so the game data stays the single source
    /// of truth (no duplicated per-item GDS assets). Obtain via <see cref="ItemBaseRegistry.Get"/>.
    /// </summary>
    public class CurveDashItemBase : ShapeItemBase
    {
        public ItemData Data;

        public override Item CreateItem() => new CurveDashItem { Base = this, Name = Name, StackSize = 1 };
    }

    /// <summary>One item instance in the player's bag/equipment, including its rolled (per-drop) state.</summary>
    [System.Serializable]
    public class CurveDashItem : ShapeItem
    {
        public List<StatModifier> RolledAffixes = new List<StatModifier>();
        public ItemRarity RolledRarity = ItemRarity.Normal;
        public int RolledItemLevel;
        /// <summary>AbilityData asset names of gems socketed into this item.</summary>
        public List<string> SocketedGemAbilityNames = new List<string>();

        public CurveDashItemBase ItemBase => Base as CurveDashItemBase;
        public ItemData Data => ItemBase != null ? ItemBase.Data : null;

        public bool HasRolledAffixes => RolledAffixes != null && RolledAffixes.Count > 0;

        /// <summary>Rarity to display: the rolled rarity for looted gear, else the base asset's.</summary>
        public ItemRarity EffectiveRarity => HasRolledAffixes ? RolledRarity : (Data != null ? Data.Rarity : ItemRarity.Normal);

        public int EffectiveItemLevel => RolledItemLevel > 0 ? RolledItemLevel : (Data != null ? Data.ItemLevel : 1);

        /// <summary>Base item stats plus rolled affixes — everything this item grants while equipped.</summary>
        public List<StatModifier> GetAllModifiers()
        {
            var list = Data != null ? Data.GetStatModifiers() ?? new List<StatModifier>() : new List<StatModifier>();
            if (RolledAffixes != null) list.AddRange(RolledAffixes);
            return list;
        }

        public T DataAs<T>() where T : ItemData => Data as T;

        public override Item Clone() => new CurveDashItem
        {
            Id = Id,
            Base = Base,
            Name = Name,
            StackSize = StackSize,
            Direction = Direction,
            RolledAffixes = RolledAffixes != null ? new List<StatModifier>(RolledAffixes) : new List<StatModifier>(),
            RolledRarity = RolledRarity,
            RolledItemLevel = RolledItemLevel,
            SocketedGemAbilityNames = SocketedGemAbilityNames != null ? new List<string>(SocketedGemAbilityNames) : new List<string>(),
        };

        public override string ToString() => Data != null ? $"{Data.ItemName} [{EffectiveRarity}] ({Id})" : base.ToString();
    }

    /// <summary>Creates and caches one <see cref="CurveDashItemBase"/> (with its grid <see cref="Shape"/>) per ItemData.</summary>
    public static class ItemBaseRegistry
    {
        private static readonly Dictionary<ItemData, CurveDashItemBase> Cache = new Dictionary<ItemData, CurveDashItemBase>();
        private static readonly Dictionary<Vector2Int, Shape> Shapes = new Dictionary<Vector2Int, Shape>();

        public static CurveDashItemBase Get(ItemData data)
        {
            if (data == null) return null;
            if (Cache.TryGetValue(data, out var cached) && cached != null) return cached;

            var itemBase = ScriptableObject.CreateInstance<CurveDashItemBase>();
            itemBase.name = data.name;
            itemBase.hideFlags = HideFlags.DontSave;
            itemBase.Data = data;
            itemBase.Name = string.IsNullOrEmpty(data.ItemName) ? data.name : data.ItemName;
            itemBase.Icon = data.Icon;
            int maxStack = ItemGridRules.GetMaxStack(data);
            itemBase.Stackable = maxStack > 1;
            itemBase.MaxStackSize = Mathf.Max(1, maxStack);
            itemBase.Shape = GetShape(ItemGridRules.GetGridSize(data));
            Cache[data] = itemBase;
            return itemBase;
        }

        /// <summary>Creates a fresh item instance for <paramref name="data"/> (one unit; set StackSize for more).</summary>
        public static CurveDashItem CreateItem(ItemData data, int stackSize = 1)
        {
            var b = Get(data);
            if (b == null) return null;
            var item = (CurveDashItem)b.CreateItem();
            item.StackSize = Mathf.Clamp(stackSize, 1, b.MaxStackSize);
            return item;
        }

        private static Shape GetShape(Vector2Int size)
        {
            size = new Vector2Int(Mathf.Max(1, size.x), Mathf.Max(1, size.y));
            if (Shapes.TryGetValue(size, out var shape) && shape != null) return shape;
            shape = ScriptableObject.CreateInstance<Shape>();
            shape.name = $"Shape_{size.x}x{size.y}";
            shape.hideFlags = HideFlags.DontSave;
            shape.Width = size.x;
            shape.Height = size.y;
            shape.Data = new int[size.x * size.y];
            shape.Fill(1);
            Shapes[size] = shape;
            return shape;
        }
    }

    /// <summary>Default grid footprint and stacking per item type (overridable per asset via ItemData.GridSize / MaxStack).</summary>
    public static class ItemGridRules
    {
        public static Vector2Int GetGridSize(ItemData data)
        {
            if (data == null) return Vector2Int.one;
            if (data.GridSize.x > 0 && data.GridSize.y > 0) return data.GridSize;
            switch (data)
            {
                case TwoHandedWeaponData _: return new Vector2Int(2, 4);
                case BowData _: return new Vector2Int(2, 3);
                case OneHandedWeaponData _: return new Vector2Int(1, 3);
                case OffHandData off: return off.SubType == OffHandType.Shield ? new Vector2Int(2, 2) : new Vector2Int(1, 3);
                case ArmorItemData armor:
                    switch (armor.Slot)
                    {
                        case EquipmentSlot.Body: return new Vector2Int(2, 3);
                        case EquipmentSlot.Head:
                        case EquipmentSlot.Hands:
                        case EquipmentSlot.Feet: return new Vector2Int(2, 2);
                        default: return Vector2Int.one;
                    }
                case BeltItemData _: return new Vector2Int(2, 1);
                case FlaskItemData _: return new Vector2Int(1, 2);
                default: return Vector2Int.one; // rings, amulets, gems, currency
            }
        }

        public static int GetMaxStack(ItemData data)
        {
            if (data == null) return 1;
            if (data.MaxStack > 0) return data.MaxStack;
            return data is CurrencyItemData ? 40 : 1;
        }
    }
}
