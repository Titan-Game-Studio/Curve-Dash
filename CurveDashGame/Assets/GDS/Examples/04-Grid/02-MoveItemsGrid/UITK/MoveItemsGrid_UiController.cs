using GDS.Core;
using GDS.Core.UITK;
using UnityEngine;
using UnityEngine.UIElements;

namespace GDS.Examples.UITK {

    [RequireComponent(typeof(UIDocument))]
    public class MoveItemsGrid_UiController : MonoBehaviour {

        [SerializeField] GridBag bagLeft = new() { Size = new(6, 6) };
        [SerializeField] GridBag bagRight = new() { Size = new(6, 6) };
        MoveItems_Store store;

        void Start() {
            store = StoreLocator.Get<MoveItems_Store>();
            store.Init(bagRight, bagLeft);

            var root = GetComponent<UIDocument>().rootVisualElement;
            root.AddManipulator(new DragDropManipulator(store));

            var leftBagView = root.Q<GridBagView>("Left");
            leftBagView.Init(bagLeft, store.Ghost);

            var rightBagView = root.Q<GridBagView>("Right");
            rightBagView.Init(bagRight, store.Ghost);
        }
    }

}