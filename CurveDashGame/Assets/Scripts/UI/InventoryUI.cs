using UnityEngine;
using System.Collections.Generic;
using Zenject;

namespace STG.CurveDash
{
    public class InventoryUI : MonoBehaviour
    {
        [Inject] private DataManager _dataManager;
        [Inject] private AssetManager _assetManager;
        [Inject] private Inventory.PlayerInventoryService _inventory;

        [Header("Equipment Slots")]
        [SerializeField] private List<InventorySlotUI> _equipmentSlots;

        private void Start()
        {
            RefreshUI();
            
            foreach (var slot in _equipmentSlots)
            {
                slot.OnSlotClicked += HandleSlotClicked;
            }

            if (_inventory != null) _inventory.Changed += RefreshUI;
        }

        private void OnDestroy()
        {
            foreach (var slot in _equipmentSlots)
            {
                if (slot != null)
                {
                    slot.OnSlotClicked -= HandleSlotClicked;
                }
            }

            if (_inventory != null) _inventory.Changed -= RefreshUI;
        }

        public void RefreshUI()
        {
            foreach (var slotUI in _equipmentSlots)
            {
                slotUI.SetItem(_inventory?.GetEquipped(slotUI.Slot)?.Data);
            }
        }

        private void HandleSlotClicked(InventorySlotUI slotUI)
        {
            Debug.Log($"[InventoryUI] Clicked slot: {slotUI.Slot}");
            // logic for opening item selection or unequipping
        }

        public void Toggle()
        {
            gameObject.SetActive(!gameObject.activeSelf);
            if (gameObject.activeSelf) RefreshUI();
        }
    }
}
