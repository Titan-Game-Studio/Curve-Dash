using UnityEngine;
using Zenject;
using STG.CurveDash.Inventory;

namespace STG.CurveDash
{
    /// <summary>
    /// "Use" action for gems in the bag: sockets the gem into equipped gear via <see cref="IGemSocketService"/>,
    /// consumes it from the bag and returns any displaced gem. Invoked from the item context menu.
    /// </summary>
    public class GemUseHandler : MonoBehaviour
    {
        [Inject] private readonly PlayerInventoryService _inventory;
        [Inject] private readonly IGemSocketService _gemSocketService;
        [Inject] private readonly AssetManager _assetManager;

        private PlayerView _playerView;

        private PlayerView GetPlayerView()
        {
            if (_playerView == null) _playerView = FindFirstObjectByType<PlayerView>();
            return _playerView;
        }

        /// <summary>Tries to socket a gem item. Returns true if the gem was consumed.</summary>
        public bool TryUseGem(CurveDashItem item)
        {
            if (!(item?.Data is GemItemData gemData))
            {
                if (item != null) Debug.LogWarning($"[GemUseHandler] Item '{item}' is not a gem – ignored.");
                return false;
            }

            var result = _gemSocketService.TrySocketGem(gemData, GetPlayerView());
            switch (result.ResultType)
            {
                case GemSocketResultType.Socketed:
                    Debug.Log($"<color=lime>[GemUseHandler] Socketed {gemData.name} into {result.TargetItemName} ({result.TargetSlotLabel})</color>");
                    break;
                case GemSocketResultType.Replaced:
                    Debug.Log($"<color=orange>[GemUseHandler] Replaced ability in {result.TargetItemName} ({result.TargetSlotLabel}) with {gemData.name}</color>");
                    break;
                case GemSocketResultType.NoCompatibleSlot:
                    Debug.LogWarning($"<color=red>[GemUseHandler] No compatible socket for {gemData.name}</color>");
                    break;
            }
            if (!result.Success) return false;

            // Persist the socket layout onto the equipped items (+ save) so gems survive swaps and restarts.
            GetPlayerView()?.PersistSocketedGems();

            if (item.StackSize > 1) { item.StackSize--; _inventory.Bag.NotifyChanged(item); }
            else _inventory.RemoveFromBag(item);

            if (result.ResultType == GemSocketResultType.Replaced && result.ReplacedAbility != null)
                ReturnGemToInventory(result.ReplacedAbility);

            GetPlayerView()?.SyncActionbarToSockets();
            return true;
        }

        private void ReturnGemToInventory(AbilityData replacedAbility)
        {
            if (replacedAbility == null || _assetManager?.MasterItemCatalog == null) return;

            foreach (var data in _assetManager.MasterItemCatalog.Items)
            {
                if (data is GemItemData g && g.EmbeddedAbility == replacedAbility)
                {
                    if (_inventory.AddNew(g) != null)
                        Debug.Log($"<color=cyan>[GemUseHandler] Displaced gem '{g.name}' returned to the bag.</color>");
                    else
                        Debug.LogWarning($"[GemUseHandler] Bag full — displaced gem '{g.name}' was lost.");
                    return;
                }
            }
            Debug.LogWarning($"[GemUseHandler] Could not find GemItemData for displaced ability '{replacedAbility.name}' — gem may be lost.");
        }
    }
}
