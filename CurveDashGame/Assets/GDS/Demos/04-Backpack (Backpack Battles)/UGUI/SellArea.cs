using System.Collections;
using GDS.Core;
using GDS.Core.Events;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace GDS.Demos.Backpack.UGUI {

    public class SellArea : MonoBehaviour, IPointerUpHandler, IPointerDownHandler, IPointerEnterHandler, IPointerExitHandler {
        [SerializeField] Image piggy;
        IStore store;
        void Awake() { store = StoreLocator.Get(); }
        public void OnPointerDown(PointerEventData eventData) {

        }

        public void OnPointerUp(PointerEventData eventData) {
            if (store.Ghost.Empty) return;
            store.Bus.Publish(new SellCurrenItem());
            StartCoroutine(AnimateScale((RectTransform)piggy.transform, 0.2f));
        }

        public void OnPointerEnter(PointerEventData eventData) {
            piggy.transform.localScale = new Vector2(1.15f, 1.15f);
        }

        public void OnPointerExit(PointerEventData eventData) {
            piggy.transform.localScale = Vector2.one;
        }

        [SerializeField] AnimationCurve scaleCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 1f);

        IEnumerator AnimateScale(RectTransform target, float duration) {
            Vector3 original = target.localScale;

            float t = 0f;
            while (t < duration) {
                t += Time.unscaledDeltaTime;

                float normalizedTime = Mathf.Clamp01(t / duration);
                float scale = scaleCurve.Evaluate(normalizedTime);

                target.localScale = original * scale;

                yield return null;
            }

            target.localScale = original;
        }

    }

}