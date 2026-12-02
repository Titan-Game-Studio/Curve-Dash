using GDS.Core.Events;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GDS.Core.UGUI {
    public class RotateGhostBehavior : MonoBehaviour {
        IStore store;
        void Awake() { store = StoreLocator.Get(); }
        void Update() {
            if (Mouse.current.rightButton.wasReleasedThisFrame) {
                if (store.Ghost.Item is not ShapeItem i) return;
                i.Direction = i.Direction.Rotate();
                store.Ghost.Notify();
                store.Bus.Publish(new RotateGhostItem());
            }
        }
    }
}