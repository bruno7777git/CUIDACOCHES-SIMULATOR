using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Camp
{
    public sealed class TentStash
    {
        public int StoredCash { get; private set; }
        public InventoryBag Items { get; private set; } = new InventoryBag(12);
        public bool HasExtraStash { get; private set; }
        public bool HasPadlock { get; private set; }
        public bool HasMattress { get; private set; }

        /// <summary>
        /// Restaura mejoras desde un save. Debe llamarse antes de repoblar Items porque el baul
        /// extendido tiene 24 slots y de lo contrario se descartarian items.
        /// </summary>
        public void RestoreUpgrades(bool extraStash, bool padlock, bool mattress)
        {
            HasExtraStash = extraStash;
            HasPadlock = padlock;
            HasMattress = mattress;
            Items = new InventoryBag(extraStash ? 24 : 12);
        }

        public bool ApplyUpgrade(string upgradeItemId)
        {
            switch (upgradeItemId)
            {
                case "tent_extra_stash":
                    if (HasExtraStash) return false;
                    HasExtraStash = true;
                    Items.ExpandTo(24);
                    return true;
                case "tent_padlock":
                    if (HasPadlock) return false;
                    HasPadlock = true;
                    return true;
                case "tent_mattress":
                    if (HasMattress) return false;
                    HasMattress = true;
                    return true;
                default:
                    return false;
            }
        }

        public void SetStoredCashRaw(int amount)
        {
            StoredCash = amount > 0 ? amount : 0;
        }

        public bool DepositCash(WalletSystem wallet, int amount)
        {
            if (wallet == null || amount <= 0) return false;
            if (!wallet.TrySpend(amount, TransactionSource.Scavenge)) return false;
            StoredCash += amount;
            return true;
        }

        public bool WithdrawCash(WalletSystem wallet, int amount)
        {
            if (wallet == null || amount <= 0 || StoredCash < amount) return false;
            StoredCash -= amount;
            wallet.AddMoney(amount, TransactionSource.Scavenge);
            return true;
        }

        public int StealCashUpTo(int maxAmount)
        {
            if (maxAmount <= 0 || StoredCash <= 0) return 0;
            int effectiveCap = HasPadlock ? System.Math.Max(0, maxAmount / 5) : maxAmount;
            if (effectiveCap <= 0) return 0;
            int stolen = StoredCash < effectiveCap ? StoredCash : effectiveCap;
            StoredCash -= stolen;
            return stolen;
        }
    }
}
