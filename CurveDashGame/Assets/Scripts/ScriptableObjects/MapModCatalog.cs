using System;
using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash
{
    /// <summary>
    /// A map modifier (GDD §6): picked before a run, makes monsters harder in exchange for better rewards.
    /// All values are percentages except <see cref="ItemLevelBonus"/>.
    /// </summary>
    [Serializable]
    public sealed class MapModDef
    {
        /// <summary>Stable id stored in <see cref="UserData.MapMods"/>.</summary>
        public string Id;
        public string Name;

        [Header("Monsters")]
        public float MonsterLife;
        public float MonsterDamage;
        public float MonsterSpeed;
        [Tooltip("More monsters per wave, in percent.")]
        public float MonsterCount;

        [Header("Rewards")]
        public float Experience;
        [Tooltip("Percent chance that each offered item is upgraded one rarity tier (up to Rare).")]
        public float ItemRarity;
        public int ItemLevelBonus;
    }

    /// <summary>Map modifier pool. Built by Curve-Dash/Map Modifiers/Build Starter Mods; loaded by <see cref="MapModifierService"/>.</summary>
    [CreateAssetMenu(fileName = "MapModCatalog", menuName = "Curve-Dash/Map Mod Catalog")]
    public class MapModCatalog : ScriptableObject
    {
        public List<MapModDef> Mods = new List<MapModDef>();

        public MapModDef Find(string id)
        {
            foreach (var m in Mods) if (m != null && m.Id == id) return m;
            return null;
        }
    }
}
