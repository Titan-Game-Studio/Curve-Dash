using System;
using System.Collections.Generic;
using UnityEngine;

namespace STG.CurveDash.Inventory
{
    /// <summary>The four crafting currencies. They are counters in <see cref="CurrencyWallet"/>, never bag items.</summary>
    public enum CraftCurrency
    {
        /// <summary>Replaces all the options of a loot pick.</summary>
        Reroll = 0,
        /// <summary>Rerolls every mod on an item.</summary>
        Reforge = 1,
        /// <summary>Adds one mod to an item.</summary>
        Empower = 2,
        /// <summary>Rerolls the values of the mods an item already has.</summary>
        Refine = 3,
    }

    [Serializable]
    public class CurrencyEntry
    {
        public int Type;
        public int Count;
    }

    /// <summary>
    /// The player's crafting currency: one persisted counter per <see cref="CraftCurrency"/>. Salvaging gear and
    /// currency drops fill it; crafting and loot rerolls spend it. Replaces currency stacks in the old grid bag.
    /// </summary>
    public class CurrencyWallet
    {
        public static readonly CraftCurrency[] All = { CraftCurrency.Reroll, CraftCurrency.Reforge, CraftCurrency.Empower, CraftCurrency.Refine };

        /// <summary>Raised after any count changes.</summary>
        public event Action Changed;

        readonly DataManager _dataManager;
        readonly AssetManager _assetManager;
        readonly int[] _counts = new int[All.Length];
        bool _loaded;

        public CurrencyWallet(DataManager dataManager, [Zenject.InjectOptional] AssetManager assetManager = null)
        {
            _dataManager = dataManager;
            _assetManager = assetManager;
        }

        public int Get(CraftCurrency c)
        {
            EnsureLoaded();
            return _counts[(int)c];
        }

        public bool Has(CraftCurrency c, int amount = 1) => Get(c) >= amount;

        public void Add(CraftCurrency c, int amount = 1)
        {
            if (amount <= 0) return;
            EnsureLoaded();
            _counts[(int)c] += amount;
            Save();
            Changed?.Invoke();
        }

        /// <summary>Spends <paramref name="amount"/>; false (and no change) when not enough is owned.</summary>
        public bool Spend(CraftCurrency c, int amount = 1)
        {
            if (amount <= 0) return true;
            EnsureLoaded();
            if (_counts[(int)c] < amount) return false;
            _counts[(int)c] -= amount;
            Save();
            Changed?.Invoke();
            return true;
        }

        void EnsureLoaded()
        {
            if (_loaded) return;
            var saved = _dataManager?.UserData?.Currency;
            if (_dataManager?.UserData == null) return; // not loaded yet: read again next call
            _loaded = true;
            if (saved == null) return;
            foreach (var e in saved)
                if (e != null && e.Type >= 0 && e.Type < _counts.Length) _counts[e.Type] = Mathf.Max(0, e.Count);
        }

        void Save()
        {
            var user = _dataManager?.UserData;
            if (user == null) return;
            user.Currency = new List<CurrencyEntry>();
            for (int i = 0; i < _counts.Length; i++) user.Currency.Add(new CurrencyEntry { Type = i, Count = _counts[i] });
            _dataManager.SaveData();
        }

        // ------------------------------------------------------------------ presentation

        public static string DisplayName(CraftCurrency c)
        {
            switch (c)
            {
                case CraftCurrency.Reroll: return "Reroll Shard";
                case CraftCurrency.Reforge: return "Reforge Orb";
                case CraftCurrency.Empower: return "Empower Orb";
                default: return "Refine Orb";
            }
        }

        public static string EffectText(CraftCurrency c)
        {
            switch (c)
            {
                case CraftCurrency.Reroll: return "New set of loot options";
                case CraftCurrency.Reforge: return "Reroll every mod";
                case CraftCurrency.Empower: return "Add one mod";
                default: return "Reroll mod values";
            }
        }

        public static Color Tint(CraftCurrency c)
        {
            switch (c)
            {
                case CraftCurrency.Reroll: return new Color(0.75f, 0.85f, 1f);
                case CraftCurrency.Reforge: return new Color(1f, 0.82f, 0.45f);
                case CraftCurrency.Empower: return new Color(1f, 0.95f, 0.7f);
                default: return new Color(0.7f, 1f, 0.8f);
            }
        }

        /// <summary>Old orb type whose icon art stands in for each currency.</summary>
        public static CurrencyType IconSource(CraftCurrency c)
        {
            switch (c)
            {
                case CraftCurrency.Reroll: return CurrencyType.OrbOfTransmutation;
                case CraftCurrency.Reforge: return CurrencyType.ChaosOrb;
                case CraftCurrency.Empower: return CurrencyType.ExaltedOrb;
                default: return CurrencyType.OrbOfAlteration;
            }
        }

        /// <summary>Which wallet counter an old orb (drop or save) feeds.</summary>
        public static CraftCurrency FromLegacy(CurrencyType type)
        {
            switch (type)
            {
                case CurrencyType.ChaosOrb: return CraftCurrency.Reforge;
                case CurrencyType.ExaltedOrb: return CraftCurrency.Empower;
                case CurrencyType.OrbOfAlteration:
                case CurrencyType.BlacksmithWhetstone:
                case CurrencyType.ArmourerScrap: return CraftCurrency.Refine;
                default: return CraftCurrency.Reroll;
            }
        }

        readonly Dictionary<CraftCurrency, Sprite> _icons = new Dictionary<CraftCurrency, Sprite>();

        public Sprite Icon(CraftCurrency c)
        {
            if (_icons.TryGetValue(c, out var s) && s != null) return s;
            var want = IconSource(c);
            var items = _assetManager?.MasterItemCatalog?.Items;
            if (items != null)
                foreach (var def in items)
                    if (def is CurrencyItemData cur && cur.CurrencyType == want && cur.Icon != null) { s = cur.Icon; break; }
            _icons[c] = s;
            return s;
        }
    }
}
