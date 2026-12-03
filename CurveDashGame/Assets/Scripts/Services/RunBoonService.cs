using System;
using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// Run boons (GDD §1 roguelike layer, Phase 5): clearing a mini boss or act boss wave pauses the game and offers
    /// three boons; the picked one lasts until the run ends (<see cref="WaveSystem.RunReset"/>). Boons feed the stat
    /// engine (<see cref="PlayerCalcService.SetRunModifiers"/>) and, for flat life / defences, the legacy sheet.
    /// </summary>
    public sealed class RunBoonService : IInitializable, ITickable, IDisposable
    {
        public const string ResourcePath = "BoonCatalog";
        public const int Choices = 3;

        public sealed class Offer
        {
            public WaveKind Source;
            public readonly List<BoonDef> Boons = new List<BoonDef>();
        }

        public static RunBoonService Current { get; private set; }

        public event Action<Offer> OfferChanged;
        public event Action OfferClosed;
        /// <summary>Raised after a pick with a short message for a toast.</summary>
        public event Action<string> Picked;
        /// <summary>Raised whenever the taken boons change (pick or run reset).</summary>
        public event Action Changed;

        readonly PlayerCalcService _calc;
        readonly WaveSystem _waves;
        readonly Dictionary<BoonDef, int> _stacks = new Dictionary<BoonDef, int>();
        readonly List<BoonDef> _order = new List<BoonDef>();
        readonly List<Modifier> _mods = new List<Modifier>();
        readonly Queue<WaveKind> _pending = new Queue<WaveKind>();
        readonly object _sheetSource = new object();
        Stats.StatsHandler _sheetApplied;
        bool _sheetDirty;

        public RunBoonService([InjectOptional] PlayerCalcService calc = null, [InjectOptional] WaveSystem waves = null)
        {
            _calc = calc;
            _waves = waves;
        }

        public BoonCatalog Catalog { get; private set; }
        public Offer CurrentOffer { get; private set; }
        /// <summary>Taken boons in pick order (each once; see <see cref="Stacks"/>).</summary>
        public IReadOnlyList<BoonDef> Taken => _order;
        public int Stacks(BoonDef boon) => boon != null && _stacks.TryGetValue(boon, out var n) ? n : 0;

        public void Initialize()
        {
            Current = this;
            Catalog = Resources.Load<BoonCatalog>(ResourcePath);
            if (Catalog == null) Debug.LogWarning($"[RunBoonService] No BoonCatalog at Resources/{ResourcePath}. Build it with Curve-Dash/Run Boons/Build Starter Boons.");
            if (_waves != null)
            {
                _waves.BossCleared += OnBossCleared;
                _waves.RunReset += ResetRun;
            }
        }

        public void Dispose()
        {
            if (Current == this) Current = null;
            if (_waves != null)
            {
                _waves.BossCleared -= OnBossCleared;
                _waves.RunReset -= ResetRun;
            }
            GamePause.Release(this);
        }

        public void Tick()
        {
            var handler = Stats.StatsManager.Player;
            if (handler == null || (handler == _sheetApplied && !_sheetDirty)) return;
            _sheetDirty = false;
            if (_sheetApplied != null && _sheetApplied != handler) LegacySheetBridge.Remove(_sheetApplied, _sheetSource);
            _sheetApplied = handler;
            LegacySheetBridge.Apply(handler, _sheetSource, _mods);
        }

        // ------------------------------------------------------------------ offers

        void OnBossCleared(WaveSystem waves, WaveKind kind) => Request(kind);

        /// <summary>Queues an offer for a cleared boss wave (shown right away when nothing else is open).</summary>
        public void Request(WaveKind kind)
        {
            if (Catalog == null || Catalog.Boons.Count == 0) return;
            if (CurrentOffer != null) { _pending.Enqueue(kind); return; }
            Open(kind);
        }

        void Open(WaveKind kind)
        {
            var offer = Roll(kind);
            if (offer.Boons.Count == 0) return; // everything is maxed
            CurrentOffer = offer;
            GamePause.Request(this);
            OfferChanged?.Invoke(offer);
        }

        public bool Pick(int index)
        {
            var offer = CurrentOffer;
            if (offer == null || index < 0 || index >= offer.Boons.Count) return false;
            var boon = offer.Boons[index];
            int n = Stacks(boon) + 1;
            _stacks[boon] = n;
            if (n == 1) _order.Add(boon);
            Debug.Log($"[RunBoon] Picked {boon.Name} ({boon.Rarity}) x{n}");
            Rebuild();
            Close();
            Picked?.Invoke(n > 1 ? $"{boon.Name} x{n}" : $"Boon gained: {boon.Name}");
            return true;
        }

        void Close()
        {
            CurrentOffer = null;
            GamePause.Release(this);
            OfferClosed?.Invoke();
            if (_pending.Count > 0) Open(_pending.Dequeue());
        }

        Offer Roll(WaveKind kind)
        {
            var offer = new Offer { Source = kind };
            var odds = kind == WaveKind.Boss ? Catalog.BossOdds : Catalog.MiniBossOdds;
            bool needEpic = kind == WaveKind.Boss;
            for (int card = 0; card < Choices; card++)
            {
                BoonRarity rarity = needEpic && card == 0 ? BoonRarity.Epic : RollRarity(odds);
                var boon = PickBoon(rarity, offer.Boons);
                // Fall back to any rarity when that tier is empty or maxed.
                for (int r = 2; boon == null && r >= 0; r--) boon = PickBoon((BoonRarity)r, offer.Boons);
                if (boon == null) break;
                offer.Boons.Add(boon);
            }
            // Show the rarest first.
            offer.Boons.Sort((a, b) => b.Rarity.CompareTo(a.Rarity));
            return offer;
        }

        static BoonRarity RollRarity(Vector3 odds)
        {
            float total = Mathf.Max(0.0001f, odds.x + odds.y + odds.z);
            float r = UnityEngine.Random.value * total;
            if (r < odds.z) return BoonRarity.Epic;
            if (r < odds.z + odds.y) return BoonRarity.Rare;
            return BoonRarity.Common;
        }

        BoonDef PickBoon(BoonRarity rarity, List<BoonDef> exclude)
        {
            float total = 0f;
            foreach (var b in Catalog.Boons)
                if (Eligible(b, rarity, exclude)) total += Mathf.Max(0f, b.Weight);
            if (total <= 0f) return null;
            float r = UnityEngine.Random.value * total;
            foreach (var b in Catalog.Boons)
            {
                if (!Eligible(b, rarity, exclude)) continue;
                r -= Mathf.Max(0f, b.Weight);
                if (r <= 0f) return b;
            }
            return null;
        }

        bool Eligible(BoonDef b, BoonRarity rarity, List<BoonDef> exclude) =>
            b != null && b.Rarity == rarity && !exclude.Contains(b) && Stacks(b) < Mathf.Max(1, b.MaxStacks);

        // ------------------------------------------------------------------ stats

        void ResetRun()
        {
            _pending.Clear();
            if (CurrentOffer != null) { CurrentOffer = null; GamePause.Release(this); OfferClosed?.Invoke(); }
            if (_order.Count == 0) return;
            _stacks.Clear();
            _order.Clear();
            Rebuild();
        }

        void Rebuild()
        {
            _mods.Clear();
            foreach (var boon in _order)
            {
                int n = Stacks(boon);
                foreach (var t in boon.Mods) _mods.Add(t.ToModifier(t.Min * n).WithSource(boon));
            }
            _calc?.SetRunModifiers(_mods);
            _sheetDirty = true;
            Changed?.Invoke();
        }
    }
}
