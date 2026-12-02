using System;
using System.Collections.Generic;
using System.Linq;
using GDS.Core.Events;
using UnityEditor;
using UnityEngine;

namespace GDS.Core {
    public enum GridShapeType { Regular, Irregular }

    [Serializable]
    public class GridBag : Bag {
        /// <summary>
        /// Event trigerred when an item has changed.
        /// </summary>
        public event Action<Item> OnItemChanged;

        /// <summary>
        /// Event trigerred when an item was added.
        /// </summary>
        public event Action<Item> OnItemAdded;

        /// <summary>
        /// Event trigerred when an item was removed.
        /// </summary>
        public event Action<Item> OnItemRemoved;

        /// <summary>
        /// Event trigerred when collection has been changed.
        /// </summary>
        public event Action OnCollectionChanged;

        /// <summary>
        /// Event trigerred when the collection has changed substantially. Typically requires a full redraw.
        /// </summary>
        public event Action OnCollectionReset;

        public GridMath.FillDirection FillDirection = GridMath.FillDirection.Horizontal;
        public GridShapeType GridShapeType = GridShapeType.Regular;
        public Size Size = new(10, 6);
        public Shape Shape;

        public GridSlot[,] Slots;
        public int[,] Occupancy = new int[0, 0];
        public List<GridItem> GridItems;
        [SerializeReference]
        public List<Item> InitialState = new();

        public bool Initialized => GridItems != null;

        public override IEnumerable<Item> Items => GridItems.OrderBy(getItemOrder).Select(gi => gi.Item);

        public override string ToString() {
            return base.ToString() + $" (name: {Name}, size: {Size})";
        }

        int getItemOrder(GridItem gridItem) {
            return FillDirection == GridMath.FillDirection.Horizontal
                ? gridItem.Pos.Y * Size.W + gridItem.Pos.X
                : gridItem.Pos.X * Size.H + gridItem.Pos.Y;

        }

        [HideInInspector]
        [TextArea(3, 6)]
        public string debugText = "";

        // TODO: validate pos
        public Slot GetSlotAt(Pos pos) => pos == null ? null : Slots[pos.Y, pos.X];
        public Item GetItemAt(Pos pos) => GetSlotAt(pos)?.Item;
        public GridItem FindGridItem(Item item) => GridItems.Find(gi => gi.Item == item);
        public override Slot GetItemPosition(Item item) {
            if (FindGridItem(item) is not GridItem gi) return null;
            return GetSlotAt(gi.Pos);
        }

        public void NotifyAdded(Item item) {
            Debug.Log($"should notify added {item}");
            OnItemAdded?.Invoke(item);
            NotifyChanged();
        }

        public void NotifyRemoved(Item item) {
            OnItemRemoved?.Invoke(item);
            NotifyChanged();
        }

        public override void NotifyChanged(Item item) {
            OnItemChanged?.Invoke(item);
            NotifyChanged();
        }

        public void NotifyChanged() {
            OnCollectionChanged?.Invoke();
            debugText = ToString();
        }

        public void NotifyReset() {
            OnCollectionReset?.Invoke();
            debugText = ToString();
        }

        public void Init() {
            Size = GridShapeType == GridShapeType.Irregular ? Shape.Size : Size;
            Slots = GridMath.CreateMatrix(Size, pos => new GridSlot() { Pos = pos });
            Occupancy = CreateOccupancy(GridShapeType, Size, Shape);
            GridItems = new();
            InitialState.ForEach(i => AddInternal(i));
            // Debug.Log(GridUtil.PrintShape(Occupancy));
        }

        int[,] CreateOccupancy(GridShapeType shapeType, Size size, Shape shape) {
            if (shapeType == GridShapeType.Regular) return new int[Size.H, Size.W];
            var matrix = new int[shape.Height, shape.Width];
            for (var j = 0; j < shape.Height; j++) {
                for (var i = 0; i < shape.Width; i++) {
                    matrix[j, i] = shape.Mask[j, i] == 0 ? 3 : 0;
                }
            }
            return matrix;
        }

        /// <summary>
        /// Clears the bag.
        /// </summary>
        public override void Clear(bool notify = true) {
            if (Occupancy == null) return;
            GridItems.Clear();
            for (var i = 0; i < Size.H; i++)
                for (var j = 0; j < Size.W; j++) {
                    Slots[i, j].Clear();
                    Occupancy[i, j] = 0;
                }
            if (notify) NotifyReset();
        }

        /// <summary>
        /// Checks whether the bag can accept the item and has available capacity.
        /// </summary>
        /// <param name="item">The item to check</param>
        /// <returns>ItemNotAccepted if bag does not accept the item. ItemCannotFit if the bag doesn't have enough capacity. Success if the item can be added.</returns>
        public override Result CanAdd(Item item) {
            if (item == null) return Fail.NullRef;
            if (!Accepts(item)) return Fail.ItemNotAccepted;
            var pos = GridMath.TryFitItemIntoGrid(Occupancy, item.Shape(), FillDirection);
            if (pos == null) return Fail.ItemCannotFit;
            return Result.Success;
        }

        /// <summary>
        /// Adds an item to the bag (without notifying subscribers)
        /// </summary>
        /// <param name="item">The item to add</param>
        /// <returns>Item position in the grid if it was added; null otherwise.</returns>
        Pos AddInternal(Item item) {
            if (item == null) { return null; }
            var pos = GridMath.TryFitItemIntoGrid(Occupancy, item.Shape(), FillDirection);
            if (pos == null) return null;
            GridItems.Add(new GridItem(item, pos));
            UpdateSlotsAndOccupancy(pos, item.Shape(), item);
            return pos;
        }

        /// <summary>
        /// Adds an item to the bag
        /// </summary>
        /// <param name="item">The item to add</param>
        /// <returns>ItemNotAccepted if bag does not accept the item. ItemCannotFit if the bag doesn't have enough capacity. PlaceItemSuccess if the item was added.</returns>
        public override Result Add(Item item) {
            if (item == null) return Fail.NullRef;
            if (!Accepts(item)) return Fail.ItemNotAccepted;
            return item.Stackable && AllowStack(item)
                ? addWithStacking(item)
                : addWithoutStacking(item);
        }

        Result addWithStacking(Item item) {
            var targets = Items.Where(x => x.Base == item.Base && x.StackSize < x.MaxStackSize);
            var remaining = item.StackSize;
            foreach (var target in targets) {
                if (target.Base != item.Base) continue;
                if (target.StackSize == target.MaxStackSize) continue;

                var toAdd = Math.Min(target.MaxStackSize - target.StackSize, remaining);
                target.StackSize += toAdd;
                remaining -= toAdd;
                NotifyChanged(target);
                if (remaining <= 0) { return new PlaceItemSuccess(item, null); }
            }

            if (item.StackSize == remaining) return addWithoutStacking(item);

            var clone = item.Clone();
            clone.StackSize = remaining;
            Pos pos = AddInternal(clone);
            if (pos == null) return new ItemStackCannotFit(clone);
            NotifyAdded(clone);
            return new PlaceItemSuccess(clone, null);

        }

        Result addWithoutStacking(Item item) {
            Pos pos = AddInternal(item);
            if (pos == null) return Fail.ItemCannotFit;
            NotifyAdded(item);
            return new PlaceItemSuccess(item, null);
        }

        /// <summary>
        /// Adds an item to the specified slot. Can replace an existing item or move a stack to target slot.
        /// </summary>
        /// <param name="slot">Target slot</param>
        /// <param name="item">Item to add</param>
        /// <returns>PlaceItemSuccess or Fail</returns>
        public override Result AddAt(Slot slot, Item item) {
            // Debug.Log($"should add at slot {slot}, item: {item}");
            if (item == null) return Fail.NullRef;
            if (slot is not GridSlot s) return Fail.WrongSlotType;
            if (!Accepts(item)) return Fail.ItemNotAccepted;
            if (!GridMath.InBounds(s.Pos, item.Size(), Size)) return Fail.ItemCannotFit;

            // Overlaps disabled slot
            if (OveralpsDisabledSlot(item.Shape(), s.Pos)) return Fail.RestrictedSlot;

            var computedShape = GridMath.ComputedShape(Occupancy, item.Shape(), s.Pos);
            var overlapping = GetOverlappingItems(computedShape, s.Pos);
            var count = overlapping.Count();
            if (count >= 2) return Result.Fail;

            Item replaced = null;
            if (count == 1) replaced = overlapping.ElementAt(0);

            // Stacking
            if (replaced != null && AllowStack(item) && item.CanStackOn(replaced)) {
                return TransferAll(item, slot, replaced);
            }

            if (replaced != null) {
                var replacedGridItem = FindGridItem(replaced);
                GridItems.Remove(replacedGridItem);
                UpdateSlotsAndOccupancy(replacedGridItem.Pos, replacedGridItem.Item.Shape(), null);
                NotifyRemoved(replaced);
            }

            var gridItem = new GridItem(item, s.Pos);
            GridItems.Add(gridItem);
            UpdateSlotsAndOccupancy(s.Pos, item.Shape(), item);
            NotifyAdded(gridItem.Item);

            return new PlaceItemSuccess(item, replaced);
        }

        /// <summary>
        /// Adds a collection of items to the bag
        /// </summary>
        /// <param name="items">Items to add</param>
        /// <returns>Success if all items where added; Fail otherwise</returns>
        public override Result AddRange(IEnumerable<Item> items) {
            Debug.Log($"should add range {items.NewLineJoin()}");
            bool success = true;
            foreach (var item in items) { if (AddInternal(item) == null) success = false; }
            NotifyReset();
            return success == true ? Result.Success : Result.Fail;
        }


        /// <summary>
        /// Removes the item from the bag
        /// </summary>
        /// <param name="item">Item to remove</param>
        /// <returns>PickItemSuccess or Fail</returns>
        public override Result Remove(Item item) {
            // In a GridBag more than 1 item can have the same grid position (due to custom shapes and rotation),
            // therefore we cannot rely on slot position but instead must find the item in the items list
            // TODO: Replace with list with dict to improve lookup?
            var index = GridItems.FindIndex(gi => gi.Item == item);
            if (index == -1) return Result.Fail;
            var gridItem = GridItems[index];
            GridItems.RemoveAt(index);
            UpdateSlotsAndOccupancy(gridItem.Pos, gridItem.Item.Shape(), null);
            NotifyRemoved(item);
            return new PickItemSuccess(gridItem.Item);
        }

        /// <summary>
        /// Transfers the whole stack from source item to target item (up to max stack) 
        /// </summary>
        /// <returns>PlaceItemSuccess or Fail</returns>
        public override Result TransferAll(Item fromItem, Slot _, Item toItem) {
            if (!Accepts(fromItem)) return Fail.ItemNotAccepted;
            if (!AllowStack(toItem)) return Fail.StackingNotAllowed;
            var (newFromItem, newToItem) = fromItem.TransferAll(toItem);
            NotifyChanged(newToItem);
            return new PlaceItemSuccess(newToItem, newFromItem);
        }

        /// <summary>
        /// Transfers one from a source item to target slot
        /// </summary>
        /// <returns>PlaceItemSuccess or Fail</returns>
        public override Result TransferOne(Item fromItem, Slot toSlot, Item _) {
            if (!fromItem.Stackable) return Result.Fail;
            if (toSlot is not GridSlot s) return Fail.WrongSlotType;
            if (!Accepts(fromItem)) return Fail.ItemNotAccepted;
            if (!AllowStack(toSlot.Item)) return Fail.StackingNotAllowed;

            // Overlaps disabled slot
            if (OveralpsDisabledSlot(fromItem.Shape(), s.Pos)) return Fail.RestrictedSlot;

            var computedShape = GridMath.ComputedShape(Occupancy, fromItem.Shape(), s.Pos);
            var overlapping = GetOverlappingItems(computedShape, s.Pos);
            var count = overlapping.Count();
            if (count >= 2) return Result.Fail;

            Item replaced = null;
            if (count == 1) replaced = overlapping.ElementAt(0);

            // Stacking
            if (replaced != null && fromItem.CanStackOn(replaced)) {
                var (newFromItem, newToItem) = fromItem.TransferOne(replaced);
                NotifyChanged(replaced);
                return new PlaceItemSuccess(newToItem, newFromItem);
            }

            // Nothing to replace
            if (replaced == null) {
                var (newFromItem, newToItem) = fromItem.TransferOne(null);
                if (newFromItem is ShapeItem nf && newToItem is ShapeItem nt) { nt.Direction = nf.Direction; }
                AddAt(toSlot, newToItem);
                return new PlaceItemSuccess(newToItem, newFromItem);
            }

            return Result.Fail;
        }

        /// <summary>
        /// Splits a stack of items in half
        /// </summary>
        /// <param name="item">The item to split</param>
        /// <returns>PickItemSuccess or Fail</returns>
        public override Result SplitHalf(Item item) {
            if (!item.Stackable) return Result.Fail;
            var gridItem = FindGridItem(item);
            if (gridItem == null) return Result.Fail;
            if (!AllowStack(item)) return Fail.StackingNotAllowed;
            if (item.StackSize == 1) return Remove(item);

            var (newFromItem, newToItem) = item.SplitHalf();
            gridItem.Item = newFromItem;
            NotifyChanged(gridItem.Item);
            return new PickItemSuccess(newToItem);

        }

        /// <summary>
        /// Updates the Slots and Occupancy matrix
        /// Used when removing an item (slots set to NoItem, passed as param, and occupancy values set to 0)
        /// or adding an item (slots set to Item, passed as param, and occupancy values set to 1)
        /// </summary>
        public void UpdateSlotsAndOccupancy(Pos pos, int[,] shape, Item item) {
            var size = GridMath.GetSize(shape);
            var slotValue = item is null ? 0 : 1;
            for (var i = 0; i < size.H; i++)
                for (var j = 0; j < size.W; j++) {
                    if (shape[i, j] == 0) continue;
                    Slots[i + pos.Y, j + pos.X].Item = item;
                    Occupancy[i + pos.Y, j + pos.X] = slotValue;
                }
        }



        /// <summary>
        /// Computes the overlap between bag items and ghost item
        /// </summary>
        /// <param name="shape">Ghost item shape</param>
        /// <param name="offset">Ghost item position</param>
        /// <returns>A list of items</returns>
        public IEnumerable<Item> GetOverlappingItems(int[,] shape, Pos offset) {
            var (x, y) = offset;
            var (h, w) = shape.GetLength2D();
            var list = new HashSet<Item>();
            for (var i = 0; i < h; i++) {
                for (var j = 0; j < w; j++) {
                    if (shape[i, j] <= 1) continue;
                    // This is redundant, but who knows
                    if (Slots[i + y, j + x].Empty()) continue;
                    list.Add(Slots[i + y, j + x].Item);
                }
            }
            return list;
        }

        // TODO: delete the previous version
        public IEnumerable<Item> GetOverlappingItems2(int[,] shape, Pos offset) {
            // TODO: validate bounds 
            var (x, y) = offset;
            var (h, w) = shape.GetLength2D();
            var list = new HashSet<Item>();
            for (var i = 0; i < h; i++) {
                for (var j = 0; j < w; j++) {
                    if (shape[i, j] + Occupancy[y + i, x + j] <= 1) continue;
                    // This is redundant, but who knows
                    if (Slots[i + y, j + x].Empty()) continue;
                    list.Add(Slots[i + y, j + x].Item);
                }
            }
            return list;
        }

        // Returns a list of items that overlap the current `ghost` item 
        // Applies the ghost shape mask to the occupancy matrix offset by ghost position and sums up the result
        // Any resulting cell with a value of 2 represents an overlap and the item at that cell position gets added to the set
        public IEnumerable<Item> GetOverlappingItems3(int[,] shape, Pos offset, HashSet<Item> list) {
            // TODO: validate bounds 
            var (x, y) = offset;
            var (h, w) = shape.GetLength2D();
            list.Clear();
            for (var i = 0; i < h; i++) {
                for (var j = 0; j < w; j++) {
                    if (shape[i, j] + Occupancy[i + y, j + x] == 2) list.Add(Slots[i + y, j + x].Item);
                }
            }
            return list;
        }

        // Checks if a `ghost` item overlaps a disabled slot
        // Applies the ghost shape mask to the occupancy matrix offset by ghost position and sums up the result
        // A disabled slot has a value of '3' in the occupancy matrix. 
        // Is it good enough? Who knows, only time will tell...
        public bool OveralpsDisabledSlot(int[,] shape, Pos offset) {
            var (x, y) = offset;
            var (h, w) = shape.GetLength2D();
            for (var i = 0; i < h; i++) {
                for (var j = 0; j < w; j++) {
                    if (shape[i, j] == 1 && Occupancy[i + y, j + x] == 3) return true;
                }
            }
            return false;
        }

    }
}