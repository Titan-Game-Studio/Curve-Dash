using System;
using System.Collections.Generic;
using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Menu buttons on the right edge during a run, one per screen (equipment, character, skills). Replaces the
    /// scene's old inventory / equipment buttons. Hidden outside gameplay and while a loot pick is open.
    /// </summary>
    public class GameMenuUI : MonoBehaviour
    {
        const int SortingOrder = 600; // above the HUD (480), under the screens
        static readonly Color ButtonColor = new Color(0.10f, 0.16f, 0.27f, 1f);

        static GameMenuUI _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (_instance != null) return;
            var go = new GameObject("[GameMenuUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<GameMenuUI>();
        }

        /// <summary>Screens reachable from the menu, top to bottom.</summary>
        static readonly List<(string label, string icon, Func<GameScreen> screen)> Entries = new List<(string, string, Func<GameScreen>)>
        {
            ("Stats", "stats", () => CharacterScreen.Instance),
            ("Gear", "gear", () => EquipmentScreen.Instance),
            ("Skills", "skills", () => SkillsScreen.Instance),
            ("Tree", "tree", () => PassiveTreeScreen.Instance),
            ("Map", "map", () => MapModsScreen.Instance),
        };

        Canvas _canvas;
        RectTransform _column;
        GameStateService _gameState;
        LootOfferService _loot;
        readonly List<GameScreen> _screens = new List<GameScreen>();

        void Awake()
        {
            UIKit.EnsureEventSystem();
            _canvas = UIKit.Canvas(transform, "GameMenuCanvas", SortingOrder);
            // A row of buttons in the top-right corner, inside the safe area (clear of notches).
            var safe = SafeArea.Create(_canvas.transform);
            _column = UIKit.Rect(safe, "Menu", typeof(HorizontalLayoutGroup));
            _column.anchorMin = _column.anchorMax = _column.pivot = new Vector2(1f, 1f);
            _column.anchoredPosition = new Vector2(-20f, -20f);
            _column.sizeDelta = new Vector2(0f, 88f);
            UIKit.Horizontal(_column, 12f, null, false);
            var fitter = _column.gameObject.AddComponent<ContentSizeFitter>();
            fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;

            foreach (var (label, icon, screen) in Entries)
            {
                var get = screen;
                // 88 tall (UI_GUIDE §5) with a Synty icon left of the label; 5 × 184 + gaps fits a 1080-wide portrait screen.
                var b = UIKit.Button(_column, label, ButtonColor, () => Show(get()), 28, 88f);
                UIKit.Size(b, 184f, 88f);
                var sprite = UITheme.Icon(icon);
                if (sprite == null) continue;
                var img = UIKit.Icon(b.transform, sprite, 44f);
                img.GetComponent<LayoutElement>().ignoreLayout = true;
                var irt = img.rectTransform;
                irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(18f, 0f);
                var text = b.GetComponentInChildren<Text>();
                text.rectTransform.offsetMin = new Vector2(64f, 0f); // the label sits right of the icon
            }
            _canvas.enabled = false;
        }

        void Show(GameScreen screen)
        {
            if (screen == null) return;
            foreach (var s in _screens) if (s != screen && s.IsOpen) s.Close();
            if (!_screens.Contains(screen)) _screens.Add(screen);
            screen.Toggle();
        }

        void LateUpdate()
        {
            var c = GameInstaller.GlobalContainer;
            if (_gameState == null && c != null) _gameState = c.TryResolve<GameStateService>();
            if (_loot == null && c != null) _loot = c.TryResolve<LootOfferService>();

            bool playing = _gameState != null && _gameState.HasState && _gameState.Current == GameState.Playing;
            bool show = playing && (_loot == null || _loot.Current == null);
            if (_canvas.enabled != show) _canvas.enabled = show;

            // Leaving gameplay (death, title) closes any open screen.
            if (!playing) foreach (var s in _screens) if (s.IsOpen) s.Close();
        }
    }
}
