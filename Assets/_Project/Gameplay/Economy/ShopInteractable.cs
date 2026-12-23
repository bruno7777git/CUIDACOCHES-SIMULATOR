using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;

namespace Cuidacoches.Gameplay.Economy
{
    public class ShopInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private ShopInventorySO shopInventory;

        public ShopInventorySO Inventory => shopInventory;
        public string ShopId => shopInventory != null ? shopInventory.ShopId : "almacen_mala_fama";
        public string PromptTable => "UI_Strings";
        public string PromptKey => "prompt_open_shop";
        public string KeyHint => "E";
        public bool CanInteract => shopInventory != null;

        public void Configure(ShopInventorySO inventory)
        {
            shopInventory = inventory;
        }

        public void Interact(GameObject interactor)
        {
            if (shopInventory == null) return;
            EventBus.Publish(new ShopToggledEvent(true, ShopId));
        }

        public bool TryBuyItem(ItemSO item, WalletSystem wallet, InventoryBag bag, bool isDirty = false)
        {
            if (item == null || wallet == null || bag == null) return false;
            if (!bag.CanAdd(item, 1)) return false;

            float mult = (isDirty && shopInventory != null) ? shopInventory.DirtyPriceMultiplier : 1f;
            int finalPrice = Mathf.RoundToInt(item.Price * mult);
            if (!wallet.TrySpend(finalPrice, TransactionSource.ShopPurchase)) return false;

            if (!bag.TryAdd(item, 1))
            {
                wallet.AddMoney(finalPrice, TransactionSource.ShopPurchase);
                return false;
            }
            return true;
        }
    }
}
