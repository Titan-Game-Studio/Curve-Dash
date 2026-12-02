using GDS.Core;
using GDS.Core.Events;
using GDS.Core.UITK;

namespace GDS.Demos.Arpg {

    public class ShopWindow : WindowView {

        public ShopWindow(Shop bag, IStore store) {
            Init(bag.Name, () => store.Bus.Publish(new CloseWindow(bag)));
            var shop = new GridBagView().WithName("Shop").Init(bag, store.Ghost, false);
            Container.Add(shop);
        }
    }

}