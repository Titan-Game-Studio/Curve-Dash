using System;
using System.Collections.Generic;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// Map modifiers (GDD §6, Phase 5): the player picks up to <see cref="MaxSelected"/> before a run. The selection is
    /// saved (<see cref="UserData.MapMods"/>) and locked in when a run starts (<see cref="WaveSystem.RunReset"/>), so
    /// changing it mid-run applies from the next run. Gameplay code reads the totals of the active set.
    /// </summary>
    public sealed class MapModifierService : IInitializable, IDisposable
    {
        public const string ResourcePath = "MapModCatalog";
        public const int MaxSelected = 3;

        public static MapModifierService Current { get; private set; }

        /// <summary>Raised when the selection or the active set changes.</summary>
        public event Action Changed;

        readonly DataManager _data;
        readonly WaveSystem _waves;
        readonly List<MapModDef> _selected = new List<MapModDef>();
        readonly List<MapModDef> _active = new List<MapModDef>();
        bool _loaded;

        public MapModifierService(DataManager data, [InjectOptional] WaveSystem waves = null)
        {
            _data = data;
            _waves = waves;
        }

        public MapModCatalog Catalog { get; private set; }
        public IReadOnlyList<MapModDef> Selected { get { EnsureLoaded(); return _selected; } }
        /// <summary>The modifiers in effect this run.</summary>
        public IReadOnlyList<MapModDef> Active { get { EnsureLoaded(); return _active; } }
        public bool SelectionDiffersFromActive
        {
            get
            {
                EnsureLoaded();
                if (_selected.Count != _active.Count) return true;
                foreach (var m in _selected) if (!_active.Contains(m)) return true;
                return false;
            }
        }

        public void Initialize()
        {
            Current = this;
            Catalog = Resources.Load<MapModCatalog>(ResourcePath);
            if (Catalog == null) Debug.LogWarning($"[MapModifierService] No MapModCatalog at Resources/{ResourcePath}. Build it with Curve-Dash/Map Modifiers/Build Starter Mods.");
            if (_waves != null) _waves.RunReset += LockIn;
        }

        public void Dispose()
        {
            if (Current == this) Current = null;
            if (_waves != null) _waves.RunReset -= LockIn;
        }

        // ------------------------------------------------------------------ selection

        public bool IsSelected(MapModDef mod) { EnsureLoaded(); return _selected.Contains(mod); }

        /// <summary>Selects or clears <paramref name="mod"/>. False when selecting past <see cref="MaxSelected"/>.</summary>
        public bool Toggle(MapModDef mod)
        {
            EnsureLoaded();
            if (mod == null) return false;
            if (!_selected.Remove(mod))
            {
                if (_selected.Count >= MaxSelected) return false;
                _selected.Add(mod);
            }
            Save();
            // Nothing spawned yet this run: let the new choice count right away.
            var waves = _waves ?? WaveSystem.Current;
            if (waves == null || waves.Phase == WavePhase.Idle) CopySelection();
            Changed?.Invoke();
            return true;
        }

        void LockIn()
        {
            EnsureLoaded();
            CopySelection();
            if (_active.Count > 0) Debug.Log($"[MapMods] Run starts with {_active.Count} map modifier(s): {string.Join(", ", _active.ConvertAll(m => m.Name))}");
            Changed?.Invoke();
        }

        void CopySelection()
        {
            _active.Clear();
            _active.AddRange(_selected);
        }

        // ------------------------------------------------------------------ totals (active set)

        public float MonsterLifeMultiplier => 1f + Sum(m => m.MonsterLife) / 100f;
        public float MonsterDamageMultiplier => 1f + Sum(m => m.MonsterDamage) / 100f;
        public float MonsterSpeedMultiplier => 1f + Sum(m => m.MonsterSpeed) / 100f;
        public float MonsterCountMultiplier => 1f + Sum(m => m.MonsterCount) / 100f;
        public float ExperienceMultiplier => 1f + Sum(m => m.Experience) / 100f;
        /// <summary>Chance (0..1) to upgrade an offered item one rarity tier.</summary>
        public float RarityUpgradeChance => Mathf.Clamp01(Sum(m => m.ItemRarity) / 100f);
        public int ItemLevelBonus => Mathf.RoundToInt(Sum(m => m.ItemLevelBonus));

        float Sum(Func<MapModDef, float> value)
        {
            float total = 0f;
            foreach (var m in Active) total += value(m);
            return total;
        }

        /// <summary>Totals of <paramref name="mods"/> as text lines, monsters first, then rewards.</summary>
        public static void Describe(IReadOnlyList<MapModDef> mods, List<string> monsters, List<string> rewards)
        {
            float life = 0, dmg = 0, speed = 0, count = 0, exp = 0, rarity = 0, ilvl = 0;
            foreach (var m in mods)
            {
                life += m.MonsterLife; dmg += m.MonsterDamage; speed += m.MonsterSpeed; count += m.MonsterCount;
                exp += m.Experience; rarity += m.ItemRarity; ilvl += m.ItemLevelBonus;
            }
            if (life != 0) monsters.Add($"{life:0}% more monster life");
            if (dmg != 0) monsters.Add($"{dmg:0}% more monster damage");
            if (speed != 0) monsters.Add($"{speed:0}% faster monsters");
            if (count != 0) monsters.Add($"{count:0}% more monsters");
            if (exp != 0) rewards.Add($"{exp:0}% more experience");
            if (rarity != 0) rewards.Add($"{rarity:0}% chance for better loot rarity");
            if (ilvl != 0) rewards.Add($"+{ilvl:0} item level on loot");
        }

        // ------------------------------------------------------------------ persistence

        void EnsureLoaded()
        {
            if (_loaded || Catalog == null) return;
            var user = _data?.UserData;
            if (user == null) return;
            _loaded = true;
            if (user.MapMods != null)
                foreach (var id in user.MapMods)
                {
                    var m = Catalog.Find(id);
                    if (m != null && !_selected.Contains(m) && _selected.Count < MaxSelected) _selected.Add(m);
                }
            CopySelection();
        }

        void Save()
        {
            var user = _data?.UserData;
            if (user == null) return;
            user.MapMods = _selected.ConvertAll(m => m.Id);
            _data.SaveData();
        }
    }
}
