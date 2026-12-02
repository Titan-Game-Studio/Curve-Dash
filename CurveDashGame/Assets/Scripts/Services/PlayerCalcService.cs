using System;
using System.Collections.Generic;
using System.Text;
using STG.CurveDash.Inventory;
using STG.CurveDash.StatEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// Owns the player's stat-engine state (Phase 2 step 4): the player <see cref="ModDB"/> built from level and equipped
    /// items, the cached <see cref="DefenceOutput"/>, and per-skill <see cref="SkillOutput"/>s. Everything is recalculated
    /// only when equipment or level changes; combat and UI read the cached results.
    /// </summary>
    public sealed class PlayerCalcService : IInitializable, IDisposable
    {
        /// <summary>Static access for self-bootstrapped UI (e.g. CharacterStatsPanel) that has no injection.</summary>
        public static PlayerCalcService Current { get; private set; }

        /// <summary>Global switch: when false, combat keeps using the legacy damage formula.</summary>
        public static bool UseForCombat = true;

        // Level scaling kept from the legacy combat/sheet formulas so power stays comparable during the switch.
        public const float DamageIncPerLevel = 3f;

        static readonly object LevelSource = "Level";
        static readonly object GemLevelSource = "GemLevel";

        readonly PlayerInventoryService _inventory;
        readonly GemLevelService _gemLevels;

        readonly Dictionary<AbilityData, SkillDefinition> _skillDefs = new Dictionary<AbilityData, SkillDefinition>();
        readonly Dictionary<AbilityData, SupportDefinition> _supportDefs = new Dictionary<AbilityData, SupportDefinition>();
        readonly Dictionary<string, SkillOutput> _skillCache = new Dictionary<string, SkillOutput>();
        readonly StringBuilder _key = new StringBuilder(128);
        readonly List<Modifier> _scratch = new List<Modifier>();
        readonly List<LinkedSupport> _links = new List<LinkedSupport>();

        bool _dirty = true;
        int _level = 1;

        public CalcConstants Constants { get; } = new CalcConstants();
        public ModDB Player { get; } = new ModDB();
        public ActorState Actor { get; } = new ActorState();
        public WeaponStats Weapon { get; private set; } = WeaponStats.Unarmed();
        public DefenceOutput Defence { get; private set; } = new DefenceOutput();
        /// <summary>Increments on every rebuild; UI can compare it to skip redraws.</summary>
        public int Version { get; private set; }
        public int Level => _level;

        /// <summary>Raised after a rebuild.</summary>
        public event Action Changed;

        /// <summary>Basic attack used when no active skill gem is socketed.</summary>
        public static readonly SkillDefinition DefaultAttack = new SkillDefinition
        {
            Id = "default_attack",
            DisplayName = "Attack",
            Tags = SkillTag.Attack | SkillTag.Melee | SkillTag.Physical,
            Scope = ModScope.Melee,
            UsesWeapon = true,
            Levels = new List<SkillLevel> { new SkillLevel { WeaponDamageMultiplier = 1f } },
        };

        public PlayerCalcService(PlayerInventoryService inventory, [InjectOptional] GemLevelService gemLevels)
        {
            _inventory = inventory;
            _gemLevels = gemLevels;
        }

        public void Initialize()
        {
            Current = this;
            if (_inventory == null) return;
            _inventory.Changed += MarkDirty;
            _inventory.Reloaded += MarkDirty;
            _inventory.EquipmentChanged += OnEquipmentChanged;
        }

        public void Dispose()
        {
            if (Current == this) Current = null;
            if (_inventory == null) return;
            _inventory.Changed -= MarkDirty;
            _inventory.Reloaded -= MarkDirty;
            _inventory.EquipmentChanged -= OnEquipmentChanged;
        }

        void OnEquipmentChanged(EquipmentSlot slot, CurveDashItem previous, CurveDashItem current) => MarkDirty();

        public void MarkDirty() => _dirty = true;

        /// <summary>Updates the character level (cheap when unchanged).</summary>
        public void SetLevel(int level)
        {
            if (level < 1) level = 1;
            if (level == _level) return;
            _level = level;
            _dirty = true;
        }

        /// <summary>Rebuilds if anything changed since the last call.</summary>
        public void Refresh()
        {
            if (_dirty) Rebuild();
        }

        void Rebuild()
        {
            _dirty = false;
            Player.Clear();
            Actor.ClearStats();
            _skillCache.Clear();
            Weapon = WeaponStats.Unarmed();

            // ---- level
            int extraLevels = Math.Max(0, _level - 1);
            if (extraLevels > 0)
            {
                float growth = PlayerStatService.AttributeGrowthPerLevel * extraLevels;
                Player.Add(Modifier.Base(StatId.AllAttributes, growth), LevelSource);
                Player.Add(Modifier.Inc(StatId.Damage, DamageIncPerLevel * extraLevels), LevelSource);
            }

            // ---- equipment
            if (_inventory != null)
            {
                foreach (var (slot, item) in _inventory.EquippedItems)
                {
                    if (item == null) continue;
                    _scratch.Clear();
                    ItemModifierBuilder.AppendItem(item, _scratch);
                    Player.AddRange(_scratch, item);

                    if (slot == EquipmentSlot.MainHand && item.Data is WeaponData weapon)
                        Weapon = ItemModifierBuilder.ToWeaponStats(weapon);
                }
            }

            DerivedStats.Apply(Player, _level, Actor, Constants);
            Defence = DefenceCalculator.Calculate(Player, new DefenceInput { Level = _level }, Actor, Constants);

            Version++;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ skills

        /// <summary>
        /// Calc result for the primary active skill among <paramref name="abilities"/> (first non-aura legacy skill),
        /// supported by every compatible support in the same list. Falls back to <see cref="DefaultAttack"/>.
        /// Cached until equipment, level or gem levels change.
        /// </summary>
        public SkillOutput GetPrimarySkill(IReadOnlyList<AbilityData> abilities)
        {
            PoEAbility primary = null;
            if (abilities != null)
                foreach (var ab in abilities)
                    if (ab is PoEAbility p && p.SkillType != PoEAbilityType.Aura) { primary = p; break; }
            return LastPrimarySkill = GetSkill(primary, abilities);
        }

        /// <summary>Last primary-skill result combat asked for (what the character panel shows). Null before the first hit.</summary>
        public SkillOutput LastPrimarySkill { get; private set; }

        /// <summary>Primary skill for display: the one combat last used, else the basic attack with current gear.</summary>
        public SkillOutput DisplaySkill()
        {
            Refresh();
            if (LastPrimarySkill != null && _skillCache.ContainsValue(LastPrimarySkill)) return LastPrimarySkill;
            return GetSkill(null, null);
        }

        public SkillOutput GetSkill(PoEAbility primary, IReadOnlyList<AbilityData> abilities)
        {
            Refresh();

            int gemLevel = primary != null && _gemLevels != null ? _gemLevels.GetLevel(primary) : 1;
            _key.Clear();
            _key.Append(primary != null ? primary.name : DefaultAttack.Id).Append('#').Append(gemLevel);
            if (abilities != null)
                foreach (var ab in abilities)
                    if (ab is SupportAbilityData s) _key.Append('|').Append(s.name);
            string key = _key.ToString();
            if (_skillCache.TryGetValue(key, out var cached)) return cached;

            var def = primary != null ? SkillDefinitionFor(primary) : DefaultAttack;
            _links.Clear();
            if (abilities != null)
                foreach (var ab in abilities)
                    if (ab is SupportAbilityData s) _links.Add(new LinkedSupport(SupportDefinitionFor(s)));

            var built = SkillBuilder.Build(def, 1, 0, _links);
            if (gemLevel > 1)
            {
                float more = (GemLevelService.MultiplierForLevel(gemLevel) - 1f) * 100f;
                built.Input.SkillMods.Add(Modifier.More(StatId.Damage, more), GemLevelSource);
            }

            var output = OffenceCalculator.Calculate(Player, built.Input, Weapon, EnemyProfile.None(), Actor, Constants);
            output.SkillId = def.Id;
            _skillCache[key] = output;
            return output;
        }

        /// <summary>Drops cached skill outputs (e.g. after a gem levels up).</summary>
        public void InvalidateSkills() => _skillCache.Clear();

        SkillDefinition SkillDefinitionFor(PoEAbility ability)
        {
            if (!_skillDefs.TryGetValue(ability, out var def))
                _skillDefs[ability] = def = LegacyGemConverter.ToSkill(ability);
            return def;
        }

        SupportDefinition SupportDefinitionFor(SupportAbilityData support)
        {
            if (!_supportDefs.TryGetValue(support, out var def))
                _supportDefs[support] = def = LegacyGemConverter.ToSupport(support);
            return def;
        }
    }
}
