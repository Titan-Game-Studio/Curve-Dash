using System;
using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEngine;

namespace STG.CurveDash
{
    public enum BoonRarity { Common, Rare, Epic }

    /// <summary>A run boon (GDD §1, roguelike layer): picked after a boss, lasts until the run ends, may stack.</summary>
    [Serializable]
    public sealed class BoonDef
    {
        /// <summary>Stable id (kept in logs and future run saves).</summary>
        public string Id;
        public string Name;
        public BoonRarity Rarity;
        [Tooltip("Times it can be taken in one run; each stack adds the mods again.")]
        public int MaxStacks = 1;
        [Tooltip("Relative weight among boons of the same rarity.")]
        public float Weight = 1f;
        public List<ModTemplate> Mods = new List<ModTemplate>();
    }

    /// <summary>
    /// The run boon pool. Built by Curve-Dash/Run Boons/Build Starter Boons; loaded from Resources by
    /// <see cref="RunBoonService"/>. Adding a boon is data only.
    /// </summary>
    [CreateAssetMenu(fileName = "BoonCatalog", menuName = "Curve-Dash/Boon Catalog")]
    public class BoonCatalog : ScriptableObject
    {
        public List<BoonDef> Boons = new List<BoonDef>();

        [Header("Rarity weights per card")]
        [Tooltip("Common / Rare / Epic odds for each card after a mini boss.")]
        public Vector3 MiniBossOdds = new Vector3(60f, 32f, 8f);
        [Tooltip("Common / Rare / Epic odds for each card after an act boss. One card is always Epic when one is left.")]
        public Vector3 BossOdds = new Vector3(30f, 50f, 20f);

        public static Color RarityColor(BoonRarity rarity)
        {
            switch (rarity)
            {
                case BoonRarity.Epic: return new Color(0.93f, 0.55f, 0.2f, 1f);
                case BoonRarity.Rare: return new Color(0.98f, 0.85f, 0.35f, 1f);
                default: return new Color(0.55f, 0.72f, 1f, 1f);
            }
        }
    }
}
