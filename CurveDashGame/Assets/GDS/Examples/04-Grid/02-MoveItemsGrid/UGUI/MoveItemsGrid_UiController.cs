using GDS.Core;
using GDS.Core.UGUI;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Examples.UGUI {

    public class MoveItemsGrid_UiController : MonoBehaviour {

        MoveItems_Store store;

        [SerializeField] GridBagView bagLeft;
        [SerializeField] GridBagView bagRight;
        [SerializeField] Button moveAllButton1;
        [SerializeField] Button moveAllButton2;

        void Start() {
            store = StoreLocator.Get<MoveItems_Store>();
            store.Init(bagRight.Bag, bagLeft.Bag);

            moveAllButton1.onClick.AddListener(OnMoveAll1Click);
            moveAllButton2.onClick.AddListener(OnMoveAll2Click);
        }

        private void OnMoveAll1Click() { BagExt.MoveAllItems(bagLeft.Bag, bagRight.Bag); }
        private void OnMoveAll2Click() { BagExt.MoveAllItems(bagRight.Bag, bagLeft.Bag); }
    }

}