using GDS.Core;
using GDS.Core.Events;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GDS.Demos.Arpg {
    public class ShopScript : MonoBehaviour, IPointerClickHandler {
        [SerializeField] Shop shop = new() { Size = new(10, 10) };
        Arpg_Store store;

        void Awake() {
            store = StoreLocator.Get<Arpg_Store>();
            shop.Init(store.PlayerInventory.PlayerGold);
        }

        public void OnPointerClick(PointerEventData eventData) {
            store.Bus.Publish(new OpenWindow(shop));
        }

        public void Refresh() => shop.Refresh();
    }
}
