using System;
using System.Collections.Generic;
using UnityEngine;

namespace Cuidacoches.Data.AI
{
    [Serializable]
    public struct ClothingSlotEntry
    {
        public string slotName;
        public GameObject clothingPrefab;
    }

    [Serializable]
    public struct GlobalColorOverride
    {
        public Material sourceMaterial;
        public Color color;
    }

    [Serializable]
    public struct PartMaterialOverride
    {
        public string rendererRelativePath;
        public int materialIndex;
        public Material overrideMaterial;
        public bool useColorOverride;
        public Color color;
    }

    [CreateAssetMenu(fileName = "Outfit_Nuevo", menuName = "Cuidacoches/NPC/Outfit")]
    public class NpcOutfitSO : ScriptableObject
    {
        public string outfitId;
        public string displayName;
        public GameObject baseModelPrefab;
        public RuntimeAnimatorController animatorController;
        public List<ClothingSlotEntry> clothingSlots = new();
        public List<GlobalColorOverride> globalColorOverrides = new();
        public List<PartMaterialOverride> partMaterialOverrides = new();
    }
}
