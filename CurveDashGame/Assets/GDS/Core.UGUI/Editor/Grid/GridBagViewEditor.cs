using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace GDS.Core.UGUI {
    [CustomEditor(typeof(GridBagView), true)]
    public class GridBagViewEditor : Editor {
        public override VisualElement CreateInspectorGUI() {
            GridBagView bag = target as GridBagView;
            var root = new VisualElement();
            EditorUtil.AddDefaultEditorStylesheet(root);

            PropertyField prop(string name) => new(serializedObject.FindProperty(name));

            var config = new Foldout() { text = "Config", viewDataKey = "GridBagViewConfig" };
            var data = prop("data");
            var showLocalDataToggle = prop("showLocalData");
            config.Add(
                prop("background"),
                prop("container"),
                prop("itemPrefab"),
                prop("gridGhostView"),
                prop("cellHoverView"),
                prop("showLocalGhost"),
                showLocalDataToggle,
                prop("cellSize")
            );

            showLocalDataToggle.RegisterValueChangeCallback(e => {
                data.SetVisible(serializedObject.FindProperty("showLocalData").boolValue);
            });


            var buttonBar = Dom.Div("row",
                Dom.Button("flex-1", "Generate grid", bag.GenerateGrid)
            );
            var box = Dom.Div("odd-row p-8", buttonBar);

            var colors = new Foldout() { text = "Colors", viewDataKey = "GridBagViewColors" };
            colors.Add(
                prop("validColor"),
                prop("invalidColor")
            );
            var actions = new Foldout() { text = "Generate grid", viewDataKey = "GridBagViewContainerActions" };
            actions.Add(box);

            var debug = new Foldout() { text = "Debug", viewDataKey = "ListBagViewDebug" };
            debug.Add(prop("debugTextTMP"), prop("debugText"));

            root.Add(config, data, colors, actions, debug);
            return root;
        }

    }

}