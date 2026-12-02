using GDS.Core;
using GDS.Core.Events;
using UnityEngine;

namespace GDS.Demos.Dayz {

    public class Dayz_Store : Store {
        public Equipment Equipment = new();
        public Hotbar Hotbar = new();
        public Hands Hands = new();

        public Observable<bool> UiOpen = new(true);

        public void Init(Equipment equipment, Hands hands, Hotbar hotbar) {
            Equipment = equipment;
            Hands = hands;
            Hotbar = hotbar;
        }

        void Awake() { StoreLocator.Register(this); }
        void OnEnable() {
            Bus.On<PickItem>(OnPickItem);
            Bus.On<PlaceGhostItem>(OnPlaceItem);
            Bus.On<PickWorldItem>(OnPickWorldItem);
            Bus.On<DropGhostItem>(OnDropGhostItem);
        }
        void OnDisable() {
            Bus.Off<PickItem>(OnPickItem);
            Bus.Off<PlaceGhostItem>(OnPlaceItem);
            Bus.Off<PickWorldItem>(OnPickWorldItem);
            Bus.Off<DropGhostItem>(OnDropGhostItem);
        }

        void OnPickItem(PickItem e) {
            Result result = e.Context.Bag.Remove(e.Context.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        void OnPlaceItem(PlaceGhostItem e) {
            Result result = e.Context.Bag.AddAt(e.Context.Slot, Ghost.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        void OnDropGhostItem(DropGhostItem e) {
            if (Ghost.Empty) return;
            if (e.IsOverUi) {
                Ghost.Bag.AddAt(Ghost.Slot, Ghost.Item);
                Ghost.Reset();
            } else {
                Bus.Publish(new SpawnWorldItem(Ghost.Item, e.WorldPosition));
                Ghost.Reset();
            }
        }

        void OnPickWorldItem(PickWorldItem e) {
            var result = Equipment.TryToFitItem(e.WorldItem.Item);
            if (result is Success) Bus.Publish(new DespawnWorldItem(e.WorldItem));
            Bus.Publish(result);
        }

        // These methods are called by the PlayerInput component
        public void OnCloseUi() {
            UiOpen.SetValue(false);
        }
        public void OnToggleUi() {
            UiOpen.Toggle();
        }

    }

}