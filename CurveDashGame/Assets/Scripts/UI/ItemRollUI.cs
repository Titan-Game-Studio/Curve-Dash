using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// PoE-style "Roll" crafting popup, opened from <see cref="ItemActionSheet"/> for a bag gear item. Shows the item's
    /// details above a strip of the four crafting orbs (icon + owned count; ineligible orbs dimmed). Tapping an eligible
    /// orb spends it and re-rolls the item via <see cref="ItemRollService"/>; the details refresh in place. Self-instantiating.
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
        public static void OpenFor(CurveDashItem item)
        {
            if (_instance == null) Bootstrap();
            if (!ItemRollService.CanRoll(item)) return;
            _instance.Open(item);
        }

        private Font _font;
        private GameObject _root;
        private Text _details;
        private RectTransform _bar;
        private Text _hint;
        private CurveDashItem _item;

        private static ItemRollService Service =>
            GameInstaller.GlobalContainer != null ? GameInstaller.GlobalContainer.TryResolve<ItemRollService>() : null;

        private void Awake()
        {
            _font = UITheme.Font; // Synty theme font (built-in fallback)
            BuildUI();
            _root.SetActive(false);
        }

        private void Open(CurveDashItem item)
        {
            _item = item;
            _root.SetActive(true);
            Refresh(null);
        }

        private void Close()
        {
            _root.SetActive(false);
            _item = null;
        }

        private void DoRoll(ItemRollService.RollCurrency c)
        {
            var service = Service;
            if (service == null || _item == null) return;
            var result = service.Roll(_item, c);
            Refresh(result.Success ? null : result.Message);
        }

        private void Refresh(string message)
        {
            var service = Service;
            if (_item == null || service == null) { Close(); return; }

            _details.text = ItemTooltipText.Build(_item);

            for (int i = _bar.childCount - 1; i >= 0; i--) Destroy(_bar.GetChild(i).gameObject);
            foreach (ItemRollService.RollCurrency c in System.Enum.GetValues(typeof(ItemRollService.RollCurrency)))
                AddCurrencySlot(service, c);

            _hint.text = string.IsNullOrEmpty(message) ? "" : $"<color=#c98a8a>{ItemTooltipText.Escape(message)}</color>";
            _hint.gameObject.SetActive(!string.IsNullOrEmpty(message));
        }

        private void AddCurrencySlot(ItemRollService service, ItemRollService.RollCurrency c)
        {
            var type = ItemRollService.ToCurrencyType(c);
            int count = service.CountCurrency(type);
            bool eligible = service.IsEligible(_item, c, out string reason);

            var cell = new GameObject("Orb", typeof(RectTransform), typeof(Image), typeof(CanvasGroup), typeof(Button), typeof(LayoutElement));
            cell.transform.SetParent(_bar, false);
            var le = cell.GetComponent<LayoutElement>();
            le.preferredWidth = le.preferredHeight = le.minWidth = le.minHeight = 116f;
            cell.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.5f);
            UITheme.Slot(cell.GetComponent<Image>());

            var iconGO = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            var irt = (RectTransform)iconGO.transform;
            irt.SetParent(cell.transform, false);
            irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
            irt.offsetMin = new Vector2(9f, 9f); irt.offsetMax = new Vector2(-9f, -9f);
            var icon = iconGO.GetComponent<Image>();
            icon.raycastTarget = false; icon.preserveAspect = true;
            var sprite = service.GetCurrencyIcon(type);
            icon.sprite = sprite; icon.enabled = sprite != null;

            var badge = NewText(cell.transform, count.ToString(), 26, TextAnchor.LowerRight);
            badge.rectTransform.anchorMin = Vector2.zero; badge.rectTransform.anchorMax = Vector2.one;
            badge.rectTransform.offsetMin = new Vector2(0f, 3f); badge.rectTransform.offsetMax = new Vector2(-6f, 0f);
            badge.fontStyle = FontStyle.Bold; badge.raycastTarget = false;
            badge.color = count > 0 ? Color.white : new Color(1f, 0.55f, 0.55f, 1f);
            var o = badge.gameObject.AddComponent<Outline>();
            o.effectColor = new Color(0f, 0f, 0f, 0.9f); o.effectDistance = new Vector2(1.2f, -1.2f);

            var cg = cell.GetComponent<CanvasGroup>();
            cg.alpha = eligible ? 1f : 0.4f;

            var btn = cell.GetComponent<Button>();
            btn.transition = Selectable.Transition.None;
            string cname = ItemRollService.DisplayName(c);
            btn.onClick.AddListener(() =>
            {
                if (eligible) DoRoll(c);
                else
                {
                    _hint.text = $"<color=#ffe9b0>{cname}</color> <color=#c98a8a>— {reason}</color>";
                    _hint.gameObject.SetActive(true);
                }
            });
        }

        // ---------------------------------------------------------------- scaffold

        private void BuildUI()
        {
            var canvasGO = new GameObject("ItemRollCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);
            var canvas = canvasGO.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 30600;
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image), typeof(Button));
            dim.transform.SetParent(canvasGO.transform, false);
            var drt = (RectTransform)dim.transform;
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one; drt.offsetMin = drt.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);
            dim.GetComponent<Button>().onClick.AddListener(Close);
            _root = dim;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            panel.transform.SetParent(dim.transform, false);
            var prt = (RectTransform)panel.transform;
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(720f, 100f);
            panel.GetComponent<Image>().color = new Color(0.07f, 0.08f, 0.12f, 0.98f);
            UITheme.Panel(panel.GetComponent<Image>());
            var vl = panel.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(26, 26, 22, 22); vl.spacing = 14f;
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;
            panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _details = NewText(panel.transform, "", 26, TextAnchor.UpperLeft);
            _details.raycastTarget = false;

            var bar = new GameObject("Orbs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            bar.transform.SetParent(panel.transform, false);
            var hl = bar.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 14f; hl.childAlignment = TextAnchor.MiddleCenter;
            hl.childControlWidth = true; hl.childControlHeight = true; hl.childForceExpandWidth = false; hl.childForceExpandHeight = false;
            _bar = (RectTransform)bar.transform;

            _hint = NewText(panel.transform, "", 22, TextAnchor.MiddleCenter);
            _hint.raycastTarget = false;
            _hint.gameObject.SetActive(false);
        }

        private Text NewText(Transform parent, string text, int size, TextAnchor anchor)
        {
            var go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = size; t.color = Color.white; t.supportRichText = true;
            t.alignment = anchor; t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            t.text = text;
            UITheme.Label(t);
            return t;
        }
    }
}
