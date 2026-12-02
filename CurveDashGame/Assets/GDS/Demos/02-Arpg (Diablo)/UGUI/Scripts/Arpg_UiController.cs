using GDS.Core.UGUI;
using UnityEngine;

namespace GDS.Demos.Arpg.UGUI {

    public class Arpg_UiController : MonoBehaviour {
        [SerializeField] Arpg_Store Store;

        [Header("Windows")]
        [SerializeField] InventoryWindow InventoryWindow;
        [SerializeField] StashWindow StashWindow;
        [SerializeField] ShopWindow ShopWindow;
        [SerializeField] CharacterSheetWindow CharacterSheetWindow;

        GameObject lastWindow;

        void Start() {
            StashWindow.Init(Store.Stash);
            InventoryWindow.Init(Store.PlayerInventory);
            CharacterSheetWindow.Init(Store.CharacterSheet);
        }

        void OnEnable() {
            Store.UiOpen.OnChange += OnUiOpenChange;
            Store.SideWindow.OnChange += OnSideWindowChange;
        }

        void OnDisable() {
            Store.UiOpen.OnChange -= OnUiOpenChange;
            Store.SideWindow.OnChange -= OnSideWindowChange;
        }

        void OnUiOpenChange(bool value) {
            InventoryWindow.gameObject.SetActive(value);
            if (value == false) {
                if (lastWindow != null) lastWindow.gameObject.SetActive(false);
            }
        }

        void OnSideWindowChange(object handle) {
            if (lastWindow != null) {
                lastWindow.gameObject.SetActive(false);
                lastWindow = null;
            }

            var newWindow = GetWindow(handle);
            if (newWindow == null) return;
            newWindow.gameObject.SetActive(true);
            lastWindow = newWindow;
        }

        GameObject GetWindow(object handle) => handle switch {
            _ when handle == Store.Stash => StashWindow.gameObject,
            _ when handle is Shop s => ShopWindow.Init(s).gameObject,
            _ when handle is CharacterSheet c => CharacterSheetWindow.Init(c).gameObject,
            _ => null
        };

    }

}