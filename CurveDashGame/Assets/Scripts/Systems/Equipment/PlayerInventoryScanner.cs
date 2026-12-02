using STG.CurveDash.Inventory;

namespace STG.CurveDash
{
    /// <summary>Finds partner items (arrows, shields, weapons) in the player's bag and equipment for SmartEquip.</summary>
    public class PlayerInventoryScanner : IInventoryScanner
    {
        private readonly PlayerInventoryService _inventory;

        public PlayerInventoryScanner(PlayerInventoryService inventory)
        {
            _inventory = inventory;
        }

        public OffHandData FindFirstArrow() => _inventory.FindFirst<OffHandData>(d => d.SubType == OffHandType.Arrow);

        public OffHandData FindFirstShield() => _inventory.FindFirst<OffHandData>(d => d.SubType == OffHandType.Shield);

        public OneHandedWeaponData FindFirstOneHandedWeapon() => _inventory.FindFirst<OneHandedWeaponData>();

        public BowData FindFirstBow() => _inventory.FindFirst<BowData>();
    }
}
