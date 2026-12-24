using UnityEngine;

namespace Cuidacoches.Data.Economy
{
    [CreateAssetMenu(menuName = "Cuidacoches/Economy/Shop Inventory", fileName = "Shop_")]
    public class ShopInventorySO : ScriptableObject
    {
        public string ShopId = "almacen_mala_fama";
        public ItemSO[] Items;
        [Min(0.1f)] public float DirtyPriceMultiplier = 1.25f;
        public bool AcceptsStolenGoods;
        [Min(0f)] public float SellPriceMultiplier = 0.5f;
    }
}
