using UnityEngine;
using TMPro;
using GDS.Core;

namespace GDS.Demos.Arpg.UGUI {

    public class Arpg_StoreDebug : MonoBehaviour {
        [SerializeField] TextMeshProUGUI debugText;
        Arpg_Store Store;

        void Awake() { Store = StoreLocator.Get<Arpg_Store>(); }

        void OnEnable() {
            Store.UiOpen.OnChange += OnAnyValueChange;
            Store.SideWindow.OnChange += OnAnyValueChange;
            Store.PlayerInventory.PlayerGold.OnChange += OnAnyValueChange;

            UpdateText();
        }

        void OnDisable() {
            Store.UiOpen.OnChange -= OnAnyValueChange;
            Store.SideWindow.OnChange -= OnAnyValueChange;
            Store.PlayerInventory.PlayerGold.OnChange -= OnAnyValueChange;
        }

        void OnAnyValueChange(bool _) => UpdateText();
        void OnAnyValueChange(object _) => UpdateText();
        void OnAnyValueChange(int _) => UpdateText();

        void UpdateText() {
            var str = "UiOpen: ".Yellow() + Store.UiOpen.Value;
            str += "\nSide window: ".Yellow() + (Store.SideWindow.Value == null ? "<empty>" : Store.SideWindow.Value);
            str += "\nPlayer gold: ".Yellow() + Store.PlayerInventory.PlayerGold.Value;
            debugText.text = str;
        }
    }

}