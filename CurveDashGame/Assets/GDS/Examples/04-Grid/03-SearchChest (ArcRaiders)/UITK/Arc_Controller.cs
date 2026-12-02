using GDS.Core;
using GDS.Core.Events;
using GDS.Core.UITK;
using UnityEngine;
using UnityEngine.UIElements;

namespace GDS.Examples {

    public class Arc_Controller : MonoBehaviour {
        [SerializeField] Arc_Chest gridBag;

        Arc_Store store;
        VisualElement Left;

        void Start() {
            store = StoreLocator.Get<Arc_Store>();
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.AddManipulator(new DragDropManipulator(store, new GhostItemWithRotation()));
            root.AddManipulator(new RotateGhostManipulator(store));
            root.Hide();

            var gridBagView = root.Q<GridBagView>();
            gridBagView.CreateItemView = () => new Arc_GridItemView();
            gridBagView.Init(gridBag, store.Ghost);

            Left = root.Q<VisualElement>("Left");
            root.Observe(store.UiOpen, value => {
                root.SetVisible(value);
            });

            root.Observe(store.SideWindow, OpenWindow);
        }

        void OnDestroy() {
            // Dispose of async tasks
            if (store.SideWindow.Value is Arc_Chest bag) bag.Dispose();
        }

        void OpenWindow(object handle) {

            Left.Clear();
            if (handle is Arc_Chest b) {
                Left.Add(new Arc_ChestWindowView(b, store));
            }
        }



    }

}