using System.Collections.Generic;
using UnityEngine;
using STG.CurveDash.Inventory;

namespace STG.CurveDash
{
    /// <summary>
    /// Crafting with wallet currency (<see cref="CurrencyWallet"/>). Works on any gear: a loot option before it is
    /// picked, or an equipped item (its stats are reapplied after the craft).
    /// <list type="bullet">
    /// <item>Reforge: rerolls every mod (a Normal item becomes Magic).</item>
    /// <item>Empower: adds one mod (Normal → Magic, Magic → Rare once it has more than two mods).</item>
    /// <item>Refine: rerolls the values of the mods the item already has.</item>
    /// </list>
    /// </summary>
    public class ItemRollService
    {
        public struct RollResult
        {
            public bool Success;
            public string Message;
        }

        public static readonly CraftCurrency[] CraftActions = { CraftCurrency.Reforge, CraftCurrency.Empower, CraftCurrency.Refine };

        readonly PlayerInventoryService _inventory;
        readonly CurrencyWallet _wallet;

        public ItemRollService(PlayerInventoryService inventory, CurrencyWallet wallet)
        {
            _inventory = inventory;
            _wallet = wallet;
        }

        /// <summary>True only for gear that carries affixes: weapons, off-hands, armour and accessories.</summary>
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

        public bool IsEligible(CurveDashItem item, CraftCurrency c, out string reason)
        {
            reason = string.Empty;
            if (item == null) { reason = "No item"; return false; }
            if (!CanRoll(item)) { reason = "Can't be crafted"; return false; }
            if (c == CraftCurrency.Reroll) { reason = "Not a craft"; return false; }
            if (item.EffectiveRarity == ItemRarity.Unique && c != CraftCurrency.Refine) { reason = "Unique"; return false; }
            if (c == CraftCurrency.Refine && !item.HasRolledAffixes) { reason = "No mods"; return false; }
            if (c == CraftCurrency.Empower && AffixSlots(item) >= 6) { reason = "Mods full"; return false; }
            if (!_wallet.Has(c)) { reason = "None owned"; return false; }
            return true;
        }

        /// <summary>Spends one currency and crafts the item in place.</summary>
        public RollResult Roll(CurveDashItem item, CraftCurrency c)
        {
            if (!IsEligible(item, c, out string reason)) return new RollResult { Message = reason };

            var data = item.Data;
            int iLvl = Mathf.Max(item.EffectiveItemLevel, 1);
            var rarity = item.EffectiveRarity;
            List<StatModifier> affixes;

            switch (c)
            {
                case CraftCurrency.Reforge:
                    if (rarity == ItemRarity.Normal) rarity = ItemRarity.Magic;
                    affixes = AffixRoller.RollFor(data, iLvl, rarity);
                    break;
                case CraftCurrency.Empower:
                    affixes = item.RolledAffixes != null ? new List<StatModifier>(item.RolledAffixes) : new List<StatModifier>();
                    var added = AffixRoller.RollAdditionalAffix(data, iLvl, affixes);
                    if (added.Count == 0) return new RollResult { Message = "No mod fits" };
                    affixes.AddRange(added);
                    if (rarity == ItemRarity.Normal) rarity = ItemRarity.Magic;
                    if (rarity == ItemRarity.Magic && CountSlots(affixes) > 2) rarity = ItemRarity.Rare;
                    break;
                default:
                    affixes = RefineValues(item, iLvl);
                    break;
            }

            if (!_wallet.Spend(c)) return new RollResult { Message = "None owned" };

            item.RolledRarity = rarity;
            item.RolledAffixes = affixes;
            if (item.RolledItemLevel <= 0) item.RolledItemLevel = iLvl;
            _inventory.NotifyItemModified(item);
            return new RollResult { Success = true };
        }

        // Each mod keeps its affix; its value is rolled again from an eligible tier of that affix.
        static List<StatModifier> RefineValues(CurveDashItem item, int itemLevel)
        {
            var templates = AffixRoller.LoadAllTemplates();
            var result = new List<StatModifier>();
            var done = new HashSet<string>();
            foreach (var mod in item.RolledAffixes)
            {
                if (mod == null) continue;
                if (!string.IsNullOrEmpty(mod.AffixName) && done.Contains(mod.AffixName)) continue;
                var template = templates.Find(t => t != null && t.AffixName == mod.AffixName);
                var tiers = template != null ? new List<AffixTier>(template.GetEligibleTiers(itemLevel)) : null;
                if (tiers == null || tiers.Count == 0)
                {
                    result.Add(new StatModifier(mod.Type, mod.Value, mod.AffixName, mod.AffixType));
                    continue;
                }
                done.Add(mod.AffixName);
                result.AddRange(template.RollTierMods(tiers[Random.Range(0, tiers.Count)]));
            }
            return result;
        }

        static int AffixSlots(CurveDashItem item) => item.RolledAffixes == null ? 0 : CountSlots(item.RolledAffixes);

        // A hybrid affix yields several mods with one name; it fills one slot.
        static int CountSlots(List<StatModifier> mods)
        {
            var names = new HashSet<string>();
            int unnamed = 0;
            foreach (var m in mods)
            {
                if (m == null) continue;
                if (string.IsNullOrEmpty(m.AffixName)) unnamed++;
                else names.Add(m.AffixName);
            }
            return names.Count + unnamed;
        }
    }
}
