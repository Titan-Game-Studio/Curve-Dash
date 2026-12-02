using UnityEngine.UIElements;
using GDS.Core.Events;

namespace GDS.Core.UITK {
    public class RotateGhostManipulator : PointerManipulator {

        IStore store;

        CustomEvent rotateEvent = new RotateGhostItem();

        public RotateGhostManipulator(IStore store) {
            this.store = store;
            activators.Add(new ManipulatorActivationFilter { button = MouseButton.RightMouse });
        }

        protected override void RegisterCallbacksOnTarget() {
            target.RegisterCallback<PointerUpEvent>(Rotate);
        }

        protected override void UnregisterCallbacksFromTarget() {
            target.UnregisterCallback<PointerUpEvent>(Rotate);
        }

        void Rotate(PointerUpEvent e) {
            if (e.button != 1) return;
            if (store.Ghost.Item is not ShapeItem i) return;
            i.Direction = i.Direction.Rotate();
            store.Ghost.Notify();
            store.Bus.Publish(rotateEvent);
        }

    }
}