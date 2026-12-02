using System;
using GDS.Core;
using GDS.Core.Events;
using STG.CurveDash.Inventory;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// GDS store for the player's inventory UI: owns the drag ghost and turns GDS pick/place commands into bag/equipment
    /// mutations. The data lives in <see cref="PlayerInventoryService"/>; this only routes UI intents.
    /// Taps (no drag) open the <see cref="ItemActionSheet"/> instead of picking the item up — friendlier on touch.
    /// </summary>
    public class CurveDashInventoryStore : Store
    {
        public static CurveDashInventoryStore Instance { get; private set; }

        /// <summary>Whether the inventory window is open.</summary>
        public readonly Observable<bool> UiOpen = new Observable<bool>(false);

        public event Action<CurveDashItem, IItemContext> ItemTapped;

        private PlayerInventoryService _inventory;
        public PlayerInventoryService Inventory => _inventory ??= ResolveInventory();

        private static PlayerInventoryService ResolveInventory()
            => GameInstaller.GlobalContainer != null ? GameInstaller.GlobalContainer.TryResolve<PlayerInventoryService>() : null;

        private void Awake()
        {
            Instance = this;
            StoreLocator.Register(this);
        }

        private void OnEnable()
        {
            Bus.On<PickItem>(OnPickItem);
            Bus.On<PlaceGhostItem>(OnPlaceItem);
            Bus.On<DropGhostItem>(OnDropItem);
            UiOpen.OnChange += OnUiOpenChange;
        }

        private void OnDisable()
        {
            Bus.Off<PickItem>(OnPickItem);
            Bus.Off<PlaceGhostItem>(OnPlaceItem);
            Bus.Off<DropGhostItem>(OnDropItem);
            UiOpen.OnChange -= OnUiOpenChange;
            ReturnGhostToBag();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void Toggle() => UiOpen.SetValue(!UiOpen.Value);
        public void Open() => UiOpen.SetValue(true);
        public void Close() => UiOpen.SetValue(false);

        /// <summary>Called by the input system for a tap (no drag) on an item.</summary>
        public void Tap(IItemContext context)
        {
            if (context?.Item is CurveDashItem item) ItemTapped?.Invoke(item, context);
        }

        private void OnPickItem(PickItem e)
        {
            if (e.Bag == null || e.Item == null) return;
            Result result = e.Bag.Remove(e.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        private void OnPlaceItem(PlaceGhostItem e)
        {
            if (Ghost.Empty || e.Bag == null) return;
            Result result = e.Bag.AddAt(e.Slot, Ghost.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        // Dropping outside any slot never destroys gear: it simply goes back into the bag.
        private void OnDropItem(DropGhostItem e)
        {
            if (Ghost.Empty || e.IsOverUi) return;
            ReturnGhostToBag();
        }

        private void OnUiOpenChange(bool open)
        {
            if (!open) ReturnGhostToBag();
        }

        /// <summary>Puts a dragged item back (bag first, else its original equipment slot) so nothing is lost on close.</summary>
        public void ReturnGhostToBag()
        {
            if (Ghost.Empty) return;
            var item = Ghost.Item as CurveDashItem;
            var source = Ghost.Bag;
            var slot = Ghost.Slot;
            Ghost.Reset();
            if (item == null) return;

            var inv = Inventory;
            if (inv != null && inv.AddToBag(item)) return;
            if (source != null && slot != null && source.AddAt(slot, item) is Success) return;
            Debug.LogWarning($"[InventoryStore] No room to return dragged item {item} — it was lost.");
        }
    }
}
