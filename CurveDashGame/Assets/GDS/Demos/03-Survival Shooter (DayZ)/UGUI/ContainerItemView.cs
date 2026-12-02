using GDS.Core;
using GDS.Core.UGUI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Demos.Dayz.UGUI {
    public class ContainerItemView : MonoBehaviour, IItemView {
        [SerializeField] Image icon;
        [SerializeField] TextMeshProUGUI nameText;
        [SerializeField] ListBagView listBagView;
        [SerializeField] GridBagView gridBagView;

        Item item;
        public Item Item { get => item; set => SetItem(value); }

        void SetItem(Item item) {
            if (item == null) return;
            if (item is not Dayz_ContainerItem i) {
                listBagView.gameObject.SetActive(false);
                gridBagView.gameObject.SetActive(false);
                return;
            }
            nameText.text = item.Name;
            icon.sprite = item.Icon;

            if (i.ListCapacity.Size == 0) {
                listBagView.gameObject.SetActive(false);
            } else {
                listBagView.gameObject.SetActive(true);
                listBagView.Init(i.ListCapacity);
            }

            if (i.GridCapacity.Size.W == 0 || i.GridCapacity.Size.H == 0) {
                gridBagView.gameObject.SetActive(false);
            } else {
                gridBagView.gameObject.SetActive(true);
                gridBagView.Init(i.GridCapacity);
            }

        }
    }
}