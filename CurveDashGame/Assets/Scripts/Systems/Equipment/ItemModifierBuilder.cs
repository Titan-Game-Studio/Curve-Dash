using System;
using System.Collections.Generic;
using STG.CurveDash.Inventory;
using STG.CurveDash.StatEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// Item → stat engine. Produces the <see cref="Modifier"/> list an equipped item adds to the player ModDB,
    /// and the <see cref="WeaponStats"/> a weapon feeds into attack skills. Replaces the name-based
    /// <see cref="AffixStatMapper"/> once the game reads from the engine (Phase 2 step 4).
    /// </summary>
    public static class ItemModifierBuilder
    {
        /// <summary>Modifiers from an item's base stats and legacy rolled affixes.</summary>
        public static void AppendItem(CurveDashItem item, List<Modifier> output)
        {
            if (item == null) return;
            StatTypeBridge.Append(item.GetAllModifiers(), output);
        }

        /// <summary>Modifiers from an item asset alone (no rolled state).</summary>
        public static void AppendItem(ItemData data, List<Modifier> output)
        {
            if (data == null) return;
            StatTypeBridge.Append(data.GetStatModifiers(), output);
        }

        /// <summary>
        /// Modifiers from structured rolled affixes. <paramref name="findAffix"/> resolves an affix id (asset name)
        /// to its <see cref="AffixData"/>; unknown ids are skipped and counted.
        /// </summary>
        public static int AppendRolled(IEnumerable<RolledAffix> rolled, Func<string, AffixData> findAffix, List<Modifier> output)
        {
            if (rolled == null || findAffix == null) return 0;
            int missing = 0;
            foreach (var r in rolled)
            {
                var affix = r != null ? findAffix(r.AffixId) : null;
                if (affix == null || !affix.AppendModifiers(r, output)) missing++;
            }
            return missing;
        }

        /// <summary>Weapon base numbers for attack skills. Null data means unarmed.</summary>
        public static WeaponStats ToWeaponStats(WeaponData weapon)
        {
            if (weapon == null) return WeaponStats.Unarmed();
            var w = new WeaponStats
            {
                AttacksPerSecond = weapon.BaseAttackSpeed > 0f ? weapon.BaseAttackSpeed : 1f,
                Range = weapon.BaseAttackRange,
                Scope = WeaponScope(weapon),
            };
            w.SetDamage(DamageType.Physical, weapon.BaseMinDamage, Math.Max(weapon.BaseMinDamage, weapon.BaseMaxDamage));
            return w;
        }

        public static ModScope WeaponScope(WeaponData weapon)
        {
            switch (weapon)
            {
                case BowData _: return ModScope.Bow | ModScope.TwoHand;
                case TwoHandedWeaponData _: return ModScope.TwoHand;
                case OneHandedWeaponData _: return ModScope.OneHand;
                case null: return ModScope.Unarmed;
                default: return ModScope.None;
            }
        }
    }
}
