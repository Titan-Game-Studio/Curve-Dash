using UnityEngine;
using GDS.Core;
using GDS.Core.Events;

namespace GDS.Demos.Backpack {

    public class Backpack_Store : Store {

        public int RerollCost = 1;

        public Observable<int> PlayerGold = new(50);

        public Backpack Backpack = new();
        public Shop Shop = new();
        public Storage Storage = new();

        bool ShouldMove(EventModifiers mods) => mods.HasFlag(EventModifiers.Control);

        private void Awake() {
            StoreLocator.Register(this);
            Shop.Init(PlayerGold);
        }
        void OnEnable() {
            Bus.On<PickItem>(OnPickItem);
            Bus.On<PlaceGhostItem>(OnPlaceItem);

            Bus.On<SellCurrenItem>(OnSellCurrentItem);
            Bus.On<RerollShop>(OnRerollShop);

        }
        void OnDisable() {
            Bus.Off<PickItem>(OnPickItem);
            Bus.Off<PlaceGhostItem>(OnPlaceItem);
            Bus.Off<SellCurrenItem>(OnSellCurrentItem);
            Bus.Off<RerollShop>(OnRerollShop);

        }

        public void ResetPlayerGold() {
            PlayerGold.Reset();
            Bus.Publish(new SellItemSuccess(null));
        }

        void OnPickItem(PickItem e) {
            Result result = true switch {
                _ when e.Bag is Backpack && ShouldMove(InputUtil.GetModifiers()) => BagExt.MoveItem(e.Bag, e.Item, Storage),
                _ => e.Bag.Remove(e.Item)
            };
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        void OnPlaceItem(PlaceGhostItem e) {
            Result result = e.Bag.AddAt(e.Slot, Ghost.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        void OnSellCurrentItem(SellCurrenItem e) {
            if (Ghost.Empty) return;
            PlayerGold.SetValue(PlayerGold.Value + Ghost.Item.SellValue());
            Bus.Publish(new SellItemSuccess(Ghost.Item));
            Ghost.Reset();
        }

        void OnRerollShop(RerollShop e) {
            if (PlayerGold.Value < RerollCost) { Bus.Publish(Result.Fail); return; }
            PlayerGold.SetValue(PlayerGold.Value - RerollCost);
            Shop.Reroll();
            Bus.Publish(new SellItemSuccess(null));
        }
    }

}