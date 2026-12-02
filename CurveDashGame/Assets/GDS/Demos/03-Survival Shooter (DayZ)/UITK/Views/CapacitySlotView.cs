using GDS.Core.UITK;

namespace GDS.Demos.Dayz {

    public class CapacitySlotView : SlotView {
        public override void Render() {
            base.Render();

            if (slot.Tags.Count > 0) AddToClassList(slot.Tags[0].name);
        }
    }

}