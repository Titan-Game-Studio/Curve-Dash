using System;
using System.Collections.Generic;

namespace STG.CurveDash
{
    [Serializable]
    public class UserData
    {
        public int TotalCoins = 0;
        public string CurrentCharacterId = "Knight_Default";

        // Player identity synced from the linked Google (Play Games) account.
        // PlayerName = display name, AvatarUrl = remote image URL fetched from GPGS.
        public string PlayerName = "";
        public string AvatarUrl = "";

        // Persistent character progression — carries level/XP across runs and deaths (RPG-style).
        public int CharacterLevel = 1;
        public int CharacterExp = 0;

        
        // Cấu trúc Equipment mới (PoE Style)
        // Key là EquipmentSlot, Value là ID của ScriptableObject (hoặc index)
        public Dictionary<EquipmentSlot, string> EquippedItems = new Dictionary<EquipmentSlot, string>();
        
        // Shop/Unlock system
        public int CurrentMountSkin = 0;
        public int CurrentBlockPartSkin = 0;
        public int CurrentVFX = 0;
        
        public List<int> UnlockedMountSkins = new List<int> { 0 };
        public List<int> UnlockedBlockPartSkins = new List<int> { 0 };
        public List<int> UnlockedVFXs = new List<int> { 0 };
        
        // List các Item ID đã sở hữu
        public List<string> OwnedItems = new List<string>();

        public long LastUpdated;

        // Bag + equipment (GDS inventory). Replaces the Devion InventoryManager save; old Devion saves are ignored.
        public STG.CurveDash.Inventory.InventorySaveData Inventory = new STG.CurveDash.Inventory.InventorySaveData();

        // Crafting currency counters (CurrencyWallet). Currency is never a bag item.
        public List<STG.CurveDash.Inventory.CurrencyEntry> Currency = new List<STG.CurveDash.Inventory.CurrencyEntry>();

        // Player-owned stat BaseValues (Free Points, allocated Strength/Dexterity/Intelligence).
        public System.Collections.Generic.List<STG.CurveDash.Stats.StatSaveEntry> CharacterStats = new System.Collections.Generic.List<STG.CurveDash.Stats.StatSaveEntry>();

        // Gem level progression (ability.name → level + XP)
        public System.Collections.Generic.List<GemProgressEntry> GemProgress = new System.Collections.Generic.List<GemProgressEntry>();

        // PoE 2 style skills (SkillLoadoutService): gems learned for good, and what sits in each skill slot.
        public List<string> KnownGems = new List<string>();
        public List<SkillSlotSave> SkillSlots = new List<SkillSlotSave>();

        // Passive tree: the chosen class start node (-1 = not chosen yet) and the other allocated node ids.
        public int PassiveStart = -1;
        public List<int> PassiveNodes = new List<int>();

        // Map modifier ids chosen for runs (MapModifierService).
        public List<string> MapMods = new List<string>();
    }
}
