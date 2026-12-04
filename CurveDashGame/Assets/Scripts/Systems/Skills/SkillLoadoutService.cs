using System;
using System.Collections.Generic;
using STG.CurveDash.Inventory;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    [Serializable]
    public class SkillSlotSave
    {
        public string Active;
        public List<string> Supports = new List<string>();
    }

    /// <summary>
    /// PoE 2 style skills: gems are not socketed in gear. Picking a gem up teaches it for good (<see cref="Known"/>);
    /// the player puts active gems into skill slots and links up to <see cref="SupportsPerSkill"/> supports to each.
    /// Slot 0 is the main attack, the others auto-cast (<see cref="AutoCastSystem"/>) or, for auras, stay up
    /// (<see cref="AuraSystem"/>). A run starts with <see cref="StartingSlots"/> slots and opens one more per act
    /// cleared. Known gems and slot contents persist in <see cref="UserData"/>.
    /// </summary>
    public class SkillLoadoutService : IInitializable
    {
        public const int SlotCount = 6;
        public const int StartingSlots = 3;
        public const int SupportsPerSkill = 3;

        public sealed class Slot
        {
            public GemItemData Active;
            public readonly List<GemItemData> Supports = new List<GemItemData>();
        }

        /// <summary>Raised after any change to the slots or the known gems.</summary>
        public event Action Changed;
        /// <summary>Raised with a short message when a gem is picked up.</summary>
        public event Action<string> Learned;

        readonly DataManager _dataManager;
        readonly AssetManager _assets;
        readonly PlayerInventoryService _inventory;
        readonly CurrencyWallet _wallet;
        readonly WaveSystem _waves;

        readonly Slot[] _slots = new Slot[SlotCount];
        readonly List<GemItemData> _known = new List<GemItemData>();
        bool _loaded;
        int _lastLoop = -1;

        public SkillLoadoutService(DataManager dataManager, AssetManager assets,
            [InjectOptional] PlayerInventoryService inventory = null, [InjectOptional] CurrencyWallet wallet = null,
            [InjectOptional] WaveSystem waves = null)
        {
            _dataManager = dataManager;
            _assets = assets;
            _inventory = inventory;
            _wallet = wallet;
            _waves = waves;
            for (int i = 0; i < SlotCount; i++) _slots[i] = new Slot();
        }

        public void Initialize()
        {
            if (_inventory != null) _inventory.Reloaded += MigrateLegacyGems;
            if (_waves != null) _waves.Changed += OnWaveChanged;
        }

        // Clearing an act opens a slot; a new run closes them again.
        void OnWaveChanged(WaveSystem waves)
        {
            if (waves.Loop == _lastLoop) return;
            bool opened = waves.Loop > _lastLoop && _lastLoop >= 0;
            _lastLoop = waves.Loop;
            if (opened) FillOpenedSlot();
            Changed?.Invoke();
        }

        // ------------------------------------------------------------------ queries

        public IReadOnlyList<GemItemData> Known { get { EnsureLoaded(); return _known; } }

        public Slot GetSlot(int index) { EnsureLoaded(); return index >= 0 && index < SlotCount ? _slots[index] : null; }

        /// <summary>Slots open this run: <see cref="StartingSlots"/> plus one per act cleared.</summary>
        public int Unlocked
        {
            get
            {
                var waves = _waves ?? WaveSystem.Current;
                int loop = waves != null ? waves.Loop : 0;
                return Mathf.Clamp(Mathf.Min(StartingSlots + loop, SlotCap), 1, SlotCount);
            }
        }

        /// <summary>Most slots that can open, lowered by passive keystones (see <see cref="PassiveTreeService"/>).</summary>
        public int SlotCap { get; private set; } = SlotCount;

        public void SetSlotCap(int cap)
        {
            cap = Mathf.Clamp(cap, 1, SlotCount);
            if (cap == SlotCap) return;
            SlotCap = cap;
            Changed?.Invoke();
        }

        public bool IsUnlocked(int index) => index >= 0 && index < Unlocked;

        public bool IsEquipped(GemItemData gem) => SlotOf(gem) >= 0;

        /// <summary>Index of the slot that holds <paramref name="gem"/> (as active or support), or -1.</summary>
        public int SlotOf(GemItemData gem)
        {
            EnsureLoaded();
            if (gem == null) return -1;
            for (int i = 0; i < SlotCount; i++)
                if (_slots[i].Active == gem || _slots[i].Supports.Contains(gem)) return i;
            return -1;
        }

        /// <summary>The active skill and its supports in an open slot; empty when the slot is locked or empty.</summary>
        public void LinksOf(int index, List<AbilityData> dest)
        {
            EnsureLoaded();
            if (!IsUnlocked(index)) return;
            var s = _slots[index];
            if (s.Active?.EmbeddedAbility == null) return;
            dest.Add(s.Active.EmbeddedAbility);
            foreach (var sup in s.Supports)
                if (sup?.EmbeddedAbility != null) dest.Add(sup.EmbeddedAbility);
        }

        /// <summary>The links of the slot whose active skill is <paramref name="ability"/>; empty if it is not slotted.</summary>
        public void LinksFor(AbilityData ability, List<AbilityData> dest)
        {
            if (ability == null) return;
            EnsureLoaded();
            for (int i = 0; i < Unlocked; i++)
                if (_slots[i].Active != null && _slots[i].Active.EmbeddedAbility == ability)
                {
                    LinksOf(i, dest);
                    return;
                }
        }

        /// <summary>Every active and support ability in the open slots.</summary>
        public void AllAbilities(List<AbilityData> dest)
        {
            for (int i = 0; i < Unlocked; i++) LinksOf(i, dest);
        }

        /// <summary>Non-aura active skills of the open slots, in slot order (the skill bar).</summary>
        public List<AbilityData> ActiveSkills()
        {
            EnsureLoaded();
            var list = new List<AbilityData>();
            for (int i = 0; i < Unlocked; i++)
                if (_slots[i].Active?.EmbeddedAbility is PoEAbility p && p.SkillType != PoEAbilityType.Aura) list.Add(p);
            return list;
        }

        public static bool IsSupport(GemItemData gem) => gem != null && gem.EmbeddedAbility is SupportAbilityData;
        public static bool IsAura(GemItemData gem) => gem?.EmbeddedAbility is PoEAbility p && p.SkillType == PoEAbilityType.Aura;

        /// <summary>
        /// True when the support can link to the slot's active skill. A slot without an active skill takes no
        /// supports: a skill is never made of supports alone.
        /// </summary>
        public bool Fits(GemItemData support, int index)
        {
            if (!(support?.EmbeddedAbility is SupportAbilityData s)) return false;
            var active = GetSlot(index)?.Active?.EmbeddedAbility as PoEAbility;
            return active != null && s.IsCompatible(active);
        }

        /// <summary>True when an open slot has an active skill that <paramref name="support"/> can link to.</summary>
        public bool FitsAnyOpenSlot(GemItemData support, bool needRoom = false)
        {
            for (int i = 0; i < Unlocked; i++)
                if (Fits(support, i) && (!needRoom || GetSlot(i).Supports.Count < SupportsPerSkill)) return true;
            return false;
        }

        /// <summary>True when any open slot holds an active skill.</summary>
        public bool HasActiveSkill
        {
            get
            {
                EnsureLoaded();
                for (int i = 0; i < Unlocked; i++) if (_slots[i].Active != null) return true;
                return false;
            }
        }

        /// <summary>Every gem in the item catalog.</summary>
        public List<GemItemData> AllGems()
        {
            var list = new List<GemItemData>();
            var items = _assets?.MasterItemCatalog?.Items;
            if (items == null) return list;
            foreach (var item in items)
                if (item is GemItemData g && g.EmbeddedAbility != null && !list.Contains(g)) list.Add(g);
            return list;
        }

        public bool IsKnown(GemItemData gem) { EnsureLoaded(); return gem != null && _known.Contains(gem); }

        // ------------------------------------------------------------------ changes

        /// <summary>
        /// Teaches a picked-up gem. A new gem goes straight into a free slot that can use it; a gem already known
        /// is turned into a Reroll Shard instead.
        /// </summary>
        public void Learn(GemItemData gem)
        {
            if (gem?.EmbeddedAbility == null) return;
            EnsureLoaded();
            if (_known.Contains(gem))
            {
                _wallet?.Add(CraftCurrency.Reroll);
                Learned?.Invoke($"{SkillsScreen.Name(gem)} already known: +1 {CurrencyWallet.DisplayName(CraftCurrency.Reroll)}");
                return;
            }

            _known.Add(gem);
            int placed = AutoPlace(gem);
            Save();
            Changed?.Invoke();
            Learned?.Invoke(placed >= 0 ? $"Learned {SkillsScreen.Name(gem)}  (slot {placed + 1})" : $"Learned {SkillsScreen.Name(gem)}  (open Skills to use it)");
        }

        /// <summary>Puts an active gem in a slot (moving it if it sits elsewhere). Supports that no longer fit drop off.</summary>
        public bool SetActive(int index, GemItemData gem)
        {
            EnsureLoaded();
            if (index < 0 || index >= SlotCount || gem == null || IsSupport(gem) || !_known.Contains(gem)) return false;
            if (index == 0 && IsAura(gem)) return false; // the main attack must be an attack or spell
            int from = SlotOf(gem);
            if (from >= 0 && from != index) { _slots[from].Active = null; _slots[from].Supports.Clear(); }
            var s = _slots[index];
            s.Active = gem;
            s.Supports.RemoveAll(sup => !Fits(sup, index));
            Save();
            Changed?.Invoke();
            return true;
        }

        public void ClearActive(int index)
        {
            var s = GetSlot(index);
            if (s?.Active == null) return;
            s.Active = null;
            s.Supports.Clear(); // no skill made of supports alone
            Save();
            Changed?.Invoke();
        }

        /// <summary>Links a support to a slot (moving it if it is linked elsewhere).</summary>
        public bool AddSupport(int index, GemItemData gem)
        {
            EnsureLoaded();
            if (index < 0 || index >= SlotCount || !IsSupport(gem) || !_known.Contains(gem) || !Fits(gem, index)) return false;
            var s = _slots[index];
            if (s.Supports.Contains(gem)) return true;
            if (s.Supports.Count >= SupportsPerSkill) return false;
            int from = SlotOf(gem);
            if (from >= 0) _slots[from].Supports.Remove(gem);
            s.Supports.Add(gem);
            Save();
            Changed?.Invoke();
            return true;
        }

        public void RemoveSupport(int index, GemItemData gem)
        {
            var s = GetSlot(index);
            if (s == null || !s.Supports.Remove(gem)) return;
            Save();
            Changed?.Invoke();
        }

        // Actives go to the first empty open slot (the main slot only takes non-auras); supports to the first slot
        // (in slot order) whose active skill they support and that has room. A support never goes to a slot without
        // an active skill. Returns the slot, or -1 when the gem stays unused.
        int AutoPlace(GemItemData gem)
        {
            int i = PlacementFor(gem);
            if (i < 0) return -1;
            if (IsSupport(gem)) _slots[i].Supports.Add(gem);
            else _slots[i].Active = gem;
            return i;
        }

        /// <summary>The slot a newly learned <paramref name="gem"/> would go to, or -1 if it would stay unused.</summary>
        public int PlacementFor(GemItemData gem)
        {
            EnsureLoaded();
            int open = Unlocked;
            if (IsSupport(gem))
            {
                for (int i = 0; i < open; i++)
                    if (_slots[i].Supports.Count < SupportsPerSkill && Fits(gem, i) && !_slots[i].Supports.Contains(gem)) return i;
                return -1;
            }
            for (int i = 0; i < open; i++)
                if (_slots[i].Active == null && !(i == 0 && IsAura(gem))) return i;
            return -1;
        }

        // An idle game should not leave a fresh slot empty: put the first unused learned skill in it.
        void FillOpenedSlot()
        {
            EnsureLoaded();
            int index = Unlocked - 1;
            if (index <= 0 || _slots[index].Active != null) return;
            foreach (var gem in _known)
            {
                if (IsSupport(gem) || IsEquipped(gem)) continue;
                _slots[index].Active = gem;
                Save();
                Learned?.Invoke($"Skill slot {index + 1} opened: {SkillsScreen.Name(gem)}");
                return;
            }
            Learned?.Invoke($"Skill slot {index + 1} opened");
        }

        // ------------------------------------------------------------------ persistence

        void EnsureLoaded()
        {
            if (_loaded) return;
            var user = _dataManager?.UserData;
            if (user == null) return; // not loaded yet
            _loaded = true;

            if (user.KnownGems != null)
                foreach (var n in user.KnownGems)
                {
                    var g = FindGem(n);
                    if (g != null && !_known.Contains(g)) _known.Add(g);
                }
            if (user.SkillSlots != null)
                for (int i = 0; i < SlotCount && i < user.SkillSlots.Count; i++)
                {
                    var save = user.SkillSlots[i];
                    if (save == null) continue;
                    var a = FindGem(save.Active);
                    if (a != null && _known.Contains(a)) _slots[i].Active = a;
                    if (save.Supports == null || _slots[i].Active == null) continue;
                    foreach (var n in save.Supports)
                    {
                        var sup = FindGem(n);
                        if (sup != null && _known.Contains(sup) && _slots[i].Supports.Count < SupportsPerSkill) _slots[i].Supports.Add(sup);
                    }
                }
        }

        void Save()
        {
            var user = _dataManager?.UserData;
            if (user == null) return;
            user.KnownGems = new List<string>();
            foreach (var g in _known) user.KnownGems.Add(g.name);
            user.SkillSlots = new List<SkillSlotSave>();
            foreach (var s in _slots)
            {
                var save = new SkillSlotSave { Active = s.Active != null ? s.Active.name : null };
                foreach (var sup in s.Supports) save.Supports.Add(sup.name);
                user.SkillSlots.Add(save);
            }
            _dataManager.SaveData();
        }

        // Looks a gem up by its asset name, or by the name of the ability it carries (old item-socket saves).
        GemItemData FindGem(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            var items = _assets?.MasterItemCatalog?.Items;
            if (items == null) return null;
            foreach (var item in items)
                if (item is GemItemData g && (g.name == name || (g.EmbeddedAbility != null && g.EmbeddedAbility.name == name))) return g;
            return null;
        }

        // Saves from before PoE 2 gems kept gems in the bag and socketed in gear: learn them all and clear the bag.
        void MigrateLegacyGems()
        {
            EnsureLoaded();
            if (_inventory == null || !_loaded) return;

            var learned = new List<GemItemData>();
            var bagGems = new List<CurveDashItem>();
            foreach (var item in _inventory.BagItems)
                if (item?.Data is GemItemData g) { bagGems.Add(item); learned.Add(g); }
            foreach (var item in _inventory.AllItems)
            {
                if (item?.SocketedGemAbilityNames == null || item.SocketedGemAbilityNames.Count == 0) continue;
                foreach (var n in item.SocketedGemAbilityNames)
                {
                    var g = FindGem(n);
                    if (g != null) learned.Add(g);
                }
                item.SocketedGemAbilityNames.Clear();
            }
            if (learned.Count == 0 && bagGems.Count == 0) return;

            // Actives first so supports find a skill to link to.
            learned.Sort((a, b) => IsSupport(a).CompareTo(IsSupport(b)));
            foreach (var g in learned)
            {
                if (_known.Contains(g)) continue;
                _known.Add(g);
                AutoPlace(g);
            }
            foreach (var item in bagGems) _inventory.Destroy(item);
            _inventory.Save();
            Save();
            Debug.Log($"[Skills] Migrated {learned.Count} legacy gem(s) into the skill loadout.");
            Changed?.Invoke();
        }
    }
}
