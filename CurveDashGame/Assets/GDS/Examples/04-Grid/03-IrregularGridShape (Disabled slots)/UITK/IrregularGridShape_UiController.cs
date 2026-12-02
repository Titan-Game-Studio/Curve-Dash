using GDS.Core;
using GDS.Core.UITK;
using UnityEngine;
using UnityEngine.UIElements;

namespace GDS.Examples.UITK {

    public class IrregularGridShape_UiController : MonoBehaviour {
        [SerializeField] UIDocument document;
        [SerializeField] GridBag gridBag;
        void Start() {
            var store = StoreLocator.Get();
            var root = document.rootVisualElement;
            root.AddManipulator(new DragDropManipulator(store, new GhostItemWithRotation() { CellSize = 64 }));
            root.AddManipulator(new TooltipManipulator());
            root.AddManipulator(new RotateGhostManipulator(store));

            var gridBagView = root.Q<GridBagView>();
            gridBagView.CreateItemView = () => new IrregularGridItemView();
            gridBagView.Init(gridBag, store.Ghost);
        }


    }

}