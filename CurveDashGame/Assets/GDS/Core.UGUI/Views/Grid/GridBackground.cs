
using UnityEngine;
using UnityEngine.UI;

namespace GDS.Core.UGUI {

    public class GridBackground : MonoBehaviour {
        [SerializeField] RawImage rawImage;
        [SerializeField] GridLayoutGroup gridLayout;
        [SerializeField] Sprite enabledSlot;
        [SerializeField] Sprite disabledSlot;
        [SerializeField] Color enabledColor = Color.white;
        [SerializeField] Color disabledColor = Color.gray;
        [SerializeField] Image gridCell;

        // TODO: Surely there must be a more elegant way to treat undo
        public void Init(Size size) {
#if UNITY_EDITOR
            var group = UnityEditor.Undo.GetCurrentGroup();
            UnityEditor.Undo.RegisterCompleteObjectUndo(gameObject, "Generate grid");
            UnityEditor.Undo.RegisterCompleteObjectUndo(rawImage, "Generate grid");
            UnityEditor.Undo.RegisterCompleteObjectUndo(gridLayout, "Generate grid");
            transform.Clear();
            gridLayout.enabled = false;
            rawImage.enabled = true;
            rawImage.uvRect = new(0, 0, size.W, size.H);
            UnityEditor.EditorUtility.SetDirty(rawImage);
            UnityEditor.EditorUtility.SetDirty(gridLayout);
            UnityEditor.EditorUtility.SetDirty(gameObject);
            UnityEditor.Undo.SetCurrentGroupName("Generate grid");
            UnityEditor.Undo.CollapseUndoOperations(group);
#else
            transform.Clear();
            gridLayout.enabled = false;
            rawImage.enabled = true;
            rawImage.uvRect = new(0, 0, size.W, size.H);
#endif
        }

        // TODO: Surely there must be a more elegant way to treat undo
        public void Init(Shape shape, int cellSize) {
#if UNITY_EDITOR
            var group = UnityEditor.Undo.GetCurrentGroup();
            UnityEditor.Undo.RegisterCompleteObjectUndo(gameObject, "Generate grid");
            UnityEditor.Undo.RegisterCompleteObjectUndo(rawImage, "Generate grid");
            UnityEditor.Undo.RegisterCompleteObjectUndo(gridLayout, "Generate grid");
            transform.Clear();
            foreach (var i in shape.Data) {
                var cell = Instantiate(gridCell, transform);
                UnityEditor.Undo.RegisterCreatedObjectUndo(cell.gameObject, "Create cell: " + cell.name);
                cell.name = i.ToString();
                cell.sprite = i == 0 ? disabledSlot : enabledSlot;
                cell.color = i == 0 ? disabledColor : enabledColor;
                if (i == 0 && disabledSlot == null) cell.color = new Color(0, 0, 0, 0);
            }
            rawImage.enabled = false;
            gridLayout.cellSize = new Vector2(cellSize, cellSize);
            gridLayout.enabled = true;
            UnityEditor.EditorUtility.SetDirty(rawImage);
            UnityEditor.EditorUtility.SetDirty(gridLayout);
            UnityEditor.EditorUtility.SetDirty(gameObject);
            UnityEditor.Undo.SetCurrentGroupName("Generate grid");
            UnityEditor.Undo.CollapseUndoOperations(group);
#else
            transform.Clear();
            foreach (var i in shape.Data) {
                var cell = Instantiate(gridCell, transform);
                cell.name = i.ToString();
                cell.sprite = i == 0 ? disabledSlot : enabledSlot;
                if (i == 0 && disabledSlot == null) cell.color = new Color(0, 0, 0, 0);
            }
            rawImage.enabled = false;
            gridLayout.cellSize = new Vector2(cellSize, cellSize);
            gridLayout.enabled = true;
#endif


        }



    }

}