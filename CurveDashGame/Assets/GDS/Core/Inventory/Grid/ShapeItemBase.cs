using System.Collections.Generic;
using UnityEngine;

namespace GDS.Core {
    [CreateAssetMenu(menuName = "SO/Core/ShapeItemBase", order = 10)]
    public class ShapeItemBase : ItemBase {
        public Shape Shape;
        override public Item CreateItem() => new ShapeItem() { Base = this, Name = Name, StackSize = MaxStackSize };
    }

    [System.Serializable]
    public class ShapeItem : Item {
        public Direction Direction = Direction.N;
        public int[,] BaseShape => (Base as ShapeItemBase).Shape.Mask;
        public int[,] Shape => getRotatedShape(Direction);
        public Size BaseSize => GridMath.GetSize(BaseShape);
        public Size Size => GridMath.GetSize(Shape);

        Dictionary<Direction, int[,]> cache = new();
        int[,] getRotatedShape(Direction dir) {
            if (cache.ContainsKey(dir)) return cache[dir];
            return cache[dir] = BaseShape.Rotate(Direction);
        }

        public override Item Clone() => new ShapeItem() { Id = Id, Base = Base, Name = Name, StackSize = StackSize };
    }

    public static class ShapeItemExt {
        public static Direction Direction(this Item item) => item is ShapeItem i ? i.Direction : Core.Direction.N;
    }
}