using System.Collections.Generic;
using UnityEngine;
using GDS.Core.UGUI;
using GDS.Core;

namespace GDS.Demos.Arpg.UGUI {

    public class EquipmentView : MonoBehaviour {

        [SerializeField] SlotView Weapon1;
        [SerializeField] SlotView Weapon2;
        [SerializeField] SlotView Helmet;
        [SerializeField] SlotView Body;
        [SerializeField] SlotView Boots;
        [SerializeField] SlotView Gloves;
        [SerializeField] SlotView RingLeft;
        [SerializeField] SlotView RingRight;

        Dictionary<string, SlotView> slotViewsDict = new();

        public void Init(Equipment bag) {
            bag.OnItemChanged += OnItemChanged;

            slotViewsDict = new() {
                {nameof(bag.Weapon1), Weapon1},
                {nameof(bag.Weapon2), Weapon2},
                {nameof(bag.Helmet), Helmet},
                {nameof(bag.Body), Body},
                {nameof(bag.Boots), Boots},
                {nameof(bag.Gloves), Gloves},
                {nameof(bag.RingLeft), RingLeft},
                {nameof(bag.RingRight), RingRight},
            };

            foreach (var s in bag.Slots) {
                if (!slotViewsDict.ContainsKey(s.Key)) {
                    Debug.LogWarning($"key: {s.Key} not found in slot dictionary (potential mismatch between data and view)", this);
                    return;
                }

                slotViewsDict[s.Key].Init(bag, s);
            }
        }

        void OnItemChanged(SetSlot s) {
            if (!slotViewsDict.ContainsKey(s.Key)) {
                Debug.LogWarning($"key: {s.Key} not found in slot dictionary (potential mismatch between data and view)", this);
                return;
            }

            slotViewsDict[s.Key].Render();
        }
    }

}