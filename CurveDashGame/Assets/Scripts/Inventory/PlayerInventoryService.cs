using System;
using System.Collections.Generic;
using System.Linq;
using GDS.Core;
using GDS.Core.Events;
using UnityEngine;

namespace STG.CurveDash.Inventory
{
    /// <summary>
    /// The player's items: a PoE-style shaped grid bag plus worn equipment, built on GDS (Inventory Framework PRO).
    /// Single source of truth for gameplay code — replaces the Devion "Inventory"/"Equipment" ItemContainers.
    /// </summary>
    public class PlayerInventoryService : Zenject.IInitializable
    {
        public const int BagWidth = 12;
        public const int BagHeight = 5;
        private const string BagLocation = "Bag";

        public GridBag Bag { get; }
        public CurveDashEquipment Equipment { get; }

        /// <summary>Raised after any bag content change (add/remove/move/stack).</summary>
        public event Action BagChanged;
        /// <summary>Raised when an equipment slot's item changes: (slot, previous, current).</summary>
        public event Action<EquipmentSlot, CurveDashItem, CurveDashItem> EquipmentChanged;
        /// <summary>Raised after the whole inventory was restored from save (listeners should fully rebuild).</summary>
        public event Action Reloaded;
        /// <summary>Raised after any change to bag or equipment (convenience for UIs / autosave).</summary>
        public event Action Changed;
        /// <summary>Raised when an item's rolled state changed in place (crafting), before an equipped item is reapplied.</summary>
        public event Action<CurveDashItem> ItemModified;

        private readonly AssetManager _assetManager;
        private readonly DataManager _dataManager;
        private readonly CurrencyWallet _wallet;
        private readonly Dictionary<EquipmentSlot, CurveDashItem> _lastEquipped = new Dictionary<EquipmentSlot, CurveDashItem>();
        private bool _enforcingRules;
        private List<CurveDashItem> _bumpSink; // collects items hand rules take off during EquipReplacing
        private bool _loading;

        public PlayerInventoryService(AssetManager assetManager, DataManager dataManager, [Zenject.InjectOptional] CurrencyWallet wallet = null)
        {
            _assetManager = assetManager;
            _dataManager = dataManager;
            _wallet = wallet;

            Bag = new GridBag { Name = "Inventory", Size = new Size(BagWidth, BagHeight) };
            Bag.Init();
            Bag.OnCollectionChanged += OnBagCollectionChanged;
            Bag.OnCollectionReset += OnBagCollectionChanged;

            Equipment = new CurveDashEquipment();
            Equipment.OnItemChanged += OnEquipmentSlotChanged;
            Equipment.OnCollectionReset += OnEquipmentReset;
        }

        /// <summary>Zenject: restore the saved inventory once DataManager has loaded UserData.</summary>
        public void Initialize() => Load();

        // ------------------------------------------------------------------ queries

        public IEnumerable<CurveDashItem> BagItems => Bag.Items.OfType<CurveDashItem>();

        public IEnumerable<(EquipmentSlot Slot, CurveDashItem Item)> EquippedItems
        {
            get
            {
                foreach (var s in CurveDashEquipment.AllSlots)
                {
                    var item = Equipment.Get(s);
                    if (item != null) yield return (s, item);
                }
            }
        }

        public IEnumerable<CurveDashItem> AllItems => BagItems.Concat(EquippedItems.Select(e => e.Item));

        public CurveDashItem GetEquipped(EquipmentSlot slot) => Equipment.Get(slot);

        public bool InBag(CurveDashItem item) => item != null && Bag.FindGridItem(item) != null;

        public EquipmentSlot? FindEquippedSlot(CurveDashItem item)
        {
            foreach (var (slot, equipped) in EquippedItems)
                if (equipped == item) return slot;
            return null;
        }

        public bool IsEquipped(CurveDashItem item) => FindEquippedSlot(item).HasValue;

        public T FindFirst<T>(Func<T, bool> predicate = null, bool includeEquipment = true) where T : ItemData
        {
            var items = includeEquipment ? AllItems : BagItems;
            foreach (var item in items)
                if (item.Data is T t && (predicate == null || predicate(t))) return t;
            return null;
        }

        public CurveDashItem FindFirstItem(Func<CurveDashItem, bool> predicate, bool includeEquipment = false)
        {
            var items = includeEquipment ? AllItems : BagItems;
            return items.FirstOrDefault(predicate);
        }

        /// <summary>Total stack count of an item asset in the bag (e.g. currency orbs).</summary>
        public int CountInBag(ItemData data) => data == null ? 0 : BagItems.Where(i => i.Data == data).Sum(i => i.StackSize);

        public int CountInBag(Func<ItemData, bool> predicate) => BagItems.Where(i => i.Data != null && predicate(i.Data)).Sum(i => i.StackSize);

        // ------------------------------------------------------------------ bag mutations

        /// <summary>Creates an item for <paramref name="data"/> and adds it to the bag. Returns the added item, or null if it didn't fit.</summary>
        public CurveDashItem AddNew(ItemData data, int stack = 1)
        {
            var item = ItemBaseRegistry.CreateItem(data, stack);
            return item != null && AddToBag(item) ? item : null;
        }

        public bool CanFit(CurveDashItem item) => item != null && Bag.CanAdd(item) is Success;

        public bool CanFit(ItemData data) => data != null && CanFit(ItemBaseRegistry.CreateItem(data));

        /// <summary>Adds an existing item instance to the bag (stacking where possible). False if it didn't fully fit.</summary>
        public bool AddToBag(CurveDashItem item)
        {
            if (item == null) return false;
            var result = Bag.Add(item);
            if (result is Fail)
            {
                Debug.LogWarning($"[PlayerInventory] Bag full — could not add {item}: {result}");
                return false;
            }
            return true;
        }

        public bool RemoveFromBag(CurveDashItem item)
        {
            if (item == null || !InBag(item)) return false;
            return Bag.Remove(item) is Success;
        }

        /// <summary>Consumes <paramref name="amount"/> units of an asset from bag stacks. False (and no change) if not enough.</summary>
        public bool Consume(ItemData data, int amount = 1)
        {
            if (data == null || amount <= 0) return amount <= 0;
            if (CountInBag(data) < amount) return false;

            foreach (var item in BagItems.Where(i => i.Data == data).OrderBy(i => i.StackSize).ToList())
            {
                if (amount <= 0) break;
                int take = Mathf.Min(item.StackSize, amount);
                amount -= take;
                if (take >= item.StackSize) Bag.Remove(item);
                else
                {
                    item.StackSize -= take;
                    Bag.NotifyChanged(item);
                }
            }
            return true;
        }

        /// <summary>Removes an item from wherever it is (bag or equipment).</summary>
        public bool Destroy(CurveDashItem item)
        {
            if (item == null) return false;
            var slot = FindEquippedSlot(item);
            if (slot.HasValue) return SetEquipped(slot.Value, null);
            return RemoveFromBag(item);
        }

        /// <summary>
        /// Call after changing an item's rolled state in place (crafting). An equipped item is taken off and put back
        /// so every listener reapplies its stats.
        /// </summary>
        public void NotifyItemModified(CurveDashItem item)
        {
            if (item == null) return;
            ItemModified?.Invoke(item);
            var slot = FindEquippedSlot(item);
            if (slot.HasValue)
            {
                var s = Equipment.GetSlot(slot.Value);
                _enforcingRules = true; // the same item comes straight back: skip hand rules for the gap
                try { s.Item = null; Equipment.NotifyChanged(s); }
                finally { _enforcingRules = false; }
                s.Item = item;
                Equipment.NotifyChanged(s);
            }
            else if (InBag(item)) Bag.NotifyChanged(item);
            else RaiseChanged();
        }

        // ------------------------------------------------------------------ equipment

        /// <summary>
        /// Equips a bag item into <paramref name="slot"/> (or its preferred slot), swapping any previous item back into the bag
        /// and applying hand rules (2H/bow clear the off-hand, arrows need a bow, shields drop bows/2H).
        /// </summary>
        public bool Equip(CurveDashItem item, EquipmentSlot? slot = null)
        {
            if (item?.Data == null) return false;
            var target = slot ?? PickSlotFor(item.Data);
            if (!target.HasValue || !EquipRules.CanGoInSlot(item.Data, target.Value)) return false;

            var previous = Equipment.Get(target.Value);
            bool fromBag = InBag(item);
            if (fromBag) Bag.Remove(item);

            if (previous != null && !AddToBag(previous))
            {
                // No room for the swapped-out item: undo.
                if (fromBag) AddToBag(item);
                return false;
            }

            SetEquipped(target.Value, item);
            return true;
        }

        /// <summary>
        /// Equips a new item that is not in the bag (a loot pick). Returns every item it takes off: the previous item
        /// of the slot plus any the hand rules remove (a two-hander clears the off-hand). The caller salvages them.
        /// </summary>
        public List<CurveDashItem> EquipReplacing(CurveDashItem item, EquipmentSlot? slot = null)
        {
            var removed = new List<CurveDashItem>();
            if (item?.Data == null) return removed;
            var target = slot ?? PickSlotFor(item.Data);
            if (!target.HasValue || !EquipRules.CanGoInSlot(item.Data, target.Value)) return removed;
            var previous = Equipment.Get(target.Value);
            if (previous != null) removed.Add(previous);
            _bumpSink = removed;
            try { SetEquipped(target.Value, item); }
            finally { _bumpSink = null; }
            return removed;
        }

        /// <summary>Moves the item in <paramref name="slot"/> back to the bag. False if the bag is full.</summary>
        public bool Unequip(EquipmentSlot slot)
        {
            var item = Equipment.Get(slot);
            if (item == null) return false;
            if (!CanFit(item)) return false;
            SetEquipped(slot, null);
            return AddToBag(item);
        }

        /// <summary>Directly sets a slot's item without touching the bag (internal plumbing / loading).</summary>
        public bool SetEquipped(EquipmentSlot slot, CurveDashItem item)
        {
            var s = Equipment.GetSlot(slot);
            if (s == null) return false;
            if (item != null && !s.Accepts(item)) return false;
            s.Item = item;
            Equipment.NotifyChanged(s);
            return true;
        }

        /// <summary>Slot an item would go to if equipped now (empty ring/flask slot first, dual wield, etc.).</summary>
        public EquipmentSlot? TargetSlotFor(ItemData data) => PickSlotFor(data);

        private EquipmentSlot? PickSlotFor(ItemData data)
        {
            if (data is FlaskItemData)
            {
                foreach (var f in new[] { EquipmentSlot.Flask1, EquipmentSlot.Flask2, EquipmentSlot.Flask3 })
                    if (Equipment.Get(f) == null) return f;
                return EquipmentSlot.Flask1;
            }
            if (data is RingItemData || (data is ArmorItemData a && EquipRules.IsRingSlot(a.Slot)))
                return Equipment.Get(EquipmentSlot.Ring1) == null ? EquipmentSlot.Ring1
                     : Equipment.Get(EquipmentSlot.Ring2) == null ? EquipmentSlot.Ring2
                     : EquipRules.PreferredSlot(data);
            if (data is OneHandedWeaponData && Equipment.Get(EquipmentSlot.MainHand)?.Data is OneHandedWeaponData
                && Equipment.Get(EquipmentSlot.OffHand) == null)
                return EquipmentSlot.OffHand; // dual wield
            return EquipRules.PreferredSlot(data);
        }

        /// <summary>Enforces cross-slot hand rules after any equipment change (including GDS drag &amp; drop).</summary>
        private void EnforceHandRules(EquipmentSlot changed)
        {
            if (_enforcingRules || _loading) return;
            _enforcingRules = true;
            try
            {
                var main = Equipment.Get(EquipmentSlot.MainHand);
                var off = Equipment.Get(EquipmentSlot.OffHand);
                if (off == null) return;

                bool mainIs2H = main?.Data is TwoHandedWeaponData;
                bool mainIsBow = main?.Data is BowData;
                bool offIsArrow = off.Data is OffHandData o && o.SubType == OffHandType.Arrow;

                bool conflict =
                    mainIs2H ||
                    (mainIsBow && !offIsArrow) ||
                    (offIsArrow && !mainIsBow);
                if (!conflict) return;

                // Keep the item that was just placed; bump the other one back into the bag.
                var bumpSlot = changed == EquipmentSlot.OffHand && !mainIs2H ? EquipmentSlot.MainHand : EquipmentSlot.OffHand;
                if (offIsArrow && main == null) bumpSlot = EquipmentSlot.OffHand;
                var bumped = Equipment.Get(bumpSlot);
                if (bumped == null) return;
                SetEquipped(bumpSlot, null);
                if (_bumpSink != null) _bumpSink.Add(bumped);
                else if (!AddToBag(bumped))
                    Debug.LogWarning($"[PlayerInventory] Bag full — {bumped} was unequipped by hand rules and could not be stored.");
            }
            finally
            {
                _enforcingRules = false;
            }
        }

        // ------------------------------------------------------------------ change plumbing

        private void OnBagCollectionChanged()
        {
            if (_loading) return;
            BagChanged?.Invoke();
            RaiseChanged();
        }

        private void OnEquipmentSlotChanged(SetSlot slot)
        {
            if (!(slot is EquipSlot es)) return;
            _lastEquipped.TryGetValue(es.SlotType, out var previous);
            var current = es.CurveDashItem;
            if (previous == current) return;
            _lastEquipped[es.SlotType] = current;
            if (_loading) return;

            EquipmentChanged?.Invoke(es.SlotType, previous, current);
            EnforceHandRules(es.SlotType);
            RaiseChanged();
        }

        private void OnEquipmentReset()
        {
            foreach (var s in CurveDashEquipment.AllSlots)
                OnEquipmentSlotChanged(Equipment.GetSlot(s));
        }

        private void RaiseChanged()
        {
            Changed?.Invoke();
            Save();
        }

        // ------------------------------------------------------------------ persistence

        public InventorySaveData CreateSaveData()
        {
            var data = new InventorySaveData();
            foreach (var gi in Bag.GridItems)
                if (gi.Item is CurveDashItem ci && ci.Data != null)
                    data.Items.Add(ToSaved(ci, BagLocation, gi.Pos.X, gi.Pos.Y));
            foreach (var (slot, item) in EquippedItems)
                if (item.Data != null)
                    data.Items.Add(ToSaved(item, slot.ToString(), -1, -1));
            return data;
        }

        public void Save()
        {
            if (_loading || _dataManager?.UserData == null) return;
            _dataManager.UserData.Inventory = CreateSaveData();
            _dataManager.SaveData();
        }

        /// <summary>Restores bag + equipment from UserData (no change events are raised; listeners should refresh afterwards).</summary>
        public void Load()
        {
            var save = _dataManager?.UserData?.Inventory;
            bool migrated = false;
            _loading = true;
            try
            {
                Bag.Clear(false);
                foreach (var s in CurveDashEquipment.AllSlots) Equipment.GetSlot(s).Item = null;
                _lastEquipped.Clear();

                if (save == null || save.Version != InventorySaveData.CurrentVersion || save.Items == null) return;

                foreach (var saved in save.Items)
                {
                    var data = _assetManager?.GetItem(saved.Asset);
                    if (data == null) { Debug.LogWarning($"[PlayerInventory] Unknown item asset '{saved.Asset}' in save — skipped."); continue; }
                    var item = FromSaved(saved, data);

                    // Currency is a wallet counter now: old bag stacks move into the wallet.
                    if (data is CurrencyItemData cur && _wallet != null)
                    {
                        _wallet.Add(CurrencyWallet.FromLegacy(cur.CurrencyType), Mathf.Max(1, saved.Stack));
                        migrated = true;
                        continue;
                    }

                    // There is no bag for gear any more: old bag gear is salvaged into currency.
                    if (saved.Location == BagLocation && !(data is GemItemData) && _wallet != null)
                    {
                        foreach (var (c, n) in SalvageService.YieldOf(item)) _wallet.Add(c, n);
                        migrated = true;
                        continue;
                    }

                    if (saved.Location != BagLocation && Enum.TryParse(saved.Location, out EquipmentSlot slot))
                    {
                        var s = Equipment.GetSlot(slot);
                        if (s != null && s.Accepts(item)) { s.Item = item; _lastEquipped[slot] = item; continue; }
                    }

                    bool placed = saved.X >= 0 && saved.Y >= 0 && Bag.AddAt(Bag.GetSlotAt(new Pos(saved.X, saved.Y)), item) is Success;
                    if (!placed && Bag.Add(item) is Fail)
                        Debug.LogWarning($"[PlayerInventory] No room to restore {item}.");
                }
            }
            finally
            {
                _loading = false;
            }
            Bag.NotifyReset();
            Equipment.NotifyReset();
            Reloaded?.Invoke();
            Changed?.Invoke();
            if (migrated) Save();
        }

        private static SavedItem ToSaved(CurveDashItem item, string location, int x, int y)
        {
            var s = new SavedItem
            {
                Asset = item.Data.name,
                Stack = item.StackSize,
                Rarity = (int)item.RolledRarity,
                ItemLevel = item.RolledItemLevel,
                Location = location,
                X = x,
                Y = y,
                Direction = (int)item.Direction,
            };
            if (item.RolledAffixes != null)
                foreach (var a in item.RolledAffixes)
                    if (a != null) s.Affixes.Add(new SavedAffix { Type = (int)a.Type, Value = a.Value, Name = a.AffixName, AffixType = (int)a.AffixType });
            if (item.SocketedGemAbilityNames != null)
                s.Gems.AddRange(item.SocketedGemAbilityNames.Where(n => !string.IsNullOrEmpty(n)));
            return s;
        }

        private static CurveDashItem FromSaved(SavedItem s, ItemData data)
        {
            var item = ItemBaseRegistry.CreateItem(data, s.Stack);
            item.RolledRarity = (ItemRarity)s.Rarity;
            item.RolledItemLevel = s.ItemLevel;
            item.Direction = Enum.IsDefined(typeof(Direction), s.Direction) ? (Direction)s.Direction : Direction.N;
            item.RolledAffixes = new List<StatModifier>();
            if (s.Affixes != null)
                foreach (var a in s.Affixes)
                    item.RolledAffixes.Add(new StatModifier((StatType)a.Type, a.Value, a.Name ?? "", (AffixType)a.AffixType));
            item.SocketedGemAbilityNames = s.Gems != null ? new List<string>(s.Gems) : new List<string>();
            return item;
        }
    }
}
