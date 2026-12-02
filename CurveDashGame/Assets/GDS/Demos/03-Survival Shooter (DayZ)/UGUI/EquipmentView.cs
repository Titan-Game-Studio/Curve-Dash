

using System;
using System.Collections.Generic;
using System.Linq;
using GDS.Core;
using GDS.Core.UGUI;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Demos.Dayz.UGUI {

    public class EquipmentView : MonoBehaviour {
        [SerializeField] SetBagView setBagView;
        [SerializeField] GameObject ContainerItemPrefab;

        SetBag setBag;
        Dictionary<string, ContainerItemView> dict;

        public void Init(SetBag setBag) {
            this.setBag = setBag;
            setBagView.Init(setBag, false);
            setBag.OnItemChanged += OnItemChanged;
            dict = setBag.Slots.ToDictionary(s => s.Key, s => CreateContainerItem(s));
        }

        void OnDestroy() {
            if (setBag == null) return;
            setBag.OnItemChanged -= OnItemChanged;
        }

        private void OnItemChanged(SetSlot slot) {
            var view = dict.GetValueOrDefault(slot.Key);
            if (view == null) return;
            if (slot.Empty() || slot.Item is not Dayz_ContainerItem) {
                view.gameObject.SetActive(false);
            } else {
                view.gameObject.SetActive(true);
                view.Item = slot.Item;
            }

            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)transform);
            float width = LayoutUtility.GetPreferredWidth((RectTransform)transform);
            float height = LayoutUtility.GetPreferredHeight((RectTransform)transform);
            var preferredSize = new Vector2(width, height);
            Debug.Log($"should rebuild layout: {preferredSize}");
        }

        ContainerItemView CreateContainerItem(SetSlot slot) {
            ContainerItemView view = Instantiate(ContainerItemPrefab, transform).GetComponent<ContainerItemView>();
            view.Item = slot.Item;
            view.gameObject.SetActive(!slot.Empty());
            return view;
        }


    }

}