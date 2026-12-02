using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash.EditorTools
{
    /// <summary>
    /// Assembles the in-game HUD prefab (<c>Assets/Resources/UI/GameHud.prefab</c>) from Synty Fantasy Warrior HUD
    /// parts and adds <see cref="GameHud"/>, which binds them at runtime. Re-run after changing the layout here.
    /// </summary>
    public static class GameHudBuilder
    {
        const string Synty = "Assets/Synty/InterfaceFantasyWarriorHUD/Prefabs/";
        const string OutPath = "Assets/Resources/UI/GameHud.prefab";

        [MenuItem("Curve-Dash/UI/Build Game HUD")]
        public static void Build()
        {
            var root = new GameObject("GameHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 480; // under popups / inventory, above the world
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1080f, 1920f);
                scaler.matchWidthOrHeight = 0.5f;

                var content = new GameObject("Content", typeof(RectTransform));
                var crt = (RectTransform)content.transform;
                crt.SetParent(root.transform, false);
                crt.anchorMin = Vector2.zero;
                crt.anchorMax = Vector2.one;
                crt.offsetMin = crt.offsetMax = Vector2.zero;

                // Bottom: life / mana vials, XP bar, skill bar.
                var bar = Place("ActionBar/HUD_FantasyWarrior_ARPGBar05", "ARPGBar", crt,
                    new Vector2(0.5f, 0f), new Vector2(0f, 40f), 0.8f); // ~1330 wide with the vials
                var xpLabel = bar.transform.Find("XPBar/Label_XP")?.GetComponent<TMP_Text>();
                AddVialLabel(bar.transform, "Container_Left/HUD_Container", xpLabel);
                AddVialLabel(bar.transform, "Container_Right/HUD_Container", xpLabel);

                // Top left: act / wave objectives. Top centre: boss bar.
                Place("Objectives_Story_Location/HUD_FantasyWarrior_Objectives01", "Objectives", crt,
                    new Vector2(0f, 1f), new Vector2(30f, -260f), 0.5f); // below the player panel
                Place("NPC_HealthBars_EnemyData/HUD_FantasyWarrior_Event_BossBar01", "BossBar", crt,
                    new Vector2(0.5f, 1f), new Vector2(0f, -560f), 0.95f); // below the objectives

                // Centre: wave banner and level-up popup.
                var banner = Place("Objectives_Story_Location/HUD_FantasyWarrior_Event_NewLocation01", "Banner", crt,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 380f), 0.8f);
                banner.AddComponent<CanvasGroup>();
                var bannerLayout = banner.GetComponent<VerticalLayoutGroup>();
                if (bannerLayout != null) bannerLayout.childAlignment = TextAnchor.MiddleCenter;
                foreach (var t in banner.GetComponentsInChildren<TMP_Text>(true)) t.alignment = TextAlignmentOptions.Center;
                Place("Popups_Notifications/HUD_FantasyWarrior_Event_LevelUp01", "LevelUp", crt,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 120f), 0.7f);

                // The HUD never takes input: let taps through to the game and the inventory button.
                foreach (var g in root.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                ReplaceMissingShaders(root);
                if (xpLabel != null) xpLabel.textWrappingMode = TextWrappingModes.NoWrap;

                root.AddComponent<GameHud>();

                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(OutPath));
                PrefabUtility.SaveAsPrefabAsset(root, OutPath);
                Debug.Log($"[GameHudBuilder] Saved {OutPath}");
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static GameObject Place(string prefab, string name, RectTransform parent, Vector2 anchor, Vector2 pos, float scale)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Synty + prefab + ".prefab");
            if (asset == null) throw new System.Exception($"Missing Synty prefab {prefab}");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = anchor;
            rt.pivot = anchor;
            rt.anchoredPosition = pos;
            rt.localScale = Vector3.one * scale;
            return go;
        }

        const string MaterialDir = "Assets/Art/UI/Materials/";

        /// <summary>
        /// The pack's Additive / Multiply HUD materials point at shaders that were not imported (they render
        /// magenta). Swap them for equivalents on our own <c>CurveDash/UI/Blend</c> shader.
        /// </summary>
        static void ReplaceMissingShaders(GameObject root)
        {
            Material additive = null, alpha = null;
            foreach (var g in root.GetComponentsInChildren<Graphic>(true))
            {
                var m = g.material;
                if (m == null || m.shader == null || m.shader.isSupported) continue;
                if (m.name.Contains("Additive"))
                    g.material = additive ??= BlendMaterial("MAT_HUD_Additive", UnityEngine.Rendering.BlendMode.SrcAlpha, UnityEngine.Rendering.BlendMode.One);
                else
                    g.material = alpha ??= BlendMaterial("MAT_HUD_AlphaBlend", UnityEngine.Rendering.BlendMode.SrcAlpha, UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            }
        }

        static Material BlendMaterial(string name, UnityEngine.Rendering.BlendMode src, UnityEngine.Rendering.BlendMode dst)
        {
            string path = MaterialDir + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                var shader = Shader.Find("CurveDash/UI/Blend");
                if (shader == null) throw new System.Exception("Shader CurveDash/UI/Blend not found");
                System.IO.Directory.CreateDirectory(MaterialDir);
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.SetFloat("_SrcBlend", (float)src);
            mat.SetFloat("_DstBlend", (float)dst);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static void AddVialLabel(Transform bar, string containerPath, TMP_Text template)
        {
            var container = bar.Find(containerPath);
            if (container == null || template == null) return;
            var label = Object.Instantiate(template.gameObject, container, false);
            label.name = "Label_Value";
            var rt = (RectTransform)label.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(230f, 110f);
            rt.localScale = Vector3.one;
            var tmp = label.GetComponent<TMP_Text>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableAutoSizing = false;
            tmp.fontSize = 34f;
            tmp.richText = true;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = "0/0";
        }
    }
}
