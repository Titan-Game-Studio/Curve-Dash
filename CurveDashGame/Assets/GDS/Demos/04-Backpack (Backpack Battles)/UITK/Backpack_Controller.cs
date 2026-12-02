using UnityEngine;
using UnityEngine.UIElements;
using GDS.Core;
using GDS.Core.UITK;

namespace GDS.Demos.Backpack {

    [RequireComponent(typeof(UIDocument))]
    public class Backpack_Controller : MonoBehaviour {
        Backpack_Store Store;

        void Start() {
            Store = StoreLocator.Get<Backpack_Store>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.AddManipulator(new DragDropManipulator(Store, new GhostItemWithRotation() { CellSize = 80 }));
            root.AddManipulator(new RotateGhostManipulator(Store));
            root.AddManipulator(new TooltipManipulator(new BackpackTooltipView()));

            var backpackView = root.Q<GridBagView>("BackpackView");
            backpackView.CreateItemView = () => new IrregularGridItemView();
            backpackView.Init(Store.Backpack, Store.Ghost);

            var storageView = root.Q<ListBagView>("StorageView");
            storageView.Init(Store.Storage, 10);

            var shopView = root.Q<ShopView>("ShopView");
            shopView.Init(Store.Shop, Store);

            var resetPlayerGoldButton = root.Q<Button>("ResetPlayerGoldButton");
            resetPlayerGoldButton.RegisterCallback<ClickEvent>(_ => Store.ResetPlayerGold());

            var piggyIcon = root.Q<VisualElement>("PiggyIcon");

            var sellArea = root.Q<VisualElement>("SellArea");
            sellArea.RegisterCallback<PointerUpEvent>(_ => {
                if (Store.Ghost.Empty) return;
                Store.Bus.Publish(new SellCurrenItem());
                piggyIcon.TriggerClassAnimation("scale-150");
            });

            var playerGoldText = root.Q<Label>("PlayerGoldText");
            root.Observe(Store.PlayerGold, value => {
                playerGoldText.text = value.ToString();
                playerGoldText.TriggerClassAnimation("scale-150");
            });
        }
    }
}
