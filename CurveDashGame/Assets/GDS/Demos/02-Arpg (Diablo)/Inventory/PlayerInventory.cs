using GDS.Core;

namespace GDS.Demos.Arpg {
    [System.Serializable]
    public class PlayerInventory {
        public Equipment Equipment = new();
        public Inventory Inventory = new();
        public Observable<int> PlayerGold = new(200);
    }
}