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

        private float _discountMultiplier = 1f;
        private float _discountRemainingSeconds;

        public ShopInventorySO Inventory => shopInventory;
        public string ShopId => shopInventory != null ? shopInventory.ShopId : "almacen_mala_fama";
        public bool IsTemporarilyClosed { get; private set; }
        public bool HasActiveDiscount => _discountMultiplier < 1f && _discountRemainingSeconds > 0f;
        public float DiscountMultiplier => _discountMultiplier;
        public string PromptTable => "UI_Strings";
        public string PromptKey => IsTemporarilyClosed ? "toast_shop_closed" : "prompt_open_shop";
        public string KeyHint => IsTemporarilyClosed ? "" : "E";
        public bool CanInteract => shopInventory != null && !IsTemporarilyClosed;

        private void Update()
        {
            TickDiscount(Time.deltaTime);
        }

        public void CloseTemporarily()
        {
            IsTemporarilyClosed = true;
            EventBus.Publish(new ShopToggledEvent(false, ShopId));
        }

        public void ReopenShop()
        {
            IsTemporarilyClosed = false;
            ClearDiscount();
        }

        public void ApplyTemporaryDiscount(float multiplier, float durationSeconds)
        {
            _discountMultiplier = Mathf.Clamp(multiplier, 0.1f, 1f);
            _discountRemainingSeconds = Mathf.Max(0f, durationSeconds);
        }

        public void TickDiscount(float deltaTime)
        {
            if (_discountRemainingSeconds <= 0f) return;
            _discountRemainingSeconds -= Mathf.Max(0f, deltaTime);
            if (_discountRemainingSeconds <= 0f) ClearDiscount();
        }

        private void ClearDiscount()
        {
            _discountMultiplier = 1f;
            _discountRemainingSeconds = 0f;
        }

        public float GetPriceMultiplier(bool isDirty)
        {
            float mult = isDirty && shopInventory != null ? shopInventory.DirtyPriceMultiplier : 1f;
            if (HasActiveDiscount) mult *= _discountMultiplier;
            return mult;
        }

        public void Configure(ShopInventorySO inventory)
        {
            shopInventory = inventory;
        }

        public void Interact(GameObject interactor)
        {
            if (shopInventory == null || IsTemporarilyClosed) return;
            EventBus.Publish(new ShopToggledEvent(true, ShopId));
        }

        public bool TryBuyItem(ItemSO item, WalletSystem wallet, InventoryBag bag, bool isDirty = false)
        {
            if (IsTemporarilyClosed) return false;
            if (item == null || wallet == null || bag == null || shopInventory == null || shopInventory.Items == null) return false;
            bool inCatalog = false;
            for (int i = 0; i < shopInventory.Items.Length; i++)
            {
                if (shopInventory.Items[i] == item) { inCatalog = true; break; }
            }
            if (!inCatalog) return false;
            if (!bag.CanAdd(item, 1)) return false;

            float mult = GetPriceMultiplier(isDirty);
            int finalPrice = Mathf.RoundToInt(item.Price * mult);
            if (finalPrice > 0 && !wallet.TrySpend(finalPrice, TransactionSource.ShopPurchase)) return false;

            if (!bag.TryAdd(item, 1))
            {
                if (finalPrice > 0) wallet.AddMoney(finalPrice, TransactionSource.ShopPurchase);
                return false;
            }
            return true;
        }
    }
}
