using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Core.UGUI {

    public class ShapeView : MonoBehaviour {
        [SerializeField] Sprite sprite;
        [SerializeField] Color color = new(1, 1, 1, 1);

        List<Image> images = new();
        int[,] lastShape;

        public void Clear() {
            images.Clear();
            foreach (Transform child in transform) { Destroy(child.gameObject); }
        }

        public void SetState(int[,] shape, int cellSize) {
            if (lastShape == shape) return;
            lastShape = shape;

            Clear();

            var (h, w) = shape.GetLength2D();
            var sizeDelta = new Vector2(cellSize, cellSize);
            ((RectTransform)transform).sizeDelta = new Vector2(w, h) * cellSize;

            for (var i = 0; i < h; i++) {
                for (var j = 0; j < w; j++) {
                    if (shape[i, j] == 0) continue;
                    var cell = new GameObject("cell");
                    RectTransform t = cell.AddComponent<RectTransform>();
                    t.SetParent(transform);
                    t.sizeDelta = sizeDelta;
                    t.localScale = Vector3.one;
                    t.anchoredPosition = new(j * cellSize, -i * cellSize);
                    t.pivot = t.anchorMin = t.anchorMax = Vector2.up;

                    var image = cell.AddComponent<Image>();
                    image.sprite = sprite;
                    image.color = color;
                    image.raycastTarget = false;

                    images.Add(image);
                }
            }
        }

        public void SetColor(Color c) {
            if (color == c) return;
            color = c;
            foreach (var i in images) { i.color = c; }
        }
    }
}
