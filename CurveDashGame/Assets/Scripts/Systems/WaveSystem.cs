using System;
using System.Collections.Generic;
using Leopotam.EcsLite;
using UnityEngine;
using Zenject;
using Random = UnityEngine.Random;

namespace STG.CurveDash
{
    public enum WavePhase { Idle, Spawning, Fighting, Break }

    /// <summary>
    /// Arena waves (GDD §6): spawns each wave of the current <see cref="ActData"/> on a ring around the player,
    /// waits until it is cleared, then starts the next. Mini bosses and bosses get extra life and a bigger model.
    /// Monsters that fall too far behind are pulled back onto the ring so a wave can always be finished.
    /// After the last wave the act loops with higher monster levels.
    /// </summary>
    public class WaveSystem : ITickable
    {
        const float SpawnRadiusMin = 11f;
        const float SpawnRadiusMax = 15f;
        const float LeashDistance = 26f;
        const float ActClearBreak = 5f;
        // Monster prefabs were built to stand on road blocks: their root sits half a unit below their feet.
        const float MonsterRootBelowGround = 0.5f;

        readonly EcsWorld world;
        readonly GameSettings settings;
        readonly GameStateService gameState;
        readonly ObjectSpawner spawner;
        readonly MonsterCatalog catalog;

        readonly EcsFilter playerFilter;
        readonly EcsFilter enemyFilter;
        readonly EcsPool<ViewLinkComponent> viewPool;
        readonly EcsPool<EnemyComponent> enemyPool;
        readonly EcsPool<EnemyHealthComponent> healthPool;

        // Pooled monster views are reused, so remember each one's prefab scale before boss-scaling it.
        readonly Dictionary<Transform, Vector3> _baseScale = new Dictionary<Transform, Vector3>();

        ActData _act;
        int _waveIndex = -1;
        int _stamp;            // unique id of the running wave, stored in EnemyComponent.Wave
        int _toSpawn;
        bool _bossPending;
        float _timer;

        /// <summary>Last constructed instance, for self-bootstrapping UI outside the container (WaveHud).</summary>
        public static WaveSystem Current { get; private set; }

        /// <summary>True while arena waves are running (arena mode and the game is being played).</summary>
        public bool Active => settings.ArenaMode && gameState.IsPlaying;

        public WavePhase Phase { get; private set; } = WavePhase.Idle;
        public ActData Act => _act ??= settings.Act != null ? settings.Act : ActData.CreateDefault();
        /// <summary>1-based wave number (0 before the first wave).</summary>
        public int Wave => _waveIndex + 1;
        public int WaveCount => Act.Waves.Count;
        public int Loop { get; private set; }
        public WaveKind Kind => CurrentDef?.Kind ?? WaveKind.Normal;
        public int Alive { get; private set; }
        /// <summary>Monsters of this wave still to kill, including ones not spawned yet.</summary>
        public int Remaining => Alive + _toSpawn + (_bossPending ? 1 : 0);
        public float BreakTimeLeft => Phase == WavePhase.Break ? Mathf.Max(0f, _timer) : 0f;
        public int MonsterLevel => Act.MonsterLevel + Loop * LoopStep + (CurrentDef?.LevelBonus ?? 0);

        /// <summary>
        /// Levels added per act loop. At least one more than the act's own level range, so the first wave of the
        /// next loop is never easier than the boss wave that ended the previous one.
        /// </summary>
        int LoopStep
        {
            get
            {
                int maxBonus = 0;
                foreach (var w in Act.Waves) if (w != null && w.LevelBonus > maxBonus) maxBonus = w.LevelBonus;
                return Mathf.Max(Act.LevelsPerLoop, maxBonus + 1);
            }
        }

        /// <summary>Raised when a wave starts, a wave is cleared, or the act is cleared.</summary>
        public event Action<WaveSystem> Changed;
        /// <summary>Raised once when the boss wave is cleared (before the act loops).</summary>
        public event Action<WaveSystem> ActCleared;
        /// <summary>Raised when a mini boss or boss wave is cleared, with that wave's kind.</summary>
        public event Action<WaveSystem, WaveKind> BossCleared;
        /// <summary>Raised when the run starts over (<see cref="ResetAct"/>).</summary>
        public event Action RunReset;

        WaveDef CurrentDef => _waveIndex >= 0 && _waveIndex < Act.Waves.Count ? Act.Waves[_waveIndex] : null;

        public WaveSystem(EcsWorld world, GameSettings settings, GameStateService gameState, ObjectSpawner spawner,
            [InjectOptional] MonsterCatalog catalog = null)
        {
            this.world = world;
            this.settings = settings;
            this.gameState = gameState;
            this.spawner = spawner;
            this.catalog = catalog;

            playerFilter = world.Filter<PlayerComponent>().Inc<ViewLinkComponent>().End();
            enemyFilter = world.Filter<EnemyComponent>().Inc<ViewLinkComponent>().Exc<EnemyDeadEvent>().End();
            viewPool = world.GetPool<ViewLinkComponent>();
            enemyPool = world.GetPool<EnemyComponent>();
            healthPool = world.GetPool<EnemyHealthComponent>();
            Current = this;
        }

        /// <summary>The strongest living boss of the running wave, for the boss life bar.</summary>
        public bool TryGetBoss(out string name, out EnemyRank rank, out float life01)
        {
            name = null;
            rank = EnemyRank.Normal;
            life01 = 0f;
            foreach (var e in enemyFilter)
            {
                ref var ec = ref enemyPool.Get(e);
                if (ec.Wave != _stamp || ec.Rank <= rank) continue;
                rank = ec.Rank;
                name = ec.Data != null && !string.IsNullOrEmpty(ec.Data.MonsterName) ? ec.Data.MonsterName : "Boss";
                if (healthPool.Has(e))
                {
                    ref var h = ref healthPool.Get(e);
                    life01 = h.MaxHealth > 0f ? Mathf.Clamp01(h.CurrentHealth / h.MaxHealth) : 0f;
                }
            }
            return rank != EnemyRank.Normal;
        }

        /// <summary>Back to before wave 1. GameSystem calls this whenever it rebuilds the scene.</summary>
        public void ResetAct()
        {
            _waveIndex = -1;
            _toSpawn = 0;
            _bossPending = false;
            Loop = 0;
            Alive = 0;
            Phase = WavePhase.Idle;
            Changed?.Invoke(this);
            RunReset?.Invoke();
        }

        public void Tick()
        {
            if (!settings.ArenaMode || !gameState.IsPlaying) return;
            if (!TryPlayer(out var playerPos)) return;
            if (Act.Waves.Count == 0) return;

            if (Phase == WavePhase.Idle)
            {
                StartWave(0);
                return;
            }

            CountAndLeash(playerPos);

            switch (Phase)
            {
                case WavePhase.Spawning:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) SpawnNext(playerPos);
                    if (_toSpawn == 0 && !_bossPending) Phase = WavePhase.Fighting;
                    break;

                case WavePhase.Fighting:
                    if (Alive == 0) WaveCleared();
                    break;

                case WavePhase.Break:
                    _timer -= Time.deltaTime;
                    if (_timer <= 0f) StartWave(_waveIndex + 1 < Act.Waves.Count ? _waveIndex + 1 : 0);
                    break;
            }
        }

        void StartWave(int index)
        {
            _waveIndex = index;
            _stamp++;
            var def = CurrentDef;
            float countMult = MapModifierService.Current?.MonsterCountMultiplier ?? 1f;
            _toSpawn = Mathf.Max(0, Mathf.RoundToInt(def.Count * countMult));
            _bossPending = def.Kind != WaveKind.Normal;
            _timer = 0f;
            Alive = 0;
            Phase = WavePhase.Spawning;
            Debug.Log($"[Wave] {Act.DisplayName} wave {Wave}/{WaveCount} ({def.Kind}), loop {Loop}, monster level {MonsterLevel}");
            Changed?.Invoke(this);
        }

        void WaveCleared()
        {
            bool actDone = _waveIndex + 1 >= Act.Waves.Count;
            var kind = Kind;
            Phase = WavePhase.Break;
            _timer = actDone ? ActClearBreak : Act.WaveBreak;
            if (actDone)
            {
                Debug.Log($"[Wave] {Act.DisplayName} cleared (loop {Loop})");
                ActCleared?.Invoke(this);
                Loop++;
            }
            Changed?.Invoke(this);
            if (kind != WaveKind.Normal) BossCleared?.Invoke(this, kind);
        }

        void SpawnNext(Vector3 playerPos)
        {
            var def = CurrentDef;
            // Boss first, so the fight starts around it and the adds trickle in.
            if (_bossPending)
            {
                _bossPending = false;
                var bossData = def.BossMonster != null ? def.BossMonster : Pick(def);
                Spawn(bossData, playerPos, def.Kind == WaveKind.Boss ? EnemyRank.Boss : EnemyRank.MiniBoss,
                    def.BossLifeMultiplier, def.BossScale);
            }
            else if (_toSpawn > 0)
            {
                _toSpawn--;
                Spawn(Pick(def), playerPos, EnemyRank.Normal, 1f, 1f);
            }
            _timer = def.SpawnInterval;
        }

        void Spawn(MonsterData data, Vector3 playerPos, EnemyRank rank, float lifeMult, float scale)
        {
            if (data == null) return;
            int e = spawner.SpawnMonster(data, RingPoint(playerPos), MonsterLevel);
            if (e < 0) return;

            ref var ec = ref enemyPool.Get(e);
            ec.Rank = rank;
            ec.Wave = _stamp;

            var map = MapModifierService.Current;
            if (map != null)
            {
                lifeMult = Mathf.Max(1f, lifeMult) * map.MonsterLifeMultiplier;
                ec.MoveSpeed *= map.MonsterSpeedMultiplier;
            }

            if (healthPool.Has(e) && lifeMult > 1f)
            {
                ref var h = ref healthPool.Get(e);
                h.MaxHealth *= lifeMult;
                h.CurrentHealth = h.MaxHealth;
            }

            var t = viewPool.Get(e).Transform;
            if (t != null)
            {
                if (!_baseScale.TryGetValue(t, out var baseScale)) _baseScale[t] = baseScale = t.localScale;
                t.localScale = baseScale * scale;
            }
            Alive++;
        }

        MonsterData Pick(WaveDef def)
        {
            if (def.Pool != null && def.Pool.Count > 0)
            {
                var m = def.Pool[Random.Range(0, def.Pool.Count)];
                if (m != null) return m;
            }
            return catalog != null ? catalog.GetRandomMonster() : null;
        }

        Vector3 RingPoint(Vector3 center)
        {
            float a = Random.value * Mathf.PI * 2f;
            float r = Random.Range(SpawnRadiusMin, SpawnRadiusMax);
            return new Vector3(center.x + Mathf.Cos(a) * r, settings.ArenaGroundY - MonsterRootBelowGround, center.z + Mathf.Sin(a) * r);
        }

        void CountAndLeash(Vector3 playerPos)
        {
            int alive = 0;
            float leashSq = LeashDistance * LeashDistance;
            foreach (var e in enemyFilter)
            {
                ref var ec = ref enemyPool.Get(e);
                if (ec.Wave != _stamp) continue;
                alive++;

                var t = viewPool.Get(e).Transform;
                if (t == null) continue;
                Vector3 d = t.position - playerPos;
                d.y = 0f;
                if (d.sqrMagnitude > leashSq) t.position = RingPoint(playerPos);
            }
            Alive = alive;
        }

        bool TryPlayer(out Vector3 pos)
        {
            foreach (var p in playerFilter)
            {
                var t = viewPool.Get(p).Transform;
                if (t == null) continue;
                pos = t.position;
                return true;
            }
            pos = default;
            return false;
        }
    }
}
