using GDS.Core;
using GDS.Core.Events;
using UnityEngine;

namespace GDS.Demos.Arpg {

    public class Arpg_Store : Store {
        public EventModifiers MoveModifier = EventModifiers.Control;
        public CharacterSheet CharacterSheet = new();
        public PlayerInventory PlayerInventory = new();
        public Stash Stash;

        public Observable<object> SideWindow = new(null);
        public Observable<bool> UiOpen = new(false);

        Bag Main => PlayerInventory.Inventory;
        Bag Secondary => SideWindow.Value as Bag;

        bool ShouldMove(EventModifiers mods) => mods.HasFlag(MoveModifier);
        Bag GetTargetBag(Bag sourceBag) {
            if (sourceBag is Equipment) return null;
            if (sourceBag is Inventory) return Secondary;
            return Main;
        }

        void Awake() {
            StoreLocator.Register(this);
            CharacterSheet.Init(PlayerInventory.Equipment);
        }

        void OnEnable() {
            Bus.On<PickItem>(OnPickItem);
            Bus.On<PlaceGhostItem>(OnPlaceItem);
            Bus.On<OpenStashWindow>(OnOpenStashWindow);
            Bus.On<OpenWindow>(OnOpenWindow);
            Bus.On<CloseWindow>(OnCloseWindow);
            Bus.On<PickWorldItem>(OnPickWorldItem);
            Bus.On<DropGhostItem>(OnDropItem);

            SideWindow.OnChange += OnSideWindowChange;
            UiOpen.OnChange += OnUiOpenChange;
        }


        void OnDisable() {
            Bus.Off<PickItem>(OnPickItem);
            Bus.Off<PlaceGhostItem>(OnPlaceItem);
            Bus.Off<OpenStashWindow>(OnOpenStashWindow);
            Bus.Off<OpenWindow>(OnOpenWindow);
            Bus.Off<CloseWindow>(OnCloseWindow);
            Bus.Off<PickWorldItem>(OnPickWorldItem);
            Bus.Off<DropGhostItem>(OnDropItem);

            SideWindow.OnChange -= OnSideWindowChange;
            UiOpen.OnChange -= OnUiOpenChange;
        }

        void OnOpenWindow(OpenWindow e) {
            SideWindow.SetValue(e.Handle);
        }

        void OnCloseWindow(CloseWindow e) {
            if (e.Handle == PlayerInventory) {
                UiOpen.SetValue(false);
            } else {
                SideWindow.SetValue(null);
            }
        }

        void OnOpenStashWindow(OpenStashWindow window) {
            SideWindow.SetValue(Stash);
        }

        void OnPickItem(PickItem e) {
            Result result;
            Bag targetBag = GetTargetBag(e.Bag);
            if (ShouldMove(InputUtil.GetModifiers()) && targetBag != null) {
                result = e.Bag.MoveItem(e.Item, targetBag);
            } else {
                result = e.Bag.Remove(e.Item);
                UpdateGhost(result, e.Context);
            }
            result = result switch {
                PlaceItemSuccess r when e.Bag is Shop => result.MapTo(new BuyItemSuccess(r.Item)),
                PlaceItemSuccess r when targetBag is Shop => result.MapTo(new SellItemSuccess(r.Item)),
                _ => result
            };
            Bus.Publish(result);
        }

        void OnPlaceItem(PlaceGhostItem e) {
            Result result = e.Bag.AddAt(e.Slot, Ghost.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        // When opening a side window, the main window should also open
        void OnSideWindowChange(object handle) {
            if (handle == null) return;
            UiOpen.SetValue(true);
        }

        // When closing the main window, side window should also close
        void OnUiOpenChange(bool value) {
            if (value == true) return;
            SideWindow.SetValue(null);
        }

        void OnDropItem(DropGhostItem e) {
            Debug.Log("should drop item");
            if (Ghost.Empty) return;
            if (e.IsOverUi) {
                // Do nothing if over UI
            } else {
                // Spawn in the world otherwise
                Bus.Publish(new SpawnWorldItem(Ghost.Item, e.WorldPosition));
                Ghost.Reset();
            }
        }

        void OnPickWorldItem(PickWorldItem e) {
            Result result = PlayerInventory.Inventory.Add(e.WorldItem.Item);
            if (result is Success) Bus.Publish(new DespawnWorldItem(e.WorldItem));
            else Bus.Publish(result);
        }

        // The methods are required by PlayerInput component
        void OnToggleInventory() { UiOpen.Toggle(); }
        void OnCloseUi() { UiOpen.SetValue(false); }
        void OnToggleCharacterSheet() { SideWindow.SetValue(SideWindow.Value == CharacterSheet ? null : CharacterSheet); }

    }

}