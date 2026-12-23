using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Tests.EditMode.Economy
{
    public class InventoryAndShopTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Shop_TryBuy_RejectsInsufficientFundsOrFullBag_WithoutChargingOrDuplicating()
        {
            var shopGo = new GameObject("Shop");
            var shopSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            var water = ScriptableObject.CreateInstance<ItemSO>();
            water.Id = "water"; water.Price = 15; water.MaxStack = 1;
            shopSo.ShopId = "almacen_mala_fama";
            shopSo.Items = new[] { water };

            try
            {
                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(shopSo);
                var wallet = new WalletSystem(20);
                var bag = new InventoryBag(1);

                // Valid purchase
                Assert.IsTrue(shop.TryBuyItem(water, wallet, bag));
                Assert.AreEqual(5, wallet.Balance);
                Assert.AreEqual(1, bag.GetCount("water"));

                // Insufficient funds -> fails cleanly
                Assert.IsFalse(shop.TryBuyItem(water, wallet, bag));
                Assert.AreEqual(5, wallet.Balance);
                Assert.AreEqual(1, bag.GetCount("water"));

                // Enough money but full bag -> fails cleanly without charging (Review Focus #3)
                wallet.AddMoney(100, Cuidacoches.Core.Types.TransactionSource.ParkingTip);
                Assert.IsFalse(shop.TryBuyItem(water, wallet, bag));
                Assert.AreEqual(105, wallet.Balance);
                Assert.AreEqual(1, bag.GetCount("water"));
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
                Object.DestroyImmediate(shopSo);
                Object.DestroyImmediate(water);
            }
        }

        [Test]
        public void InventoryBag_CountsIllegalItemsCorrectly()
        {
            var legal = ScriptableObject.CreateInstance<ItemSO>();
            legal.Id = "water"; legal.IsIllegal = false; legal.MaxStack = 5;
            var illegal = ScriptableObject.CreateInstance<ItemSO>();
            illegal.Id = "stimulant"; illegal.IsIllegal = true; illegal.MaxStack = 5;
            try
            {
                var bag = new InventoryBag(4);
                Assert.IsTrue(bag.TryAdd(legal, 2));
                Assert.IsTrue(bag.TryAdd(illegal, 3));
                Assert.AreEqual(3, bag.CountIllegalItems());
            }
            finally
            {
                Object.DestroyImmediate(legal);
                Object.DestroyImmediate(illegal);
            }
        }
    }
}
