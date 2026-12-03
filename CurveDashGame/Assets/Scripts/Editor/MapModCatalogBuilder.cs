using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace STG.CurveDash.EditorTools
{
    /// <summary>Builds the starter map modifier pool (Phase 5) at Resources/MapModCatalog.asset. Re-running replaces the list.</summary>
    public static class MapModCatalogBuilder
    {
        const string AssetPath = "Assets/Resources/" + MapModifierService.ResourcePath + ".asset";

        [MenuItem("Curve-Dash/Map Modifiers/Build Starter Mods")]
        public static void Build()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<MapModCatalog>(AssetPath);
            if (catalog == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
                catalog = ScriptableObject.CreateInstance<MapModCatalog>();
                AssetDatabase.CreateAsset(catalog, AssetPath);
            }
            Fill(catalog);
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[MapModCatalogBuilder] Built {catalog.Mods.Count} map modifiers at {AssetPath}.");
            Selection.activeObject = catalog;
        }

        public static void Fill(MapModCatalog c)
        {
            c.Mods = new List<MapModDef>
            {
                new MapModDef { Id = "hardened", Name = "Hardened Foes", MonsterLife = 50, Experience = 15, ItemRarity = 10 },
                new MapModDef { Id = "savage", Name = "Savage Foes", MonsterDamage = 40, Experience = 15, ItemRarity = 10 },
                new MapModDef { Id = "swift", Name = "Swift Foes", MonsterSpeed = 25, Experience = 10, ItemRarity = 10 },
                new MapModDef { Id = "teeming", Name = "Teeming", MonsterCount = 40, Experience = 25 },
                new MapModDef { Id = "horde", Name = "Bloodthirsty Horde", MonsterDamage = 25, MonsterCount = 25, Experience = 20, ItemRarity = 15 },
                new MapModDef { Id = "ancient", Name = "Ancient Ground", MonsterLife = 30, MonsterDamage = 20, ItemRarity = 10, ItemLevelBonus = 3 },
                new MapModDef { Id = "relentless", Name = "Relentless", MonsterSpeed = 20, MonsterLife = 25, Experience = 15, ItemLevelBonus = 2 },
                new MapModDef { Id = "cursed_grove", Name = "Cursed Grove", MonsterDamage = 60, ItemRarity = 30 },
            };
        }
    }
}
