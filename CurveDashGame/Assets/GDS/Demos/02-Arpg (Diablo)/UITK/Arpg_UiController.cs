using UnityEngine;
using UnityEngine.UIElements;
using GDS.Core;
using GDS.Core.UITK;
using GDS.Core.Events;


namespace GDS.Demos.Arpg.UITK {

    public class Arpg_UiController : MonoBehaviour {
        [SerializeField, Required] Arpg_Store Store;
        [SerializeField, Required] UIDocument Document;

        void OnEnable() {
            var root = Document.rootVisualElement;
            root.AddManipulator(new DragDropManipulator(Store, new GridItemView()));
            root.AddManipulator(new HighlightSlotManipulator(Store));
            root.AddManipulator(new TooltipManipulator(new ArpgTooltipView()));

            var left = root.Q<VisualElement>("Left");
            var right = root.Q<VisualElement>("Right");

            var equipmentView = root.Q<EquipmentView>("EquipmentView");
            equipmentView.Init(Store.PlayerInventory.Equipment);

            var inventoryView = root.Q<GridBagView>("InventoryView");
            inventoryView.Init(Store.PlayerInventory.Inventory, Store.Ghost, false);

            var playerGoldLabel = root.Q<Label>("PlayerGoldLabel");
            var inventoryCloseButton = root.Q<VisualElement>("InventoryWindow").Q<Button>("CloseButton");
            inventoryCloseButton.clicked += () => Store.Bus.Publish(new CloseWindow(Store.PlayerInventory));

            root.Observe(Store.UiOpen, value => root.SetVisible(value));
            root.Observe(Store.SideWindow, value => {
                Debug.Log($"should open side window {value}");
                left.Clear();
                if (value == null) return;
                left.Add(CreateSideWindowView(value, Store));
            });
            root.Observe(Store.PlayerInventory.PlayerGold, value => {
                playerGoldLabel.text = value.ToString();
            });

            var backdrop = root.Q<VisualElement>("Backdrop");
            backdrop.RegisterCallback<PointerUpEvent>(e => {
                if (Store.Ghost.Value == null) return;
                Store.Bus.Publish(new DropGhostItem());
            });
        }

        //  Creates a side window 
        VisualElement CreateSideWindowView(object handle, Arpg_Store store) => handle switch {
            CharacterSheet b => new CharacterSheetWindow(b, store),
            Stash b => new StashWindow(b, store),
            Shop b => new ShopWindow(b, store),
            _ => Dom.Div()
        };
    }

}