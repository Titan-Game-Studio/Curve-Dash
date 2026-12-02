using UnityEngine;

namespace STG.CurveDash
{
    public enum ItemRarity
    {
        Normal,
        Magic,
        Rare,
        Unique
    }

    public enum ItemType
    {
        Weapon,
        Armor,
        Accessory,
        Flask
    }

    public abstract class ItemData : ScriptableObject
    {
        public string ItemName;
        public Sprite Icon;
        public ItemRarity Rarity;
        public ItemType Type;
        public UnityEngine.AddressableAssets.AssetReferenceGameObject Prefab;

        
        [TextArea]
        public string Description;

        [Header("Item Level")]
        [Tooltip("Gates which affix tiers can roll on this item — higher item level unlocks stronger tiers.")]
        public int ItemLevel = 1;

        [Header("Universal Stat Modifiers")]
        [Tooltip("Data-driven stats granted by this item while equipped. Add any StatType here instead of " +
                 "creating new typed fields — they are routed to the character sheet via AffixStatMapper. " +
                 "Works on every item type (weapon, armor, off-hand, accessory, flask).")]
        public System.Collections.Generic.List<StatModifier> Modifiers = new System.Collections.Generic.List<StatModifier>();

        [Header("Inventory Grid")]
        [Tooltip("Cells this item occupies in the grid inventory (W×H). Leave at 0×0 to use the default size for its type.")]
        public Vector2Int GridSize = Vector2Int.zero;

        [Tooltip("Max stack size in the inventory. 1 = not stackable. 0 = default for its type (currency/gems stack).")]
        public int MaxStack = 0;


        /// <summary>
        /// Every character-sheet stat this item grants, as data. The base returns the universal
        /// <see cref="Modifiers"/> list; each item subclass overrides this to also project its own
        /// typed stat fields (Defense, HealthBonus, …) into the same vocabulary. The equipment adapter
        /// runs this single list through AffixStatMapper — so there are no per-type stat branches anymore.
        /// </summary>
        public virtual System.Collections.Generic.List<StatModifier> GetStatModifiers()
        {
            var list = new System.Collections.Generic.List<StatModifier>();
            if (Modifiers != null) list.AddRange(Modifiers);
            return list;
        }

        /// <summary>
        /// Tags describing this item for affix spawning. An affix may roll on this item only if it is
        /// unrestricted or shares one of these tags. Base returns none (matches unrestricted affixes only).
        /// </summary>
        public virtual System.Collections.Generic.List<ItemTag> GetAffixTags()
            => new System.Collections.Generic.List<ItemTag>();
    }
}
