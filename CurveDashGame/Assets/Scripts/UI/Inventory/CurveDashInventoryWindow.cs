using GDS.Core.UGUI;
using STG.CurveDash.Inventory;
using UnityEngine;
using UnityEngine.UI;

namespace STG.CurveDash
{
    /// <summary>
    /// Binds the GDS views in the inventory window (grid bag + equipment slots) to <see cref="PlayerInventoryService"/>
    /// and shows/hides the window from <see cref="CurveDashInventoryStore.UiOpen"/>.
    /// </summary>
    public class CurveDashInventoryWindow : MonoBehaviour
    {
        [SerializeField] private CurveDashInventoryStore store;
        [SerializeField] private GameObject windowRoot;
        [SerializeField] private GridBagView bagView;
        [SerializeField] private SetBagView equipmentView;
        [Tooltip("True: equipment slot views are generated at runtime. False: use the pre-placed children (in slot order).")]
        [SerializeField] private bool generateEquipmentSlots = true;
        [SerializeField] private Button closeButton;
        [Header("Responsive layout")]
        [SerializeField] private RectTransform equipmentHolder;
        [SerializeField] private RectTransform bagHolder;
        [SerializeField] private int equipmentColumns = 7;
        [SerializeField] private Button[] toggleButtons;

        private bool _bound;
        private float _lastWidth = -1f;

        private void Start()
        {
            if (store == null) store = CurveDashInventoryStore.Instance;
            ApplyTheme();
            TryBind();
            if (store != null)
            {
                store.UiOpen.OnChange += OnUiOpenChange;
                OnUiOpenChange(store.UiOpen.Value);
            }
            if (closeButton != null) closeButton.onClick.AddListener(() => store?.Close());
            if (toggleButtons != null)
                foreach (var b in toggleButtons) if (b != null) b.onClick.AddListener(() => store?.Toggle());
        }

        private void OnDestroy()
        {
            if (store != null) store.UiOpen.OnChange -= OnUiOpenChange;
        }

        /// <summary>Synty look: framed dark window, gold header, themed close button.</summary>
        private void ApplyTheme()
        {
            var root = windowRoot != null ? windowRoot : gameObject;
            UITheme.Panel(root.GetComponent<Image>());
            var header = root.transform.Find("Header");
            if (header != null) UITheme.Header(header.GetComponent<TMPro.TMP_Text>());
            if (closeButton != null) UITheme.Button(closeButton.GetComponent<Image>(), new Color(0.55f, 0.22f, 0.24f, 1f));
            // The bag grid's backdrop is a flat light grey; darken it to sit inside the panel.
            if (bagView != null)
            {
                var grid = bagView.GetComponent<Image>();
                if (grid != null) grid.color = new Color(0.07f, 0.06f, 0.05f, 0.85f);
            }
        }

        private void TryBind()
        {
            if (_bound || store == null) return;
            var inv = store.Inventory;
            if (inv == null) return;
            if (bagView != null) bagView.Init(inv.Bag, true);
            if (equipmentView != null) equipmentView.Init(inv.Equipment, generateEquipmentSlots);
            _bound = true;
        }

        private void OnUiOpenChange(bool open)
        {
            TryBind();
            if (windowRoot != null) windowRoot.SetActive(open);
            _lastWidth = -1f;
            // GDS views only listen while enabled: rebuild the grid from the live bag every time the window opens.
            if (open && _bound && bagView != null && store?.Inventory != null) bagView.Init(store.Inventory.Bag, false);
        }

        private void LateUpdate()
        {
            if (windowRoot == null || !windowRoot.activeInHierarchy || bagHolder == null) return;
            float width = bagHolder.rect.width;
            if (width <= 1f || Mathf.Approximately(width, _lastWidth)) return;
            _lastWidth = width;
            FitLayout(width);
        }

        // Sizes the equipment cells and scales the grid bag so the whole window fits the screen width (portrait phones).
        private void FitLayout(float width)
        {
            if (equipmentView != null && equipmentHolder != null)
            {
                var grid = equipmentView.GetComponentInChildren<GridLayoutGroup>(true);
                if (grid != null)
                {
                    int cols = Mathf.Max(1, equipmentColumns);
                    int count = CurveDashEquipment.AllSlots.Length;
                    int rows = Mathf.CeilToInt(count / (float)cols);
                    var gridRt = (RectTransform)grid.transform;
                    float inset = -gridRt.sizeDelta.x; // stretched container: negative sizeDelta = total horizontal inset
                    float cell = Mathf.Floor((width - inset - grid.padding.horizontal - grid.spacing.x * (cols - 1)) / cols);
                    grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                    grid.constraintCount = cols;
                    grid.cellSize = new Vector2(cell, cell);
                    float height = rows * cell + (rows - 1) * grid.spacing.y + grid.padding.vertical - gridRt.sizeDelta.y;
                    SetPreferredHeight(equipmentHolder, height);
                }
            }

            if (bagView != null && store?.Inventory != null)
            {
                var size = store.Inventory.Bag.Size;
                float scale = width / (size.W * bagView.cellSize);
                var rt = (RectTransform)bagView.transform;
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = Vector2.zero;
                rt.localScale = new Vector3(scale, scale, 1f);
                SetPreferredHeight(bagHolder, size.H * bagView.cellSize * scale);
            }
        }

        private static void SetPreferredHeight(RectTransform rt, float h)
        {
            var le = rt.GetComponent<LayoutElement>() ?? rt.gameObject.AddComponent<LayoutElement>();
            le.preferredHeight = h;
            le.minHeight = h;
        }
    }
}
