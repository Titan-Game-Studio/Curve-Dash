using GDS.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GDS.Demos.Arpg {
    public class StashScript : MonoBehaviour, IPointerClickHandler {
        public void OnPointerClick(PointerEventData eventData) {
            StoreLocator.Get().Bus.Publish(new OpenStashWindow());
        }
    }
}
