using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.Camp
{
    public sealed class TentStash
    {
        public int StoredCash { get; private set; }
        public InventoryBag Items { get; } = new InventoryBag(12);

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
            int stolen = StoredCash < maxAmount ? StoredCash : maxAmount;
            StoredCash -= stolen;
            return stolen;
        }
    }
}
