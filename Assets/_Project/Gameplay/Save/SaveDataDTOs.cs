using System;
using System.Collections.Generic;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Save
{
    [Serializable]
    public struct SavedItemStack
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public struct SavedNpcRelationship
    {
        public string npcId;
        public int relationshipScore;
    }

    [Serializable]
    public struct SavedZoneOwner
    {
        public string zoneId;
        public string ownerId;
    }

    [Serializable]
    public sealed class GameSaveData
    {
        public int saveVersion = 1;
        public int dayNumber = 1;
        public int walletCash = 0;
        public int tentStoredCash = 0;
        public TentState tentState = TentState.Pitched;

        public float health = 100f;
        public float stamina = 100f;
        public float energy = 100f;
        public float hunger = 100f;
        public float thirst = 100f;
        public float bladder = 0f;
        public float bowel = 0f;

        public float nicotineAddiction = 1.0f;
        public float alcoholAddiction = 1.0f;
        public float substancesAddiction = 0.0f;
        public float nicotineCraving = 25f;
        public float alcoholCraving = 20f;
        public float substancesCraving = 0f;

        public List<SavedItemStack> inventoryItems = new List<SavedItemStack>();
        public List<SavedItemStack> tentStashItems = new List<SavedItemStack>();
        public List<SavedNpcRelationship> npcRelationships = new List<SavedNpcRelationship>();
        public List<SavedZoneOwner> zoneOwners = new List<SavedZoneOwner>();
    }
}
