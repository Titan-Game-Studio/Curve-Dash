using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Skill bar HUD: one icon per active skill gem socketed in the player's gear (<see cref="PlayerView.GetSocketedActiveSkills"/>),
    /// each with a PoE-style radial cooldown sweep and seconds countdown read from <see cref="SkillCooldownTracker"/>.
    /// Self-instantiating; rebuilds when the socketed skills change.
    /// </summary>
    public class ActionbarCooldownUI : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (GameHud.Available || FindAnyObjectByType<ActionbarCooldownUI>() != null) return; // replaced by the Synty HUD
            var go = new GameObject("[SkillBarHUD]");
            DontDestroyOnLoad(go);
            go.AddComponent<ActionbarCooldownUI>();
        }

        private sealed class Cell
        {
            public AbilityData Ability;
            public GameObject Root;
            public Image Radial;
            public Text Countdown;
        }

        private Font _font;
        private Sprite _whiteSprite;
        private RectTransform _bar;
        private readonly List<Cell> _cells = new List<Cell>();
        private PlayerView _player;
        private bool _dirty = true;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            var tex = Texture2D.whiteTexture;
            _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            BuildCanvas();
        }

        private void OnDestroy()
        {
            if (_player != null) _player.SocketedSkillsChanged -= MarkDirty;
        }

        private void MarkDirty() => _dirty = true;

        private void LateUpdate()
        {
            if (_player == null)
            {
                _player = FindAnyObjectByType<PlayerView>();
                if (_player == null) { if (_cells.Count > 0) Rebuild(null); return; }
                _player.SocketedSkillsChanged += MarkDirty;
                _dirty = true;
            }

            if (_dirty) { _dirty = false; Rebuild(_player.GetSocketedActiveSkills()); }

            foreach (var cell in _cells)
            {
                float fraction = 0f, remaining = 0f;
                if (cell.Ability != null) SkillCooldownTracker.TryGetByItemName(cell.Ability.AbilityName, out fraction, out remaining);
                bool show = fraction > 0f;
                cell.Radial.gameObject.SetActive(show);
                cell.Countdown.gameObject.SetActive(show);
                if (!show) continue;
                cell.Radial.fillAmount = fraction;
                cell.Countdown.text = remaining >= 1f ? remaining.ToString("0") : remaining.ToString("0.0");
            }
        }

        private void Rebuild(List<AbilityData> skills)
        {
            foreach (var c in _cells) if (c.Root != null) Destroy(c.Root);
            _cells.Clear();
            if (skills == null) return;
            foreach (var ability in skills) _cells.Add(CreateCell(ability));
        }

        private void BuildCanvas()
        {
            var canvasGO = new GameObject("SkillBarCanvas", typeof(Canvas), typeof(CanvasScaler));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 500;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            var bar = new GameObject("Bar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bar.transform.SetParent(canvasGO.transform, false);
            _bar = (RectTransform)bar.transform;
            _bar.anchorMin = _bar.anchorMax = new Vector2(0.5f, 0f);
            _bar.pivot = new Vector2(0.5f, 0f);
            _bar.anchoredPosition = new Vector2(0f, 40f);
            _bar.sizeDelta = new Vector2(900f, 110f);
            var hl = bar.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 12f; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = false; hl.childControlHeight = false; hl.childForceExpandWidth = false;
        }

        private Cell CreateCell(AbilityData ability)
        {
            var root = new GameObject(ability != null ? ability.AbilityName : "Skill", typeof(RectTransform), typeof(Image));
            root.transform.SetParent(_bar, false);
            ((RectTransform)root.transform).sizeDelta = new Vector2(96f, 96f);
            var bg = root.GetComponent<Image>();
            bg.color = new Color(0f, 0f, 0f, 0.55f);
            bg.raycastTarget = false;

            var icon = Stretch(new GameObject("Icon", typeof(RectTransform), typeof(Image)), root.transform, 6f).GetComponent<Image>();
            icon.sprite = ability != null ? ability.Icon : null;
            icon.enabled = icon.sprite != null;
            icon.preserveAspect = true; icon.raycastTarget = false;

            var radial = Stretch(new GameObject("CooldownRadial", typeof(RectTransform), typeof(Image)), root.transform, 0f).GetComponent<Image>();
            radial.sprite = _whiteSprite;
            radial.type = Image.Type.Filled;
            radial.fillMethod = Image.FillMethod.Radial360;
            radial.fillOrigin = (int)Image.Origin360.Top;
            radial.fillClockwise = true;
            radial.color = new Color(0f, 0f, 0f, 0.62f);
            radial.raycastTarget = false;

            var text = Stretch(new GameObject("CooldownText", typeof(RectTransform), typeof(Text)), root.transform, 0f).GetComponent<Text>();
            text.font = _font; text.alignment = TextAnchor.MiddleCenter; text.color = Color.white; text.fontStyle = FontStyle.Bold;
            text.resizeTextForBestFit = true; text.resizeTextMinSize = 8; text.resizeTextMaxSize = 28;
            text.raycastTarget = false; text.supportRichText = false;

            return new Cell { Ability = ability, Root = root, Radial = radial, Countdown = text };
        }

        private static GameObject Stretch(GameObject go, Transform parent, float inset)
        {
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(inset, inset); rt.offsetMax = new Vector2(-inset, -inset);
            return go;
        }
    }
}
