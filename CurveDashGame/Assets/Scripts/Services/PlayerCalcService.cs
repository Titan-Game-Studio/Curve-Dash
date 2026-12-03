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
        /// <summary>Static access for self-bootstrapped UI (e.g. CharacterScreen) that has no injection.</summary>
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
        readonly List<LinkedSupport> _links = new List<LinkedSupport>();
        readonly List<AbilityData> _lastAbilities = new List<AbilityData>();
        PoEAbility _lastPrimary;
        readonly List<Modifier> _passiveScratch = new List<Modifier>();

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

        /// <summary>Allocated passive tree nodes. Null = no tree yet (Phase 4 adds the tree UI and save).</summary>
        public PassiveAllocation Passives { get; private set; }

        /// <summary>Uses <paramref name="allocation"/> for passive modifiers. Call <see cref="MarkDirty"/> after allocating or refunding.</summary>
        public void SetPassives(PassiveAllocation allocation)
        {
            Passives = allocation;
            _dirty = true;
        }

        readonly List<Modifier> _runMods = new List<Modifier>();

        /// <summary>Run boon modifiers (<see cref="RunBoonService"/>), each tagged with its boon as the source.</summary>
        public IReadOnlyList<Modifier> RunModifiers => _runMods;

        public void SetRunModifiers(IReadOnlyList<Modifier> mods)
        {
            _runMods.Clear();
            if (mods != null) _runMods.AddRange(mods);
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
            _skillCache.Clear();
            Weapon = BuildPlayer(Player, Actor, CurrentEquipment());
            Defence = DefenceCalculator.Calculate(Player, new DefenceInput { Level = _level }, Actor, Constants);

            Version++;
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ equipment as data

        /// <summary>One equipped item reduced to what the engine needs. Lets what-if comparisons and tests swap items freely.</summary>
        public readonly struct EquipEntry
        {
            public readonly EquipmentSlot Slot;
            public readonly object Source;
            public readonly IReadOnlyList<Modifier> Mods;
            /// <summary>Weapon base numbers when this entry is a weapon (used from the main hand), else null.</summary>
            public readonly WeaponStats Weapon;
            /// <summary>True for weapons that occupy both hands (equipping one in the main hand empties the off hand).</summary>
            public readonly bool BothHands;

            public EquipEntry(EquipmentSlot slot, object source, IReadOnlyList<Modifier> mods, WeaponStats weapon = null, bool bothHands = false)
            {
                Slot = slot;
                Source = source;
                Mods = mods ?? Array.Empty<Modifier>();
                Weapon = weapon;
                BothHands = bothHands;
            }

            public static EquipEntry FromItem(EquipmentSlot slot, CurveDashItem item)
            {
                var mods = new List<Modifier>();
                ItemModifierBuilder.AppendItem(item, mods);
                var weapon = item.Data as WeaponData;
                return new EquipEntry(slot, item, mods,
                    weapon != null ? ItemModifierBuilder.ToWeaponStats(weapon) : null,
                    weapon is TwoHandedWeaponData || weapon is BowData);
            }
        }

        /// <summary>Source of the equipped items. Defaults to the inventory; tests can replace it.</summary>
        public Func<IEnumerable<EquipEntry>> EquipmentProvider;

        IEnumerable<EquipEntry> CurrentEquipment()
        {
            if (EquipmentProvider != null) return EquipmentProvider();
            var list = new List<EquipEntry>();
            if (_inventory != null)
                foreach (var (slot, item) in _inventory.EquippedItems)
                    if (item != null) list.Add(EquipEntry.FromItem(slot, item));
            return list;
        }

        /// <summary>Fills the DB and actor from level + equipment and returns the main-hand weapon.</summary>
        WeaponStats BuildPlayer(ModDB db, ActorState actor, IEnumerable<EquipEntry> equipment)
        {
            db.Clear();
            actor.ClearStats();
            var weapon = WeaponStats.Unarmed();

            int extraLevels = Math.Max(0, _level - 1);
            if (extraLevels > 0)
            {
                float growth = PlayerStatService.AttributeGrowthPerLevel * extraLevels;
                db.Add(Modifier.Base(StatId.AllAttributes, growth), LevelSource);
                db.Add(Modifier.Inc(StatId.Damage, DamageIncPerLevel * extraLevels), LevelSource);
            }

            if (Passives != null)
            {
                _passiveScratch.Clear();
                Passives.AppendModifiers(_passiveScratch);
                foreach (var m in _passiveScratch) db.Add(m); // each mod already carries its node as source
            }

            foreach (var m in _runMods) db.Add(m);

            if (equipment != null)
            {
                foreach (var e in equipment)
                {
                    db.AddRange(e.Mods, e.Source);
                    if (e.Slot == EquipmentSlot.MainHand && e.Weapon != null) weapon = e.Weapon;
                }
            }

            DerivedStats.Apply(db, _level, actor, Constants);
            return weapon;
        }

        // ------------------------------------------------------------------ what-if compare

        /// <summary>
        /// DPS / EHP if the candidate replaced whatever sits in the slot, with the current skill setup
        /// (the skill combat last used). A both-hands weapon in the main hand also empties the off hand.
        /// </summary>
        public ItemComparison Compare(CurveDashItem candidate, EquipmentSlot slot)
        {
            if (candidate == null) return null;
            return CompareWith(EquipEntry.FromItem(slot, candidate));
        }

        public ItemComparison CompareWith(EquipEntry candidate)
        {
            Refresh();
            var after = new List<EquipEntry>();
            object replaced = null;
            foreach (var e in CurrentEquipment())
            {
                bool sameSlot = e.Slot == candidate.Slot;
                bool offHandDropped = candidate.Slot == EquipmentSlot.MainHand && candidate.BothHands && e.Slot == EquipmentSlot.OffHand;
                if (sameSlot) replaced = e.Source;
                if (sameSlot || offHandDropped) continue;
                after.Add(e);
            }
            after.Add(candidate);

            var skillBefore = GetSkill(_lastPrimary, _lastAbilities);

            var db = new ModDB();
            var actor = new ActorState { Flags = Actor.Flags };
            var weapon = BuildPlayer(db, actor, after);
            var defence = DefenceCalculator.Calculate(db, new DefenceInput { Level = _level }, actor, Constants);
            var skillAfter = ComputeSkill(_lastPrimary, _lastAbilities, db, weapon, actor);

            return new ItemComparison
            {
                Slot = candidate.Slot,
                Replaced = replaced,
                DpsBefore = skillBefore.Dps,
                DpsAfter = skillAfter.Dps,
                EhpBefore = Defence.EffectiveHitPool,
                EhpAfter = defence.EffectiveHitPool,
                LifeBefore = Defence.Life,
                LifeAfter = defence.Life,
            };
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
            _lastPrimary = primary;
            _lastAbilities.Clear();
            if (abilities != null) _lastAbilities.AddRange(abilities);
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

            var output = ComputeSkill(primary, abilities, Player, Weapon, Actor);
            _skillCache[key] = output;
            return output;
        }

        SkillOutput ComputeSkill(PoEAbility primary, IReadOnlyList<AbilityData> abilities, ModDB db, WeaponStats weapon, ActorState actor)
        {
            int gemLevel = primary != null && _gemLevels != null ? _gemLevels.GetLevel(primary) : 1;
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

            var output = OffenceCalculator.Calculate(db, built.Input, weapon, EnemyProfile.None(), actor, Constants);
            output.SkillId = def.Id;
            return output;
        }

        /// <summary>Drops cached skill outputs (e.g. after a gem levels up).</summary>
        public void InvalidateSkills() => _skillCache.Clear();

        /// <summary>Structured definition (tags, cooldown, radius) of a legacy skill gem. Cached.</summary>
        public SkillDefinition DefinitionFor(PoEAbility ability) => SkillDefinitionFor(ability);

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

    /// <summary>Before/after numbers for swapping one item in. Deltas are after minus before.</summary>
    public sealed class ItemComparison
    {
        public EquipmentSlot Slot;
        /// <summary>The item that would be taken off (null when the slot is empty).</summary>
        public object Replaced;
        public float DpsBefore, DpsAfter;
        public float EhpBefore, EhpAfter;
        public float LifeBefore, LifeAfter;

        public float DeltaDps => DpsAfter - DpsBefore;
        public float DeltaEhp => EhpAfter - EhpBefore;
        public float DpsPercent => DpsBefore > 0f ? DeltaDps / DpsBefore * 100f : 0f;
        public float EhpPercent => EhpBefore > 0f ? DeltaEhp / EhpBefore * 100f : 0f;
    }
}
