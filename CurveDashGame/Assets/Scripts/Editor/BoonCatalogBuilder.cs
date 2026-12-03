using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEditor;
using UnityEngine;

namespace STG.CurveDash.EditorTools
{
    /// <summary>
    /// Builds the starter run boon pool (Phase 5) at Resources/BoonCatalog.asset: 8 common, 5 rare, 4 epic boons
    /// using stats the game applies today (damage, speed, crit, life, defences, resistances). Re-running replaces
    /// the list; edit the asset afterwards to tune values.
    /// </summary>
    public static class BoonCatalogBuilder
    {
        const string AssetPath = "Assets/Resources/" + RunBoonService.ResourcePath + ".asset";

        static ModTemplate Inc(StatId s, float v) => ModTemplate.Fixed(s, ModOp.Inc, v);
        static ModTemplate More(StatId s, float v) => ModTemplate.Fixed(s, ModOp.More, v);
        static ModTemplate Flat(StatId s, float v) => ModTemplate.Fixed(s, ModOp.Base, v);

        static BoonDef B(string id, string name, BoonRarity rarity, params ModTemplate[] mods) => new BoonDef
        {
            Id = id,
            Name = name,
            Rarity = rarity,
            MaxStacks = rarity == BoonRarity.Common ? 5 : rarity == BoonRarity.Rare ? 3 : 1,
            Weight = 1f,
            Mods = new List<ModTemplate>(mods),
        };

        [MenuItem("Curve-Dash/Run Boons/Build Starter Boons")]
        public static void Build()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<BoonCatalog>(AssetPath);
            if (catalog == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                catalog = ScriptableObject.CreateInstance<BoonCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }
            Fill(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[BoonCatalogBuilder] Built {catalog.Boons.Count} boons at {AssetPath}.");
            Selection.activeObject = catalog;
        }

        public static void Fill(BoonCatalog c)
        {
            c.Boons = new List<BoonDef>
            {
                // Common: small, stack up to 5.
                B("keen_edge", "Keen Edge", BoonRarity.Common, Inc(StatId.Damage, 12)),
                B("second_wind", "Second Wind", BoonRarity.Common, Flat(StatId.Life, 30)),
                B("swift_hands", "Swift Hands", BoonRarity.Common, Inc(StatId.AttackSpeed, 7), Inc(StatId.CastSpeed, 7)),
                B("sharp_eye", "Sharp Eye", BoonRarity.Common, Inc(StatId.CritChance, 20)),
                B("thick_hide", "Thick Hide", BoonRarity.Common, Flat(StatId.Armour, 80), Flat(StatId.Evasion, 60)),
                B("spark_touch", "Spark Touch", BoonRarity.Common, Inc(StatId.ElementalDamage, 15)),
                B("brute_force", "Brute Force", BoonRarity.Common, Inc(StatId.PhysicalDamage, 18)),
                B("warding_charm", "Warding Charm", BoonRarity.Common, Flat(StatId.ElementalResist, 8)),

                // Rare: stronger mixes, stack up to 3.
                B("executioner", "Executioner", BoonRarity.Rare, Inc(StatId.Damage, 20), Flat(StatId.CritMultiplier, 25)),
                B("iron_heart", "Iron Heart", BoonRarity.Rare, Flat(StatId.Life, 70), Flat(StatId.Armour, 100)),
                B("tempest", "Tempest", BoonRarity.Rare, Inc(StatId.AttackSpeed, 15), Inc(StatId.CastSpeed, 15)),
                B("prism", "Prism", BoonRarity.Rare, Inc(StatId.ElementalDamage, 30), Flat(StatId.ElementalResist, 6)),
                B("hunters_patience", "Hunter's Patience", BoonRarity.Rare, Inc(StatId.CritChance, 35), Inc(StatId.Damage, 10)),

                // Epic: build-defining, once per run.
                B("wrath", "Wrath of the Wilds", BoonRarity.Epic, More(StatId.Damage, 30)),
                B("unbreakable_oath", "Unbreakable Oath", BoonRarity.Epic, Flat(StatId.Life, 150), Flat(StatId.Armour, 200)),
                B("overdrive", "Overdrive", BoonRarity.Epic, More(StatId.AttackSpeed, 25), More(StatId.CastSpeed, 25)),
                B("killing_intent", "Killing Intent", BoonRarity.Epic, Inc(StatId.CritChance, 50), Flat(StatId.CritMultiplier, 50)),
            };
        }
    }
}
