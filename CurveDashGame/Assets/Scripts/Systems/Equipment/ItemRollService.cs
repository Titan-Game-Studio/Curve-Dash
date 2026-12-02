using System.Collections.Generic;
using UnityEngine;
using STG.CurveDash.Inventory;

namespace STG.CurveDash
{
    /// <summary>
    /// PoE-style crafting logic for re-rolling a bag item's affixes with currency orbs. Pure logic
    /// (no UI): it counts/consumes currency from the player's bag (PlayerInventoryService), decides which orb
    /// applies to an item's current rarity, and rolls the new affix set via <see cref="AffixRoller"/>.
    /// <see cref="ItemRollUI"/> drives this and presents the result.
    ///
    /// Only the four crafting orbs are supported; quality/identify currencies are out of scope.
    /// Rolling is restricted to bag items — equipped gear is never rolled (avoids live stat recalc).
    /// </summary>
    public class ItemRollService
    {
        public enum RollCurrency { Transmutation, Alteration, Chaos, Exalted }

        public struct RollResult
        {
            public bool Success;
            public string Message;
            public ItemRarity Rarity;
            public List<StatModifier> Affixes;
            public CurrencyType ConsumedType;
            public int Remaining;       // currency of that type still owned after the roll
        }

        private readonly PlayerInventoryService _inventory;
        private readonly AssetManager _assetManager;

        public ItemRollService(PlayerInventoryService inventory, AssetManager assetManager)
        {
            _inventory = inventory;
            _assetManager = assetManager;
        }

        public static CurrencyType ToCurrencyType(RollCurrency c)
        {
            switch (c)
            {
                case RollCurrency.Transmutation: return CurrencyType.OrbOfTransmutation;
                case RollCurrency.Alteration:    return CurrencyType.OrbOfAlteration;
                case RollCurrency.Chaos:         return CurrencyType.ChaosOrb;
                default:                         return CurrencyType.ExaltedOrb;
            }
        }

        public static string DisplayName(RollCurrency c)
        {
            switch (c)
            {
                case RollCurrency.Transmutation: return "Orb of Transmutation";
                case RollCurrency.Alteration:    return "Orb of Alteration";
                case RollCurrency.Chaos:         return "Chaos Orb";
                default:                         return "Exalted Orb";
            }
        }

        public static string EffectText(RollCurrency c)
        {
            switch (c)
            {
                case RollCurrency.Transmutation: return "Normal → Magic (roll magic mods)";
                case RollCurrency.Alteration:    return "Reroll a Magic item's mods";
                case RollCurrency.Chaos:         return "Reroll a Rare item's mods";
                default:                         return "Add one mod to a Rare item";
            }
        }

        /// <summary>True only for gear that carries affixes — weapons, off-hands, armour and accessories.</summary>
        public static bool CanRoll(CurveDashItem item)
        {
            switch (item?.Data)
            {
                case WeaponData _:
                case OffHandData _:
                case ArmorItemData _:
                case RingItemData _:
                case AmuletItemData _:
                case BeltItemData _:
                    return true;
                default:
                    return false;
            }
        }

        private static bool IsCurrency(ItemData data, CurrencyType type) =>
            data is CurrencyItemData currency && currency.CurrencyType == type;

        /// <summary>How many of a currency the player currently holds (summed stacks in the bag).</summary>
        public int CountCurrency(CurrencyType type) => _inventory.CountInBag(d => IsCurrency(d, type));

        /// <summary>Whether a given orb may be used on this item right now, with a reason if not.</summary>
        public bool IsEligible(CurveDashItem item, RollCurrency c, out string reason)
        {
            reason = string.Empty;
            if (item == null) { reason = "No item"; return false; }
            if (!CanRoll(item)) { reason = "Can't be rolled"; return false; }
            if (_inventory.IsEquipped(item)) { reason = "Unequip first"; return false; }
            if (CountCurrency(ToCurrencyType(c)) <= 0) { reason = "None owned"; return false; }

            var rarity = item.EffectiveRarity;
            switch (c)
            {
                case RollCurrency.Transmutation:
                    if (rarity != ItemRarity.Normal) { reason = "Needs a Normal item"; return false; }
                    return true;
                case RollCurrency.Alteration:
                    if (rarity != ItemRarity.Magic) { reason = "Needs a Magic item"; return false; }
                    return true;
                case RollCurrency.Chaos:
                    if (rarity != ItemRarity.Rare) { reason = "Needs a Rare item"; return false; }
                    return true;
                case RollCurrency.Exalted:
                    if (rarity != ItemRarity.Rare) { reason = "Needs a Rare item"; return false; }
                    if (!HasOpenAffixSlot(item)) { reason = "No open mod"; return false; }
                    return true;
            }
            return false;
        }

        // PoE Rare cap is 6 affix groups (3 prefixes + 3 suffixes); Exalted needs at least one open.
        private static bool HasOpenAffixSlot(CurveDashItem item)
        {
            if (item.RolledAffixes == null) return true;
            var groups = new HashSet<string>();
            foreach (var m in item.RolledAffixes)
                if (m != null && !string.IsNullOrEmpty(m.AffixName)) groups.Add(m.AffixName);
            return groups.Count < 6;
        }

        /// <summary>Performs the roll: consumes one orb, rolls the new affixes/rarity, applies and saves.</summary>
        public RollResult Roll(CurveDashItem item, RollCurrency c)
        {
            var type = ToCurrencyType(c);
            if (item?.Data == null) return Fail("Invalid item", type);
            if (!IsEligible(item, c, out string reason)) return Fail(reason, type);

            var data = item.Data;
            int iLvl = Mathf.Max(item.RolledItemLevel, Mathf.Max(data.ItemLevel, 1));

            ItemRarity newRarity;
            List<StatModifier> newAffixes;

            switch (c)
            {
                case RollCurrency.Transmutation:
                case RollCurrency.Alteration:
                    newRarity = ItemRarity.Magic;
                    newAffixes = AffixRoller.RollFor(data, iLvl, ItemRarity.Magic);
                    break;
                case RollCurrency.Chaos:
                    newRarity = ItemRarity.Rare;
                    newAffixes = AffixRoller.RollFor(data, iLvl, ItemRarity.Rare);
                    break;
                default: // Exalted: keep existing mods, append one more
                    newRarity = ItemRarity.Rare;
                    newAffixes = item.RolledAffixes != null ? new List<StatModifier>(item.RolledAffixes) : new List<StatModifier>();
                    var added = AffixRoller.RollAdditionalAffix(data, iLvl, newAffixes);
                    if (added.Count == 0) return Fail("No mod could be added", type);
                    newAffixes.AddRange(added);
                    break;
            }

            // Consume exactly one orb before applying the result.
            var currencyData = _inventory.FindFirstItem(i => IsCurrency(i.Data, type))?.Data;
            if (currencyData == null || !_inventory.Consume(currencyData, 1)) return Fail("None owned", type);

            item.RolledRarity = newRarity;
            item.RolledAffixes = newAffixes;
            if (item.RolledItemLevel <= 0) item.RolledItemLevel = iLvl;
            _inventory.Bag.NotifyChanged(item); // redraw + autosave

            return new RollResult
            {
                Success = true,
                Message = string.Empty,
                Rarity = newRarity,
                Affixes = newAffixes,
                ConsumedType = type,
                Remaining = CountCurrency(type),
            };
        }

        /// <summary>Icon for a currency: from an owned stack, else from the item catalog so a zero-count orb still shows.</summary>
        public Sprite GetCurrencyIcon(CurrencyType type)
        {
            var owned = _inventory.FindFirstItem(i => IsCurrency(i.Data, type));
            if (owned?.Data?.Icon != null) return owned.Data.Icon;

            var catalog = _assetManager?.MasterItemCatalog;
            if (catalog?.Items != null)
                foreach (var def in catalog.Items)
                    if (IsCurrency(def, type)) return def.Icon;
            return null;
        }

        private RollResult Fail(string message, CurrencyType type) => new RollResult
        {
            Success = false,
            Message = message,
            Affixes = new List<StatModifier>(),
            ConsumedType = type,
            Remaining = CountCurrency(type),
        };
    }
}
