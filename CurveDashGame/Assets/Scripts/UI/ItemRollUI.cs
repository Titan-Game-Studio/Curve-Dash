using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using DevionGames.InventorySystem;

namespace STG.CurveDash
{
    /// <summary>
    /// PoE-style "Roll" crafting popup. Opened from the item context menu (<see cref="ItemActionSheet"/>)
    /// for a bag equipment item. The four crafting orbs are shown as an action-bar-style horizontal strip
    /// of icon slots (orb icon + owned count); orbs that don't apply to the item's rarity are greyed out.
    /// Tapping an eligible orb spends it and re-rolls the item via <see cref="ItemRollService"/>, then shows
    /// the result in Devion's own item tooltip (the same detail window used elsewhere) rather than a
    /// bespoke panel. The strip stays up so the player can keep rolling. Self-instantiating.
    /// </summary>
    public class ItemRollUI : MonoBehaviour
    {
        private static ItemRollUI _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null) return;
            var go = new GameObject("[ItemRollUI]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ItemRollUI>();
        }

        /// <summary>Opens the roll popup for a bag item (no-op if the item can't be rolled).</summary>
        public static void OpenFor(Item item, ItemSlot slot)
        {
            if (_instance == null || !ItemRollService.CanRoll(item)) return;
            _instance.Open(item as CurveDashEquipmentAdapter, slot);
        }

        private Font _font;
        private GameObject _root;
        private RectTransform _panel;   // the context-menu box (positioned above the rolled item)
        private Image _panelImg;        // its translucent background
        private Image _panelBorderImg;  // a standout outline around the panel
        private RectTransform _bar;     // horizontal strip that holds the currency slots
        private Text _hint;             // transient message (e.g. roll failure reason)

        private CurveDashEquipmentAdapter _item;
        private ItemSlot _slot;
        private bool _changed;          // whether any roll happened (so we repaint the slot on close)
        private bool _detailShown;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("Arial.ttf");
            EnsureEventSystem();
            BuildUI();
            ShowRoot(false);
        }

        // ---------------------------------------------------------------- flow

        private void Open(CurveDashEquipmentAdapter item, ItemSlot slot)
        {
            if (item == null) return;
            _item = item;
            _slot = slot;
            _changed = false;
            ShowRoot(true);
            RebuildBar(null);
            PositionAboveSlot();  // pop up directly over the rolled item, overlaying the bag UI
            ShowDetail();         // show Devion's detail window alongside the bar from the start
        }

        // Places the context menu just above the rolled item's slot (centred on it, clamped on screen;
        // flips below the slot when there isn't room above). Overlays the inventory UI via our canvas order.
        private void PositionAboveSlot()
        {
            if (_panel == null || _slot == null) return;
            var canvas = _panel.GetComponentInParent<Canvas>();
            var slotRT = _slot.transform as RectTransform;
            if (canvas == null || slotRT == null) return;

            LayoutRebuilder.ForceRebuildLayoutImmediate(_panel);

            // Our canvas is ScreenSpaceOverlay; the slot may live on a different (camera) canvas.
            var ourCam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            var slotCanvas = _slot.GetComponentInParent<Canvas>();
            var slotCam = (slotCanvas != null && slotCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? slotCanvas.worldCamera : null;
            float scale = canvas.scaleFactor <= 0f ? 1f : canvas.scaleFactor;

            var corners = new Vector3[4];
            slotRT.GetWorldCorners(corners); // 0=BL, 1=TL, 2=TR, 3=BR
            Vector2 bl = RectTransformUtility.WorldToScreenPoint(slotCam, corners[0]);
            Vector2 tr = RectTransformUtility.WorldToScreenPoint(slotCam, corners[2]);
            float slotCenterX = (bl.x + tr.x) * 0.5f;
            float slotTopY = Mathf.Max(bl.y, tr.y);
            float slotBottomY = Mathf.Min(bl.y, tr.y);

            Vector2 panelSize = _panel.rect.size * scale; // canvas units -> screen pixels
            const float gap = 14f, edge = 10f;

            // Pivot is bottom-centre: park it a small gap above the slot's top edge.
            float x = Mathf.Clamp(slotCenterX, panelSize.x * 0.5f + edge, Screen.width - panelSize.x * 0.5f - edge);
            float y = slotTopY + gap;
            if (y + panelSize.y > Screen.height - edge)          // not enough room above -> drop below the slot
                y = slotBottomY - gap - panelSize.y;
            y = Mathf.Clamp(y, edge, Screen.height - panelSize.y - edge);

            var canvasRT = canvas.transform as RectTransform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, new Vector2(x, y), ourCam, out var lp))
                _panel.anchoredPosition = lp;
        }

        private void Close()
        {
            HideDetail();
            // Repaint the source slot so its rarity colour / name reflect any roll.
            if (_changed && _slot != null) _slot.ObservedItem = _slot.ObservedItem;
            ShowRoot(false);
            _item = null;
            _slot = null;
        }

        private void DoRoll(ItemRollService.RollCurrency c)
        {
            var result = ItemRollService.Roll(_item, c);
            if (result.Success)
            {
                _changed = true;
                RebuildBar(null);          // refresh counts / eligibility / title rarity
                ShowDetail();              // Devion's own detail window shows the new stats
            }
            else
            {
                RebuildBar(result.Message); // keep the strip, show why it didn't roll
            }
        }

        // ---------------------------------------------------------------- currency strip (action-bar style)

        private void RebuildBar(string message)
        {
            ClearBar();
            if (_item == null) { Close(); return; }

            // Rounded translucent backdrop + standout border (sprites only resolvable once Devion's UI is live).
            if (_panelImg != null && _panelImg.sprite == null && BgSprite != null)
            { _panelImg.sprite = BgSprite; _panelImg.type = Image.Type.Sliced; }
            if (_panelBorderImg != null && _panelBorderImg.sprite == null && OutlineSprite != null)
            {
                _panelBorderImg.sprite = OutlineSprite;
                _panelBorderImg.type = Image.Type.Sliced;
                _panelBorderImg.pixelsPerUnitMultiplier = 0.5f;           // thicker stroke so all 4 edges read clearly
                _panelBorderImg.color = new Color(1f, 0.84f, 0.40f, 1f);  // solid warm gold edge so the menu pops
            }

            foreach (ItemRollService.RollCurrency c in System.Enum.GetValues(typeof(ItemRollService.RollCurrency)))
                AddCurrencySlot(c);

            _hint.text = string.IsNullOrEmpty(message) ? "" : $"<color=#c98a8a>{EscapeRich(message)}</color>";
            _hint.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        // One orb cell, built to match the action-bar look but fully self-contained (no Devion Slot clone,
        // so every cell is identical): a full-cell rounded dark background ("icon bg"), the orb icon, a
        // full-cell dashed rounded outline (Devion's "Rounded Square Dotted Outline" sprite) and an owned-
        // count badge. Eligible orbs roll on tap; ineligible ones are dimmed but stay tappable to explain why.
        private void AddCurrencySlot(ItemRollService.RollCurrency c)
        {
            var type = ItemRollService.ToCurrencyType(c);
            int count = ItemRollService.CountCurrency(type);
            bool eligible = ItemRollService.IsEligible(_item, c, out string reason);

            // Cell root = full-cell dark rounded background + button + dim group.
            var cell = new GameObject("Orb", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button), typeof(LayoutElement));
            cell.transform.SetParent(_bar, false);
            var le = cell.GetComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = 116f;
            le.minWidth = le.minHeight = 116f;
            var bg = cell.GetComponent<Image>();
            if (BgSprite != null) { bg.sprite = BgSprite; bg.type = Image.Type.Sliced; }
            bg.color = new Color(0f, 0f, 0f, 0.5f); // icon background, fills the whole cell
            bg.raycastTarget = true;

            // Orb icon — slightly inset so it sits inside the dashed frame.
            var iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            var irt = (RectTransform)iconGO.transform;
            irt.SetParent(cell.transform, false);
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(9f, 9f); irt.offsetMax = new Vector2(-9f, -9f);
            var icon = iconGO.GetComponent<Image>();
            icon.raycastTarget = false; icon.preserveAspect = true;
            var sprite = ItemRollService.GetCurrencyIcon(type);
            icon.sprite = sprite; icon.enabled = sprite != null;

            // Dashed outline — inset a few px inside the cell so the dashes aren't clipped at the edges.
            var outGO = new GameObject("DashOutline", typeof(RectTransform), typeof(Image));
            var ort = (RectTransform)outGO.transform;
            ort.SetParent(cell.transform, false);
            ort.anchorMin = Vector2.zero; ort.anchorMax = Vector2.one;
            ort.offsetMin = new Vector2(4f, 4f); ort.offsetMax = new Vector2(-4f, -4f);
            var outImg = outGO.GetComponent<Image>();
            outImg.raycastTarget = false;
            if (DashSprite != null) { outImg.sprite = DashSprite; outImg.type = Image.Type.Sliced; outImg.color = Color.white; }
            else outImg.color = new Color(1f, 1f, 1f, 0f); // no dashed sprite found -> draw nothing (avoid a white box)

            // Owned-count badge, bottom-right.
            AddCountBadge(cell, count);

            // Dim ineligible orbs; keep them tappable so a tap can explain why they can't be used.
            var cg = cell.GetComponent<CanvasGroup>();
            cg.alpha = eligible ? 1f : 0.4f; cg.interactable = true; cg.blocksRaycasts = true;

            var btn = cell.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            var cc = c; bool ce = eligible; string cr = reason;
            string cname = ItemRollService.DisplayName(c).Replace("Orb of ", "").Replace(" Orb", "");
            btn.onClick.AddListener(() =>
            {
                if (ce) DoRoll(cc);
                else
                {
                    _hint.text = $"<color=#ffe9b0>{cname}</color> <color=#c98a8a>— {cr}</color>";
                    _hint.gameObject.SetActive(true);
                }
            });
        }

        private void AddCountBadge(GameObject slotGO, int count)
        {
            var badgeGO = new GameObject("Count", typeof(RectTransform), typeof(Text), typeof(Outline));
            var brt = (RectTransform)badgeGO.transform;
            brt.SetParent(slotGO.transform, false);
            brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one;
            brt.offsetMin = new Vector2(0f, 3f); brt.offsetMax = new Vector2(-6f, 0f);
            var badge = badgeGO.GetComponent<Text>();
            badge.font = _font; badge.fontSize = 26; badge.fontStyle = FontStyle.Bold;
            badge.alignment = TextAnchor.LowerRight; badge.raycastTarget = false;
            badge.color = count > 0 ? Color.white : new Color(1f, 0.55f, 0.55f, 1f);
            badge.text = count.ToString();
            var o = badgeGO.GetComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f); o.effectDistance = new Vector2(1.2f, -1.2f);
        }

        // ---------------------------------------------------------------- shared slot sprites (Devion Flat GUI)

        private Sprite _bgSprite;      // "Rounded Square"
        private Sprite _dashSprite;    // "Rounded Square Dotted Outline"
        private Sprite _outlineSprite; // "Rounded Square Outline" (solid — used for the panel's standout border)

        private Sprite BgSprite { get { ResolveSprites(); return _bgSprite; } }
        private Sprite DashSprite { get { ResolveSprites(); return _dashSprite; } }
        private Sprite OutlineSprite { get { ResolveSprites(); return _outlineSprite; } }

        // Grabs the rounded-square background + dashed/solid outline sprites from whatever's already loaded
        // (they are in use by Devion's slots at runtime). Re-resolves until the dashed sprite is found.
        private void ResolveSprites()
        {
            if (_dashSprite != null && _bgSprite != null && _outlineSprite != null) return;
            foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (s == null) continue;
                if (s.name == "Rounded Square Dotted Outline") _dashSprite = s;
                else if (s.name == "Rounded Square Outline") { if (_outlineSprite == null) _outlineSprite = s; }
                else if (_bgSprite == null && s.name == "Rounded Square") _bgSprite = s;
                if (_dashSprite != null && _bgSprite != null && _outlineSprite != null) break;
            }
        }

        // ---------------------------------------------------------------- Devion detail tooltip (result)

        private void ShowDetail()
        {
            var tt = InventoryManager.UI != null ? InventoryManager.UI.tooltip : null;
            if (tt == null || _item == null) return;

            DisableFollow(tt);
            string title = DevionGames.UnityTools.ColorString(_item.DisplayName, _item.Rarity.Color);
            tt.Show(title, _item.Description, _item.Icon, _item.GetPropertyInfo());

            // Devion's tooltip lives on a lower canvas; lift it above our dim so it's visible, and park it
            // in the upper-centre area (away from the bottom strip).
            RaiseTooltip(tt, true);
            PositionTooltipUpper(tt);
            _detailShown = true;
        }

        private void HideDetail()
        {
            if (!_detailShown) return;
            var tt = InventoryManager.UI != null ? InventoryManager.UI.tooltip : null;
            if (tt != null) { tt.Close(); RaiseTooltip(tt, false); RestoreFollow(tt); }
            _detailShown = false;
        }

        private const System.Reflection.BindingFlags _ttFlags =
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
        private static System.Reflection.FieldInfo _ttFollowField; // protected bool m_UpdatePosition
        private static System.Reflection.FieldInfo _ttActiveField; // private  bool _updatePosition
        private bool _ttFollowSaved, _ttFollowOverridden;

        private void DisableFollow(DevionGames.UIWidgets.Tooltip tt)
        {
            if (tt == null) return;
            var tType = typeof(DevionGames.UIWidgets.Tooltip);
            if (_ttFollowField == null) _ttFollowField = tType.GetField("m_UpdatePosition", _ttFlags);
            if (_ttActiveField == null) _ttActiveField = tType.GetField("_updatePosition", _ttFlags);
            if (_ttFollowField != null && !_ttFollowOverridden)
            {
                _ttFollowSaved = (bool)_ttFollowField.GetValue(tt);
                _ttFollowOverridden = true;
            }
            _ttFollowField?.SetValue(tt, false);
            _ttActiveField?.SetValue(tt, false);
        }

        private void RestoreFollow(DevionGames.UIWidgets.Tooltip tt)
        {
            if (!_ttFollowOverridden || tt == null || _ttFollowField == null) return;
            _ttFollowField.SetValue(tt, _ttFollowSaved);
            _ttFollowOverridden = false;
        }

        // Adds (once) a Canvas override on the tooltip so it draws above our dim while a roll session is open.
        private void RaiseTooltip(DevionGames.UIWidgets.Tooltip tt, bool raise)
        {
            if (tt == null) return;
            var canvas = tt.GetComponent<Canvas>();
            if (raise)
            {
                if (canvas == null) canvas = tt.gameObject.AddComponent<Canvas>();
                canvas.overrideSorting = true;
                canvas.sortingOrder = 30650; // above our dim (30600), below the socket popup
            }
            else if (canvas != null)
            {
                canvas.overrideSorting = false;
            }
        }

        private void PositionTooltipUpper(DevionGames.UIWidgets.Tooltip tt)
        {
            var rt = tt.GetComponent<RectTransform>();
            var canvas = tt.GetComponentInParent<Canvas>();
            if (rt == null || canvas == null) return;
            LayoutRebuilder.ForceRebuildLayoutImmediate(rt);

            var cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            float scale = canvas.scaleFactor <= 0f ? 1f : canvas.scaleFactor;
            Vector2 ttSize = rt.rect.size * scale;
            float x = Mathf.Clamp(Screen.width * 0.5f, ttSize.x * 0.5f + 16f, Screen.width - ttSize.x * 0.5f - 16f);
            float y = Mathf.Clamp(Screen.height * 0.62f, ttSize.y * 0.5f + 16f, Screen.height - ttSize.y * 0.5f - 16f);

            var canvasRT = canvas.transform as RectTransform;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRT, new Vector2(x, y), cam, out var lp))
                tt.transform.position = canvas.transform.TransformPoint(lp);
        }

        // ---------------------------------------------------------------- UI scaffold

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<StandaloneInputModule>();
            DontDestroyOnLoad(es);
        }

        private void BuildUI()
        {
            var canvasGO = new GameObject("ItemRollCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30600; // above the item action sheet (30500)
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            // Dim backdrop — tapping outside the strip closes the popup.
            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image), typeof(Button));
            dim.transform.SetParent(canvas.transform, false);
            var drt = dim.GetComponent<RectTransform>();
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.35f);
            dim.GetComponent<Button>().onClick.AddListener(Close);
            _root = dim;

            // A minimal context-menu strip: just the row of currency cells (plus an on-demand hint line).
            // No title, no Close button — tapping the dim backdrop closes it.
            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            panel.transform.SetParent(dim.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f); prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.pivot = new Vector2(0.5f, 0f); // bottom-centre, so it sits just above the rolled item
            prt.anchoredPosition = Vector2.zero;
            prt.sizeDelta = new Vector2(560f, 100f); // height driven by the fitter; width holds the cell row
            _panel = prt;
            _panelImg = panel.GetComponent<Image>();
            _panelImg.color = new Color(0.06f, 0.07f, 0.11f, 0.55f); // translucent backdrop (rounded sprite set on first open)
            var pvlg = panel.GetComponent<VerticalLayoutGroup>();
            pvlg.padding = new RectOffset(18, 18, 16, 16);
            pvlg.spacing = 8f;
            pvlg.childControlWidth = true; pvlg.childControlHeight = true;
            pvlg.childForceExpandWidth = true; pvlg.childForceExpandHeight = false;
            pvlg.childAlignment = TextAnchor.MiddleCenter;
            panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Standout border framing the whole panel (overlay — ignores the vertical layout). Sprite set on
            // first open once Devion's UI sprites are loaded.
            var border = new GameObject("PanelBorder", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            border.transform.SetParent(panel.transform, false);
            border.GetComponent<LayoutElement>().ignoreLayout = true;
            var bordRT = (RectTransform)border.transform;
            bordRT.anchorMin = Vector2.zero; bordRT.anchorMax = Vector2.one;
            bordRT.offsetMin = new Vector2(3f, 3f); bordRT.offsetMax = new Vector2(-3f, -3f); // inset so all edges show
            _panelBorderImg = border.GetComponent<Image>();
            _panelBorderImg.raycastTarget = false;

            // The action-bar-style horizontal strip of orb slots.
            var barGO = new GameObject("CurrencyBar", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            barGO.transform.SetParent(panel.transform, false);
            barGO.GetComponent<LayoutElement>().minHeight = 124f;
            var hlg = barGO.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 16f; hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true; hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false; hlg.childForceExpandHeight = false;
            _bar = (RectTransform)barGO.transform;

            _hint = NewText(panel.transform, "", 22, TextAnchor.MiddleCenter);
            _hint.raycastTarget = false;
            _hint.gameObject.SetActive(false);
        }

        private void ShowRoot(bool show) { if (_root != null) _root.SetActive(show); }

        private void ClearBar()
        {
            if (_bar == null) return;
            for (int i = _bar.childCount - 1; i >= 0; i--) Destroy(_bar.GetChild(i).gameObject);
        }

        private Text NewText(Transform parent, string text, int size, TextAnchor anchor)
        {
            var go = new GameObject("Row", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = size; t.color = Color.white; t.supportRichText = true;
            t.alignment = anchor; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            return t;
        }

        private static string EscapeRich(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("<", "‹");
    }
}
