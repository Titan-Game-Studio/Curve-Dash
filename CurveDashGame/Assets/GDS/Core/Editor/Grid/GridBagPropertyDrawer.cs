using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine.UIElements;

namespace GDS.Core {
    [CustomPropertyDrawer(typeof(GridBag), true)]
    public class GridBagPropertyDrawer : PropertyDrawer {
        public override VisualElement CreatePropertyGUI(SerializedProperty property) {

            var root = new Foldout() { text = ObjectNames.NicifyVariableName(property.name) };
            var fields = EditorUtil.IterateChildren(property);
            PropertyField shapeTypeField = null, sizeField = null, shapeField = null;
            var propFields = fields.Select(field => {
                var pf = new PropertyField(field) { name = field.name };
                if (field.name == nameof(GridBag.GridShapeType)) shapeTypeField = pf;
                if (field.name == nameof(GridBag.Size)) sizeField = pf;
                if (field.name == nameof(GridBag.Shape)) shapeField = pf;
                return pf;
            });
            root.Add(propFields.ToArray());

            if (shapeTypeField != null && sizeField != null && shapeField != null) {
                shapeTypeField.RegisterValueChangeCallback(e => {
                    var index = property.FindPropertyRelative(nameof(GridBag.GridShapeType)).enumValueIndex;
                    var shapeType = (GridShapeType)index;
                    sizeField.SetVisible(shapeType == GridShapeType.Regular);
                    shapeField.SetVisible(shapeType == GridShapeType.Irregular);
                });
            }

            return root;
        }
    }
}