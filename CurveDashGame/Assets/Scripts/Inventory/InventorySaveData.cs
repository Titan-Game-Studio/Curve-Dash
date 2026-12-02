using System;
using System.Collections.Generic;

namespace STG.CurveDash.Inventory
{
    /// <summary>JsonUtility-friendly snapshot of the player's bag + equipment (stored in <see cref="UserData.Inventory"/>).</summary>
    [Serializable]
    public class InventorySaveData
    {
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        public List<SavedItem> Items = new List<SavedItem>();
    }

    [Serializable]
    public class SavedItem
    {
        /// <summary>ItemData asset name (key of ItemCatalog.GetItem).</summary>
        public string Asset;
        public int Stack = 1;
        public int Rarity;
        public int ItemLevel;
        public List<SavedAffix> Affixes = new List<SavedAffix>();
        public List<string> Gems = new List<string>();

        /// <summary>"Bag" or an EquipmentSlot name.</summary>
        public string Location = "Bag";
        public int X = -1, Y = -1;
        public int Direction;
    }

    [Serializable]
    public class SavedAffix
    {
        public int Type;
        public float Value;
        public string Name;
        public int AffixType;
    }
}
