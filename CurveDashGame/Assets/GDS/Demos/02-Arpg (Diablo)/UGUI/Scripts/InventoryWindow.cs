using GDS.Core.UGUI;
using TMPro;
using UnityEngine;

namespace GDS.Demos.Arpg.UGUI {

    public class InventoryWindow : MonoBehaviour {
        [SerializeField] WindowView WindowView;
        [SerializeField] EquipmentView EquipmentView;
        [SerializeField] GridBagView InventoryView;
        [SerializeField] TextMeshProUGUI goldLabel;

        PlayerInventory playerInventory;

        public InventoryWindow Init(PlayerInventory playerInventory) {
            this.playerInventory = playerInventory;
            WindowView.Init(playerInventory);
            InventoryView.Init(playerInventory.Inventory);
            EquipmentView.Init(playerInventory.Equipment);
            playerInventory.PlayerGold.OnChange += UpdateGold;
            UpdateGold(playerInventory.PlayerGold.Value);
            return this;
        }

        void Awake() { WindowView = GetComponent<WindowView>(); }
        void OnDestroy() { playerInventory.PlayerGold.OnChange -= UpdateGold; }
        void UpdateGold(int value) { goldLabel.text = value.ToString(); }
    }

}