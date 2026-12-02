using UnityEngine;
using GDS.Core;
using GDS.Core.UGUI;

namespace GDS.Demos.Dayz.UGUI {

    public class Dayz_Controller : MonoBehaviour {
        [SerializeField] ListBagView hotbarView;
        [SerializeField] EquipmentView equipmentView;
        [SerializeField] EquipmentView handsView;
        [SerializeField] GameObject UI;

        Dayz_Store Store;

        void Start() {
            Store = StoreLocator.Get<Dayz_Store>();

            equipmentView.Init(Store.Equipment);
            hotbarView.Init(Store.Hotbar);
            handsView.Init(Store.Hands);

            Store.UiOpen.OnChange += UpdateUi;
        }

        void OnDestroy() {
            Store.UiOpen.OnChange -= UpdateUi;
        }

        private void UpdateUi(bool value) {
            UI.SetActive(value);
        }
    }

}