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

        const string ThemePath = "Assets/Resources/UI/UITheme.asset";
        const string SyntySprites = "Assets/Synty/InterfaceFantasyWarriorHUD/Sprites/";
        const string SyntyFonts = "Assets/Synty/InterfaceFantasyWarriorHUD/Fonts/";

        /// <summary>Creates / refreshes the <see cref="UIThemeData"/> used by the code-built panels.</summary>
        [MenuItem("Curve-Dash/UI/Build UI Theme")]
        public static void BuildTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<UIThemeData>(ThemePath);
            if (theme == null)
            {
                theme = ScriptableObject.CreateInstance<UIThemeData>();
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(ThemePath));
                AssetDatabase.CreateAsset(theme, ThemePath);
            }
            theme.BodyFont = AssetDatabase.LoadAssetAtPath<Font>(SyntyFonts + "Texturina/Texturina_18pt-SemiBold.ttf");
            theme.HeaderFont = AssetDatabase.LoadAssetAtPath<Font>(SyntyFonts + "Grenze/Grenze-SemiBold.ttf");
            theme.HeaderTmpFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(SyntyFonts + "Grenze/Grenze-SemiBold SDF.asset");
            theme.Panel = AssetDatabase.LoadAssetAtPath<Sprite>(SyntySprites + "HUD/SPR_HUD_FantasyWarrior_Box_Medium_Gradient01.png");
            // Gold frames of the ARPGBar02 skill bar, so panels match the HUD.
            theme.Frame = AssetDatabase.LoadAssetAtPath<Sprite>(SyntySprites + "FantasyWarrior/SPR_FantasyWarrior_Frame_Box15.png");
            theme.Slot = AssetDatabase.LoadAssetAtPath<Sprite>(SyntySprites + "FantasyWarrior/SPR_FantasyWarrior_Frame_Box18_Variant02.png");
            var icons = new System.Collections.Generic.List<UIThemeData.NamedSprite>();
            foreach (var (key, path) in IconPaths)
            {
                var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(SyntySprites + path + "_Clean.png");
                if (sprite == null) { Debug.LogWarning($"[GameHudBuilder] Missing icon {path}"); continue; }
                icons.Add(new UIThemeData.NamedSprite { Key = key, Sprite = sprite });
            }
            theme.Icons = icons.ToArray();
            EditorUtility.SetDirty(theme);
            AssetDatabase.SaveAssets();
            Debug.Log($"[GameHudBuilder] UI theme saved ({theme.Icons.Length} icons): fonts {theme.BodyFont != null}/{theme.HeaderFont != null}, " +
                      $"sprites {theme.Panel != null}/{theme.Frame != null}/{theme.Slot != null}");
        }

        /// <summary>Icon keys for <see cref="UITheme.Icon"/> → Synty sprite (without "_Clean.png"). UI_GUIDE §6b.</summary>
        static readonly (string key, string path)[] IconPaths =
        {
            // Attributes and pools
            ("strength", "Icons_Stats/ICON_FantasyWarrior_Stat_Strength01"),
            ("dexterity", "Icons_Stats/ICON_FantasyWarrior_Stat_Speed01"),
            ("intelligence", "Icons_Stats/ICON_FantasyWarrior_Stat_Mind01"),
            ("life", "Icons_Stats/ICON_FantasyWarrior_Stat_Health01"),
            ("mana", "Icons_Stats/ICON_FantasyWarrior_Stat_Magic01"),
            ("energyshield", "Icons_Status/ICON_FantasyWarrior_Status_FortifiedHealth01"),
            // Damage types
            ("fire", "Icons_Elements/ICON_FantasyWarrior_Element_Fire01"),
            ("cold", "Icons_Elements/ICON_FantasyWarrior_Element_Ice01"),
            ("lightning", "Icons_Map/ICON_FantasyWarrior_Map_Lightning01"),
            ("chaos", "Icons_Status/ICON_FantasyWarrior_Status_Poisoned01"),
            ("physical", "Icons_Status/ICON_FantasyWarrior_Status_Attack01"),
            // Offence / defence rows
            ("damage", "Icons_Status/ICON_FantasyWarrior_Status_Attack01"),
            ("critical", "Icons_Status/ICON_FantasyWarrior_Status_Critical01"),
            ("speed", "Icons_Status/ICON_FantasyWarrior_Status_SpeedUp01"),
            ("accuracy", "Icons_Stats/ICON_FantasyWarrior_Stat_Accuracy01"),
            ("armour", "Icons_Status/ICON_FantasyWarrior_Status_Armour01"),
            ("evasion", "Icons_Stats/ICON_FantasyWarrior_Stat_Speed02"),
            ("block", "Icons_Status/ICON_FantasyWarrior_Status_Defense01"),
            ("defence", "Icons_Status/ICON_FantasyWarrior_Status_FortifiedDefense01"),
            ("time", "Icons_Status/ICON_FantasyWarrior_Status_Time01"),
            ("xp", "Icons_Status/ICON_FantasyWarrior_Status_XP01"),
            // Map, menus, states
            ("monster", "Icons_Map/ICON_FantasyWarrior_Map_Skull01"),
            ("reward", "Icons_Map/ICON_FantasyWarrior_Map_Treasure01"),
            ("chosen", "Icons_Map/ICON_FantasyWarrior_Map_Star01"),
            ("lock", "Icons_Map/ICON_FantasyWarrior_Map_Lock01"),
            ("map", "Icons_Map/ICON_FantasyWarrior_Map_Flag01"),
            ("stats", "Icons_Stats/ICON_FantasyWarrior_Stat_Strength02"),
            ("gear", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Armor01"),
            ("skills", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Spellbooks01"),
            ("tree", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Plants01"),
            // Item types (fallback when an item has no icon of its own)
            ("item", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Items01"),
            ("sword", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Swords01"),
            ("axe", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Axes01"),
            ("mace", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Maces01"),
            ("dagger", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Daggers01"),
            ("staff", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Staves01"),
            ("bow", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Bows01"),
            ("quiver", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Arrows01"),
            ("shield", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Shields01"),
            ("helmet", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Helmets01"),
            ("armor", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Armor01"),
            ("ring", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Rings01"),
            ("amulet", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Necklaces01"),
            ("flask", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Potions01"),
            ("gem", "Icons_Inventory/ICON_FantasyWarrior_Inventory_Magic01"),
        };

        [MenuItem("Curve-Dash/UI/Build Game HUD")]
        public static void Build()
        {
            BuildTheme();
            var root = new GameObject("GameHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            try
            {
                var canvas = root.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = 480; // under popups / inventory, above the world
                var scaler = root.GetComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
                scaler.matchWidthOrHeight = 0.5f;

                // Gameplay HUD follows the safe area (notch / punch-hole phones); title and results stay full screen.
                var content = new GameObject("Content", typeof(RectTransform), typeof(SafeArea));
                var crt = (RectTransform)content.transform;
                crt.SetParent(root.transform, false);
                crt.anchorMin = Vector2.zero;
                crt.anchorMax = Vector2.one;
                crt.offsetMin = crt.offsetMax = Vector2.zero;

                // Bottom: life / mana vials, XP bar, skill bar.
                // ARPGBar02: life / mana globes, two stone dwarves, six skill slots under the XP bar.
                var bar = Place("ActionBar/HUD_FantasyWarrior_ARPGBar02", "ARPGBar", crt,
                    new Vector2(0.5f, 0f), new Vector2(0f, 48f), BarScale); // ~800 wide; raised so the ATK / AUTO tags clear the edge
                var xpLabel = bar.transform.Find("XPBar/Label_XP")?.GetComponent<TMP_Text>();
                AddVialLabel(bar.transform, "Container_Left/HUD_Container", xpLabel);
                AddVialLabel(bar.transform, "Container_Right/HUD_Container", xpLabel);
                BuildFlaskBar(crt, bar.transform);

                // Top left: act / wave objectives. Top centre: boss bar.
                Place("Objectives_Story_Location/HUD_FantasyWarrior_Objectives01", "Objectives", crt,
                    new Vector2(0f, 1f), new Vector2(24f, -195f), 0.5f); // right under the player panel
                Place("NPC_HealthBars_EnemyData/HUD_FantasyWarrior_Event_BossBar01", "BossBar", crt,
                    new Vector2(0.5f, 1f), new Vector2(0f, -40f), 0.8f); // top centre

                // Centre: wave banner and level-up popup.
                var banner = Place("Objectives_Story_Location/HUD_FantasyWarrior_Event_NewLocation01", "Banner", crt,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 230f), 0.7f);
                banner.AddComponent<CanvasGroup>();
                var bannerLayout = banner.GetComponent<VerticalLayoutGroup>();
                if (bannerLayout != null) bannerLayout.childAlignment = TextAnchor.MiddleCenter;
                foreach (var t in banner.GetComponentsInChildren<TMP_Text>(true)) t.alignment = TextAlignmentOptions.Center;
                Place("Popups_Notifications/HUD_FantasyWarrior_Event_LevelUp01", "LevelUp", crt,
                    new Vector2(0.5f, 0.5f), new Vector2(0f, 80f), 0.6f);

                BuildTitle(root.transform);
                BuildGameOver(root.transform);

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

        const float BarScale = 0.46f;
        const int FlaskSlots = 3;
        const float FlaskBarScale = 0.4f;

        /// <summary>
        /// Flask bar centred just above the skill bar (fits portrait phones too): Synty HotBar01 (square slots with the hotkey number
        /// under each) cut down to three slots. Each slot gets a dark radial overlay over its icon for missing charges.
        /// </summary>
        static void BuildFlaskBar(RectTransform parent, Transform bar)
        {
            var go = Place("ActionBar/HUD_FantasyWarrior_HotBar01", "FlaskBar", parent,
                new Vector2(0.5f, 0f), new Vector2(0f, 206f), FlaskBarScale); // centred just above the skill bar
            var slots = go.transform.Find("ActionBar");
            int kept = 0;
            for (int i = 0; i < slots.childCount; i++)
            {
                var c = slots.GetChild(i);
                if (kept >= FlaskSlots) { c.gameObject.SetActive(false); continue; }
                c.name = "Flask_0" + kept;
                kept++;
                var icon = FindDeep(c, "ICON") as RectTransform;
                if (icon == null) continue;
                // Over the icon (same rect), under the hotkey.
                var charge = new GameObject("Charge", typeof(RectTransform), typeof(Image));
                var crt = (RectTransform)charge.transform;
                crt.SetParent(icon.parent, false);
                crt.SetSiblingIndex(icon.GetSiblingIndex() + 1);
                crt.anchorMin = icon.anchorMin;
                crt.anchorMax = icon.anchorMax;
                crt.pivot = icon.pivot;
                crt.anchoredPosition = icon.anchoredPosition;
                crt.sizeDelta = icon.sizeDelta;
                crt.localScale = icon.localScale;
                var img = charge.GetComponent<Image>();
                img.color = new Color(0f, 0f, 0f, 0.62f);
                img.type = Image.Type.Filled;
                img.fillMethod = Image.FillMethod.Radial360;
                img.fillOrigin = (int)Image.Origin360.Top;
                img.fillClockwise = false;
                img.fillAmount = 0f;
            }
            // Destroy the spare slots after the loop (destroying while iterating skips children).
            for (int i = slots.childCount - 1; i >= 0; i--)
                if (!slots.GetChild(i).gameObject.activeSelf) Object.DestroyImmediate(slots.GetChild(i).gameObject);
            var shadow = go.transform.Find("SPR_Shadow");
            if (shadow != null) shadow.gameObject.SetActive(false);
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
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

        // ------------------------------------------------------------------ title / results screens

        static void BuildTitle(Transform canvas)
        {
            var screen = Screen(canvas, "Title");
            PlaceStretched("FullscreenOverlays/HUD_FantasyWarrior_Background_Dark", "Background", screen);

            var title = Place("Objectives_Story_Location/Screen_FantasyWarrior_ChapterTitle01", "Logo", screen,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 220f), 0.4f);
            // The prefab expects a full-screen parent (block anchored top-left); centre it and keep it static.
            var block = (RectTransform)title.transform.Find("ChapterTitle");
            if (block != null)
            {
                block.anchorMin = block.anchorMax = block.pivot = new Vector2(0.5f, 0.5f);
                block.anchoredPosition = Vector2.zero;
            }
            Freeze(title);
            foreach (var t in title.GetComponentsInChildren<TMP_Text>(true)) t.alignment = TextAlignmentOptions.Center;
            SetText(title.transform, "Label_ChapterNumber", "Idle Action RPG");
            SetText(title.transform, "Label_ChapterName", "CURVE DASH");
            var subtitle = FindText(title.transform, "Label_ChapterNumber");

            Label(screen, "Label_Info", subtitle, new Vector2(0f, 20f), new Vector2(900f, 80f), 44f, "Character level 1");
            Prompt(screen, "Tap to start", new Vector2(0f, -300f));
        }

        static void BuildGameOver(Transform canvas)
        {
            var screen = Screen(canvas, "GameOver");
            PlaceStretched("FullscreenOverlays/HUD_FantasyWarrior_Background_Dark", "Background", screen);

            var banner = Place("Timed/HUD_FantasyWarrior_Event_TimeUp01", "Banner", screen,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 280f), 0.45f);
            Freeze(banner);
            SetText(banner.transform, "Label_TimeUp", "YOU DIED");

            var template = FindText(banner.transform, "Label_TimeUp");
            Label(screen, "Label_Summary", template, new Vector2(0f, -20f), new Vector2(900f, 360f), 44f,
                "Act 1  ·  Wave 1/10\nMonster level 1\nCharacter level 1\nScore 0");
            Prompt(screen, "Tap to try again", new Vector2(0f, -330f));
        }

        /// <summary>Turns off a part's intro animator and makes every faded group fully visible.</summary>
        static void Freeze(GameObject go)
        {
            foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;
            foreach (var g in go.GetComponentsInChildren<CanvasGroup>(true)) g.alpha = 1f;
        }

        static RectTransform Screen(Transform canvas, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = (RectTransform)go.transform;
            rt.SetParent(canvas, false);
            Stretch(rt);
            return rt;
        }

        static void PlaceStretched(string prefab, string name, RectTransform parent)
        {
            var go = Place(prefab, name, parent, new Vector2(0.5f, 0.5f), Vector2.zero, 1f);
            Stretch((RectTransform)go.transform);
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
        }

        /// <summary>The context prompt box with its key icon hidden, used as a "tap" hint.</summary>
        static void Prompt(RectTransform parent, string text, Vector2 pos)
        {
            var go = Place("Input_Interactions/HUD_FantasyWarrior_Interact_ContextSensitive01", "Prompt", parent,
                new Vector2(0.5f, 0.5f), pos, 1.6f);
            var key = go.transform.Find("Content/Input_Action/Input_KeyButton");
            if (key != null) key.gameObject.SetActive(false);
            // The box grows with its text from a left pivot; grow it from the centre instead.
            var content = (RectTransform)go.transform.Find("Content");
            if (content != null)
            {
                content.anchorMin = new Vector2(0.5f, content.anchorMin.y);
                content.anchorMax = new Vector2(0.5f, content.anchorMax.y);
                content.pivot = new Vector2(0.5f, content.pivot.y);
                content.anchoredPosition = new Vector2(0f, content.anchoredPosition.y);
            }
            SetText(go.transform, "Label_Action", text);
        }

        static void Label(RectTransform parent, string name, TMP_Text template, Vector2 pos, Vector2 size, float fontSize, string text)
        {
            if (template == null) return;
            var go = Object.Instantiate(template.gameObject, parent, false);
            go.name = name;
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            rt.localScale = Vector3.one;
            var tmp = go.GetComponent<TMP_Text>();
            tmp.enableAutoSizing = false;
            tmp.fontSize = fontSize;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.text = text;
        }

        static TMP_Text FindText(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                if (t.name == name) return t;
            return null;
        }

        static void SetText(Transform root, string name, string text)
        {
            var t = FindText(root, name);
            if (t != null) t.text = text;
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
