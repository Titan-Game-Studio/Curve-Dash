using GDS.Core;
using GDS.Core.UGUI;
using UnityEngine;

namespace GDS.Demos.Dayz.UGUI {

    public class EquipmentSlot : SlotView {

        public override void Init(Bag bag, Slot slot) {
            base.Init(bag, slot);
            if (slot.Tags.Count > 0) {
                Background.sprite = (slot.Tags[0] as Dayz_Tag)?.Icon;
            }
        }

        public override void Render() {
            if (slot == null) return;
            base.Render();
            Background.gameObject.SetActive(slot.Empty());
        }
    }

}