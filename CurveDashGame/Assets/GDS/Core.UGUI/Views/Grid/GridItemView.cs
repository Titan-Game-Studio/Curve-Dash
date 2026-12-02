using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Core.UGUI {

    public class GridItemView : MonoBehaviour, IItemView {

        [SerializeField, Required] RectTransform IconRoot;
        [SerializeField, Required] Image Icon;
        [SerializeField, Required] TextMeshProUGUI StackSize;
        [SerializeField] ShapeView Shape;
        [SerializeField] bool RotationTransition = false;

        [Header("Colors")]
        [SerializeField] Color Default = Color.blue;
        [SerializeField] Color Valid = Color.green;
        [SerializeField] Color Warning = Color.yellow;
        [SerializeField] Color Invalid = Color.red;

        List<Color> colors;

        void Awake() { colors = new() { Default, Valid, Warning, Invalid }; }

        public int CellSize = 100;

        [NonSerialized] Item item;
        public Item Item { get => item; set => SetItem(value); }

        public string itemDebug;

        RectTransform RectTransform => (RectTransform)transform;

        void SetItem(Item value) {
            bool startedAsNull = item == null || item != value;

            item = value;
            if (item == null) return;

            Icon.sprite = item.Icon;
            StackSize.enabled = item.Stackable;
            StackSize.text = item.StackSize.ToString();

            if (item is not ShapeItem i) return;
            // Provide some debug in editor
            name = $"{i.Id}, rot: {i.Direction}";
            itemDebug = $"{i.Id}, rot: {i.Direction} ({(int)i.Direction})";

            RectTransform.sizeDelta = new Vector2(i.Size.W, i.Size.H) * CellSize;
            Icon.rectTransform.sizeDelta = new Vector2(i.BaseSize.W, i.BaseSize.H) * CellSize;

            if (RotationTransition == false || startedAsNull) {
                StopRotation();
                // Transform direction into trigonometric orientation
                IconRoot.rotation = Quaternion.Euler(0, 0, GetEulerAngle(i.Direction));
            } else {
                StartRotation(i.Direction);
            }

            if (Shape != null) {
                Shape.SetState(i.Shape(), CellSize);
                Shape.SetColor(Default);
            }

        }

        public void SetState(int value) {
            Shape.SetColor(colors[value]);
        }

        float GetEulerAngle(Direction dir) => dir switch {
            Direction.N => 0,
            Direction.W => 90,
            Direction.S => 180,
            Direction.E => -90,
            _ => 0
        };

        Direction targetDir;
        float startAngle;
        float targetAngle;
        float duration = .25f;
        float elapsed;
        bool rotating;


        void StartRotation(Direction dir) {
            targetDir = dir;
            startAngle = IconRoot.eulerAngles.z;
            float rawTargetAngle = GetEulerAngle(dir);
            targetAngle = rawTargetAngle;
            // GetForwardAngle(startAngle, rawTargetAngle);

            elapsed = 0f;
            rotating = true;
        }

        void StopRotation() {
            rotating = false;
        }

        void Update() {
            if (RotationTransition == false) return;
            if (!rotating) return;

            elapsed += Time.deltaTime;

            float t = Mathf.Clamp01(elapsed / duration);
            t = Easing.OutQuad(t);

            float angle = Mathf.Lerp(startAngle, targetAngle, t);

            IconRoot.rotation = Quaternion.Euler(0f, 0f, angle);

            if (t >= 1f) {
                rotating = false;
                // normalize back into 0–360 range
                // float finalAngle = targetAngle % 360f;
                IconRoot.rotation = Quaternion.Euler(0f, 0f, GetEulerAngle(targetDir));
            }

        }



    }
}
