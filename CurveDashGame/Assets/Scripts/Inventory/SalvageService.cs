using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace STG.CurveDash.Inventory
{
    /// <summary>
    /// Turns unwanted gear into crafting currency. Every loot pick salvages the options not taken (and the item
    /// they replace); rarer items give rarer currency.
    /// </summary>
    public class SalvageService
    {
        readonly CurrencyWallet _wallet;

        public SalvageService(CurrencyWallet wallet) => _wallet = wallet;

        /// <summary>Currency an item salvages into. Deterministic so the UI can show it before the player picks.</summary>
        public static List<(CraftCurrency Currency, int Count)> YieldOf(CurveDashItem item)
        {
            var list = new List<(CraftCurrency, int)>();
            if (item?.Data == null) return list;
            if (item.Data is CurrencyItemData cur)
            {
                list.Add((CurrencyWallet.FromLegacy(cur.CurrencyType), Mathf.Max(1, item.StackSize)));
                return list;
            }
            switch (item.EffectiveRarity)
            {
                case ItemRarity.Normal:
                    list.Add((CraftCurrency.Reroll, 1));
                    break;
                case ItemRarity.Magic:
                    list.Add((CraftCurrency.Reroll, 1));
                    list.Add((CraftCurrency.Refine, 1));
                    break;
                case ItemRarity.Rare:
                    list.Add((CraftCurrency.Reroll, 1));
                    list.Add((CraftCurrency.Reforge, 1));
                    break;
                default: // Unique and above
                    list.Add((CraftCurrency.Reforge, 2));
                    list.Add((CraftCurrency.Empower, 1));
                    break;
            }
            return list;
        }

        /// <summary>Adds the item's yield to the wallet. The caller removes the item from wherever it was.</summary>
        public void Salvage(CurveDashItem item)
        {
            foreach (var (c, n) in YieldOf(item)) _wallet.Add(c, n);
        }

        public void SalvageAll(IEnumerable<CurveDashItem> items)
        {
            if (items == null) return;
            foreach (var i in items) Salvage(i);
        }

        /// <summary>Short text such as "+1 Reroll Shard, +1 Reforge Orb".</summary>
        public static string YieldText(IEnumerable<CurveDashItem> items)
        {
            var totals = new int[CurrencyWallet.All.Length];
            foreach (var item in items)
                foreach (var (c, n) in YieldOf(item)) totals[(int)c] += n;
            var sb = new StringBuilder();
            for (int i = 0; i < totals.Length; i++)
            {
                if (totals[i] <= 0) continue;
                if (sb.Length > 0) sb.Append(", ");
                sb.Append('+').Append(totals[i]).Append(' ').Append(CurrencyWallet.DisplayName((CraftCurrency)i));
            }
            return sb.ToString();
        }
    }
}
