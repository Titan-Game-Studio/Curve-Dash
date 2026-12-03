using System;
using System.Collections.Generic;

namespace STG.CurveDash.StatEngine
{
    /// <summary>
    /// Authoring form of a <see cref="Modifier"/> whose value is a band (Min..Max) instead of a number.
    /// Affix tiers, gem levels and passive nodes store these; rolling picks a value inside the band.
    /// A fixed value is simply Min == Max.
    /// </summary>
    [Serializable]
    public struct ModTemplate
    {
        public StatId Stat;
        public ModOp Op;
        public ModScope Scope;
        public SkillTag Tags;
        public float Min;
        public float Max;

        /// <summary>Round the rolled value to a whole number (most PoE-style percentages are integers).</summary>
        public bool Integer;

        /// <summary>
        /// Reuse the previous template's roll fraction, so linked values move together
        /// (e.g. "Adds X to Y damage" where min and max should not cross).
        /// </summary>
        public bool SameRollAsPrevious;

        public ModTemplate(StatId stat, ModOp op, float min, float max, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None, bool integer = false, bool sameRollAsPrevious = false)
        {
            Stat = stat;
            Op = op;
            Min = min;
            Max = max;
            Scope = scope;
            Tags = tags;
            Integer = integer;
            SameRollAsPrevious = sameRollAsPrevious;
        }

        public static ModTemplate Fixed(StatId stat, ModOp op, float value, ModScope scope = ModScope.None, SkillTag tags = SkillTag.None)
            => new ModTemplate(stat, op, value, value, scope, tags);

        public float Midpoint => (Min + Max) * 0.5f;

        /// <summary>Value at roll fraction <paramref name="t"/> in [0,1] (0 = Min, 1 = Max).</summary>
        public float ValueAt(float t)
        {
            if (t < 0f) t = 0f; else if (t > 1f) t = 1f;
            float v = Min + (Max - Min) * t;
            return Integer ? (float)Math.Round(v, MidpointRounding.AwayFromZero) : v;
        }

        public Modifier ToModifier(float value) => new Modifier(Stat, Op, value, Scope, Tags);

        public Modifier ToModifierAt(float t) => ToModifier(ValueAt(t));

        /// <summary>
        /// Rolls one value per template. <paramref name="nextFraction"/> returns a uniform [0,1] number
        /// (UnityEngine.Random.value at runtime, a seeded source in tests). Linked templates reuse the previous fraction.
        /// </summary>
        public static float[] Roll(IReadOnlyList<ModTemplate> templates, Func<float> nextFraction)
        {
            if (templates == null || templates.Count == 0) return Array.Empty<float>();
            var values = new float[templates.Count];
            float t = 0f;
            for (int i = 0; i < templates.Count; i++)
            {
                if (i == 0 || !templates[i].SameRollAsPrevious) t = nextFraction();
                values[i] = templates[i].ValueAt(t);
            }
            return values;
        }

        /// <summary>Builds modifiers from templates and previously rolled values (missing values fall back to the midpoint).</summary>
        public static void AppendModifiers(IReadOnlyList<ModTemplate> templates, IReadOnlyList<float> values, List<Modifier> output, float scale = 1f)
        {
            if (templates == null) return;
            for (int i = 0; i < templates.Count; i++)
            {
                float v = values != null && i < values.Count ? values[i] : templates[i].Midpoint;
                output.Add(templates[i].ToModifier(v * scale));
            }
        }

        public override string ToString() => $"{Op} {Stat} {Min}-{Max}" + (Scope != ModScope.None ? $" [{Scope}]" : "") + (Tags != SkillTag.None ? $" <{Tags}>" : "");
    }

    /// <summary>One rolled affix as stored in a save: which affix, which tier, and the rolled numbers.</summary>
    [Serializable]
    public sealed class RolledAffix
    {
        /// <summary>Stable affix id (the AffixData asset name).</summary>
        public string AffixId;
        public int TierIndex;
        public float[] Values = Array.Empty<float>();

        public RolledAffix() { }

        public RolledAffix(string affixId, int tierIndex, float[] values)
        {
            AffixId = affixId;
            TierIndex = tierIndex;
            Values = values ?? Array.Empty<float>();
        }

        public RolledAffix Clone() => new RolledAffix(AffixId, TierIndex, (float[])Values.Clone());
    }
}
