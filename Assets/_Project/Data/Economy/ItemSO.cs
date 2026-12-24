using UnityEngine;
using UnityEngine.Localization;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Data.Economy
{
    [CreateAssetMenu(menuName = "Cuidacoches/Economy/Item", fileName = "Item_")]
    public class ItemSO : ScriptableObject
    {
        public string Id;
        public LocalizedString DisplayName;
        public ItemCategory Category = ItemCategory.Gear;
        public GearSlot GearSlot = GearSlot.None;
        [Min(0)] public int Price = 10;
        public Sprite Icon;
        public GameObject WorldPrefab;
        public bool IsIllegal;
        [Min(1)] public int MaxStack = 5;
        [Min(0)] public int SellValue;
        public bool IsStolenGoods;
        [Min(0f)] public float WeaponDamage;
        [Min(0f)] public float WeaponRange = 2.1f;
        public string DescriptionKey;
    }
}
