using GDS.Core.UGUI;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Demos.Arpg.UGUI {
    public class ShopWindow : MonoBehaviour {
        [SerializeField] WindowView WindowView;
        [SerializeField] Button refresh;
        [SerializeField] GridBagView shopView;

        public ShopWindow Init(Shop shop) {
            shopView.Init(shop);
            WindowView.Init(shop);
            refresh.onClick.AddListener(shop.Refresh);
            return this;
        }

    }

}