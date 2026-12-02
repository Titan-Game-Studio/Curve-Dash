using GDS.Core;

namespace GDS.Demos.Arpg {

    public class CharacterStats {
        public IntRange PhysicalDamage = new();
        public float AttackSpeed;
        public int Armor;
        public int BlockChance;
        public float Dps => PhysicalDamage.Avg * AttackSpeed;
    }

    public class CharacterSheet {
        public Observable<CharacterStats> Stats = new(new());

        Equipment Equipment;
        public void Init(Equipment equipment) {
            Equipment = equipment;
            equipment.OnCollectionChanged += OnEquipmentChanged;
            OnEquipmentChanged();
        }

        public void Reset() {
            Stats.SetValue(new());
        }

        void OnEquipmentChanged() {
            CharacterStats stats = new();
            foreach (var item in Equipment.Items) {
                if (item is Arpg_Armor a) { stats.Armor += a.Armor; }
                if (item is Arpg_Shield s) { stats.Armor += s.Armor; stats.BlockChance = s.BlockChance; }
                if (item is Arpg_Weapon w) {
                    stats.PhysicalDamage += w.ItemBase.PhysicalDamage.Clone();
                    stats.AttackSpeed = stats.AttackSpeed == 0 ? w.ItemBase.AttackSpeed : (stats.AttackSpeed + w.ItemBase.AttackSpeed) / 2;
                }
            }

            Stats.SetValue(stats);
        }
    }
}
