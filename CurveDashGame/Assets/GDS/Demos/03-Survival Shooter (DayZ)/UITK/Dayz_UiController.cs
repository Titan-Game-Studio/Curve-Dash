using UnityEngine;
using UnityEngine.UIElements;

using GDS.Core;
using GDS.Core.UITK;
using GDS.Core.Events;

namespace GDS.Demos.Dayz.UITK {
    [RequireComponent(typeof(UIDocument))]
    public class Dayz_Controller : MonoBehaviour {

        [Space(12)]
        public bool ShowDebugLabels = true;


        bool uiOpen = true;
        VisualElement root;
        Dayz_Store Store;

        void OnValidate() {
            if (root == null) return;
            root.EnableInClassList("show-debug-labels", ShowDebugLabels);
        }

        void OnEnable() {
            Store = StoreLocator.Get<Dayz_Store>();
            // Store.Init(Equipment, Hands, Hotbar);

            root = GetComponent<UIDocument>().rootVisualElement;
            root.AddManipulator(new DragDropManipulator(Store, new GhostItemWithRotation()));
            root.AddManipulator(new HighlightSlotManipulator(Store));
            root.AddManipulator(new RotateGhostManipulator(Store));

            root.EnableInClassList("show-debug-labels", ShowDebugLabels);

            var equipmentView = root.Q<EquipmentView>();
            equipmentView.Init(Store.Equipment, Store);

            var hotbarView = root.Q<ListBagView>("HotbarView");
            hotbarView.Init(Store.Hotbar);

            var handsView = root.Q<HandsView>("HandsView");
            handsView.Init(Store.Hands, Store);

            var backdrop = root.Q<VisualElement>("Backdrop");
            backdrop.RegisterCallback<PointerUpEvent>(e => {
                if (e.button != 0) return;
                if (Store.Ghost.Value == null) return;
                Store.Bus.Publish(new DropGhostItem());
            });
        }

        // These methods are called by the PlayerInput component
        public void OnCloseUi() {
            uiOpen = false;
            root.SetVisible(uiOpen);
        }
        public void OnToggleUi() {
            uiOpen = !uiOpen;
            root.SetVisible(uiOpen);
        }
    }

}