This example shows how to add a grid inventory with an irregular shape.

If your game requires an inventory with disabled slots you can use a `Shape Scriptable Object` inside grid bag view data source.
To create a `Shape` go to `Create > SO > Core > Shape`, set the shape size and fill in the cells in the inspector.
Select the `GridBag` prefab in the hierarchy and expand the `GridBagView` script. Set the `GridShapeType` to `Irregular` and press "Generate grid" button.
Add some items to the initial state.

Follow the `MinimalGrid` example to add item rotation and proper ghost size.