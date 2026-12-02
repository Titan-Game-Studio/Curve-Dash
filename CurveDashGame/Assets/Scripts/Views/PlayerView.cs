using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;
using Zenject;
using Random = UnityEngine.Random;

namespace STG.CurveDash
{
    [RequireComponent(typeof(Rigidbody))]
    public class PlayerView : MonoBehaviour, IEquippedLoadout
    {
        [Inject] private AssetManager _assetManager;
        [Inject] private DataManager _dataManager;
        [Inject] private ShopService _shopService;
        [Inject] private GameSettings _gameSettings;
        [Inject] private PlayerStatService _playerStatService;
        
        [SerializeField] private Transform _skinContainerTransform;
        [SerializeField] private Transform _auraContainerTransform;
        [SerializeField] private Transform _characterContainerTransform;
        
        private Transform _rightHandSlot;
        private Transform _leftHandSlot;
        
        private int _skinIndex = -1;
        private int _auraIndex = -1;
        private string _characterId = "";

        private CancellationTokenSource _skinCts;
        private CancellationTokenSource _auraCts;
        private CancellationTokenSource _characterCts;

        private readonly Dictionary<int, GameObject> _cachedSkins = new Dictionary<int, GameObject>();
        private readonly Dictionary<int, GameObject> _cachedAuras = new Dictionary<int, GameObject>();
        private readonly Dictionary<string, GameObject> _cachedCharacters = new Dictionary<string, GameObject>();

        // One runtime WeaponInstance per physical equipped item. Equipping/unequipping (or any
        // equipment change that triggers a loadout rebuild) re-runs BuildWeaponInstance, which would
        // otherwise create a brand-new instance and drop everything socketed at runtime. Caching by the
        // item's Devion adapter keeps its socketed gems (DynamicAbilities) and rolled stats intact
        // across swaps, so previously-linked gems are never lost.
        private readonly Dictionary<Inventory.CurveDashItem, WeaponInstance> _weaponInstanceCache = new Dictionary<Inventory.CurveDashItem, WeaponInstance>();

        // Auto-socketing "testing" skill/support gems into empty weapons was a dev convenience, but it
        // fights the real gem flow: it re-seeds gems every equip and churns against the gems the player
        // socketed / popped back to the bag. Gems are now fully player-driven, so keep this off.
        private static readonly bool AutoSocketTestingGems = false;

        public WeaponInstance GetWeapon() { return CurrentWeaponInstance; }

        public List<AbilityData> GetArmorRuntimeSockets(EquipmentSlot slot) { return _armorRuntimeSockets.ContainsKey(slot) ? _armorRuntimeSockets[slot] : new List<AbilityData>(); }
        public int GetArmorMaxSockets(EquipmentSlot slot)
        {
            if (_dataManager?.UserData?.EquippedItems != null && _assetManager != null)
            {
                if (_dataManager.UserData.EquippedItems.TryGetValue(slot, out string itemId))
                {
                    var item = _assetManager.GetItem(itemId);
                    if (item is ArmorItemData armor)
                        return armor.MaxSockets;
                }
            }
            return 0; // fallback if not equipped or data missing
        }
        public void AddArmorAbility(EquipmentSlot slot, AbilityData ability) { if (!_armorRuntimeSockets.ContainsKey(slot)) _armorRuntimeSockets[slot] = new List<AbilityData>(); _armorRuntimeSockets[slot].Add(ability); }
        public void RemoveArmorAbility(EquipmentSlot slot, AbilityData ability) { if (_armorRuntimeSockets.ContainsKey(slot)) _armorRuntimeSockets[slot].Remove(ability); }

        public string GetEquippedItemName(EquipmentSlot slot) { return _dataManager.UserData.EquippedItems.ContainsKey(slot) ? _dataManager.UserData.EquippedItems[slot] : "None"; }

        // Runtime armor socket storage (slot -> list of abilities)
        private readonly Dictionary<EquipmentSlot, List<AbilityData>> _armorRuntimeSockets = new Dictionary<EquipmentSlot, List<AbilityData>>();

        // Ensure armor runtime socket entry exists
        private void EnsureArmorSlotEntry(EquipmentSlot slot)
        {
            if (!_armorRuntimeSockets.ContainsKey(slot))
                _armorRuntimeSockets[slot] = new List<AbilityData>();
        }

        private bool _isInvincible;
        private float _blinkTimer;
        private bool _isWhite;
        private Material _whiteMaterial;
        private Dictionary<Renderer, Material[]> _originalMaterials = new Dictionary<Renderer, Material[]>();
        
        private float _damageFlashTimer;


        private Animator _characterAnimator;
        private Animator _mountAnimator;
        private bool _isRunning;
        private RuntimeAnimatorController _originalCharacterController;
        
        private EquippableData _leftHandItem;   // Tay Trái: GreatSword, Hammer, Bow, Shield
        private EquippableData _rightHandItem;  // Tay Phải: Sword, Arrow
        private GameObject _rightWeaponObj;
        private GameObject _leftWeaponObj;
        private ModularCharacterView _modularView;
        private RangeCircleVisualizer _rangeVisualizer;

        public EquippableData LeftHandItem => _leftHandItem;
        public EquippableData RightHandItem => _rightHandItem;
        public EquippableData GetLeftHandItem() => _leftHandItem;
        public EquippableData GetRightHandItem() => _rightHandItem;
        public WeaponInstance CurrentWeaponInstance { get; set; }

        /// <summary>
        /// Feet-level anchor that follows the character. Aura VFX parent to this so they sit under the
        /// player and travel with them, instead of being stamped at a fixed world position on cast.
        /// </summary>
        public Transform AuraAnchor => _auraContainerTransform;

        /// <summary>
        /// Retrieves all abilities socketed inside equipped armor pieces (Helmet, Chest, Gloves, Boots)
        /// using the DataManager's UserData and AssetManager's catalog.
        /// </summary>
        public List<AbilityData> GetEquippedArmorAbilities()
        {
            var list = new List<AbilityData>();
            if (_dataManager == null || _assetManager == null || _dataManager.UserData == null || _dataManager.UserData.EquippedItems == null)
                return list;

            var slotsToCheck = new List<EquipmentSlot> { EquipmentSlot.Head, EquipmentSlot.Body, EquipmentSlot.Hands, EquipmentSlot.Feet };
            foreach (var slot in slotsToCheck)
            {
                // Static abilities from ScriptableObject armor
                if (_dataManager.UserData.EquippedItems.TryGetValue(slot, out string itemId))
                {
                    var item = _assetManager.GetItem(itemId);
                    if (item is ArmorItemData armor && armor.Abilities != null)
                    {
                        foreach (var ab in armor.Abilities)
                        {
                            if (ab != null && !list.Contains(ab))
                                list.Add(ab);
                        }
                    }
                }
                // Runtime socketed abilities
                if (_armorRuntimeSockets.TryGetValue(slot, out var runtimeList))
                {
                    foreach (var ab in runtimeList)
                    {
                        if (ab != null && !list.Contains(ab))
                            list.Add(ab);
                    }
                }
            }
            return list;
        }

        public float MovementSpeed { get; set; } = 5f;
        public float AttackSpeed { get; set; } = 1f;

        [Inject] private BeltFlaskService _beltFlaskService;
        [Inject] private Inventory.PlayerInventoryService _inventory;
        private SmartEquipService _smartEquipService;

        private void EnsureSmartEquipService()
        {
            if (_smartEquipService == null)
            {
                _smartEquipService = new SmartEquipService(new EquipmentResolver(), new PlayerInventoryScanner(_inventory));
            }
        }

        private void Start()
        {
            EnsureSmartEquipService();
            Init();
            
            // Create simulator/game-view range visualizer for player
            var rangeObj = new GameObject("PlayerRangeVisualizer");
            rangeObj.transform.SetParent(transform, false);
            rangeObj.transform.localPosition = new Vector3(0, 0.05f, 0); // slightly above ground
            _rangeVisualizer = rangeObj.AddComponent<RangeCircleVisualizer>();
            _rangeVisualizer.SetColor(Color.cyan);
            UpdateRangeVisualizer();

            if (_inventory != null)
            {
                _inventory.EquipmentChanged += OnInventoryEquipmentChanged;
                _inventory.ItemModified += OnInventoryItemModified;
                _inventory.Reloaded += RebuildFromEquipment;
            }
            StartCoroutine(InitialEquipmentSync());

            // Re-apply flask sheet buffs whenever the active-buff set changes (flask activates/expires/(un)equips).
            if (_beltFlaskService != null)
                _beltFlaskService.ActiveBuffsChanged += ReapplyFlaskBuffsToSheet;

#if UNITY_EDITOR
            StartCoroutine(ApplyDebugGemsDelayed());
#endif
        }

        // Waits a frame so the inventory has restored its save, then mirrors the worn equipment onto the character.
        private System.Collections.IEnumerator InitialEquipmentSync()
        {
            yield return null;
            RebuildFromEquipment();
        }

        /// <summary>
        /// Rebuilds every equipment-derived runtime state (hands, weapon instance, armor sockets, belt/flasks,
        /// modular armor meshes, character sheet) from the inventory's equipment slots.
        /// </summary>
        private void RebuildFromEquipment()
        {
            if (_inventory == null) return;

            _dataManager?.UserData?.EquippedItems?.Clear();
            _armorRuntimeSockets.Clear();
            CurrentWeaponInstance = null;
            _currentWeaponItem = null;
            _beltFlaskService?.SetBelt(null);
            _beltFlaskService?.ClearEquipmentFlasks();

            foreach (var (slot, item) in _inventory.EquippedItems)
                ApplySlot(slot, null, item);

            RebuildHands();
            ApplyEquippedArmorVisuals();
            ScheduleEquipmentSync();
            Debug.Log($"<color=cyan>[PlayerView] RebuildFromEquipment: weapon={CurrentWeaponInstance?.BaseData?.name ?? "none"}, items={_dataManager?.UserData?.EquippedItems?.Count ?? 0}</color>");
        }

        // Re-applies the modular armor/belt meshes for whatever is equipped. Idempotent; a null model no-ops
        // until OnVisualLoaded runs (which calls this again).
        private void ApplyEquippedArmorVisuals()
        {
            if (_modularView == null || _inventory == null) return;

            foreach (var slot in new[] { EquipmentSlot.Head, EquipmentSlot.Body, EquipmentSlot.Hands, EquipmentSlot.Feet })
            {
                if (_inventory.GetEquipped(slot)?.Data is ArmorItemData armor)
                    _modularView.SetPartByName(armor.Slot, armor.MeshPartName, armor.ModularPartIndex);
                else
                    _modularView.SetPart(slot, -1);
            }

            if (_inventory.GetEquipped(EquipmentSlot.Belt)?.Data is BeltItemData belt)
                _modularView.SetPartByName(EquipmentSlot.Belt, belt.MeshPartName, belt.ModularPartIndex);
            else
                _modularView.SetPart(EquipmentSlot.Belt, -1);
        }


#if UNITY_EDITOR
        // Waits one frame for Devion to finish loading saved equipment, then auto-sockets
        // debug gems into any weapon that has empty DynamicAbilities. Editor-only.
        private System.Collections.IEnumerator ApplyDebugGemsDelayed()
        {
            yield return null;
            if (AutoSocketTestingGems && CurrentWeaponInstance != null && CurrentWeaponInstance.DynamicAbilities.Count == 0)
            {
                var catalog = _assetManager?.MasterItemCatalog;
                ItemPickupSystem.AutoLinkTestingAbilities(CurrentWeaponInstance, CurrentWeaponInstance.BaseData, catalog);
                Debug.Log("<color=yellow>[PlayerView] DEBUG: Applied startup gems to pre-equipped weapon.</color>");
            }
        }
#endif

        // The equipped item that owns CurrentWeaponInstance (main-hand weapon).
        private Inventory.CurveDashItem _currentWeaponItem;
        private bool _equipmentSyncPending;

        // A crafted item must rebuild its weapon instance from the new affixes.
        private void OnInventoryItemModified(Inventory.CurveDashItem item)
        {
            if (item != null) _weaponInstanceCache.Remove(item);
        }

        private void OnInventoryEquipmentChanged(EquipmentSlot slot, Inventory.CurveDashItem previous, Inventory.CurveDashItem current)
        {
            if (this == null || gameObject == null) return;

            ApplySlot(slot, previous, current);

            // Smart partner equip: a freshly equipped bow grabs arrows from the bag if the off-hand is free.
            if (slot == EquipmentSlot.MainHand && current?.Data is BowData && _inventory.GetEquipped(EquipmentSlot.OffHand) == null)
            {
                var arrow = _inventory.FindFirstItem(i => i.Data is OffHandData o && o.SubType == OffHandType.Arrow);
                if (arrow != null) _inventory.Equip(arrow, EquipmentSlot.OffHand);
            }

            RebuildHands();
            ScheduleEquipmentSync();
        }

        /// <summary>Applies the runtime side effects of one slot changing from <paramref name="previous"/> to <paramref name="current"/>.</summary>
        private void ApplySlot(EquipmentSlot slot, Inventory.CurveDashItem previous, Inventory.CurveDashItem current)
        {
            var equipped = _dataManager?.UserData?.EquippedItems;

            // --- tear down the previous item (keep its sockets on the item, PoE-style) ---
            if (previous?.Data != null)
            {
                SaveSocketsToItem(slot, previous);
                switch (previous.Data)
                {
                    case ArmorItemData armor:
                        _armorRuntimeSockets.Remove(armor.Slot);
                        if (_modularView != null) _modularView.SetPart(armor.Slot, -1);
                        break;
                    case BeltItemData _:
                        if (_modularView != null) _modularView.SetPart(EquipmentSlot.Belt, -1);
                        _beltFlaskService.SetBelt(null);
                        break;
                    case FlaskItemData flask:
                        _beltFlaskService.RemoveEquipmentFlask(flask);
                        break;
                    case WeaponData _ when slot == EquipmentSlot.MainHand:
                        if (_currentWeaponItem == previous) { CurrentWeaponInstance = null; _currentWeaponItem = null; }
                        break;
                    case OffHandData _:
                        _armorRuntimeSockets.Remove(EquipmentSlot.OffHand);
                        break;
                }
                equipped?.Remove(slot);
            }

            // --- set up the new item ---
            if (current?.Data == null) return;
            if (equipped != null) equipped[slot] = current.Data.name;

            switch (current.Data)
            {
                case ArmorItemData armor:
                    EnsureArmorSlotEntry(armor.Slot);
                    RestoreArmorSockets(armor.Slot, current);
                    if (_modularView != null) _modularView.SetPartByName(armor.Slot, armor.MeshPartName, armor.ModularPartIndex);
                    break;
                case BeltItemData belt:
                    if (_modularView != null) _modularView.SetPartByName(EquipmentSlot.Belt, belt.MeshPartName, belt.ModularPartIndex);
                    _beltFlaskService.SetBelt(belt);
                    break;
                case FlaskItemData flask:
                    _beltFlaskService.AddEquipmentFlask(flask);
                    break;
                case OffHandData _:
                    RestoreArmorSockets(EquipmentSlot.OffHand, current);
                    break;
                case WeaponData weaponBase when slot == EquipmentSlot.MainHand:
                    var instance = BuildWeaponInstance(current, weaponBase);
                    if (AutoSocketTestingGems && instance.DynamicAbilities.Count == 0)
                        ItemPickupSystem.AutoLinkTestingAbilities(instance, weaponBase, _assetManager?.MasterItemCatalog);
                    CurrentWeaponInstance = instance;
                    _currentWeaponItem = current;
                    break;
            }
        }

        /// <summary>Derives the left/right hand items from the MainHand/OffHand slots and refreshes weapon visuals.</summary>
        private void RebuildHands()
        {
            var main = _inventory?.GetEquipped(EquipmentSlot.MainHand)?.Data as EquippableData;
            var off = _inventory?.GetEquipped(EquipmentSlot.OffHand)?.Data as EquippableData;

            EquippableData left = null, right = null;
            if (main is BowData || main is TwoHandedWeaponData) left = main;
            else if (main is OneHandedWeaponData) right = main;

            if (off is OffHandData o)
            {
                if (o.SubType == OffHandType.Arrow) right = off;
                else left = off;
            }
            else if (off is OneHandedWeaponData)
            {
                if (right == null) right = off; else left = off; // dual wield
            }

            _leftHandItem = left;
            _rightHandItem = right;
            RefreshWeaponVisuals();
            RefreshAnimator();
            UpdateRangeVisualizer();
        }

        // Batches stat/actionbar syncs triggered by several slot changes in one frame.
        private void ScheduleEquipmentSync()
        {
            if (_equipmentSyncPending || !isActiveAndEnabled) { if (!isActiveAndEnabled) { SyncCharacterInfoStats(); SyncActionbarToSockets(); } return; }
            _equipmentSyncPending = true;
            StartCoroutine(EquipmentSyncNextFrame());
        }

        private System.Collections.IEnumerator EquipmentSyncNextFrame()
        {
            yield return null;
            _equipmentSyncPending = false;
            SyncCharacterInfoStats();
            SyncActionbarToSockets();
        }


        private void OnEnable()
        {
            if (_shopService != null)
            {
                _shopService.OnMountSkinEquipped += UpdateSkin;
                _shopService.OnVFXEquipped += UpdateAura;
                _shopService.OnCharacterEquipped += UpdateCharacter;
            }
        }

        private void OnDisable()
        {
            if (_shopService != null)
            {
                _shopService.OnMountSkinEquipped -= UpdateSkin;
                _shopService.OnVFXEquipped -= UpdateAura;
                _shopService.OnCharacterEquipped -= UpdateCharacter;
            }
        }

        private void Update()
        {

            if (_damageFlashTimer > 0)
            {
                _damageFlashTimer -= Time.deltaTime;
                _blinkTimer += Time.deltaTime;
                if (_blinkTimer > 0.05f)
                {
                    _blinkTimer = 0f;
                    _isWhite = !_isWhite;
                    ToggleWhiteMaterials(_isWhite);
                }

                if (_damageFlashTimer <= 0)
                {
                    RestoreOriginalMaterials();
                    _isWhite = false;
                }
            }
            // Logic bất tử cũ (nếu muốn mờ đi thay vì chớp trắng)
            else if (_isInvincible)
            {
                // Có thể thêm hiệu ứng mờ alpha ở đây nếu muốn
            }

            // Sync animator speeds based on active states
            UpdateAnimatorSpeeds();

            // Smoothly align model back to forward road direction when running
            if (_isRunning && _characterContainerTransform != null)
            {
                _characterContainerTransform.localRotation = Quaternion.Slerp(_characterContainerTransform.localRotation, Quaternion.identity, Time.deltaTime * 10f);
            }

            // Toggle range debug visualization on simulator (runs in built games too)
            if (UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current[UnityEngine.InputSystem.Key.F3].wasPressedThisFrame)
            {
                RangeCircleVisualizer.IsDebugEnabled = !RangeCircleVisualizer.IsDebugEnabled;
                Debug.Log($"[Debug] Range circle debug visualization toggled: {RangeCircleVisualizer.IsDebugEnabled}");
            }

            // Mana regeneration: 5 mana/sec
            if (_playerStatService != null)
                _playerStatService.AddMana(5f * Time.deltaTime);

            // Energy Shield recharge (PoE-style: refills after a no-damage delay)
            if (_playerStatService != null)
                _playerStatService.TickShieldRecharge(Time.deltaTime);

            // Flask auto-use tick (belt-linked and equipment-slot flasks)
            if (_beltFlaskService.HasAnyFlask && _playerStatService != null)
            {
                ref var playerStats = ref _playerStatService.GetPlayerStat();
                var (lifeHeal, manaRestore) = _beltFlaskService.Tick(
                    Time.deltaTime,
                    playerStats.CurrentLife, playerStats.MaxLife,
                    playerStats.CurrentMana, playerStats.MaxMana);

                if (lifeHeal > 0f)
                    _playerStatService.AddLife(lifeHeal);
                if (manaRestore > 0f)
                    _playerStatService.AddMana(manaRestore);

                // Flask BUFFS are NOT applied here. Sheet stats (armor, resistances, crit, …) are pushed to the
                // Devion character sheet by ReapplyFlaskBuffsToSheet, driven by the BeltFlaskService
                // ActiveBuffsChanged event; movement/attack speed are read directly from the same active-buff
                // data by PlayerMovementSystem and CombatSystem. Adding a new flask effect needs only data.
            }
        }



        private void Init()
        {
            UpdateCharacter(_dataManager.UserData.CurrentCharacterId);
            _beltFlaskService.RefillAll();
        }

        private void OnDestroy()
        {
            if (_inventory != null)
            {
                _inventory.EquipmentChanged -= OnInventoryEquipmentChanged;
                _inventory.ItemModified -= OnInventoryItemModified;
                _inventory.Reloaded -= RebuildFromEquipment;
            }
            if (_beltFlaskService != null)
            {
                _beltFlaskService.ActiveBuffsChanged -= ReapplyFlaskBuffsToSheet;
            }

            _skinCts?.Cancel();
            _skinCts?.Dispose();
            _auraCts?.Cancel();
            _auraCts?.Dispose();
            _characterCts?.Cancel();
            _characterCts?.Dispose();

            if (_modularView != null)
            {
                _modularView.OnAttackHitEvent -= OnAnimationHitTriggered;
            }
        }

        public void UpdateSkin(int index)
        {
            if (_skinIndex == index) return;
            _skinIndex = index;
            LoadOrEnableAsset(index, _skinContainerTransform, _cachedSkins, _assetManager.LoadMountSkin, ref _skinCts, OnVisualLoaded);
        }

        public void UpdateAura(int index)
        {
            if (_auraIndex == index) return;
            _auraIndex = index;
            LoadOrEnableAsset(index, _auraContainerTransform, _cachedAuras, _assetManager.LoadVFX, ref _auraCts, OnVisualLoaded);
        }

        public void UpdateCharacter(string characterId)
        {
            if (string.IsNullOrEmpty(characterId) || _characterId == characterId) return;
            _characterId = characterId;

            foreach (var kvp in _cachedCharacters)
            {
                if (kvp.Value != null) kvp.Value.SetActive(false);
            }

            if (_cachedCharacters.TryGetValue(characterId, out var existingObj) && existingObj != null)
            {
                existingObj.SetActive(true);
                OnVisualLoaded();
                return;
            }

            _characterCts?.Cancel();
            _characterCts?.Dispose();
            _characterCts = new CancellationTokenSource();
            var token = _characterCts.Token;

            _assetManager.LoadCharacter(characterId, prefab => 
            {
                if (this == null || token.IsCancellationRequested) return;
                var obj = Instantiate(prefab, _characterContainerTransform);
                _cachedCharacters[characterId] = obj;
                OnVisualLoaded();
            });
        }

        #region SMART EQUIPMENT SYSTEM (Rule Based)

        /// <summary>
        /// Builds the runtime WeaponInstance for an equipped weapon. If the inventory item carries
        /// affixes rolled at drop time (looted gear), those persist instead of being re-rolled;
        /// otherwise (starter/base items) it rolls fresh as before.
        /// </summary>
        private WeaponInstance BuildWeaponInstance(Inventory.CurveDashItem adapter, WeaponData weaponBase)
        {
            // Reuse the cached instance for this exact item so its runtime state — socketed gems
            // (DynamicAbilities) and rolled damage — survives equipment swaps. Without this, swapping
            // any gear rebuilds the weapon from scratch and previously-linked gems disappear.
            if (adapter != null
                && _weaponInstanceCache.TryGetValue(adapter, out var cached)
                && cached != null
                && cached.BaseData == weaponBase)
            {
                return cached;
            }

            WeaponInstance instance = (adapter != null && adapter.HasRolledAffixes)
                ? WeaponInstance.FromRolled(weaponBase, adapter.RolledRarity, adapter.RolledItemLevel, adapter.RolledAffixes)
                : new WeaponInstance(weaponBase, weaponBase.Rarity);

            // Restore gems socketed in a previous session (persisted on the item). Leaving the list
            // empty when there are none lets the caller auto-seed testing gems for a brand-new weapon.
            if (adapter != null && adapter.SocketedGemAbilityNames != null && adapter.SocketedGemAbilityNames.Count > 0)
            {
                instance.DynamicAbilities.Clear();
                foreach (var gemName in adapter.SocketedGemAbilityNames)
                {
                    var ability = ResolveAbilityByName(gemName);
                    if (ability != null) instance.DynamicAbilities.Add(ability);
                }
            }

            if (adapter != null)
                _weaponInstanceCache[adapter] = instance;

            return instance;
        }

        // Rebuilds an armor slot's runtime sockets from the gems persisted on its adapter, so a piece
        // keeps its gems when re-equipped (and across save/load).
        private void RestoreArmorSockets(EquipmentSlot slot, Inventory.CurveDashItem adapter)
        {
            var list = new List<AbilityData>();
            if (adapter != null && adapter.SocketedGemAbilityNames != null)
            {
                foreach (var gemName in adapter.SocketedGemAbilityNames)
                {
                    var ability = ResolveAbilityByName(gemName);
                    if (ability != null) list.Add(ability);
                }
            }
            _armorRuntimeSockets[slot] = list;
        }

        /// <summary>
        /// Writes the current runtime sockets (weapon DynamicAbilities + armor/off-hand sockets) onto the equipped
        /// inventory items and saves, so socketed gems survive swaps and restarts.
        /// </summary>
        public void PersistSocketedGems()
        {
            if (_inventory == null) return;
            foreach (var (slot, item) in _inventory.EquippedItems)
                SaveSocketsToItem(slot, item);
            _inventory.Save();
        }

        private void SaveSocketsToItem(EquipmentSlot slot, Inventory.CurveDashItem item)
        {
            if (item?.Data == null) return;
            if (item.Data is WeaponData && slot == EquipmentSlot.MainHand)
            {
                if (_currentWeaponItem == item && CurrentWeaponInstance != null)
                    item.SocketedGemAbilityNames = AbilityNames(CurrentWeaponInstance.DynamicAbilities);
            }
            else if (item.Data is ArmorItemData armor)
            {
                if (_armorRuntimeSockets.TryGetValue(armor.Slot, out var list)) item.SocketedGemAbilityNames = AbilityNames(list);
            }
            else if (item.Data is OffHandData)
            {
                if (_armorRuntimeSockets.TryGetValue(EquipmentSlot.OffHand, out var list)) item.SocketedGemAbilityNames = AbilityNames(list);
            }
        }

        /// <summary>Puts gems back into the bag (used when a gem is unsocketed or replaced).</summary>
        private void ReturnSocketedGemsToInventory(System.Collections.Generic.IEnumerable<AbilityData> abilities)
        {
            if (abilities == null || _inventory == null) return;
            foreach (var ability in abilities)
            {
                var gem = FindGemByAbility(ability);
                if (gem == null) continue; // innate (non-gem) ability → nothing to return
                if (_inventory.AddNew(gem) != null)
                    Debug.Log($"<color=cyan>[Gems] Returned gem '{gem.name}' to the bag.</color>");
                else
                    Debug.LogWarning($"[Gems] Bag full — gem '{gem.name}' was lost.");
            }
        }



        /// <summary>
        /// Maps a socketed <see cref="AbilityData"/> back to the <see cref="GemItemData"/> that carries it,
        /// scanning the master item catalog. Returns null for innate (non-gem) abilities. Used by the
        /// interactive socket UI to show a gem's socket colour and stats.
        /// </summary>
        public GemItemData FindGemByAbility(AbilityData ability)
        {
            if (ability == null) return null;
            var catalog = _assetManager?.MasterItemCatalog;
            if (catalog?.Items == null) return null;
            foreach (var item in catalog.Items)
                if (item is GemItemData g && g.EmbeddedAbility == ability) return g;
            return null;
        }

        /// <summary>
        /// Removes a player-socketed gem (runtime ability) from the given equipment slot, pops it back to
        /// the Inventory bag, persists the new layout and re-syncs the Actionbar. Only runtime sockets are
        /// touched — innate abilities baked into the item asset are never removed. Returns true on success.
        /// Called by the interactive socket UI (GemTreePanel).
        /// </summary>
        public bool UnsocketGem(EquipmentSlot slot, AbilityData ability)
        {
            if (ability == null) return false;

            bool removed;
            if (slot == EquipmentSlot.MainHand)
                removed = CurrentWeaponInstance != null && CurrentWeaponInstance.DynamicAbilities.Remove(ability);
            else
                removed = _armorRuntimeSockets.TryGetValue(slot, out var list) && list.Remove(ability);

            if (!removed) return false;

            ReturnSocketedGemsToInventory(new[] { ability });
            PersistSocketedGems();
            SyncActionbarToSockets();
            return true;
        }

        /// <summary>
        /// Sockets a gem into the first empty runtime socket of the given slot, persists and re-syncs.
        /// Does NOT touch the Devion gem instance in the bag — the caller removes the consumed gem item.
        /// Returns false if the slot is full or the gem carries no ability. Used by the socket popup.
        /// </summary>
        public bool SocketGemIntoSlot(EquipmentSlot slot, GemItemData gem)
        {
            if (gem == null || gem.EmbeddedAbility == null) return false;
            var list = RuntimeListForSlot(slot, create: true);
            if (list == null || list.Count >= MaxSocketsForSlot(slot)) return false;

            list.Add(gem.EmbeddedAbility);
            PersistSocketedGems();
            SyncActionbarToSockets();
            return true;
        }

        /// <summary>
        /// Replaces the gem ability currently in a slot with a new gem (same socket position), popping the
        /// old gem back to the bag. The caller removes the consumed new gem item from the bag. Returns false
        /// if the old ability is not socketed here. Used by the socket popup's "replace" action.
        /// </summary>
        public bool ReplaceGemAtSlot(EquipmentSlot slot, AbilityData oldAbility, GemItemData newGem)
        {
            if (oldAbility == null || newGem == null || newGem.EmbeddedAbility == null) return false;
            var list = RuntimeListForSlot(slot, create: false);
            if (list == null) return false;
            int idx = list.IndexOf(oldAbility);
            if (idx < 0) return false;

            list[idx] = newGem.EmbeddedAbility;
            ReturnSocketedGemsToInventory(new[] { oldAbility });
            PersistSocketedGems();
            SyncActionbarToSockets();
            return true;
        }

        /// <summary>Max sockets for a slot: the weapon's MaxSockets for MainHand, else the equipped armor/off-hand's.</summary>
        public int MaxSocketsForSlot(EquipmentSlot slot)
        {
            if (slot == EquipmentSlot.MainHand)
                return CurrentWeaponInstance?.BaseData != null ? CurrentWeaponInstance.BaseData.MaxSockets : 0;

            if (_dataManager?.UserData?.EquippedItems != null && _assetManager != null
                && _dataManager.UserData.EquippedItems.TryGetValue(slot, out string itemId))
            {
                var item = _assetManager.GetItem(itemId);
                if (item is ArmorItemData armor) return armor.MaxSockets;
                if (item is OffHandData off) return off.MaxSockets;
            }
            return 0;
        }

        // The actual mutable runtime socket list backing a slot — weapon DynamicAbilities for MainHand,
        // else the armor/off-hand runtime dictionary entry. Returns null when there is nothing to back it.
        private List<AbilityData> RuntimeListForSlot(EquipmentSlot slot, bool create)
        {
            if (slot == EquipmentSlot.MainHand)
                return CurrentWeaponInstance?.DynamicAbilities;
            if (_armorRuntimeSockets.TryGetValue(slot, out var list)) return list;
            if (!create) return null;
            var fresh = new List<AbilityData>();
            _armorRuntimeSockets[slot] = fresh;
            return fresh;
        }

        /// <summary>Raised when the set of socketed active skills changes (drives the skill bar HUD).</summary>
        public event Action SocketedSkillsChanged;

        /// <summary>Active (non-Aura) skills socketed across the weapon and armor, in display order.</summary>
        public List<AbilityData> GetSocketedActiveSkills()
        {
            var actives = new List<AbilityData>();
            if (CurrentWeaponInstance != null) CollectActiveSkills(CurrentWeaponInstance.DynamicAbilities, actives);
            foreach (var kvp in _armorRuntimeSockets) CollectActiveSkills(kvp.Value, actives);
            return actives;
        }

        /// <summary>Notifies the skill bar that socketed skills changed (socket, unsocket, equip, load).</summary>
        public void SyncActionbarToSockets()
        {
            SocketedSkillsChanged?.Invoke();
        }

        // Adds every active (non-Aura) PoE skill from a socket list into dest (no duplicates).
        private static void CollectActiveSkills(List<AbilityData> source, List<AbilityData> dest)
        {
            if (source == null) return;
            foreach (var ab in source)
                if (ab is PoEAbility poe && poe.SkillType != PoEAbilityType.Aura && !dest.Contains(ab))
                    dest.Add(ab);
        }



        // Resolves a saved AbilityData asset name back to the live AbilityData. Searches socketable gems
        // in the master catalog first, then the broader ability pool used for auto-linking.
        private AbilityData ResolveAbilityByName(string abilityName)
        {
            if (string.IsNullOrEmpty(abilityName)) return null;

            var catalog = _assetManager?.MasterItemCatalog;
            if (catalog != null && catalog.Items != null)
            {
                foreach (var item in catalog.Items)
                    if (item is GemItemData gem && gem.EmbeddedAbility != null && gem.EmbeddedAbility.name == abilityName)
                        return gem.EmbeddedAbility;
            }

            foreach (var ab in ItemPickupSystem.GetAvailableAbilities(catalog))
                if (ab != null && ab.name == abilityName) return ab;

            return null;
        }

        private static List<string> AbilityNames(List<AbilityData> abilities)
        {
            var names = new List<string>();
            if (abilities != null)
                foreach (var a in abilities)
                    if (a != null) names.Add(a.name);
            return names;
        }

        private void UpdateRangeVisualizer()
        {
            if (_rangeVisualizer == null) return;
            float range = 2f; // Default
            if (_rightHandItem is WeaponData weapon) range = weapon.BaseAttackRange;
            else if (_leftHandItem is WeaponData weapon2) range = weapon2.BaseAttackRange;
            _rangeVisualizer.SetRadius(range);
        }


        private void RefreshWeaponVisuals()
        {
            if (_rightWeaponObj != null) Destroy(_rightWeaponObj);
            if (_leftWeaponObj != null) Destroy(_leftWeaponObj);

            var rSlot = _rightHandSlot != null ? _rightHandSlot : transform;
            var lSlot = _leftHandSlot != null ? _leftHandSlot : transform;

            // Instantiate tay trái
            if (_leftHandItem != null && _leftHandItem.VisualModel != null)
            {
                _leftWeaponObj = Instantiate(_leftHandItem.VisualModel, lSlot);
                _leftWeaponObj.transform.localPosition = _leftHandItem.PositionOffset;
                _leftWeaponObj.transform.localRotation = Quaternion.Euler(_leftHandItem.RotationOffset);
                _leftWeaponObj.transform.localScale = Vector3.one;
                SetLayerRecursive(_leftWeaponObj, 0);
            }

            // Instantiate tay phải
            if (_rightHandItem != null && _rightHandItem.VisualModel != null)
            {
                _rightWeaponObj = Instantiate(_rightHandItem.VisualModel, rSlot);
                _rightWeaponObj.transform.localPosition = _rightHandItem.PositionOffset;
                _rightWeaponObj.transform.localRotation = Quaternion.Euler(_rightHandItem.RotationOffset);
                _rightWeaponObj.transform.localScale = Vector3.one;
                SetLayerRecursive(_rightWeaponObj, 0);
            }
        }

        private void SetLayerRecursive(GameObject obj, int layer)
        {
            obj.layer = layer;
            foreach (Transform child in obj.transform)
            {
                SetLayerRecursive(child.gameObject, layer);
            }
        }

        private void RefreshAnimator()
        {
            if (_characterAnimator == null) return;

            RuntimeAnimatorController targetController = _originalCharacterController;

            // Logic chọn Hoạt ảnh dựa trên Rule
            
            // 1. ƯU TIÊN VŨ KHÍ 2 TAY HOẶC CUNG (Luôn ở tay trái theo Rule)
            if (_leftHandItem is TwoHandedWeaponData || _leftHandItem is BowData)
            {
                if (_leftHandItem.MainAnimator != null) targetController = _leftHandItem.MainAnimator;
            }
            // 2. ƯU TIÊN KIẾM 1 TAY (Vũ khí chính ở tay phải)
            else if (_rightHandItem is OneHandedWeaponData sword)
            {
                if (_leftHandItem == null)
                {
                    if (sword.MainAnimator != null) targetController = sword.MainAnimator;
                }
                else if (_leftHandItem is OneHandedWeaponData)
                {
                    // Song kiếm
                    if (sword.DualWieldController != null) targetController = sword.DualWieldController;
                }
                else if (_leftHandItem is OffHandData offHand && offHand.SubType == OffHandType.Shield)
                {
                    // Kiếm + Khiên
                    if (sword.SwordShieldController != null) targetController = sword.SwordShieldController;
                }
                else
                {
                    // Trường hợp khác (ví dụ cầm kiếm + item lạ)
                    if (sword.MainAnimator != null) targetController = sword.MainAnimator;
                }
            }
            // 3. TRƯỜNG HỢP CHỈ CẦM KHIÊN
            else if (_leftHandItem is OffHandData oh && oh.SubType == OffHandType.Shield)
            {
                if (oh.MainAnimator != null) targetController = oh.MainAnimator;
            }

            if (targetController == null)
            {
                targetController = _originalCharacterController;
            }


            if (_characterAnimator.runtimeAnimatorController != targetController)
            {
                _characterAnimator.runtimeAnimatorController = targetController;
                
                // Sau khi đổi Controller, gán lại các biến
                _characterAnimator.SetBool("IsRunning", _isRunning);

                // Ép nhảy vào State phù hợp nếu nó tồn tại trong Controller mới
                string stateName = _isRunning ? "Run" : "Idle";
                if (_characterAnimator.HasState(0, Animator.StringToHash(stateName)))
                {
                    _characterAnimator.Play(stateName, 0, 0f);
                }
                
                // Cập nhật ngay lập tức
                _characterAnimator.Update(0f);
            }



        }

        #endregion

        // Cycling index for when all 3 flask slots are occupied (4th flask → slot 1, 5th → slot 2, etc.)
        private void LoadOrEnableAsset(
            int index, 
            Transform container, 
            Dictionary<int, GameObject> cache, 
            Action<int, Action<GameObject>> loadFunc,
            ref CancellationTokenSource cts,
            Action onLoadedCallback)
        {
            foreach (var kvp in cache)
            {
                if (kvp.Value != null) kvp.Value.SetActive(false);
            }

            if (cache.TryGetValue(index, out var existingObj) && existingObj != null)
            {
                existingObj.SetActive(true);
                onLoadedCallback?.Invoke();
                return;
            }

            cts?.Cancel();
            cts?.Dispose();
            cts = new CancellationTokenSource();
            var token = cts.Token;

            loadFunc(index, prefab => 
            {
                if (this == null || token.IsCancellationRequested) return;
                var obj = Instantiate(prefab, container);
                cache[index] = obj;
                onLoadedCallback?.Invoke();
            });
        }

        private void OnVisualLoaded()
        {
            if (_modularView != null)
            {
                _modularView.OnAttackHitEvent -= OnAnimationHitTriggered;
            }

            if (_cachedCharacters.TryGetValue(_characterId, out var characterObj) && characterObj != null)
            {
                _modularView = characterObj.GetComponent<ModularCharacterView>();
                if (_modularView != null)
                {
                    _modularView.OnAttackHitEvent += OnAnimationHitTriggered;
                }
                // Tìm Animator trên chính object nhân vật trước, tránh tìm nhầm vào vũ khí con
                _characterAnimator = characterObj.GetComponent<Animator>();
                if (_characterAnimator == null) 
                    _characterAnimator = characterObj.GetComponentInChildren<Animator>();

                
                if (_originalCharacterController == null && _characterAnimator != null)
                {
                    _originalCharacterController = _characterAnimator.runtimeAnimatorController;
                }

                if (_modularView != null)
                {
                    _rightHandSlot = _modularView.RightHandSlot;
                    _leftHandSlot = _modularView.LeftHandSlot;

                    // Apply the currently worn armor/belt meshes and weapons onto the freshly loaded model.
                    ApplyEquippedArmorVisuals();
                }
                
                RefreshWeaponVisuals();
                RefreshAnimator();
            }

            if (_cachedSkins.TryGetValue(_skinIndex, out var mountObj) && mountObj != null)
            {
                _mountAnimator = mountObj.GetComponentInChildren<Animator>();
            }
            else
            {
                _mountAnimator = null;
            }

            SetRunning(_isRunning);

            if (_isInvincible)
            {
                RestoreOriginalMaterials();
                _isInvincible = false;
                SetInvincible(true);
            }
        }

        public void FlashWhite(float duration)
        {
            if (_damageFlashTimer > 0) return; // Đang chớp rồi thì thôi
            
            _damageFlashTimer = duration;
            _blinkTimer = 0;
            _isWhite = true;
            
            PrepareOriginalMaterials();
            ToggleWhiteMaterials(true);
        }

        private void PrepareOriginalMaterials()
        {
            _originalMaterials.Clear();
            var renderers = new List<Renderer>();
            if (_skinContainerTransform != null) renderers.AddRange(_skinContainerTransform.GetComponentsInChildren<Renderer>());
            if (_characterContainerTransform != null) renderers.AddRange(_characterContainerTransform.GetComponentsInChildren<Renderer>());

            foreach (var r in renderers)
            {
                if (r is ParticleSystemRenderer) continue;
                _originalMaterials[r] = r.sharedMaterials;
            }

            if (_whiteMaterial == null)
            {
                _whiteMaterial = new Material(FindSolidColorShader());
                _whiteMaterial.color = Color.white;
            }
        }

        // "Unlit/Color" exists in the Editor but is STRIPPED from a device build unless it is referenced
        // (it's now in Always Included Shaders). This fallback chain — ending in the always-present error
        // shader — guarantees a non-null shader so `new Material(...)` can never throw on device again.
        private static Shader FindSolidColorShader()
        {
            return Shader.Find("Unlit/Color")
                ?? Shader.Find("Universal Render Pipeline/Unlit")
                ?? Shader.Find("Sprites/Default")
                ?? Shader.Find("Hidden/InternalErrorShader");
        }

        public void SetInvincible(bool isInvincible)
        {
            _isInvincible = isInvincible;
            if (!isInvincible && _damageFlashTimer <= 0)
            {
                RestoreOriginalMaterials();
            }
        }


        private void ToggleWhiteMaterials(bool useWhite)
        {
            foreach (var kvp in _originalMaterials)
            {
                if (kvp.Key == null) continue;
                if (useWhite)
                {
                    var mats = new Material[kvp.Value.Length];
                    for (int i = 0; i < mats.Length; i++) mats[i] = _whiteMaterial;
                    kvp.Key.sharedMaterials = mats;
                }
                else kvp.Key.sharedMaterials = kvp.Value;
            }
        }

        private void RestoreOriginalMaterials()
        {
            foreach (var kvp in _originalMaterials)
            {
                if (kvp.Key != null) kvp.Key.sharedMaterials = kvp.Value;
            }
            _originalMaterials.Clear();
        }

        public void SetRunning(bool isRunning)
        {
            _isRunning = isRunning;
            if (_characterAnimator != null) _characterAnimator.SetBool("IsRunning", isRunning);
            if (_mountAnimator != null) _mountAnimator.SetBool("IsRunning", isRunning);
        }

        public void RotateModelTowards(Vector3 targetPosition)
        {
            if (_characterContainerTransform == null) return;
            Vector3 direction = targetPosition - transform.position;
            direction.y = 0; // Lock Y axis
            if (direction != Vector3.zero)
            {
                _characterContainerTransform.rotation = Quaternion.LookRotation(direction, Vector3.up);
            }
        }

        private Action _onAttackImpactCallback;
        private Coroutine _attackDelayCoroutine;

        public void TriggerAttack(Action onImpact, float attackSpeed, bool useAnimationEvent, float attackHitDelay, string animationTrigger = "Attack")
        {
            if (_attackDelayCoroutine != null)
            {
                StopCoroutine(_attackDelayCoroutine);
                _attackDelayCoroutine = null;
            }

            _onAttackImpactCallback = onImpact;

            // Trigger the attack animation
            PlayAttack(animationTrigger);

            if (useAnimationEvent)
            {
                // Start a safety timeout (e.g. 1.5s / attackSpeed) to guarantee the attack triggers even if the animation event fails
                float safetyTimeout = (attackHitDelay > 0 ? attackHitDelay * 2.0f : 1.0f) / attackSpeed;
                _attackDelayCoroutine = StartCoroutine(CoSafetyTimeout(safetyTimeout));
            }
            else
            {
                // Start standard delay timer
                float delay = attackHitDelay / attackSpeed;
                _attackDelayCoroutine = StartCoroutine(CoAttackDelay(delay));
            }
        }

        private void TriggerImpact()
        {
            if (_attackDelayCoroutine != null)
            {
                StopCoroutine(_attackDelayCoroutine);
                _attackDelayCoroutine = null;
            }

            if (_onAttackImpactCallback != null)
            {
                var callback = _onAttackImpactCallback;
                _onAttackImpactCallback = null; // Clear to prevent double triggering
                callback.Invoke();
            }
        }

        private void OnAnimationHitTriggered()
        {
            TriggerImpact();
        }

        private System.Collections.IEnumerator CoAttackDelay(float delay)
        {
            yield return new WaitForSeconds(delay);
            TriggerImpact();
        }

        private System.Collections.IEnumerator CoSafetyTimeout(float timeout)
        {
            yield return new WaitForSeconds(timeout);
            TriggerImpact();
        }

        public void PlayAttack(string triggerName = "Attack")
        {
            if (_characterAnimator == null) return;

            _characterAnimator.ResetTrigger(triggerName);
            _characterAnimator.SetTrigger(triggerName);
        }

        private void UpdateAnimatorSpeeds()
        {
            if (_characterAnimator == null) return;

            bool isAttacking = false;
            for (int i = 0; i < _characterAnimator.layerCount; i++)
            {
                var stateInfo = _characterAnimator.GetCurrentAnimatorStateInfo(i);
                if (stateInfo.IsTag("Attack"))
                {
                    isAttacking = true;
                    break;
                }
            }

            if (isAttacking)
            {
                // Attack animation speed scales with the attack speed (enforce a healthy minimum of 0.2f to prevent locking)
                float attackAnimSpeed = AttackSpeed;
                if (attackAnimSpeed < 0.2f) attackAnimSpeed = 1.0f;
                _characterAnimator.speed = attackAnimSpeed;
                
                // Mount doesn't attack, run it at normal speed (or idle)
                if (_mountAnimator != null) _mountAnimator.speed = 1f;
            }
            else if (_isRunning)
            {
                // Run animation speed scales with the movement speed
                // Normalize by baseline movement speed (e.g. BallInitialSpeed)
                float baseSpeed = _gameSettings != null ? _gameSettings.BallInitialSpeed : 5f;
                if (baseSpeed <= 0f) baseSpeed = 5f;
                
                float runSpeedFactor = MovementSpeed / baseSpeed;
                _characterAnimator.speed = runSpeedFactor;
                
                if (_mountAnimator != null) _mountAnimator.speed = runSpeedFactor;
            }
            else
            {
                // Idle or other states
                _characterAnimator.speed = 1f;
                if (_mountAnimator != null) _mountAnimator.speed = 1f;
            }
        }

        #region DEBUG GIZMOS

        private void OnDrawGizmos()
        {
            float range = 2f; // Default
            if (_rightHandItem is WeaponData weapon) range = weapon.BaseAttackRange;
            else if (_leftHandItem is WeaponData weapon2) range = weapon2.BaseAttackRange;


            // 1. Vẽ tầm đánh
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, range);

            // 2. Tìm và vẽ quái vật gần đó (Tối ưu: Chỉ tìm trong bán kính rộng hơn tầm đánh chút)
            Gizmos.color = Color.yellow;
            var colliders = Physics.OverlapSphere(transform.position, range * 2f);
            int count = 0;
            foreach (var col in colliders)
            {
                if (count > 5) break; // Giới hạn số lượng line để không bị loạn
                if (col.CompareTag("Enemy") || col.gameObject.name.Contains("Monster"))
                {
                    Gizmos.DrawLine(transform.position, col.transform.position);
                    count++;
                }
            }

        }

        #endregion

        #region CHARACTER INFO STATS SYNC

        /// <summary>
        /// Pushes live game stats into the "Player Stats" character sheet so Character Info UI reflects
        /// actual gameplay values. Sets the LEAF stats that formula stats (Melee/Ranged Attack) derive from.
        /// Called after any equip/unequip event and on startup.
        /// </summary>
        public void SyncCharacterInfoStats()
        {
            try
            {
                var handler = Stats.StatsManager.Player;
                if (handler == null)
                {
                    Debug.LogWarning("[PlayerView] SyncCharacterInfoStats: 'Player Stats' handler is NULL — aborting.");
                    return;
                }

                // Aggregate every equipped item's contribution (typed fields + rolled affixes) and push it onto the
                // character sheet ourselves — this is what makes resistances, crit, attributes, etc. update on equip.
                var statBonuses = new Dictionary<string, float>(); // sheet stat name → summed flat bonus
                WeaponInstance weaponInSlot = null;

                if (_inventory != null)
                {
                    foreach (var (slot, item) in _inventory.EquippedItems)
                    {
                        if (item?.Data == null) continue;

                        // Damage comes from the weapon instance below (Final Min/Max), not leaf stats.
                        if (slot == EquipmentSlot.MainHand && item.Data is WeaponData weaponBase && weaponInSlot == null)
                        {
                            // Prefer CurrentWeaponInstance when it matches (preserves gem modifiers).
                            weaponInSlot = (_currentWeaponItem == item && CurrentWeaponInstance != null)
                                ? CurrentWeaponInstance
                                : BuildWeaponInstance(item, weaponBase);
                        }

                        AccumulateCharacterSheetStats(item.GetAllModifiers(), statBonuses);
                    }
                }

                // Damage: bypass the Min/Max Damage leaf stats — the Melee/Ranged Attack formula
                // reads them and would double-count. Set the display stats straight from the weapon's
                // average damage instead (Value = BaseValue + formula(0,0) = BaseValue).
                if (weaponInSlot?.BaseData != null)
                {
                    float avgDmg = (weaponInSlot.FinalMinDamage + weaponInSlot.FinalMaxDamage) / 2f;
                    bool isRanged = weaponInSlot.BaseData is BowData;
                    TrySetStatBase(handler, "Melee Attack",  isRanged ? 0f : avgDmg);
                    TrySetStatBase(handler, "Ranged Attack", isRanged ? avgDmg : 0f);
                }
                else
                {
                    TrySetStatBase(handler, "Melee Attack", 0f);
                    TrySetStatBase(handler, "Ranged Attack", 0f);
                }

                // Push every mapped character-sheet stat as innate base + equipment bonus. Iterating the
                // full name set means a stat with no current contributor resets to its innate base when
                // gear is removed. Innate bases are captured once so authored values (Critical Multiplier
                // = 150, Movement Speed = 100, Chaos Resistance = -60, …) are preserved, not overwritten.
                CacheInnateStatBases(handler);
                foreach (var statName in AffixStatMapper.AllStatNames)
                {
                    if (CharSheetStatSkip.Contains(statName)) continue;
                    float bonus  = statBonuses.TryGetValue(statName, out float v) ? v : 0f;

                    // STR/DEX/INT BaseValue is owned by the progression system: authored base +
                    // per-level auto-growth (PlayerStatService modifier) + manually-allocated Free Points
                    // (the stats UI writes BaseValue; PlayerStatService persists it). Apply the gear bonus as a Flat MODIFIER
                    // so re-syncing on every equip/startup never wipes those points (the old bug).
                    if (AttributeStatNames.Contains(statName))
                    {
                        ApplyGearAttributeModifier(handler, statName, bonus);
                        continue;
                    }

                    float innate = _innateStatBase.TryGetValue(statName, out float b) ? b : 0f;
                    TrySetStatBase(handler, statName, innate + bonus);
                }

                Debug.Log($"<color=lime>[PlayerView] SyncCharacterInfoStats → Weapon={weaponInSlot?.BaseData?.name ?? "none"}, bonuses={statBonuses.Count}</color>");
                handler.onUpdate?.Invoke();
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[PlayerView] SyncCharacterInfoStats failed: {ex.Message}\n{ex.StackTrace}");
            }
        }

        // Sheet stats NOT driven by the generic equipment aggregation: "Shield" (a resource pool owned
        // by PlayerStatService, with no affix mapping) and the weapon-owned damage leaves (Min/Max
        // Damage, fed into Melee/Ranged Attack above). Heart/Mana ARE aggregated: gear +Life/+Mana adds
        // to their BaseValue (= max), while PlayerStatService independently owns their CurrentValue, so
        // growing the max never resets current life/mana. Everything else is gear-aggregated.
        private static readonly System.Collections.Generic.HashSet<string> CharSheetStatSkip =
            new System.Collections.Generic.HashSet<string> { "Shield", "Min Damage", "Max Damage" };

        // Attributes whose BaseValue is owned by the progression system (level growth + manual Free Points).
        // Gear bonuses for these are applied as modifiers, never written into BaseValue (which would wipe
        // allocated/leveled points on the next equip/startup sync).
        private static readonly System.Collections.Generic.HashSet<string> AttributeStatNames =
            new System.Collections.Generic.HashSet<string> { "Strength", "Dexterity", "Intelligence" };

        // Innate (gear-free) base values, captured once so equipment bonuses ADD on top instead of
        // overwriting authored bases (e.g. Critical Multiplier = 150, Movement Speed = 100).
        private System.Collections.Generic.Dictionary<string, float> _innateStatBase;

        private void CacheInnateStatBases(Stats.StatsHandler handler)
        {
            if (_innateStatBase != null) return;
            _innateStatBase = new System.Collections.Generic.Dictionary<string, float>();
            foreach (var statName in AffixStatMapper.AllStatNames)
            {
                if (CharSheetStatSkip.Contains(statName)) continue;
                var stat = handler.GetStat(statName);
                if (stat != null) _innateStatBase[statName] = stat.BaseValue;
            }
        }

        // Maps each modifier to its sheet stat name(s) and sums the FlatAdd contributions for the
        // character sheet. Percent-mult mappings and the damage leaves are skipped (weapon path owns them).
        private static void AccumulateCharacterSheetStats(
            System.Collections.Generic.List<StatModifier> mods,
            System.Collections.Generic.Dictionary<string, float> statBonuses)
        {
            if (mods == null) return;
            foreach (var mod in mods)
            {
                if (mod == null) continue;
                foreach (var mapping in AffixStatMapper.GetMappings(mod.Type))
                {
                    if (mapping.Contribution != AffixStatMapper.ContributionType.FlatAdd) continue;
                    if (CharSheetStatSkip.Contains(mapping.StatName)) continue;
                    statBonuses[mapping.StatName] =
                        (statBonuses.TryGetValue(mapping.StatName, out float cur) ? cur : 0f) + mod.Value;
                }
            }
        }

        // Applies the summed gear bonus for an attribute (Strength/Dexterity/Intelligence) as a single Flat
        // modifier tagged with this PlayerView as the source, replacing any previous gear modifier. The
        // stat's BaseValue (authored + level growth + manual points) is left untouched.
        private void ApplyGearAttributeModifier(Stats.StatsHandler handler, string statName, float bonus)
        {
            var stat = handler.GetStat(statName);
            if (stat == null) return;
            stat.RemoveModifiersFromSource(this);
            if (Mathf.Abs(bonus) > 0.0001f)
                stat.AddModifier(new Stats.StatMod(
                    bonus, Stats.StatModType.Flat, this));
        }

        // Private source token so we only ever touch OUR flask modifiers on the sheet (never gear/level ones).
        private readonly object _flaskBuffSource = new object();

        // Re-applies every currently-active flask buff onto the character sheet as Flat modifiers,
        // tagged by _flaskBuffSource. Fully generic via AffixStatMapper: any StatType a flask grants maps to
        // its sheet stat(s) with zero per-stat code. Called on BeltFlaskService.ActiveBuffsChanged, so it runs
        // only when a flask activates/expires or is (un)equipped — never every frame. Wipe-then-re-add keeps
        // it idempotent; gear/affix Armor lives in BaseValue and is untouched. Movement/attack speed are
        // consumed by the ECS systems directly, so their (non-existent or damage-coupled) sheet mappings here
        // are simply a no-op or display-only — the real effect is applied there.
        private void ReapplyFlaskBuffsToSheet()
        {
            var handler = Stats.StatsManager.Player;
            if (handler == null) return;

            // 1. Clear our previous flask modifiers from every sheet stat the mapper can write to.
            foreach (var statName in AffixStatMapper.AllStatNames)
                handler.GetStat(statName)?.RemoveModifiersFromSource(_flaskBuffSource);

            // 2. Re-add Flat contributions for the buffs that are active right now.
            if (_beltFlaskService != null)
            {
                foreach (var mod in _beltFlaskService.GetActiveModifiers())
                {
                    if (mod == null) continue;
                    foreach (var mapping in AffixStatMapper.GetMappings(mod.Type))
                    {
                        // Only Flat sheet contributions are mirrored here — same rule SyncCharacterInfoStats
                        // uses for gear. PercentMult mappings (damage, attack speed) are owned by the weapon/
                        // combat path and must not be double-applied to the sheet.
                        if (mapping.Contribution != AffixStatMapper.ContributionType.FlatAdd) continue;
                        handler.GetStat(mapping.StatName)?.AddModifier(new Stats.StatMod(
                            mod.Value, Stats.StatModType.Flat, _flaskBuffSource));
                    }
                }
            }

            handler.onUpdate?.Invoke();
        }

        private void TrySetStatBase(Stats.StatsHandler handler, string statName, float value)
        {
            var stat = handler.GetStat(statName);
            if (stat != null)
            {
                float before = stat.BaseValue;
                stat.BaseValue = value;
                Debug.Log($"<color=lime>[PlayerView] TrySetStatBase: '{statName}' {before} → {value} (Value after={stat.Value})</color>");
            }
            else
            {
                Debug.LogWarning($"[PlayerView] TrySetStatBase: stat '{statName}' NOT FOUND in 'Player Stats'. Available: {string.Join(", ", System.Linq.Enumerable.Select(handler.Stats, s => s != null ? s.Name : "null"))}");
            }
        }

        #endregion
    }

    public class PlayerViewFactory : PlaceholderFactory<PlayerView> { }
}

