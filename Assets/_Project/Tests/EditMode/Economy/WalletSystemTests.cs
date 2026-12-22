using NUnit.Framework;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Tests.EditMode.Economy
{
    public class WalletSystemTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void AddMoney_IncreasesBalanceAndPublishesMoneyChangedEvent()
        {
            var wallet = new WalletSystem();
            MoneyChangedEvent evt = default;
            int calls = 0;
            EventBus.Subscribe<MoneyChangedEvent>(e => { evt = e; calls++; });

            wallet.AddMoney(35, TransactionSource.ParkingTip);

            Assert.AreEqual(35, wallet.Balance);
            Assert.AreEqual(1, calls);
            Assert.AreEqual(35, evt.NewBalance);
            Assert.AreEqual(35, evt.Delta);
            Assert.AreEqual(TransactionSource.ParkingTip, evt.Source);
        }

        [Test]
        public void TrySpend_FailsWithoutModifyingBalanceOrEmitting_WhenInsufficientFunds()
        {
            var wallet = new WalletSystem(35);
            int calls = 0;
            EventBus.Subscribe<MoneyChangedEvent>(_ => calls++);

            bool spent = wallet.TrySpend(50, TransactionSource.ShopPurchase);

            Assert.IsFalse(spent);
            Assert.AreEqual(35, wallet.Balance);
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void AddMoney_ZeroOrNegative_IsIgnoredSafely()
        {
            var wallet = new WalletSystem(20);
            int calls = 0;
            EventBus.Subscribe<MoneyChangedEvent>(_ => calls++);

            wallet.AddMoney(0, TransactionSource.ParkingTip);
            wallet.AddMoney(-15, TransactionSource.Gambling);

            Assert.AreEqual(20, wallet.Balance);
            Assert.AreEqual(0, calls);
        }
    }
}
