using GDS.Core;
using GDS.Core.Events;

namespace GDS.Examples {

    public class Arc_Store : Store {

        void Awake() { StoreLocator.Register(this); }

        void OnEnable() {
            Bus.On<PickItem>(OnPickItem);
            Bus.On<PlaceGhostItem>(OnPlaceItem);
            Bus.On<OpenWindow>(OnOpenWindow);
            Bus.On<CloseWindow>(OnCloseWindow);
        }

        void OnDisable() {
            Bus.Off<PickItem>(OnPickItem);
            Bus.Off<PlaceGhostItem>(OnPlaceItem);
            Bus.Off<OpenWindow>(OnOpenWindow);
            Bus.Off<CloseWindow>(OnCloseWindow);
        }

        public Observable<bool> UiOpen = new(false);
        public Observable<object> SideWindow = new(null);

        void OnPickItem(PickItem e) {
            Result result = e.Bag.Remove(e.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        void OnPlaceItem(PlaceGhostItem e) {
            var result = e.Bag.AddAt(e.Slot, Ghost.Item);
            UpdateGhost(result, e.Context);
            Bus.Publish(result);
        }

        void OnOpenWindow(OpenWindow e) {
            LogUtil.LogEvent(e);
            SideWindow.SetValue(e.Handle);
            UiOpen.SetValue(true);
            if (e.Handle is Arc_Chest bag) bag.Open();
        }

        void OnCloseWindow(CloseWindow e) {
            LogUtil.LogEvent(e);
            if (SideWindow.Value is Arc_Chest bag) bag.Close();
            SideWindow.SetValue(null);
        }

        public void OnToggleUi() {
            UiOpen.Toggle();
            if (UiOpen.Value == false) {
                if (SideWindow.Value is Arc_Chest bag) bag.Close();
                SideWindow.SetValue(null);
            }
        }

        public void OnCloseUi() {
            UiOpen.SetValue(false);
            if (SideWindow.Value is Arc_Chest bag) bag.Close();
            SideWindow.SetValue(null);
        }


    }


}