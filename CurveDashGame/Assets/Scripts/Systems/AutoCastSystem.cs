using System.Collections.Generic;
using Leopotam.EcsLite;
using STG.CurveDash.StatEngine;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// The auto-cast skill slots (GDD §4). In arena mode skill slot 1 of <see cref="SkillLoadoutService"/> is the main
    /// attack (<see cref="CombatSystem"/>); the other open slots holding a non-aura skill cast on their own cadence when
    /// their <see cref="AutoCastRule"/> holds (preset from the gem's tags in Act 1), hitting targets chosen by the
    /// rule. Damage comes from the stat engine, so supports, gem level and gear all apply.
    /// </summary>
    public class AutoCastSystem : ITickable
    {
        public const int SlotCount = SkillLoadoutService.SlotCount - 1;
        /// <summary>Slots cast at most this often, whatever their use rate.</summary>
        const float MinInterval = 1.2f;
        /// <summary>A slot casts at this fraction of its own use rate, so it adds to the main attack instead of doubling it.</summary>
        const float CadenceFactor = 0.5f;
        const float RetryDelay = 0.2f;
        const float NoManaDelay = 0.5f;
        const float SpellRange = 9f;
        const float DefaultArea = 3f;
        const float ChainHop = 4f;

        public sealed class Slot
        {
            public PoEAbility Ability;
            public SkillDefinition Definition;
            public SkillExecutorKind Executor;
            public AutoCastRule Rule;
            public SkillOutput Output;
            public float Interval = MinInterval;
            public float Timer;
            public int Casts;
            public readonly List<AbilityData> Links = new List<AbilityData>(); // the skill + its linked supports
            public bool Cooling; // true from a cast until the timer runs out (drives the skill bar sweep)

            public string Name => Definition != null ? Definition.DisplayName : Ability != null ? Ability.name : "";
            /// <summary>0 = ready, 1 = just cast.</summary>
            public float Cooldown01 => Interval > 0f ? Mathf.Clamp01(Timer / Interval) : 0f;
        }

        static readonly HashSet<AbilityData> _owned = new HashSet<AbilityData>();

        /// <summary>True when a slot casts this ability, so the main attack must not also fire it.</summary>
        public static bool Owns(AbilityData ability) => ability != null && _owned.Contains(ability);

        readonly EcsWorld world;
        readonly GameSettings settings;
        readonly GameStateService gameState;
        readonly CombatSystem combat;
        readonly PlayerCalcService calc;
        readonly PlayerStatService stats;
        readonly SkillLoadoutService loadout;

        readonly EcsFilter playerFilter;
        readonly EcsFilter enemyFilter;
        readonly EcsPool<ViewLinkComponent> viewPool;
        readonly EcsPool<EnemyComponent> enemyPool;
        readonly EcsPool<EnemyHealthComponent> healthPool;

        readonly Slot[] _slots = new Slot[SlotCount];
        readonly List<AbilityData> _abilities = new List<AbilityData>();
        readonly List<int> _targets = new List<int>();
        readonly List<(int e, float d)> _near = new List<(int, float)>();

        public IReadOnlyList<Slot> Slots => _slots;

        public AutoCastSystem(EcsWorld world, GameSettings settings, GameStateService gameState, CombatSystem combat,
            [InjectOptional] PlayerCalcService calc = null, [InjectOptional] PlayerStatService stats = null,
            [InjectOptional] SkillLoadoutService loadout = null)
        {
            this.world = world;
            this.settings = settings;
            this.gameState = gameState;
            this.combat = combat;
            this.calc = calc;
            this.stats = stats;
            this.loadout = loadout;

            playerFilter = world.Filter<PlayerComponent>().Inc<ViewLinkComponent>().Inc<PlayerCombatComponent>().End();
            enemyFilter = world.Filter<EnemyComponent>().Inc<ViewLinkComponent>().Exc<EnemyDeadEvent>().End();
            viewPool = world.GetPool<ViewLinkComponent>();
            enemyPool = world.GetPool<EnemyComponent>();
            healthPool = world.GetPool<EnemyHealthComponent>();
        }

        public void Tick()
        {
            if (!settings.ArenaMode || calc == null || loadout == null)
            {
                Clear();
                return;
            }

            foreach (var player in playerFilter)
            {
                var tr = viewPool.Get(player).Transform;
                var view = tr != null ? tr.GetComponent<PlayerView>() : null;
                if (view == null) continue;

                SyncSlots(view);
                if (!gameState.IsPlaying) return;

                for (int i = 0; i < SlotCount; i++)
                    if (_slots[i] != null) TickSlot(_slots[i], player, tr, view);
                return;
            }
        }

        // ------------------------------------------------------------------ slot assignment

        void SyncSlots(PlayerView view)
        {
            // Skill slot 1 is the main attack; slots 2.. auto-cast their skill (auras are kept up by AuraSystem).
            for (int i = 0; i < SlotCount; i++)
            {
                _abilities.Clear();
                loadout.LinksOf(i + 1, _abilities);
                if (_abilities.Count > 0 && _abilities[0] is PoEAbility p && p.SkillType != PoEAbilityType.Aura)
                {
                    Assign(i, p);
                    _slots[i].Links.Clear();
                    _slots[i].Links.AddRange(_abilities);
                }
                else _slots[i] = null;
            }

            _owned.Clear();
            foreach (var s in _slots) if (s != null) _owned.Add(s.Ability);

            // Refresh outputs every frame: GetSkill is cached until gear / level / gems change.
            foreach (var s in _slots)
            {
                if (s == null) continue;
                s.Output = calc.GetSkill(s.Ability, s.Links);
                float cadence = s.Output.UsesPerSecond > 0f ? 1f / (s.Output.UsesPerSecond * CadenceFactor) : MinInterval;
                s.Interval = Mathf.Max(MinInterval, s.Definition.Cooldown, cadence);
            }
        }

        void Assign(int index, PoEAbility ability)
        {
            if (_slots[index] != null && _slots[index].Ability == ability) return;
            var def = calc.DefinitionFor(ability);
            _slots[index] = new Slot
            {
                Ability = ability,
                Definition = def,
                Executor = LegacyGemConverter.ExecutorFor(ability.SkillType, ability.ProjectileCount),
                Rule = AutoCastRule.DefaultFor(def.Tags),
                Timer = 0.5f, // short grace so a freshly socketed gem doesn't fire on the same frame
            };
        }

        void Clear()
        {
            for (int i = 0; i < SlotCount; i++) _slots[i] = null;
            _owned.Clear();
        }

        // ------------------------------------------------------------------ casting

        void TickSlot(Slot s, int player, Transform tr, PlayerView view)
        {
            s.Timer -= Time.deltaTime;
            if (s.Cooling)
            {
                SkillCooldownTracker.Report(s.Ability.AbilityName, Mathf.Max(0f, s.Timer), s.Interval);
                if (s.Timer <= 0f) s.Cooling = false;
            }
            if (s.Timer > 0f) return;

            Vector3 from = tr.position;
            float range = s.Executor == SkillExecutorKind.Melee ? Mathf.Max(CombatSystem.LastAttackRange, 1.5f) : SpellRange;

            if (!ConditionHolds(s, from, range) || !PickTarget(s, from, range, out int target, out Vector3 point))
            {
                s.Timer = RetryDelay;
                return;
            }

            if (stats != null && s.Output.ManaCost > 0f && !stats.TrySpendMana(s.Output.ManaCost))
            {
                s.Timer = NoManaDelay;
                return;
            }

            CollectTargets(s, target, point);
            foreach (var e in _targets) combat.ApplySkillHit(player, e, s.Output, view);

            point.y = settings.ArenaGroundY;
            s.Ability.Execute(tr.gameObject, point);
            s.Casts++;
            s.Timer = s.Interval;
            s.Cooling = true;
        }

        bool ConditionHolds(Slot s, Vector3 from, float range)
        {
            var r = s.Rule;
            switch (r.Condition)
            {
                case AutoCastCondition.EliteInRange:
                    foreach (var e in enemyFilter)
                        if (enemyPool.Get(e).Rank != EnemyRank.Normal && InRange(e, from, range)) return true;
                    return false;

                case AutoCastCondition.EnemiesInRadius:
                    return DensestCluster(from, range, Radius(s), out _, out int count) && count >= Mathf.Max(1, r.Count);

                case AutoCastCondition.LifeBelow:
                    if (stats == null) return false;
                    var ps = stats.GetPlayerStat();
                    return ps.MaxLife > 0f && ps.CurrentLife / ps.MaxLife * 100f < r.Threshold;

                case AutoCastCondition.ManaAbove:
                    if (stats == null) return true;
                    var pm = stats.GetPlayerStat();
                    return pm.MaxMana > 0f && pm.CurrentMana / pm.MaxMana * 100f > r.Threshold;

                default:
                    // Always, BuffMissing and TargetHasAilment (no buffs/ailments in the slice yet): cast when a target exists.
                    return true;
            }
        }

        bool PickTarget(Slot s, Vector3 from, float range, out int target, out Vector3 point)
        {
            target = -1;
            point = from;
            switch (s.Rule.Target)
            {
                case AutoCastTarget.Self:
                    return AnyInRange(from, Mathf.Max(Radius(s), range));

                case AutoCastTarget.DensestCluster:
                    if (!DensestCluster(from, range, Radius(s), out target, out _)) return false;
                    break;

                default:
                    float best = float.MaxValue;
                    foreach (var e in enemyFilter)
                    {
                        if (!InRange(e, from, range, out float d)) continue;
                        float score = Score(s.Rule.Target, e, d);
                        if (score < best) { best = score; target = e; }
                    }
                    if (target < 0) return false;
                    break;
            }
            point = viewPool.Get(target).Transform.position;
            return true;
        }

        float Score(AutoCastTarget mode, int e, float distance)
        {
            switch (mode)
            {
                case AutoCastTarget.HighestLife: return -Life(e);
                case AutoCastTarget.LowestLife: return Life(e);
                case AutoCastTarget.PreferBoss:
                    var rank = enemyPool.Get(e).Rank;
                    return distance - (rank == EnemyRank.Boss ? 1000f : rank == EnemyRank.MiniBoss ? 500f : 0f);
                default: return distance;
            }
        }

        float Life(int e) => healthPool.Has(e) ? healthPool.Get(e).CurrentHealth : 0f;

        void CollectTargets(Slot s, int target, Vector3 point)
        {
            _targets.Clear();
            switch (s.Executor)
            {
                case SkillExecutorKind.Area:
                case SkillExecutorKind.Aura:
                {
                    float r = Radius(s);
                    foreach (var e in enemyFilter) if (InRange(e, point, r)) _targets.Add(e);
                    break;
                }
                case SkillExecutorKind.Projectile:
                {
                    // Main target, then extra projectiles / pierce / chain jump to the closest enemies around it.
                    int extra = Mathf.Max(0, s.Output.ProjectileCount - 1) + Mathf.RoundToInt(s.Output.Pierce + s.Output.Chain);
                    if (target >= 0) _targets.Add(target);
                    if (extra <= 0) break;
                    _near.Clear();
                    foreach (var e in enemyFilter)
                        if (e != target && InRange(e, point, ChainHop, out float d)) _near.Add((e, d));
                    _near.Sort((a, b) => a.d.CompareTo(b.d));
                    for (int i = 0; i < extra && i < _near.Count; i++) _targets.Add(_near[i].e);
                    break;
                }
                default:
                    if (target >= 0) _targets.Add(target);
                    break;
            }
        }

        float Radius(Slot s) => s.Rule.Radius > 0f ? s.Rule.Radius : s.Output != null && s.Output.AreaRadius > 0f ? s.Output.AreaRadius : DefaultArea;

        bool DensestCluster(Vector3 from, float range, float radius, out int center, out int count)
        {
            center = -1;
            count = 0;
            foreach (var e in enemyFilter)
            {
                if (!InRange(e, from, range)) continue;
                var p = viewPool.Get(e).Transform.position;
                int n = 0;
                foreach (var o in enemyFilter) if (InRange(o, p, radius)) n++;
                if (n > count) { count = n; center = e; }
            }
            return center >= 0;
        }

        bool AnyInRange(Vector3 from, float range)
        {
            foreach (var e in enemyFilter) if (InRange(e, from, range)) return true;
            return false;
        }

        bool InRange(int e, Vector3 from, float range) => InRange(e, from, range, out _);

        bool InRange(int e, Vector3 from, float range, out float distance)
        {
            distance = 0f;
            var t = viewPool.Get(e).Transform;
            if (t == null || !t.gameObject.activeInHierarchy) return false;
            Vector3 d = t.position - from;
            d.y = 0f;
            distance = d.magnitude;
            return distance <= range;
        }
    }
}
