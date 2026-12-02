using GDS.Core;
using GDS.Core.UITK;
using UnityEngine;
using UnityEngine.UIElements;

namespace GDS.Examples.UITK {
    public class MinimalGrid_UiController : MonoBehaviour {
        [SerializeField] GridBag bag = new() { Size = new(10, 5) };

        void Start() {
            var store = StoreLocator.Get();
            var root = GetComponent<UIDocument>().rootVisualElement;
            root.AddManipulator(new DragDropManipulator(store, new GhostItemWithRotation() { CellSize = 64 }));
            root.AddManipulator(new RotateGhostManipulator(store));
            root.AddManipulator(new TooltipManipulator());

            var gridBagView = root.Q<GridBagView>();
            gridBagView.CreateItemView = () => new IrregularGridItemView();
            gridBagView.Init(bag, store.Ghost);
        }
    }
}