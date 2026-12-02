using System.Collections.Generic;
using Leopotam.EcsLite;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// Arena-mode scenery: the open ground is cut into square chunks, and every chunk near the player gets a few
    /// Kubikos props (the GameAssetCatalog obstacle prefabs: trees, palms). Each chunk is seeded from its
    /// coordinates, so walking away and back shows the same layout. Props are pure visuals: colliders are
    /// disabled, so they never block movement or hurt the player. Instances are pooled per prefab.
    /// </summary>
    public class ChunkDecorSystem : ITickable
    {
        const float ChunkSize = 12f;
        const int ViewRadius = 2;          // chunks kept around the player's chunk (5×5)
        const int MinProps = 1, MaxProps = 4;
        const float ClearRadius = 3.5f;    // keep the spawn point free

        readonly GameSettings settings;
        readonly AssetManager assets;
        readonly EcsFilter playerFilter;
        readonly EcsPool<ViewLinkComponent> viewPool;

        readonly Dictionary<Vector2Int, List<(int prefab, GameObject go)>> _live = new Dictionary<Vector2Int, List<(int, GameObject)>>();
        readonly Dictionary<int, Stack<GameObject>> _pool = new Dictionary<int, Stack<GameObject>>();
        readonly Dictionary<int, GameObject> _prefabs = new Dictionary<int, GameObject>();
        readonly List<Vector2Int> _scratch = new List<Vector2Int>();
        Transform _root;
        Vector2Int _center = new Vector2Int(int.MinValue, int.MinValue);

        public ChunkDecorSystem(EcsWorld world, GameSettings settings, [InjectOptional] AssetManager assets = null)
        {
            this.settings = settings;
            this.assets = assets;
            playerFilter = world.Filter<PlayerComponent>().Inc<ViewLinkComponent>().End();
            viewPool = world.GetPool<ViewLinkComponent>();
        }

        public void Tick()
        {
            if (!settings.ArenaMode || assets == null || assets.ObstacleCount == 0)
            {
                if (_live.Count > 0) UnloadAll();
                return;
            }

            if (!TryPlayer(out var pos)) return;
            var c = new Vector2Int(Mathf.FloorToInt(pos.x / ChunkSize), Mathf.FloorToInt(pos.z / ChunkSize));
            if (c == _center) return;
            _center = c;

            // Drop chunks that left the window, then fill the window.
            _scratch.Clear();
            foreach (var key in _live.Keys)
                if (Mathf.Abs(key.x - c.x) > ViewRadius || Mathf.Abs(key.y - c.y) > ViewRadius) _scratch.Add(key);
            foreach (var key in _scratch) Unload(key);

            for (int dx = -ViewRadius; dx <= ViewRadius; dx++)
            for (int dz = -ViewRadius; dz <= ViewRadius; dz++)
            {
                var key = new Vector2Int(c.x + dx, c.y + dz);
                if (!_live.ContainsKey(key)) Load(key);
            }
        }

        void Load(Vector2Int key)
        {
            var list = new List<(int, GameObject)>();
            _live[key] = list;

            var rng = new System.Random(Hash(key));
            int count = rng.Next(MinProps, MaxProps + 1);
            for (int i = 0; i < count; i++)
            {
                int prefab = rng.Next(assets.ObstacleCount);
                float x = (key.x + (float)rng.NextDouble()) * ChunkSize;
                float z = (key.y + (float)rng.NextDouble()) * ChunkSize;
                float yaw = (float)rng.NextDouble() * 360f;
                float scale = 0.8f + (float)rng.NextDouble() * 0.5f;
                if (x * x + z * z < ClearRadius * ClearRadius) continue;

                var place = new Placement(new Vector3(x, settings.ArenaGroundY, z), yaw, scale);
                if (_prefabs.TryGetValue(prefab, out var loaded)) list.Add((prefab, Place(prefab, loaded, place)));
                else RequestPrefab(prefab, key, place);
            }
        }

        readonly struct Placement
        {
            public readonly Vector3 Position; public readonly float Yaw; public readonly float Scale;
            public Placement(Vector3 p, float yaw, float s) { Position = p; Yaw = yaw; Scale = s; }
        }

        void RequestPrefab(int prefab, Vector2Int key, Placement place)
        {
            assets.LoadObstacleAsync(prefab, go =>
            {
                if (go == null) return;
                _prefabs[prefab] = go;
                // The chunk may have been unloaded while the asset was loading.
                if (_live.TryGetValue(key, out var list)) list.Add((prefab, Place(prefab, go, place)));
            });
        }

        GameObject Place(int prefab, GameObject source, Placement p)
        {
            if (_root == null) _root = new GameObject("ArenaDecor").transform;

            GameObject go = null;
            if (_pool.TryGetValue(prefab, out var stack))
                while (go == null && stack.Count > 0) go = stack.Pop();
            if (go == null)
            {
                go = Object.Instantiate(source, _root);
                foreach (var col in go.GetComponentsInChildren<Collider>(true)) col.enabled = false;
                foreach (var rb in go.GetComponentsInChildren<Rigidbody>(true)) rb.isKinematic = true;
            }

            go.transform.SetPositionAndRotation(p.Position, Quaternion.Euler(0f, p.Yaw, 0f));
            go.transform.localScale = source.transform.localScale * p.Scale;
            go.SetActive(true);
            return go;
        }

        void Unload(Vector2Int key)
        {
            if (!_live.TryGetValue(key, out var list)) return;
            foreach (var (prefab, go) in list)
            {
                if (go == null) continue;
                go.SetActive(false);
                if (!_pool.TryGetValue(prefab, out var stack)) _pool[prefab] = stack = new Stack<GameObject>();
                stack.Push(go);
            }
            _live.Remove(key);
        }

        void UnloadAll()
        {
            _scratch.Clear();
            _scratch.AddRange(_live.Keys);
            foreach (var key in _scratch) Unload(key);
            _center = new Vector2Int(int.MinValue, int.MinValue);
        }

        static int Hash(Vector2Int k) => unchecked((k.x * 73856093) ^ (k.y * 19349663) ^ 0x5bd1e995);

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
