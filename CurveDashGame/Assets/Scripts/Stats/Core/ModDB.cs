using System;
using System.Collections.Generic;

namespace STG.CurveDash.StatEngine
{
    /// <summary>
    /// Modifiers bucketed by stat, with an optional parent chain (skill DB → player DB).
    /// Queries walk this DB and then its parents. Build it on change, not every frame.
    /// </summary>
    public sealed class ModDB
    {
        readonly Dictionary<StatId, List<Modifier>> _mods = new Dictionary<StatId, List<Modifier>>();

        public ModDB Parent { get; set; }
        public int Count { get; private set; }

        public ModDB(ModDB parent = null)
        {
            Parent = parent;
        }

        // ---------------------------------------------------------------- mutation

        public void Add(Modifier mod)
        {
            if (!_mods.TryGetValue(mod.Stat, out var list))
            {
                list = new List<Modifier>();
                _mods.Add(mod.Stat, list);
            }
            list.Add(mod);
            Count++;
        }

        public void Add(Modifier mod, object source) => Add(mod.WithSource(source));

        public void AddRange(IEnumerable<Modifier> mods, object source = null)
        {
            if (mods == null) return;
            foreach (var mod in mods)
                Add(source != null ? mod.WithSource(source) : mod);
        }

        /// <summary>Removes every modifier whose Source equals <paramref name="source"/> (this DB only). Returns how many were removed.</summary>
        public int RemoveBySource(object source)
        {
            int removed = 0;
            foreach (var list in _mods.Values)
                removed += list.RemoveAll(m => Equals(m.Source, source));
            Count -= removed;
            return removed;
        }

        public void Clear()
        {
            _mods.Clear();
            Count = 0;
        }

        // ---------------------------------------------------------------- queries

        public float Sum(ModOp op, in CalcQuery q, StatId stat)
        {
            float result = 0f;
            for (var db = this; db != null; db = db.Parent)
                result += db.SumLocal(op, q, stat);
            return result;
        }

        public float Sum(ModOp op, in CalcQuery q, IReadOnlyList<StatId> stats)
        {
            float result = 0f;
            for (int i = 0; i < stats.Count; i++)
                result += Sum(op, q, stats[i]);
            return result;
        }

        /// <summary>Product of (1 + v/100) over all matching MORE modifiers.</summary>
        public float More(in CalcQuery q, StatId stat)
        {
            float result = 1f;
            for (var db = this; db != null; db = db.Parent)
            {
                if (!db._mods.TryGetValue(stat, out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list[i];
                    if (m.Op != ModOp.More || !Matches(m, q, out float scale)) continue;
                    result *= 1f + m.Value * scale / 100f;
                }
            }
            return result;
        }

        public float More(in CalcQuery q, IReadOnlyList<StatId> stats)
        {
            float result = 1f;
            for (int i = 0; i < stats.Count; i++)
                result *= More(q, stats[i]);
            return result;
        }

        public bool Flag(in CalcQuery q, StatId stat)
        {
            for (var db = this; db != null; db = db.Parent)
            {
                if (!db._mods.TryGetValue(stat, out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list[i];
                    if (m.Op == ModOp.Flag && m.Value != 0f && Matches(m, q, out _)) return true;
                }
            }
            return false;
        }

        /// <summary>First matching OVERRIDE, searching this DB before its parents.</summary>
        public bool TryOverride(in CalcQuery q, StatId stat, out float value)
        {
            for (var db = this; db != null; db = db.Parent)
            {
                if (!db._mods.TryGetValue(stat, out var list)) continue;
                for (int i = 0; i < list.Count; i++)
                {
                    var m = list[i];
                    if (m.Op == ModOp.Override && Matches(m, q, out _))
                    {
                        value = m.Value;
                        return true;
                    }
                }
            }
            value = 0f;
            return false;
        }

        /// <summary>(1 + ΣInc/100) × ΠMore for the given stats.</summary>
        public float IncMore(in CalcQuery q, IReadOnlyList<StatId> stats) => (1f + Sum(ModOp.Inc, q, stats) / 100f) * More(q, stats);

        public float IncMore(in CalcQuery q, StatId stat) => (1f + Sum(ModOp.Inc, q, stat) / 100f) * More(q, stat);

        /// <summary>Override if present, else (extraBase + ΣBase) × (1 + ΣInc/100) × ΠMore.</summary>
        public float Calc(in CalcQuery q, StatId stat, float extraBase = 0f)
        {
            if (TryOverride(q, stat, out float ov)) return ov;
            return (extraBase + Sum(ModOp.Base, q, stat)) * IncMore(q, stat);
        }

        /// <summary>Like <see cref="Calc(in CalcQuery, StatId, float)"/> but summing several stats together (e.g. Strength + AllAttributes).</summary>
        public float Calc(in CalcQuery q, IReadOnlyList<StatId> stats, float extraBase = 0f)
        {
            if (stats.Count > 0 && TryOverride(q, stats[0], out float ov)) return ov;
            return (extraBase + Sum(ModOp.Base, q, stats)) * IncMore(q, stats);
        }

        // ---------------------------------------------------------------- matching

        float SumLocal(ModOp op, in CalcQuery q, StatId stat)
        {
            if (!_mods.TryGetValue(stat, out var list)) return 0f;
            float result = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                if (m.Op != op || !Matches(m, q, out float scale)) continue;
                result += m.Value * scale;
            }
            return result;
        }

        /// <summary>
        /// Scope: the query must contain all of the modifier's scope bits.
        /// Tags: none = always; otherwise any bit in common, or all bits when MatchAll is set.
        /// Conditions: all must hold; PerAmount conditions multiply the value via <paramref name="scale"/>.
        /// </summary>
        public static bool Matches(in Modifier m, in CalcQuery q, out float scale)
        {
            scale = 1f;
            if ((q.Scope & m.Scope) != m.Scope) return false;

            if (m.Tags != SkillTag.None)
            {
                if ((m.Tags & SkillTag.MatchAll) != 0)
                {
                    var need = m.Tags & ~SkillTag.MatchAll;
                    if ((q.Tags & need) != need) return false;
                }
                else if ((q.Tags & m.Tags) == 0)
                {
                    return false;
                }
            }

            var conds = m.Conditions;
            if (conds == null) return true;
            var actor = q.Actor;
            for (int i = 0; i < conds.Length; i++)
            {
                var c = conds[i];
                switch (c.Kind)
                {
                    case ConditionKind.Flag:
                        if (actor == null || !actor.Has(c.Flag)) return false;
                        break;
                    case ConditionKind.NotFlag:
                        if (actor != null && actor.Has(c.Flag)) return false;
                        break;
                    case ConditionKind.PerAmount:
                        if (c.Amount <= 0f) break;
                        scale *= (float)Math.Floor((actor?.GetStat(c.Stat) ?? 0f) / c.Amount);
                        break;
                    case ConditionKind.StatAtLeast:
                        if ((actor?.GetStat(c.Stat) ?? 0f) < c.Amount) return false;
                        break;
                }
            }
            return true;
        }
    }
}
