using GDS.Core;
using GDS.Core.UGUI;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GDS.Demos.Backpack.UGUI {

    public class ShopSlot : SlotView {
        [SerializeField] GameObject price;
        [SerializeField] TextMeshProUGUI priceText;
        [SerializeField] ShapeView shapeView;
        [SerializeField] int shapeCellSize = 64;
        void Awake() {

        }
        public override void Render() {
            ItemView.gameObject.SetActive(Item != null);
            price.SetActive(Item != null);
            if (Item == null) {
                shapeView.gameObject.SetActive(false);
                return;
            }
            ItemView.Item = slot.Item;
            ((RectTransform)ItemView.transform).sizeDelta = new Vector2(Item.Size().W, Item.Size().H) * shapeCellSize;
            priceText.text = Item.Cost().ToString();
            shapeView.SetState(Item.Shape(), shapeCellSize);
        }

        public override void OnPointerEnter(PointerEventData eventData) {
            if (Item == null) return;
            shapeView.gameObject.SetActive(true);
        }

        public override void OnPointerExit(PointerEventData eventData) {
            if (Item == null) return;
            shapeView.gameObject.SetActive(false);
        }
    }
}