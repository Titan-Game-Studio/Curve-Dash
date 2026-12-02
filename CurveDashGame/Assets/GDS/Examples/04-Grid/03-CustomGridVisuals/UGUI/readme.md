This example shows how to set custom cell sprites on an irregular shaped grid.

Select `GridBag > Background` game object in the hierarchy and expand the `GridBackground` script.
Set sprite references for enabled and disabled slots and their respective tint colors. Click "Generate grid" button.
Select `GridBag > GridGhost` and set the sprite reference in `ShapeView` script. 
"GridGhost" is the shape that indicates the shape and position of the item when you drag it over the grid. The sprite will fill up one cell in said shape. 
You can set "GridGhost" valid and invalid colors in the inspector by selecting `GridBag` game object in the hierarchy and expanding the `GridBagView` script.