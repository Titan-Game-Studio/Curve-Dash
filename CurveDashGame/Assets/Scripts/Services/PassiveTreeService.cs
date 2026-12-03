using System;
using System.Collections.Generic;
using STG.CurveDash.StatEngine;
using UnityEngine;
using Zenject;

namespace STG.CurveDash
{
    /// <summary>
    /// The player's passive tree (GDD §5): the chosen class start, the allocated nodes and the points to spend.
    /// Edits go into a pending copy first, so allocating is free to undo until <see cref="Confirm"/>; refunding a
    /// confirmed node costs gold from level <see cref="FreeRespecBelowLevel"/> on. Confirmed nodes feed the stat engine
    /// (<see cref="PlayerCalcService.SetPassives"/>) and, for life / mana / armour / evasion / resistances, the
    /// legacy character sheet that still owns the vitals.
    /// </summary>
    public sealed class PassiveTreeService : IInitializable, ITickable, IDisposable
    {
        public const string ResourcePath = "PassiveTree";
        /// <summary>Respec is free below this character level (GDD §5).</summary>
        public const int FreeRespecBelowLevel = 20;
        public const int GoldPerRefundPerLevel = 5;
        public const int GoldPerResetPerLevel = 30;

        public static PassiveTreeService Current { get; private set; }

        /// <summary>Raised after any change: allocation, pending edits, confirm, reset.</summary>
        public event Action Changed;

        readonly DataManager _data;
        readonly PlayerCalcService _calc;
        readonly SkillLoadoutService _skills;
        readonly object _sheetSource = new object();
        readonly List<Modifier> _mods = new List<Modifier>();

        PassiveAllocation _committed;
        PassiveAllocation _pending;
        int _pendingGold;
        bool _loaded;
        Stats.StatsHandler _sheetApplied;
        bool _sheetDirty = true;

        public PassiveTreeService(DataManager data, [InjectOptional] PlayerCalcService calc = null,
            [InjectOptional] SkillLoadoutService skills = null)
        {
            _data = data;
            _calc = calc;
            _skills = skills;
        }

        public PassiveTreeData Tree { get; private set; }

        public void Initialize()
        {
            Current = this;
            Tree = Resources.Load<PassiveTreeData>(ResourcePath);
            if (Tree == null) Debug.LogWarning($"[PassiveTreeService] No PassiveTreeData at Resources/{ResourcePath}. Build it with Curve-Dash/Passive Tree/Build Starter Tree.");
        }

        public void Dispose()
        {
            if (Current == this) Current = null;
        }

        public void Tick()
        {
            EnsureLoaded();
            var handler = Stats.StatsManager.Player;
            if (handler != null && (handler != _sheetApplied || _sheetDirty)) ApplyToSheet(handler);
        }

        // ------------------------------------------------------------------ queries

        public bool HasTree => Tree != null && Tree.Graph.StartNodes.Count > 0;
        public bool HasStart { get { EnsureLoaded(); return _committed != null; } }
        /// <summary>The allocation shown and edited: the pending copy while editing, else the confirmed one.</summary>
        public PassiveAllocation View { get { EnsureLoaded(); return _pending ?? _committed; } }
        public bool HasPendingChanges => _pending != null;
        public int PendingGold => _pendingGold;

        public int Level => Mathf.Max(1, _data?.UserData?.CharacterLevel ?? 1);
        /// <summary>One point per level after the first. Chapter boss bonuses come later.</summary>
        public int TotalPoints => Level - 1;
        public int PointsLeft => TotalPoints - (View?.PointsSpent ?? 0);
        public int Gold => _data?.UserData?.TotalCoins ?? 0;
        public bool RespecIsFree => Level < FreeRespecBelowLevel;

        public bool IsAllocated(int id) => View != null && View.IsAllocated(id);
        public bool IsPending(int id) => _pending != null && _pending.IsAllocated(id) && !_committed.IsAllocated(id);
        public bool IsConfirmed(int id) => _committed != null && _committed.IsAllocated(id);

        /// <summary>Points to reach and take <paramref name="id"/>, or -1 when it cannot be reached.</summary>
        public int CostTo(int id) => View == null || View.IsAllocated(id) ? -1 : View.CostTo(id);

        public bool CanAllocate(int id)
        {
            int cost = CostTo(id);
            return cost > 0 && cost <= PointsLeft;
        }

        public bool CanRefund(int id) => View != null && View.CanRefund(id);

        /// <summary>Gold to take <paramref name="id"/> back: free for pending nodes and below the free-respec level.</summary>
        public int RefundGold(int id) => IsConfirmed(id) && !RespecIsFree ? GoldPerRefundPerLevel * Level : 0;

        public int ResetGold => RespecIsFree ? 0 : GoldPerResetPerLevel * Level;

        bool IsStart(int id)
        {
            foreach (var s in Tree.Graph.StartNodes) if (s == id) return true;
            return false;
        }

        public bool HasRule(KeystoneRule rule)
        {
            if (_committed == null) return false;
            foreach (var r in _committed.ActiveRules()) if (r == rule) return true;
            return false;
        }

        /// <summary>Index into <see cref="PassiveTreeData.StartNodes"/> names: Warrior, Ranger, Mage.</summary>
        public static string StartName(int index) => index switch { 0 => "Warrior", 1 => "Ranger", 2 => "Mage", _ => "Start" };

        // ------------------------------------------------------------------ edits

        /// <summary>Picks a class start when none is chosen yet. Changing class later goes through <see cref="ResetAll"/>.</summary>
        public bool ChooseStart(int startId)
        {
            EnsureLoaded();
            if (!HasTree || _committed != null || !IsStart(startId)) return false;
            _committed = Tree.CreateAllocation(startId);
            CommitAndNotify();
            return true;
        }

        public bool Allocate(int id)
        {
            if (!CanAllocate(id)) return false;
            BeginEdit();
            if (!_pending.AllocatePath(id, PointsLeft)) return false;
            Notify();
            return true;
        }

        public bool Refund(int id)
        {
            if (!CanRefund(id)) return false;
            int gold = RefundGold(id);
            BeginEdit();
            if (!_pending.Refund(id)) return false;
            _pendingGold += gold;
            Notify();
            return true;
        }

        /// <summary>Applies the pending edits, paying their gold. False when the gold is short.</summary>
        public bool Confirm()
        {
            if (_pending == null) return true;
            if (_pendingGold > Gold) return false;
            if (_pendingGold > 0) _data.UserData.TotalCoins -= _pendingGold;
            _committed = _pending;
            _pending = null;
            _pendingGold = 0;
            CommitAndNotify();
            return true;
        }

        public void Cancel()
        {
            if (_pending == null) return;
            _pending = null;
            _pendingGold = 0;
            Notify();
        }

        /// <summary>
        /// Refunds every node at <see cref="ResetGold"/>. With <paramref name="newStart"/> the character also changes
        /// class; with -1 (or no start chosen) it returns to the class picker.
        /// </summary>
        public bool ResetAll(int newStart = -2)
        {
            EnsureLoaded();
            if (_committed == null) return false;
            int cost = ResetGold;
            if (cost > Gold) return false;
            if (cost > 0) _data.UserData.TotalCoins -= cost;
            _pending = null;
            _pendingGold = 0;
            int start = newStart == -2 ? _committed.StartNode : newStart;
            _committed = HasTree && IsStart(start) ? Tree.CreateAllocation(start) : null;
            CommitAndNotify();
            return true;
        }

        void BeginEdit()
        {
            if (_pending != null) return;
            _pending = Tree.CreateAllocation(_committed.StartNode, _committed.Allocated);
            _pendingGold = 0;
        }

        void Notify() => Changed?.Invoke();

        void CommitAndNotify()
        {
            Save();
            ApplyCommitted();
            Notify();
        }

        // ------------------------------------------------------------------ persistence and stats

        void EnsureLoaded()
        {
            if (_loaded || !HasTree) return;
            var user = _data?.UserData;
            if (user == null) return;
            _loaded = true;

            if (user.PassiveStart >= 0 && IsStart(user.PassiveStart))
            {
                _committed = Tree.CreateAllocation(user.PassiveStart);
                int dropped = _committed.Load(user.PassiveNodes);
                if (dropped > 0) Debug.Log($"[PassiveTreeService] {dropped} saved node(s) no longer fit the tree; their points are free again.");
            }
            ApplyCommitted();
        }

        void Save()
        {
            var user = _data?.UserData;
            if (user == null) return;
            user.PassiveStart = _committed != null ? _committed.StartNode : -1;
            user.PassiveNodes = new List<int>();
            if (_committed != null)
                foreach (var id in _committed.Allocated)
                    if (id != _committed.StartNode) user.PassiveNodes.Add(id);
            _data.SaveData();
        }

        void ApplyCommitted()
        {
            if (_calc != null)
            {
                _calc.SetPassives(_committed);
                _calc.MarkDirty();
            }
            _skills?.SetSlotCap(HasRule(KeystoneRule.TwoSlotsOnly) ? 2 : SkillLoadoutService.SlotCount);
            _sheetDirty = true;
        }

        // Life, mana and defences still live on the legacy character sheet: mirror flat passive values there.
        void ApplyToSheet(Stats.StatsHandler handler)
        {
            _sheetDirty = false;
            if (_sheetApplied != null && _sheetApplied != handler) LegacySheetBridge.Remove(_sheetApplied, _sheetSource);
            _sheetApplied = handler;
            _mods.Clear();
            _committed?.AppendModifiers(_mods);
            LegacySheetBridge.Apply(handler, _sheetSource, _mods);
        }

        // ------------------------------------------------------------------ text

        /// <summary>One line per modifier, e.g. "+12 to maximum Life", "15% increased Physical Damage".</summary>
        public static void Describe(PassiveNode node, List<string> lines)
        {
            if (node?.Mods == null) return;
            foreach (var t in node.Mods) lines.Add(DescribeMod(t.Stat, t.Op, t.Min, t.Scope));
            switch (node.Rule)
            {
                case KeystoneRule.TwoSlotsOnly: lines.Add("Only skill slots 1 and 2 can be used"); break;
                case KeystoneRule.ManaOnlyFromKills: lines.Add("No natural mana regeneration"); break;
                case KeystoneRule.RootedWhileCasting: lines.Add("Cannot move while casting"); break;
            }
        }

        public static string DescribeMod(StatId stat, ModOp op, float value, ModScope scope = ModScope.None) =>
            ModText.Describe(stat, op, value, scope);
    }
}
