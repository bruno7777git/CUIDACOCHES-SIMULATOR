using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;

namespace Cuidacoches.Gameplay.Economy
{
    public sealed class WalletSystem
    {
        public int Balance { get; private set; }

        public WalletSystem(int initialBalance = 0)
        {
            Balance = initialBalance > 0 ? initialBalance : 0;
        }

        public void RestoreBalance(int balance)
        {
            Balance = balance > 0 ? balance : 0;
        }

        public void AddMoney(int amount, TransactionSource source)
        {
            if (amount <= 0) return;
            Balance += amount;
            EventBus.Publish(new MoneyChangedEvent(Balance, amount, source));
        }

        public bool TrySpend(int amount, TransactionSource source)
        {
            if (amount <= 0) return false;
            if (Balance < amount) return false;

            Balance -= amount;
            EventBus.Publish(new MoneyChangedEvent(Balance, -amount, source));
            return true;
        }
    }
}
