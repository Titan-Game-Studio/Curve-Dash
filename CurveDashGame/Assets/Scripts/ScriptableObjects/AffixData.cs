using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEngine;

namespace STG.CurveDash
{
    public enum AffixType
    {
        Prefix,
        Suffix
    }

    /// <summary>
    /// Item categories an affix is allowed to spawn on. An affix with an empty AllowedTags list
    /// can roll on ANY item; otherwise it only rolls on items that share at least one tag.
    /// Items declare their tags via <see cref="ItemData.GetAffixTags"/>.
    /// </summary>
    public enum ItemTag
    {
        Weapon,
        Armour,
        Accessory,
        Ring,
        Amulet,
        Belt,
        Flask,
    }

    /// <summary>A simple inclusive value band, used for a hybrid affix's extra stats.</summary>
    [System.Serializable]
    public class ValueRange
    {
        public float MinValue;
        public float MaxValue;
    }

    /// <summary>
    /// One value band of an affix, gated by item level and weighted for rarity.
    /// Stronger tiers normally require a higher item level and use a lower spawn weight.
    /// </summary>
    [System.Serializable]
    public class AffixTier
    {
        [Tooltip("Optional cosmetic label, e.g. T1 / T2.")]
        public string TierName;

        [Tooltip("Minimum item level required for this tier to be eligible to roll.")]
        public int RequiredItemLevel = 0;

        public float MinValue;
        public float MaxValue;

        [Tooltip("Spawn weight. Higher = more common. Use a lower weight for strong tiers so they stay rare.")]
        public int Weight = 1000;

        [Tooltip("Hybrid affixes only: one band per AffixData.ExtraStats entry (aligned by index). " +
                 "Leave empty for single-stat affixes.")]
        public List<ValueRange> ExtraRanges = new List<ValueRange>();

        [Tooltip("Stat-engine modifiers this tier grants (StatId, Op, Scope, Tags, Min..Max). When filled, these replace " +
                 "the legacy Stat/ExtraStats bands. Fill automatically via Curve-Dash/Stat Engine/Migrate Affix Tiers.")]
        public List<ModTemplate> Mods = new List<ModTemplate>();

        public bool HasStructuredMods => Mods != null && Mods.Count > 0;
    }

    [CreateAssetMenu(fileName = "NewAffix", menuName = "Curve-Dash/Items/Affix Template")]
    public class AffixData : ScriptableObject
    {
        public string AffixName;
        public AffixType TypeOfAffix; // Tiền tố hay Hậu tố
        public StatType Stat;

        [Header("Mod Group (mutual exclusion)")]
        [Tooltip("Affixes sharing a non-empty ModGroup are mutually exclusive on one item (PoE 'mod groups' — " +
                 "e.g. two different +Life affixes can't co-exist). Leave EMPTY to group by AffixName " +
                 "(each affix only excludes itself, matching legacy behaviour).")]
        public string ModGroup;

        [Header("Hybrid (extra stats)")]
        [Tooltip("Additional stats granted alongside the primary Stat (e.g. +Life AND +Mana). " +
                 "Each tier supplies a matching ExtraRanges band by index. Leave EMPTY for single-stat affixes.")]
        public List<StatType> ExtraStats = new List<StatType>();

        [Header("Spawn Restriction")]
        [Tooltip("Item categories this affix may roll on. Leave EMPTY to allow any item.")]
        public List<ItemTag> AllowedTags = new List<ItemTag>();

        [Header("Tiers (item-level gated, weighted)")]
        [Tooltip("Each tier is a value band gated by item level with its own spawn weight. " +
                 "If left empty, the legacy Min/Max range below is used as a single open tier.")]
        public List<AffixTier> Tiers = new List<AffixTier>();

        [Header("Legacy Range (used only when Tiers is empty)")]
        public float MinValue;
        public float MaxValue;

        /// <summary>True if this affix may roll on an item carrying any of the given tags.</summary>
        public bool CanRollOn(IReadOnlyList<ItemTag> itemTags)
        {
            if (AllowedTags == null || AllowedTags.Count == 0) return true; // unrestricted
            if (itemTags == null) return false;
            for (int i = 0; i < itemTags.Count; i++)
                if (AllowedTags.Contains(itemTags[i])) return true;
            return false;
        }

        /// <summary>
        /// Tiers whose RequiredItemLevel &lt;= itemLevel. When no tiers are authored, yields a single
        /// synthesized tier from the legacy Min/Max range so existing affix assets keep working.
        /// </summary>
        public IEnumerable<AffixTier> GetEligibleTiers(int itemLevel)
        {
            if (Tiers != null && Tiers.Count > 0)
            {
                foreach (var t in Tiers)
                    if (t != null && t.RequiredItemLevel <= itemLevel)
                        yield return t;
            }
            else
            {
                yield return new AffixTier
                {
                    RequiredItemLevel = 0,
                    MinValue = MinValue,
                    MaxValue = MaxValue,
                    Weight = 1000,
                };
            }
        }

        /// <summary>
        /// Key used to decide which affixes are mutually exclusive on one item. Defaults to the affix
        /// name (legacy: each affix only blocks itself) unless an explicit ModGroup is set.
        /// </summary>
        public string GroupKey => string.IsNullOrEmpty(ModGroup) ? AffixName : ModGroup;

        /// <summary>Integer-only stats stay integers; everything else keeps its fractional roll.</summary>
        private static float RollValue(StatType stat, float min, float max)
        {
            float v = Random.Range(min, max);
            if (stat == StatType.IncreasedPhysicalDamage || stat == StatType.IncreasedAttackSpeed)
                v = Mathf.Round(v);
            return v;
        }

        /// <summary>Resolves the (min,max) band for the i-th stat: -1 = primary, otherwise an extra stat.</summary>
        private void GetBand(AffixTier tier, int extraIndex, out float min, out float max)
        {
            if (extraIndex < 0 || ExtraStats == null || extraIndex >= ExtraStats.Count
                || tier.ExtraRanges == null || extraIndex >= tier.ExtraRanges.Count
                || tier.ExtraRanges[extraIndex] == null)
            {
                // Primary band, or an extra stat with no authored range → reuse the primary band.
                min = tier.MinValue;
                max = tier.MaxValue;
                return;
            }
            min = tier.ExtraRanges[extraIndex].MinValue;
            max = tier.ExtraRanges[extraIndex].MaxValue;
        }

        /// <summary>
        /// Rolls every StatModifier this affix grants from a specific tier: the primary Stat plus any
        /// hybrid ExtraStats. All modifiers share this affix's name so they count as one prefix/suffix.
        /// </summary>
        public List<StatModifier> RollTierMods(AffixTier tier)
        {
            var mods = new List<StatModifier>();
            GetBand(tier, -1, out float pMin, out float pMax);
            mods.Add(new StatModifier(Stat, RollValue(Stat, pMin, pMax), AffixName, TypeOfAffix));

            if (ExtraStats != null)
            {
                for (int i = 0; i < ExtraStats.Count; i++)
                {
                    GetBand(tier, i, out float min, out float max);
                    mods.Add(new StatModifier(ExtraStats[i], RollValue(ExtraStats[i], min, max), AffixName, TypeOfAffix));
                }
            }
            return mods;
        }

        /// <summary>(stat, midpoint) for every stat this affix grants on a tier — used by the power budget.</summary>
        public IEnumerable<(StatType stat, float midpoint)> TierMidpoints(AffixTier tier)
        {
            GetBand(tier, -1, out float pMin, out float pMax);
            yield return (Stat, (pMin + pMax) * 0.5f);

            if (ExtraStats != null)
            {
                for (int i = 0; i < ExtraStats.Count; i++)
                {
                    GetBand(tier, i, out float min, out float max);
                    yield return (ExtraStats[i], (min + max) * 0.5f);
                }
            }
        }

        /// <summary>Rolls only the primary StatModifier from a tier. Kept for legacy single-stat callers.</summary>
        public StatModifier RollTier(AffixTier tier)
        {
            GetBand(tier, -1, out float min, out float max);
            return new StatModifier(Stat, RollValue(Stat, min, max), AffixName, TypeOfAffix);
        }

        // ------------------------------------------------------------------ stat engine

        /// <summary>Stable id stored in saves (<see cref="RolledAffix.AffixId"/>): the asset name.</summary>
        public string AffixId => name;

        /// <summary>
        /// Stat-engine templates for a tier: the authored <see cref="AffixTier.Mods"/>, or — for affixes not migrated yet —
        /// templates derived from the legacy Stat/ExtraStats bands through <see cref="StatTypeBridge"/>.
        /// </summary>
        public List<ModTemplate> GetTemplates(AffixTier tier)
        {
            if (tier == null) return new List<ModTemplate>();
            if (tier.HasStructuredMods) return tier.Mods;
            return BuildLegacyTemplates(tier);
        }

        /// <summary>Legacy Stat/ExtraStats bands of a tier expressed as templates (used by the migration tool).</summary>
        public List<ModTemplate> BuildLegacyTemplates(AffixTier tier)
        {
            var list = new List<ModTemplate>();
            GetBand(tier, -1, out float pMin, out float pMax);
            StatTypeBridge.AppendTemplates(Stat, pMin, pMax, list);
            if (ExtraStats != null)
            {
                for (int i = 0; i < ExtraStats.Count; i++)
                {
                    GetBand(tier, i, out float min, out float max);
                    StatTypeBridge.AppendTemplates(ExtraStats[i], min, max, list);
                }
            }
            return list;
        }

        /// <summary>Tier by save index; index -1 or an affix without tiers resolves to the synthesized legacy tier.</summary>
        public AffixTier GetTier(int tierIndex)
        {
            if (Tiers != null && Tiers.Count > 0)
                return tierIndex >= 0 && tierIndex < Tiers.Count ? Tiers[tierIndex] : null;
            foreach (var t in GetEligibleTiers(int.MaxValue)) return t;
            return null;
        }

        /// <summary>Index of a tier inside <see cref="Tiers"/> (-1 for the synthesized legacy tier).</summary>
        public int IndexOfTier(AffixTier tier) => Tiers != null ? Tiers.IndexOf(tier) : -1;

        /// <summary>Rolls this affix on a tier into its saveable form.</summary>
        public RolledAffix RollStructured(AffixTier tier)
        {
            var templates = GetTemplates(tier);
            var values = ModTemplate.Roll(templates, () => Random.value);
            return new RolledAffix(AffixId, IndexOfTier(tier), values);
        }

        /// <summary>Rebuilds the engine modifiers of a rolled affix. Returns false if the tier no longer exists.</summary>
        public bool AppendModifiers(RolledAffix rolled, List<Modifier> output)
        {
            if (rolled == null) return false;
            var tier = GetTier(rolled.TierIndex);
            if (tier == null) return false;
            ModTemplate.AppendModifiers(GetTemplates(tier), rolled.Values, output);
            return true;
        }

        /// <summary>Legacy uniform roll over the legacy Min/Max range. Kept for older callers.</summary>
        public StatModifier Roll()
        {
            float rolledValue = Random.Range(MinValue, MaxValue);
            if (Stat == StatType.IncreasedPhysicalDamage || Stat == StatType.IncreasedAttackSpeed)
            {
                rolledValue = Mathf.Round(rolledValue);
            }
            return new StatModifier(Stat, rolledValue, AffixName, TypeOfAffix);
        }
    }
}
