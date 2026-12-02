using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GDS.Core.UGUI {
    public class GridBagView : MonoBehaviour, IItemContext {


        [SerializeField, Required] GridBackground background;
        [SerializeField, Required] RectTransform container;
        [SerializeField, Required] GameObject itemPrefab;
        [SerializeField] ShapeView gridGhostView;
        [SerializeField] RectTransform cellHoverView;
        [SerializeField] bool showLocalData = true;
        public int cellSize = 100;

        [SerializeField] GridBag data;

        [SerializeField] Color validColor = Color.green;
        [SerializeField] Color invalidColor = Color.red;

        [SerializeField] TextMeshProUGUI debugTextTMP;
        [SerializeField, TextArea(3, 10)] protected string debugText;

        [NonSerialized] GridBag bag;
        [NonSerialized] GhostContext ghost;

        public Bag Bag => bag;
        public Item Item => GetContextItem();
        public Slot Slot => GetContextSlot();
        public Rect WorldBound => GetContextWorldBound();
        public Pos GhostCoord => lastGhostCoord;

        int maxX, maxY, maxW, maxH;

        Dictionary<Item, GridItemView> itemViews = new();
        HashSet<Item> overlappingItems = new();
        GridItemView lastHoveredItemView;
        Vector2 lastPointerPos;
        Vector2 lastLocalPos;
        Pos lastPointerCoord;
        Pos lastGhostCoord;
        bool overlapsDisabledSlot;



        void Awake() {
            if (bag == null) Init(data, true);
            ghost = StoreLocator.Get().Ghost;
        }

        public void Init(GridBag gridBag, bool generateGrid = true) {
            bag = gridBag;
            Debug.Log($"Init grid bag view: {bag}, generate slots: {generateGrid}, show local data: {showLocalData}, size: {bag.Size} grid shape type: {bag.GridShapeType}");

            if (!bag.Initialized) bag.Init();
            if (generateGrid) {
                if (bag.GridShapeType == GridShapeType.Regular) GenerateGridRegular(bag);
                else GenerateGridIrregular(bag);
            }
            maxX = bag.Size.W - 1;
            maxY = bag.Size.H - 1;
            maxW = bag.Size.W * cellSize;
            maxH = bag.Size.H * cellSize;
            CreateItems();
            RegisterEvents();
            UpdateCellHover();
        }

        void OnEnable() {
            RegisterEvents();
        }

        void OnDestroy() {
            UnregisterEvents();
        }

        [ContextMenu("GenerateGrid")]
        public void GenerateGrid() {
            if (data.GridShapeType == GridShapeType.Regular) GenerateGridRegular(data);
            else GenerateGridIrregular(data);
        }

        void CreateItems() {
            container.transform.Clear();
            foreach (var item in bag.GridItems) {
                CreateGridItemView(item);
            }
        }

        void CreateGridItemView(GridItem gridItem) {
            var instance = Instantiate(itemPrefab, container.transform).GetComponent<GridItemView>();
            instance.CellSize = cellSize;
            instance.Item = gridItem.Item;
            ((RectTransform)instance.transform).anchoredPosition = new(gridItem.Pos.X * cellSize, -gridItem.Pos.Y * cellSize);
            instance.name = gridItem.Item.ToString();
            itemViews[gridItem.Item] = instance;
        }

        void RegisterEvents() {
            if (bag == null) return;
            if (ghost == null) return;
            UnregisterEvents();
            bag.OnItemChanged += OnItemChanged;
            bag.OnItemAdded += OnItemAdded;
            bag.OnItemRemoved += OnItemRemoved;
            bag.OnCollectionReset += OnCollectionReset;
        }

        void UnregisterEvents() {
            if (bag == null) return;
            if (ghost == null) return;
            bag.OnItemChanged -= OnItemChanged;
            bag.OnItemAdded -= OnItemAdded;
            bag.OnItemRemoved -= OnItemRemoved;
            bag.OnCollectionReset -= OnCollectionReset;
        }

        void OnItemChanged(Item item) {
            if (itemViews.ContainsKey(item)) {
                itemViews[item].Item = item;
            } else {
                Debug.LogWarning($"Item not in bag: {item}, {bag}");
            }
        }

        void OnItemAdded(Item item) {
            var gridItem = bag.FindGridItem(item);
            CreateGridItemView(gridItem);
        }

        void OnItemRemoved(Item item) {
            itemViews.TryGetValue(item, out var itemView);
            if (itemView == null) return;
            itemViews.Remove(item);
            Destroy(itemView.gameObject);
        }

        void OnCollectionReset() {
            itemViews.Clear();
            CreateItems();
        }

        // LocalPos is a Y-down screen-space coord, (top-left origin, and y increases down)
        public Vector2 GetLocalPos(RectTransform rectTransform, Vector3 screenPos) {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, screenPos, null, out Vector2 localPos);
            // Invert the y axis for easier screen-space math 
            localPos.y = -localPos.y;
            return localPos;
        }

        // TODO: make this alloc free
        public Pos GetGridCoord(Vector2 localPos) {
            var x = (int)Math.Floor(localPos.x / cellSize);
            x = Math.Clamp(x, 0, maxX);
            var y = (int)Math.Floor(localPos.y / cellSize);
            y = Math.Clamp(y, 0, maxY);
            return new Pos(x, y);
        }

        // TODO: make this alloc free
        public Pos CreateGridGhostPos(Vector2 localPos, Size itemSize) {
            var (W, H) = itemSize;
            var Size = bag.Size;
            var CellSize = cellSize;
            if (W > Size.W || H > Size.H) return null;
            var (hw, hh) = (W * CellSize / 2, H * CellSize / 2);
            int x = (int)Math.Round((localPos.x - hw) / CellSize);
            int y = (int)Math.Round((localPos.y - hh) / CellSize);
            int xClamp = Math.Clamp(x, 0, Size.W - W);
            int yClamp = Math.Clamp(y, 0, Size.H - H);
            return new Pos(xClamp, yClamp);
        }

        GridItemView GetHoveredItemView(Pos pos) {
            if (bag == null) return null;
            if (pos == null) return null;
            var item = bag.GetItemAt(pos);
            if (item == null) return null;
            return itemViews.GetValueOrDefault(item);
        }

        void Update() {

            if (Pointer.current == null) return;
            lastPointerPos = Pointer.current.position.value;
            lastLocalPos = GetLocalPos(container, lastPointerPos);

            if (lastLocalPos.x < 0 || lastLocalPos.y < 0 || lastLocalPos.x > maxW || lastLocalPos.y > maxH) {
                lastPointerCoord = null;
                ClearGridGhost();
                ClearHoveredCell();
                ClearHoveredItem();
                ClearOverlapping();
                ClearDebug();

                return;
            }

            lastPointerCoord = GetGridCoord(lastLocalPos);
            if (ghost.Empty) {
                lastGhostCoord = null;
            } else {
                lastGhostCoord = CreateGridGhostPos(lastLocalPos, ghost.Item.Size());
            }
            UpdateGridGhost();
            UpdateHoveredCell();
            UpdateHoveredItem();
            UpdateOverlapping();
            UpdateDebug();
        }

        Item GetContextItem() {
            return bag.GetItemAt(lastPointerCoord);
        }

        Slot GetContextSlot() {
            if (!ghost.Empty) return bag.GetSlotAt(lastGhostCoord);
            if (Item == null) return bag.GetSlotAt(lastPointerCoord);
            return bag.GetItemPosition(Item);
        }

        Rect GetContextWorldBound() {
            if (Item == null) return Rect.zero;
            itemViews.TryGetValue(Item, out var view);
            if (view == null) return Rect.zero;
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(null, view.transform.position);
            return new(screenPoint, ((RectTransform)view.transform).rect.size);
        }

        void UpdateGridGhost() {
            if (lastGhostCoord == null) {
                gridGhostView.gameObject.SetActive(false);
                return;
            }

            gridGhostView.SetState(ghost.Item.Shape(), cellSize);
            ((RectTransform)gridGhostView.transform).anchoredPosition = new Vector2(lastGhostCoord.X, -lastGhostCoord.Y) * cellSize;
            gridGhostView.gameObject.SetActive(true);
        }

        void ClearGridGhost() {
            lastGhostCoord = null;
            gridGhostView.gameObject.SetActive(false);
        }

        void UpdateHoveredCell() {
            if (cellHoverView) {
                cellHoverView.anchoredPosition = cellSize * new Vector2(lastPointerCoord.X, -lastPointerCoord.Y);
                cellHoverView.gameObject.SetActive(true);
            }
        }

        void ClearHoveredCell() {
            if (cellHoverView) { cellHoverView.gameObject.SetActive(false); }
        }

        void UpdateHoveredItem() {
            var newHoveredItem = GetHoveredItemView(lastPointerCoord);
            if (newHoveredItem != lastHoveredItemView) {
                if (lastHoveredItemView != null) lastHoveredItemView.SetState(0);
                if (newHoveredItem != null) newHoveredItem.SetState(1);
                lastHoveredItemView = newHoveredItem;
            }
        }

        void ClearHoveredItem() {
            if (lastHoveredItemView != null) { lastHoveredItemView.SetState(0); }
            lastHoveredItemView = null;
        }

        void UpdateOverlapping() {
            ClearOverlapping();
            if (lastGhostCoord == null) return;

            bag.GetOverlappingItems3(ghost.Item.Shape(), lastGhostCoord, overlappingItems);
            overlapsDisabledSlot = bag.OveralpsDisabledSlot(ghost.Item.Shape(), lastGhostCoord);
            foreach (var i in overlappingItems) {
                itemViews[i]?.SetState(2);
            }
            if (!bag.Accepts(ghost.Item) || overlappingItems.Count > 1 || overlapsDisabledSlot) {
                gridGhostView.SetColor(invalidColor);
            } else {
                gridGhostView.SetColor(validColor);
            }
        }

        void ClearOverlapping() {
            foreach (var i in overlappingItems) {
                // Item view may have been removed since last frame
                if (itemViews.ContainsKey(i)) itemViews[i].SetState(0);
            }
            overlappingItems.Clear();
        }

        void UpdateCellHover() {
            if (cellHoverView) cellHoverView.sizeDelta = new(cellSize, cellSize);
        }

        string d;
        void UpdateDebug() {
            // Note: out of bounds is treated in Update
            d = "";
            d += "screen pos: ".Yellow() + lastPointerPos;
            d += "\nlocal pos: ".Yellow() + lastLocalPos;
            d += "\nhover pos: ".Yellow() + lastPointerCoord;
            d += "\ngridghost pos: ".Yellow() + lastGhostCoord ?? "(empty)";
            d += "\nhovered item: ".Yellow() + Item ?? "(empty)";
            d += "\noverlap item rect: ".Yellow() + WorldBound;
            d += "\noverlaps disabled slot: ".Yellow() + overlapsDisabledSlot;

            if (overlappingItems.Count > 0) {
                d += "\noverlapping:".Yellow();
                foreach (var item in overlappingItems) { d += "\n\t" + item; }
            }

            debugText = d;
            if (debugTextTMP != null) debugTextTMP.SetText(debugText);
        }

        void ClearDebug() {
            debugText = "Invalid pos";
            if (debugTextTMP != null) debugTextTMP.SetText(debugText);
        }

        public void GenerateGridRegular(GridBag bag) {
#if UNITY_EDITOR
            var group = UnityEditor.Undo.GetCurrentGroup();
            UnityEditor.Undo.RecordObject(transform, "Generate grid");
            UnityEditor.Undo.RecordObject(container, "Generate grid");
#endif
            var size = bag.Size;
            ((RectTransform)transform).sizeDelta = container.sizeDelta = new Vector2(size.W, size.H) * cellSize;
            background.Init(size);
#if UNITY_EDITOR
            UnityEditor.Undo.SetCurrentGroupName("Generate grid");
            UnityEditor.Undo.CollapseUndoOperations(group);
#endif
        }

        public void GenerateGridIrregular(GridBag bag) {
#if UNITY_EDITOR
            var group = UnityEditor.Undo.GetCurrentGroup();
            UnityEditor.Undo.RecordObject(transform, "Generate grid");
            UnityEditor.Undo.RecordObject(container, "Generate grid");
#endif
            var shape = bag.Shape;
            if (shape == null) { Debug.LogError("Could not find shape!", this); return; }
            ((RectTransform)transform).sizeDelta = container.sizeDelta = new Vector2(shape.Width, shape.Height) * cellSize;
            background.Init(shape, cellSize);
            // bag.Size = new Size(shape.Width, shape.Height);
#if UNITY_EDITOR
            UnityEditor.Undo.SetCurrentGroupName("Generate grid");
            UnityEditor.Undo.CollapseUndoOperations(group);
#endif
        }
    }
}