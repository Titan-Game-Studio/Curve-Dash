using System;
using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash.Stats
{
    /// <summary>How a <see cref="StatMod"/> contributes to a stat. Order of application: Flat → PercentAdd (summed) → PercentMult.</summary>
    public enum StatModType
    {
        Flat = 0,
        PercentAdd = 1,
        PercentMult = 2,
    }

    /// <summary>A runtime modifier on a character <see cref="Stat"/>, tagged with the object that owns it so it can be removed as a group.</summary>
    public sealed class StatMod
    {
        public readonly float Value;
        public readonly StatModType Type;
        public readonly object Source;

        public StatMod(float value, StatModType type, object source)
        {
            Value = value;
            Type = type;
            Source = source;
        }
    }

    /// <summary>
    /// A named character stat. Value = clamp((BaseValue + Formula + ΣFlat) × (1 + ΣPercentAdd) × Π(1 + PercentMult), 0, Cap).
    /// Formula stats recalculate automatically when a stat they depend on changes.
    /// </summary>
    public class Stat
    {
        public string Name { get; }
        public float Cap { get; }

        private float _baseValue;
        private float _value;
        private readonly List<StatMod> _modifiers = new List<StatMod>();
        private readonly Func<StatsHandler, float> _formula;
        private readonly string[] _dependencies;
        protected StatsHandler Handler { get; private set; }

        /// <summary>Raised when <see cref="Value"/> changes.</summary>
        public event Action onValueChange;
        internal event Action onValueChangeInternal;

        public Stat(string name, float baseValue, float cap = -1f, Func<StatsHandler, float> formula = null, params string[] dependencies)
        {
            Name = name;
            _baseValue = baseValue;
            Cap = cap;
            _formula = formula;
            _dependencies = dependencies ?? Array.Empty<string>();
        }

        public float Value => _value;

        public float BaseValue
        {
            get => _baseValue;
            set
            {
                if (Mathf.Approximately(_baseValue, value)) return;
                _baseValue = value;
                CalculateValue();
            }
        }

        public IReadOnlyList<StatMod> Modifiers => _modifiers;

        internal virtual void Initialize(StatsHandler handler)
        {
            Handler = handler;
            foreach (var dep in _dependencies)
            {
                var stat = handler.GetStat(dep);
                if (stat != null) stat.onValueChangeInternal += CalculateValue;
                else Debug.LogWarning($"[Stats] '{Name}' depends on missing stat '{dep}'.");
            }
        }

        internal virtual void ApplyStartValues() => CalculateValue();

        /// <summary>Adds <paramref name="amount"/> to <see cref="BaseValue"/> (e.g. granting Free Points).</summary>
        public void Add(float amount) => BaseValue = _baseValue + amount;

        public void AddModifier(StatMod modifier)
        {
            if (modifier == null) return;
            _modifiers.Add(modifier);
            CalculateValue();
        }

        public bool RemoveModifier(StatMod modifier)
        {
            if (!_modifiers.Remove(modifier)) return false;
            CalculateValue();
            return true;
        }

        public bool RemoveModifiersFromSource(object source)
        {
            if (_modifiers.RemoveAll(m => ReferenceEquals(m.Source, source)) == 0) return false;
            CalculateValue();
            return true;
        }

        public void CalculateValue()
        {
            float final = _baseValue + (_formula != null && Handler != null ? _formula(Handler) : 0f);
            float percentAdd = 0f;
            float percentMult = 1f;
            foreach (var mod in _modifiers)
            {
                switch (mod.Type)
                {
                    case StatModType.Flat: final += mod.Value; break;
                    case StatModType.PercentAdd: percentAdd += mod.Value; break;
                    case StatModType.PercentMult: percentMult *= 1f + mod.Value; break;
                }
            }
            final *= (1f + percentAdd) * percentMult;
            if (Cap >= 0f) final = Mathf.Clamp(final, 0f, Cap);

            if (Mathf.Approximately(_value, final)) return;
            _value = final;
            OnValueRecalculated();
            onValueChange?.Invoke();
            onValueChangeInternal?.Invoke();
        }

        protected virtual void OnValueRecalculated() { }

        public override string ToString() => $"{Name}: {Value}";
    }

    /// <summary>A resource stat (Life, Mana, Energy Shield) with a current value clamped to [0, Value].</summary>
    public class Attribute : Stat
    {
        private readonly float _startCurrentFraction;
        private float _currentValue;

        public event Action onCurrentValueChange;

        public Attribute(string name, float baseValue, float startCurrentFraction = 1f, float cap = -1f,
            Func<StatsHandler, float> formula = null, params string[] dependencies)
            : base(name, baseValue, cap, formula, dependencies)
        {
            _startCurrentFraction = Mathf.Clamp01(startCurrentFraction);
        }

        public float CurrentValue
        {
            get => _currentValue;
            set
            {
                float clamped = Mathf.Clamp(value, 0f, Value);
                if (Mathf.Approximately(_currentValue, clamped)) return;
                _currentValue = clamped;
                onCurrentValueChange?.Invoke();
            }
        }

        internal override void ApplyStartValues()
        {
            base.ApplyStartValues();
            _currentValue = Value * _startCurrentFraction;
        }

        protected override void OnValueRecalculated()
        {
            if (_currentValue > Value) CurrentValue = Value;
        }

        public override string ToString() => $"{Name}: {CurrentValue}/{Value}";
    }

    /// <summary>A set of stats for one character. Replaces Devion's StatsHandler.</summary>
    public class StatsHandler
    {
        public string HandlerName { get; }
        private readonly List<Stat> _stats = new List<Stat>();
        private readonly Dictionary<string, Stat> _byName = new Dictionary<string, Stat>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Raised by owners after a batch of changes so UIs can redraw once.</summary>
        public Action onUpdate;

        public StatsHandler(string handlerName, IEnumerable<Stat> stats)
        {
            HandlerName = handlerName;
            foreach (var s in stats)
            {
                _stats.Add(s);
                _byName[s.Name] = s;
            }
            foreach (var s in _stats) s.Initialize(this);
            // Two passes so formula stats see their dependencies' final values regardless of declaration order.
            foreach (var s in _stats) s.CalculateValue();
            foreach (var s in _stats) s.ApplyStartValues();
        }

        public IReadOnlyList<Stat> Stats => _stats;

        public Stat GetStat(string name) =>
            !string.IsNullOrEmpty(name) && _byName.TryGetValue(name, out var s) ? s : null;

        public Attribute GetAttribute(string name) => GetStat(name) as Attribute;

        public float GetValue(string name, float fallback = 0f) => GetStat(name)?.Value ?? fallback;

        /// <summary>Snapshot of every stat's BaseValue (and CurrentValue for attributes) for persistence.</summary>
        public List<StatSaveEntry> Save()
        {
            var list = new List<StatSaveEntry>(_stats.Count);
            foreach (var s in _stats)
                list.Add(new StatSaveEntry { Name = s.Name, BaseValue = s.BaseValue, CurrentValue = (s as Attribute)?.CurrentValue ?? -1f });
            return list;
        }

        public void Load(IEnumerable<StatSaveEntry> entries, IReadOnlyCollection<string> onlyThese = null)
        {
            if (entries == null) return;
            foreach (var e in entries)
            {
                if (e == null) continue;
                if (onlyThese != null && !Contains(onlyThese, e.Name)) continue;
                var stat = GetStat(e.Name);
                if (stat == null) continue;
                stat.BaseValue = e.BaseValue;
                if (stat is Attribute a && e.CurrentValue >= 0f) a.CurrentValue = e.CurrentValue;
            }
            onUpdate?.Invoke();
        }

        private static bool Contains(IReadOnlyCollection<string> names, string name)
        {
            foreach (var n in names) if (string.Equals(n, name, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }
    }

    [Serializable]
    public class StatSaveEntry
    {
        public string Name;
        public float BaseValue;
        public float CurrentValue = -1f;
    }

    /// <summary>Global registry of stat handlers by name (the player's is <see cref="PlayerHandlerName"/>).</summary>
    public static class StatsManager
    {
        public const string PlayerHandlerName = "Player Stats";
        private static readonly Dictionary<string, StatsHandler> Handlers = new Dictionary<string, StatsHandler>();

        public static StatsHandler GetStatsHandler(string name) =>
            name != null && Handlers.TryGetValue(name, out var h) ? h : null;

        public static StatsHandler Player => GetStatsHandler(PlayerHandlerName);

        public static void Register(StatsHandler handler)
        {
            if (handler != null) Handlers[handler.HandlerName] = handler;
        }

        public static void Unregister(StatsHandler handler)
        {
            if (handler != null && Handlers.TryGetValue(handler.HandlerName, out var h) && h == handler)
                Handlers.Remove(handler.HandlerName);
        }

        /// <summary>Creates (or replaces) the player's stat sheet from <see cref="CharacterStatDefinitions"/>.</summary>
        public static StatsHandler CreatePlayerHandler()
        {
            var handler = new StatsHandler(PlayerHandlerName, CharacterStatDefinitions.CreatePlayerStats());
            Register(handler);
            return handler;
        }
    }
}
