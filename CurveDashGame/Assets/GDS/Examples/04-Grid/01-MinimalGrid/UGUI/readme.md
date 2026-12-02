To create a grid inventory view, right click on a Canvas in hierarchy and select `GDS > GridBag`.
Alternatively, you can drag the `GridBag` prefab from `GDS/Core.UGUI/Views/Grid` into the hierarchy.
All "bag" views require a Store in the scene. You can add the default Store to the hierarchy by selecting `GDS > DefaultStore` in the hierarchy context menu.
The default store contains the functionality which updates the inventory on drag and drop.
Add the drag and drop system from the context menu (`GDS > DragAndDropSystem`)

Select the GridBag in the hierarchy, expand the GridBagView script and set the preferred grid size (`Data.Size`) and preferred cell size (`Config.CellSize`).
To update the view in edit mode, click `Generate Grid` button.

With `GridBagView script` selected, add some empty items to the initial state list (`Data.InitialState`) and populate them with test items from `GDS/Common/SO/Grid/GridItems`.
At this point you should be able to move items inside the grid, but the "ghost" item does not respect the item size and cannot be rotated.
Go to `GDS/Core.UGUI/Views/Grid` and drag the GridItem prefab into the hierarchy as a child of `DragAndDropSystem`, then expand the `DragAndDropSystem` script and update the Ghost Prefab reference with the newly created GridIem. (You can delete the old Item).
You can se the pivot of the GridItem to center `(0.5, 0.5)` if you want the item to appear centered at the cursor position.

To add item rotation on right click, select `DragAndDropSystem` in the hierarchy and add `RotateGhostBehavior` component to it (`GDS/Core.UGUI/Systems/Grid`).
You can animate ghost item rotation by toggling on Rotation Transition variable on the GridItem (`GridItemView > Rotation Transition`)