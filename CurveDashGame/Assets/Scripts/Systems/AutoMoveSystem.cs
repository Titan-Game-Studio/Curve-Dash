using Leopotam.EcsLite;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// Arena-mode movement (GDD §3): the character picks a target on its own, walks into attack range and stops
    /// there so <see cref="CombatSystem"/> can fight. No input. The legacy block runner
    /// (<see cref="PlayerMovementSystem"/>) idles while <see cref="GameSettings.ArenaMode"/> is on.
    /// </summary>
    public class AutoMoveSystem : ITickable
    {
        const float RetargetInterval = 0.25f;
        // Stop a little inside the real range so small enemy drift doesn't push the target out again.
        const float RangeSlack = 0.85f;
        // A new target must score this much better than the current one before we switch (no jitter).
        const float SwitchMargin = 1.5f;

        readonly EcsWorld world;
        readonly GameSettings settings;
        readonly GameStateService gameState;
        readonly BeltFlaskService flasks;
        readonly PlayerMovementSystem contacts;

        readonly EcsFilter playerFilter;
        readonly EcsFilter enemyFilter;
        readonly EcsPool<PlayerComponent> playerPool;
        readonly EcsPool<ViewLinkComponent> viewPool;
        readonly EcsPool<EnemyComponent> enemyPool;
        readonly EcsPool<EnemyHealthComponent> healthPool;

        EcsPackedEntity _target;
        bool _hasTarget;
        float _retargetTimer;

        /// <summary>Current target entity, or -1. Read by the wave HUD / debug tools.</summary>
        public int Target => _hasTarget && _target.Unpack(world, out int e) && enemyPool.Has(e) ? e : -1;

        public AutoMoveSystem(EcsWorld world, GameSettings settings, GameStateService gameState,
            PlayerMovementSystem contacts, [InjectOptional] BeltFlaskService flasks = null)
        {
            this.world = world;
            this.settings = settings;
            this.gameState = gameState;
            this.contacts = contacts;
            this.flasks = flasks;

            playerFilter = world.Filter<PlayerComponent>().Inc<ViewLinkComponent>().End();
            enemyFilter = world.Filter<EnemyComponent>().Inc<ViewLinkComponent>().End();
            playerPool = world.GetPool<PlayerComponent>();
            viewPool = world.GetPool<ViewLinkComponent>();
            enemyPool = world.GetPool<EnemyComponent>();
            healthPool = world.GetPool<EnemyHealthComponent>();
        }

        public void Tick()
        {
            if (!settings.ArenaMode || !gameState.IsPlaying) return;
            foreach (var player in playerFilter) Step(player);
        }

        void Step(int player)
        {
            ref var view = ref viewPool.Get(player);
            var tr = view.Transform;
            if (tr == null) return;
            ref var pc = ref playerPool.Get(player);
            var playerView = tr.GetComponent<PlayerView>();

            float moveBonusPct = flasks != null ? flasks.SumActiveValue(StatType.AddedMovementSpeed) : 0f;
            float speed = pc.Speed * (1f + moveBonusPct / 100f);
            if (playerView != null) playerView.MovementSpeed = speed;

            Vector3 pos = tr.position;
            _retargetTimer -= Time.deltaTime;
            int target = Target;
            if (target < 0 || _retargetTimer <= 0f)
            {
                _retargetTimer = RetargetInterval;
                target = PickTarget(pos, target);
            }

            if (target < 0)
            {
                Stop(ref pc, playerView);
                return;
            }

            Vector3 to = viewPool.Get(target).Transform.position - pos;
            to.y = 0f;
            float dist = to.magnitude;
            Vector3 dir = dist > 0.001f ? to / dist : tr.forward;

            float stopAt = Mathf.Max(0.5f, CombatSystem.LastAttackRange * RangeSlack);
            if (dist <= stopAt)
            {
                // In range: stand and face the target; CombatSystem swings.
                Stop(ref pc, playerView);
                tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
                return;
            }

            float step = Mathf.Min(speed * Time.deltaTime, dist - stopAt);
            pc.Direction = dir;
            pc.LastNonZeroDirection = dir;
            tr.position = new Vector3(pos.x + dir.x * step, pos.y, pos.z + dir.z * step);
            tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
            if (playerView != null) playerView.SetRunning(true);

            contacts.ProcessContacts(tr.position);
        }

        static void Stop(ref PlayerComponent pc, PlayerView view)
        {
            pc.Direction = Vector3.zero;
            if (view != null) view.SetRunning(false);
        }

        /// <summary>
        /// Lowest score wins: distance, minus a bonus for wounded enemies (finish kills) and for bosses.
        /// Keeps <paramref name="current"/> unless another target is clearly better.
        /// </summary>
        int PickTarget(Vector3 from, int current)
        {
            float maxSq = settings.AutoMoveSearchRadius * settings.AutoMoveSearchRadius;
            int best = -1;
            float bestScore = float.MaxValue;
            float currentScore = float.MaxValue;

            foreach (var e in enemyFilter)
            {
                var t = viewPool.Get(e).Transform;
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                Vector3 d = t.position - from;
                d.y = 0f;
                float sq = d.sqrMagnitude;
                if (sq > maxSq) continue;

                float score = Score(e, Mathf.Sqrt(sq));
                if (e == current) currentScore = score;
                if (score < bestScore) { bestScore = score; best = e; }
            }

            if (current >= 0 && currentScore < float.MaxValue && bestScore > currentScore - SwitchMargin)
                best = current;

            if (best >= 0) { _target = world.PackEntity(best); _hasTarget = true; }
            else _hasTarget = false;
            return best;
        }

        float Score(int enemy, float distance)
        {
            float score = distance;
            if (healthPool.Has(enemy))
            {
                ref var h = ref healthPool.Get(enemy);
                if (h.MaxHealth > 0f) score -= 3f * (1f - Mathf.Clamp01(h.CurrentHealth / h.MaxHealth));
            }
            ref var ec = ref enemyPool.Get(enemy);
            score -= ec.Rank == EnemyRank.Boss ? 6f : ec.Rank == EnemyRank.MiniBoss ? 3f : 0f;
            return score;
        }
    }
}
