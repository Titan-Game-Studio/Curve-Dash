using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash.EditorTools
{
    /// <summary>
    /// Saves the diamond gem socket used by the skills screen and the gem pick (<see cref="GemSlotWidget"/>) as
    /// <c>Resources/UI/GemSlot.prefab</c>: an unpacked copy of the Synty Hotbar03 slot (Button_FantasyWarrior_HotBar_Item04)
    /// with its hotkey hidden and its animator on unscaled time, so it still reacts while the game is paused.
    /// </summary>
    public static class GemSlotBuilder
    {
        const string Source = "Assets/Synty/InterfaceFantasyWarriorHUD/Prefabs/ActionBar/_Parts/Button_FantasyWarrior_HotBar_Item04.prefab";
        const string OutPath = "Assets/Resources/" + GemSlotWidget.ResourcePath + ".prefab";

        [MenuItem("Curve-Dash/UI/Build Gem Slot")]
        public static void Build()
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Source);
            if (asset == null) { Debug.LogError($"[GemSlotBuilder] Missing {Source}"); return; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            try
            {
                PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                go.name = "GemSlot";
                foreach (var t in go.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Input_Hotkey") t.gameObject.SetActive(false);
                foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.updateMode = AnimatorUpdateMode.UnscaledTime;
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = Vector3.one;
                rt.localRotation = Quaternion.identity;
                // The layout around it decides its size: no layout components of its own on the root.
                var le = go.GetComponent<LayoutElement>();
                if (le != null) Object.DestroyImmediate(le);
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(OutPath));
                PrefabUtility.SaveAsPrefabAsset(go, OutPath);
                Debug.Log($"[GemSlotBuilder] Saved {OutPath} (size {rt.rect.size})");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
