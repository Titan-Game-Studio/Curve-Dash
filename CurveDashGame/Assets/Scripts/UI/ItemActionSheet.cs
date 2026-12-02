using GDS.Core;
using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Mobile-friendly item interaction: a tap on a bag/equipment item (see <see cref="CurveDashInventoryInput"/>) opens a
    /// big-button action sheet — Equip / Unequip / Use, Details (with an equipped-item comparison), Sockets, Roll, Drop.
    /// Self-instantiating; listens to <see cref="CurveDashInventoryStore.ItemTapped"/>.
    /// </summary>
    public class ItemActionSheet : MonoBehaviour
    {
        private static ItemActionSheet _instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (_instance != null) return;
            var go = new GameObject("[ItemActionSheet]");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<ItemActionSheet>();
        }

        /// <summary>Opens the sheet for an item (also usable from code, e.g. a long-press elsewhere).</summary>
        public static void OpenFor(CurveDashItem item)
        {
            if (_instance == null) Bootstrap();
            _instance.Open(item);
        }

        private Font _font;
        private Canvas _canvas;
        private GameObject _root;
        private RectTransform _content;
        private Text _title;
        private CurveDashInventoryStore _store;
        private CurveDashItem _item;
        private bool _showDetails;

        private PlayerInventoryService Inventory =>
            GameInstaller.GlobalContainer != null ? GameInstaller.GlobalContainer.TryResolve<PlayerInventoryService>() : null;

        private void Awake()
        {
            _font = UITheme.Font; // Synty theme font (built-in fallback)
            EnsureEventSystem();
            BuildUI();
            ShowRoot(false);
        }

        private void Update()
        {
            // The store lives in the gameplay scene; (re)attach whenever it appears.
            var store = CurveDashInventoryStore.Instance;
            if (store == _store) return;
            if (_store != null) _store.ItemTapped -= OnItemTapped;
            _store = store;
            if (_store != null) _store.ItemTapped += OnItemTapped;
        }

        private void OnDestroy()
        {
            if (_store != null) _store.ItemTapped -= OnItemTapped;
        }

        private void OnItemTapped(CurveDashItem item, IItemContext context) => Open(item);

        private void Open(CurveDashItem item)
        {
            if (item?.Data == null) return;
            _item = item;
            _showDetails = false;
            ShowRoot(true);
            Rebuild();
        }

        private void Close()
        {
            ShowRoot(false);
            _item = null;
        }

        // ---------------------------------------------------------------- menu

        private void Rebuild()
        {
            ClearContent();
            var inv = Inventory;
            if (_item?.Data == null || inv == null) { Close(); return; }

            var data = _item.Data;
            var equippedSlot = inv.FindEquippedSlot(_item);
            bool inEquipment = equippedSlot.HasValue;
            bool isEquippable = EquipRules.IsEquippable(data);
            var it = _item;

            _title.text = ItemTooltipText.Title(_item);

            if (_showDetails) AddDetails(inv, inEquipment);

            if (inEquipment)
                Button("Unequip", new Color(0.20f, 0.45f, 0.30f, 1f), () =>
                {
                    if (!inv.Unequip(equippedSlot.Value)) Toast("Bag is full");
                    Close();
                });
            else if (isEquippable)
                Button("Equip", new Color(0.20f, 0.45f, 0.30f, 1f), () =>
                {
                    if (!inv.Equip(it)) Toast("Can't equip that here");
                    Close();
                });
            else if (data is GemItemData)
                Button("Socket gem", new Color(0.20f, 0.45f, 0.30f, 1f), () =>
                {
                    var handler = FindAnyObjectByType<GemUseHandler>();
                    if (handler == null || !handler.TryUseGem(it)) Toast("No free socket");
                    Close();
                });

            Button(_showDetails ? "Hide details" : "Details", new Color(0.22f, 0.30f, 0.48f, 1f), () => { _showDetails = !_showDetails; Rebuild(); });

            if (inEquipment && EquipmentSocketUI.HasSockets(_item))
                Button("Sockets", new Color(0.42f, 0.30f, 0.55f, 1f), () => { Close(); EquipmentSocketUI.OpenFor(it); });

            // PoE-style crafting: re-roll affixes with currency orbs. Bag gear only (never equipped).
            if (!inEquipment && ItemRollService.CanRoll(_item))
                Button("Roll", new Color(0.55f, 0.45f, 0.15f, 1f), () => { Close(); ItemRollUI.OpenFor(it); });

            if (!inEquipment)
                Button("Destroy", new Color(0.55f, 0.22f, 0.24f, 1f), () => { inv.Destroy(it); Close(); });

            Button("Close", new Color(0.26f, 0.28f, 0.34f, 1f), Close);
        }

        // Details for the item, side by side with the currently-equipped item of the same slot (bag items only).
        private void AddDetails(PlayerInventoryService inv, bool inEquipment)
        {
            CurveDashItem equipped = null;
            ItemComparison comparison = null;
            if (!inEquipment)
            {
                var slot = ItemTooltipText.CompareSlot(_item.Data) != null ? inv.TargetSlotFor(_item.Data) : null;
                if (slot.HasValue)
                {
                    equipped = inv.GetEquipped(slot.Value);
                    var calc = PlayerCalcService.Current;
                    if (calc != null) comparison = calc.Compare(_item, slot.Value);
                }
            }

            var row = new GameObject("Details", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(_content, false);
            var hl = row.GetComponent<HorizontalLayoutGroup>();
            hl.spacing = 18f; hl.childControlWidth = true; hl.childControlHeight = true;
            hl.childForceExpandWidth = true; hl.childForceExpandHeight = false;

            if (equipped != null)
                DetailsBox(row.transform, "<size=20><color=#8a8f9c>EQUIPPED</color></size>\n" + ItemTooltipText.Build(equipped));
            var text = ItemTooltipText.Build(_item);
            if (comparison != null) text += "\n" + ItemTooltipText.CompareText(comparison);
            DetailsBox(row.transform, text);
        }

        private void DetailsBox(Transform parent, string text)
        {
            var box = new GameObject("Box", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup));
            box.transform.SetParent(parent, false);
            box.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.45f);
            UITheme.Slot(box.GetComponent<Image>());
            var vl = box.GetComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(16, 16, 12, 12);
            vl.childControlWidth = true; vl.childControlHeight = true; vl.childForceExpandWidth = true;
            var t = NewText(box.transform, text, 24, TextAnchor.UpperLeft);
            t.raycastTarget = false;
        }

        private void Toast(string message) => Debug.Log($"[ItemActionSheet] {message}");

        // ---------------------------------------------------------------- UI scaffold

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem));
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            DontDestroyOnLoad(es);
        }

        private void BuildUI()
        {
            var canvasGO = new GameObject("ItemActionSheetCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGO.transform.SetParent(transform, false);
            _canvas = canvasGO.GetComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 30500; // above the inventory; below the socket popup (31000)
            var scaler = canvasGO.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;

            var dim = new GameObject("Dim", typeof(RectTransform), typeof(Image), typeof(Button));
            dim.transform.SetParent(_canvas.transform, false);
            var drt = dim.GetComponent<RectTransform>();
            drt.anchorMin = Vector2.zero; drt.anchorMax = Vector2.one;
            drt.offsetMin = Vector2.zero; drt.offsetMax = Vector2.zero;
            dim.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);
            dim.GetComponent<Button>().onClick.AddListener(Close);
            _root = dim;

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            panel.transform.SetParent(dim.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(860f, 100f);
            panel.GetComponent<Image>().color = new Color(0.07f, 0.08f, 0.12f, 0.98f);
            UITheme.Panel(panel.GetComponent<Image>());
            var pvlg = panel.GetComponent<VerticalLayoutGroup>();
            pvlg.padding = new RectOffset(30, 30, 24, 28);
            pvlg.spacing = 16f;
            pvlg.childControlWidth = true; pvlg.childControlHeight = true;
            pvlg.childForceExpandWidth = true; pvlg.childForceExpandHeight = false;
            panel.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _title = NewText(panel.transform, "", 32, TextAnchor.MiddleCenter);
            _title.raycastTarget = false;
            UITheme.Header(_title);
            _title.gameObject.AddComponent<LayoutElement>().minHeight = 56f;
            _content = (RectTransform)panel.transform;
        }

        private void ShowRoot(bool show) { if (_root != null) _root.SetActive(show); }

        private void ClearContent()
        {
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                var child = _content.GetChild(i);
                if (child == _title.transform) continue;
                Destroy(child.gameObject);
            }
        }

        private Button Button(string text, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_content, false);
            go.GetComponent<Image>().color = color;
            go.GetComponent<LayoutElement>().minHeight = 92f; // large finger target
            go.GetComponent<Button>().onClick.AddListener(onClick);

            var label = NewText(go.transform, text, 30, TextAnchor.MiddleCenter);
            var lrt = label.rectTransform;
            lrt.anchorMin = Vector2.zero; lrt.anchorMax = Vector2.one;
            lrt.offsetMin = new Vector2(16f, 0f); lrt.offsetMax = new Vector2(-16f, 0f);
            label.fontStyle = FontStyle.Bold; label.raycastTarget = false;
            UITheme.Button(go.GetComponent<Image>(), color);
            return go.GetComponent<Button>();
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
