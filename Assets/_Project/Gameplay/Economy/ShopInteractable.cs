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
        [SerializeField] private bool nightOnly;

        private float _discountMultiplier = 1f;
        private float _discountRemainingSeconds;
        private TimeBlock _currentTimeBlock = TimeBlock.Morning;

        public ShopInventorySO Inventory => shopInventory;
        public string ShopId => shopInventory != null ? shopInventory.ShopId : "almacen_mala_fama";
        public bool IsTemporarilyClosed { get; private set; }
        public bool NightOnly => nightOnly;
        public TimeBlock CurrentTimeBlock => _currentTimeBlock;
        public bool IsScheduleClosed => nightOnly && _currentTimeBlock != TimeBlock.Night;
        public bool HasActiveDiscount => _discountMultiplier < 1f && _discountRemainingSeconds > 0f;
        public float DiscountMultiplier => _discountMultiplier;
        public string PromptTable => "UI_Strings";
        public string PromptKey => IsScheduleClosed ? "toast_contacto_closed" : IsTemporarilyClosed ? "toast_shop_closed" : "prompt_open_shop";
        public string KeyHint => (IsTemporarilyClosed || IsScheduleClosed) ? "" : "E";
        public bool CanInteract => shopInventory != null && !IsTemporarilyClosed && !IsScheduleClosed;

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
        }

        public void SetTimeBlock(TimeBlock block)
        {
            _currentTimeBlock = block;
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

        public void Configure(ShopInventorySO inventory, bool nightOnly = false)
        {
            shopInventory = inventory;
            this.nightOnly = nightOnly;
        }

        public void Interact(GameObject interactor)
        {
            if (shopInventory == null || IsTemporarilyClosed || IsScheduleClosed) return;
            EventBus.Publish(new ShopToggledEvent(true, ShopId));
        }

        public int GetBuyPrice(ItemSO item, bool isDirty)
        {
            if (item == null) return 0;
            float mult = GetPriceMultiplier(isDirty);
            return Mathf.Max(0, Mathf.RoundToInt(item.Price * mult));
        }

        public int GetSellPrice(ItemSO item)
        {
            if (item == null || item.SellValue <= 0) return 0;
            float mult = shopInventory != null && shopInventory.SellPriceMultiplier > 0f ? shopInventory.SellPriceMultiplier : 1f;
            return Mathf.Max(0, Mathf.RoundToInt(item.SellValue * mult));
        }

        public bool TryBuyItem(ItemSO item, WalletSystem wallet, InventoryBag bag, bool isDirty = false)
        {
            if (IsTemporarilyClosed || IsScheduleClosed) return false;
            if (item == null || wallet == null || bag == null || shopInventory == null || shopInventory.Items == null) return false;
            bool inCatalog = false;
            for (int i = 0; i < shopInventory.Items.Length; i++)
            {
                if (shopInventory.Items[i] == item) { inCatalog = true; break; }
            }
            if (!inCatalog) return FailPurchase();
            if (!bag.CanAdd(item, 1)) return FailPurchase();

            int finalPrice = GetBuyPrice(item, isDirty);
            if (finalPrice > 0 && !wallet.TrySpend(finalPrice, TransactionSource.ShopPurchase)) return FailPurchase();

            if (!bag.TryAdd(item, 1))
            {
                if (finalPrice > 0) wallet.AddMoney(finalPrice, TransactionSource.ShopPurchase);
                return FailPurchase();
            }
            ApplyImmediateProgressionPurchase(item);
            EventBus.Publish(new PlaySfxEvent(SfxCueId.CashRegister, transform.position, 0.85f));
            return true;
        }

        private bool FailPurchase()
        {
            EventBus.Publish(new PlaySfxEvent(SfxCueId.Thump, transform.position, 0.5f));
            return false;
        }

        private void ApplyImmediateProgressionPurchase(ItemSO item)
        {
            if (item == null || string.IsNullOrEmpty(item.Id)) return;
            var boot = FindAnyObjectByType<Cuidacoches.Gameplay.Core.GameBootstrap>();
            if (boot != null && boot.TentStash != null && boot.TentStash.ApplyUpgrade(item.Id))
            {
                return;
            }
            if (item.Id == "tent_kit")
            {
                var spots = FindObjectsByType<Cuidacoches.Gameplay.Camp.SleepSpotInteractable>();
                for (int i = 0; i < spots.Length; i++)
                {
                    if (spots[i] != null && !spots[i].IsCardboardFallback)
                    {
                        spots[i].SetTentState(TentState.Pitched);
                    }
                }
            }
        }

        public bool TrySellAtSlot(int slotIndex, int quantity, WalletSystem wallet, InventoryBag bag)
        {
            if (IsTemporarilyClosed || IsScheduleClosed) return false;
            if (wallet == null || bag == null || shopInventory == null || quantity <= 0) return false;
            if (slotIndex < 0 || slotIndex >= bag.Slots.Count) return false;
            var slot = bag.Slots[slotIndex];
            if (slot == null || slot.Item == null || slot.Count <= 0) return false;
            var item = slot.Item;
            if (item.IsStolenGoods && !shopInventory.AcceptsStolenGoods) return false;

            int pricePerUnit = GetSellPrice(item);
            if (pricePerUnit <= 0) return false;
            int removed = bag.RemoveAtSlot(slotIndex, quantity);
            if (removed <= 0) return false;
            int revenue = pricePerUnit * removed;
            if (revenue > 0) wallet.AddMoney(revenue, TransactionSource.FenceSale);
            EventBus.Publish(new ItemSoldEvent(ShopId, item.Id, removed, revenue));
            return true;
        }

        public int TrySellAllStolen(WalletSystem wallet, InventoryBag bag)
        {
            if (IsTemporarilyClosed || IsScheduleClosed) return 0;
            if (wallet == null || bag == null || shopInventory == null || !shopInventory.AcceptsStolenGoods) return 0;

            int totalSold = 0;
            for (int i = 0; i < bag.Slots.Count; i++)
            {
                var slot = bag.Slots[i];
                if (slot == null || slot.Item == null || slot.Count <= 0 || !slot.Item.IsStolenGoods) continue;
                var item = slot.Item;
                if (GetSellPrice(item) <= 0) continue;
                int quantity = slot.Count;
                int removed = bag.RemoveAtSlot(i, quantity);
                if (removed <= 0) continue;
                int revenue = GetSellPrice(item) * removed;
                totalSold += removed;
                if (revenue > 0) wallet.AddMoney(revenue, TransactionSource.FenceSale);
                EventBus.Publish(new ItemSoldEvent(ShopId, item.Id, removed, revenue));
            }
            return totalSold;
        }
    }
}
