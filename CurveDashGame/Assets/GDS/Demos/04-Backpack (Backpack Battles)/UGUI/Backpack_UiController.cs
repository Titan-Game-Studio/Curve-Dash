using GDS.Core;
using GDS.Core.UGUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Demos.Backpack.UGUI {

    public class Backpack_UiController : MonoBehaviour {

        [SerializeField] GridBagView backpack;
        [SerializeField] ListBagView storage;
        [SerializeField] ListBagView shop;

        [SerializeField] Button shopRerollBtn;
        [SerializeField] TextMeshProUGUI goldText;

        Backpack_Store store;
        void Awake() {
            store = StoreLocator.Get<Backpack_Store>();
            shop.Init(store.Shop, false);
            backpack.Init(store.Backpack);
            storage.Init(store.Storage);
            UpdateGold(store.PlayerGold.Value);

            shopRerollBtn.onClick.AddListener(() => store.Bus.Publish(new RerollShop()));
            store.PlayerGold.OnChange += UpdateGold;
        }

        void OnDestroy() {
            store.PlayerGold.OnChange -= UpdateGold;
        }

        void UpdateGold(int value) => goldText.text = value.ToString();
    }

}