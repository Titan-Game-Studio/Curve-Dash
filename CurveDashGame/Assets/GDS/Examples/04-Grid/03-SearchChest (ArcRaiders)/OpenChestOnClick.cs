using GDS.Core;
using GDS.Core.Events;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GDS.Examples {

    public class OpenChestOnClick : MonoBehaviour, IPointerClickHandler {
        [SerializeField] Arc_Chest Bag;

        public void OnPointerClick(PointerEventData eventData) {
            StoreLocator.Get().Bus.Publish(new OpenWindow(Bag));
        }
    }

}
