using System;
using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash.Inventory
{
    /// <summary>
    /// "Pick 1 of 3" loot. Picking up gear opens an offer: the dropped item plus two more rolled at the same item
    /// level. The game pauses while an offer is open. Picking equips the item; the other options (and whatever it
    /// replaces) are salvaged into currency. Options can be crafted, the whole offer rerolled, or all salvaged.
    /// </summary>
    public class LootOfferService
    {
        public const int OptionCount = 3;

        public sealed class Offer
        {
            public readonly List<CurveDashItem> Options = new List<CurveDashItem>();
            public int ItemLevel;
        }

        /// <summary>Raised when an offer opens or its options change (craft, reroll).</summary>
        public event Action<Offer> OfferChanged;
        /// <summary>Raised when the open offer is resolved; the next queued one (if any) follows right after.</summary>
        public event Action OfferClosed;
        /// <summary>Raised after a pick or salvage with a short result line for the UI.</summary>
        public event Action<string> Resolved;

        public Offer Current { get; private set; }
        public int Queued => _queue.Count;

        readonly PlayerInventoryService _inventory;
        readonly SalvageService _salvage;
        readonly CurrencyWallet _wallet;
        readonly ItemRollService _craft;
        readonly AssetManager _assets;
        readonly Queue<Offer> _queue = new Queue<Offer>();

        public LootOfferService(PlayerInventoryService inventory, SalvageService salvage, CurrencyWallet wallet,
            ItemRollService craft, AssetManager assets)
        {
            _inventory = inventory;
            _salvage = salvage;
            _wallet = wallet;
            _craft = craft;
            _assets = assets;
        }

        /// <summary>Gear that goes through an offer instead of the bag.</summary>
        public static bool IsOfferItem(ItemData data) =>
            data is WeaponData || data is ArmorItemData || data is RingItemData || data is AmuletItemData
            || data is BeltItemData || data is FlaskItemData;

        /// <summary>Starts (or queues) an offer around a picked-up item.</summary>
        public void OfferFor(CurveDashItem dropped)
        {
            if (dropped?.Data == null) return;
            int mapLevels = MapModifierService.Current?.ItemLevelBonus ?? 0;
            var offer = new Offer { ItemLevel = Mathf.Max(1, dropped.EffectiveItemLevel + mapLevels) };
            offer.Options.Add(dropped);
            while (offer.Options.Count < OptionCount)
            {
                var extra = RollRandomGear(offer.ItemLevel);
                if (extra == null) break;
                offer.Options.Add(extra);
            }
            Shuffle(offer.Options);

            if (Current != null) { _queue.Enqueue(offer); return; }
            Open(offer);
        }

        /// <summary>Equips option <paramref name="index"/> and salvages the rest plus anything it replaces.</summary>
        public void Pick(int index)
        {
            var offer = Current;
            if (offer == null || index < 0 || index >= offer.Options.Count) return;
            var chosen = offer.Options[index];
            var toSalvage = new List<CurveDashItem>();
            for (int i = 0; i < offer.Options.Count; i++) if (i != index) toSalvage.Add(offer.Options[i]);
            toSalvage.AddRange(_inventory.EquipReplacing(chosen));
            string yield = SalvageService.YieldText(toSalvage);
            _salvage.SalvageAll(toSalvage);
            Close($"Equipped {Name(chosen)}" + (yield.Length > 0 ? $"  ·  {yield}" : ""));
        }

        public void SalvageAll()
        {
            var offer = Current;
            if (offer == null) return;
            string yield = SalvageService.YieldText(offer.Options);
            _salvage.SalvageAll(offer.Options);
            Close(yield.Length > 0 ? $"Salvaged  ·  {yield}" : "Salvaged");
        }

        /// <summary>Spends a Reroll Shard for a fresh set of options at the same item level.</summary>
        public bool Reroll()
        {
            var offer = Current;
            if (offer == null || !_wallet.Spend(CraftCurrency.Reroll)) return false;
            offer.Options.Clear();
            while (offer.Options.Count < OptionCount)
            {
                var item = RollRandomGear(offer.ItemLevel);
                if (item == null) break;
                offer.Options.Add(item);
            }
            OfferChanged?.Invoke(offer);
            return true;
        }

        /// <summary>Crafts one option in place before it is picked.</summary>
        public ItemRollService.RollResult Craft(int index, CraftCurrency currency)
        {
            var offer = Current;
            if (offer == null || index < 0 || index >= offer.Options.Count) return new ItemRollService.RollResult { Message = "No item" };
            var result = _craft.Roll(offer.Options[index], currency);
            if (result.Success) OfferChanged?.Invoke(offer);
            return result;
        }

        /// <summary>Drops every open and queued offer without salvaging (run reset).</summary>
        public void ClearAll()
        {
            _queue.Clear();
            if (Current == null) return;
            Current = null;
            GamePause.Release(this);
            OfferClosed?.Invoke();
        }

        // ------------------------------------------------------------------ internals

        void Open(Offer offer)
        {
            GamePause.Request(this);
            Current = offer;
            OfferChanged?.Invoke(offer);
        }

        void Close(string message)
        {
            Current = null;
            Resolved?.Invoke(message);
            if (_queue.Count > 0) { Open(_queue.Dequeue()); return; }
            GamePause.Release(this);
            OfferClosed?.Invoke();
        }

        static string Name(CurveDashItem item) =>
            item?.Data == null ? "item" : string.IsNullOrEmpty(item.Data.ItemName) ? item.Data.name : item.Data.ItemName;

        static void Shuffle(List<CurveDashItem> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (list[i], list[j]) = (list[j], list[i]);
            }
        }

        readonly List<ItemData> _pool = new List<ItemData>();

        /// <summary>A weapon, armour piece or accessory rolled at <paramref name="itemLevel"/> with drop rarity weights.</summary>
        public CurveDashItem RollRandomGear(int itemLevel)
        {
            var items = _assets?.MasterItemCatalog?.Items;
            if (items == null) return null;

            float r = UnityEngine.Random.value;
            bool bowEquipped = _inventory.GetEquipped(EquipmentSlot.MainHand)?.Data is BowData;
            _pool.Clear();
            foreach (var d in items)
            {
                if (d == null) continue;
                bool match = r < 0.35f ? d is WeaponData
                           : r < 0.75f ? d is ArmorItemData
                           : d is RingItemData || d is AmuletItemData || d is BeltItemData;
                if (!match) continue;
                // Arrows only help a bow; offering one otherwise would knock the main weapon off.
                if (d is OffHandData o && o.SubType == OffHandType.Arrow && !bowEquipped) continue;
                _pool.Add(d);
            }
            if (_pool.Count == 0) return null;

            var data = _pool[UnityEngine.Random.Range(0, _pool.Count)];
            var rarity = RollRarity();
            var item = ItemBaseRegistry.CreateItem(data);
            if (item == null) return null;
            item.RolledRarity = rarity;
            item.RolledItemLevel = Mathf.Max(1, itemLevel);
            item.RolledAffixes = data is WeaponData w && !(data is OffHandData)
                ? new WeaponInstance(w, rarity, true, item.RolledItemLevel).Affixes
                : AffixRoller.RollFor(data, item.RolledItemLevel, rarity);
            if (item.RolledAffixes == null) item.RolledAffixes = new List<StatModifier>();
            return item;
        }

        static ItemRarity RollRarity()
        {
            float r = UnityEngine.Random.value;
            var rarity = r < 0.45f ? ItemRarity.Normal : r < 0.80f ? ItemRarity.Magic : r < 0.97f ? ItemRarity.Rare : ItemRarity.Unique;
            // Map modifiers: a chance to move Normal / Magic up one tier.
            float upgrade = MapModifierService.Current?.RarityUpgradeChance ?? 0f;
            if (upgrade > 0f && rarity < ItemRarity.Rare && UnityEngine.Random.value < upgrade) rarity++;
            return rarity;
        }
    }
}
