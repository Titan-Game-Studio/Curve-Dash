using System.Collections.Generic;
using Leopotam.EcsLite;
using Zenject;
using UnityEngine;
using STG.CurveDash.Inventory;

namespace STG.CurveDash
{
    public class ItemPickupSystem : ITickable
    {
        private readonly ObjectSpawner spawner;
        private readonly GameAssetCatalog assetCatalog;
        private readonly PlayerInventoryService inventory;
        private readonly CurrencyWallet wallet;
        private readonly LootOfferService loot;
        private readonly SkillLoadoutService skills;
        private readonly GemOfferService gemOffers;
        private readonly EcsFilter hitItemFilter;
        private readonly EcsPool<ItemPickupComponent> itemPickupPool;
        private readonly EcsPool<ViewLinkComponent> viewLinkPool;
        private readonly EcsPool<PlayerCombatComponent> combatPool;
        private readonly EcsFilter playerFilter;

        public ItemPickupSystem(EcsWorld world, ObjectSpawner spawner, GameAssetCatalog assetCatalog, PlayerInventoryService inventory,
            [InjectOptional] CurrencyWallet wallet = null, [InjectOptional] LootOfferService loot = null,
            [InjectOptional] SkillLoadoutService skills = null, [InjectOptional] GemOfferService gemOffers = null)
        {
            this.gemOffers = gemOffers;
            this.skills = skills;
            this.wallet = wallet;
            this.loot = loot;
            this.spawner = spawner;
            this.inventory = inventory;
            this.assetCatalog = assetCatalog;
            hitItemFilter = world.Filter<ItemPickupComponent>().Inc<PlayerHitItemEvent>().End();
            playerFilter = world.Filter<PlayerComponent>().Inc<PlayerCombatComponent>().End();
            
            itemPickupPool = world.GetPool<ItemPickupComponent>();
            viewLinkPool = world.GetPool<ViewLinkComponent>();
            combatPool = world.GetPool<PlayerCombatComponent>();
        }

        public void Tick()
        {
            foreach (var itemEntity in hitItemFilter)
            {
                Debug.Log($"[ItemPickupSystem] Starting pickup processing for Entity {itemEntity}");
                try
                {
                    ref var itemViewLink = ref viewLinkPool.Get(itemEntity);
                    if (itemViewLink.View != null)
                    {
                        var itemView = itemViewLink.View.GetComponent<ItemPickupView>();
                        if (itemView != null && itemView.ItemToGive != null)
                        {
                            Debug.Log($"[ItemPickupSystem] Detected Item to give: {itemView.ItemToGive.ItemName} ({itemView.ItemToGive.GetType().Name})");
                            if (itemView.ItemToGive is CurrencyItemData currency && wallet != null)
                            {
                                wallet.Add(CurrencyWallet.FromLegacy(currency.CurrencyType));
                                continue;
                            }
                            // Gems are learned, not carried (PoE 2 style skill slots): a gem drop offers three gems.
                            if (itemView.ItemToGive is GemItemData gem && skills != null)
                            {
                                if (gemOffers != null) gemOffers.OfferFor(gem);
                                else skills.Learn(gem);
                                continue;
                            }
                                var item = ItemBaseRegistry.CreateItem(itemView.ItemToGive);
                                if (item != null && itemView.RolledAffixes != null && itemView.RolledAffixes.Count > 0)
                                {
                                    // Monster-dropped gear: carry the rolled affixes onto the inventory instance.
                                    item.RolledAffixes = new List<StatModifier>(itemView.RolledAffixes);
                                    item.RolledRarity = itemView.RolledRarity;
                                    item.RolledItemLevel = itemView.RolledItemLevel;
                                    Debug.Log($"<color=yellow>[ItemPickupSystem] Looted {item.RolledRarity} '{itemView.ItemToGive.ItemName}' iLvl {item.RolledItemLevel} with {item.RolledAffixes.Count} affix(es).</color>");
                                }
                                else if (item != null && itemView.RolledItemLevel > 0)
                                {
                                    item.RolledRarity = itemView.RolledRarity;
                                    item.RolledItemLevel = itemView.RolledItemLevel;
                                }

                                // Gear opens a pick-1-of-3 offer (the game pauses until the player chooses).
                                if (item != null && loot != null && LootOfferService.IsOfferItem(item.Data))
                                {
                                    loot.OfferFor(item);
                                    continue;
                                }

                                if (item == null || !inventory.AddToBag(item))
                                {
                                    Debug.LogWarning($"[ItemPickupSystem] Bag full — '{itemView.ItemToGive.ItemName}' was lost.");
                                    continue;
                                }

                                Debug.Log($"<color=green>[ItemPickup] Player picked up '{itemView.ItemToGive.ItemName}' successfully!</color>");
                        }
                    }
                }
                catch (System.Exception ex)
                {
                    Debug.LogError($"[ItemPickupSystem] Critical error in Tick loop for Entity {itemEntity}: {ex.Message}\n{ex.StackTrace}");
                }
                finally
                {
                    Debug.Log($"[ItemPickupSystem] Finalizing despawn for Entity {itemEntity}");
                    spawner.DespawnObject(itemEntity);
                }
            }
        }
    }
}
