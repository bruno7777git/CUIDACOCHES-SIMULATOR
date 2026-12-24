using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Tests.EditMode.Hito7
{
    public class ShopBuySellTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ItemSO MakeItem(string id, int price, int sellValue = 0, bool stolen = false, int maxStack = 5)
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = id;
            item.Price = price;
            item.SellValue = sellValue;
            item.IsStolenGoods = stolen;
            item.MaxStack = maxStack;
            return item;
        }

        private static ShopInteractable MakeShop(ShopInventorySO so)
        {
            var go = new GameObject("ShopTest");
            var shop = go.AddComponent<ShopInteractable>();
            shop.Configure(so);
            return shop;
        }

        [Test]
        public void Shop_BuyWhenBagFull_DoesNotDeductMoney()
        {
            var so = ScriptableObject.CreateInstance<ShopInventorySO>();
            var water = MakeItem("water", 15, maxStack: 1);
            var rock = MakeItem("rock", 1, maxStack: 5);
            so.Items = new[] { water };
            var shop = MakeShop(so);
            try
            {
                var wallet = new WalletSystem(100);
                var bag = new InventoryBag(1);
                Assert.IsTrue(bag.TryAdd(rock, 1));

                Assert.IsFalse(shop.TryBuyItem(water, wallet, bag));
                Assert.AreEqual(100, wallet.Balance);
                Assert.AreEqual(0, bag.GetCount("water"));
            }
            finally
            {
                Object.DestroyImmediate(shop.gameObject);
                Object.DestroyImmediate(so);
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(rock);
            }
        }

        [Test]
        public void Shop_BuyWithExactCashAfterDirtyMultiplierAndDiscount_Succeeds()
        {
            var so = ScriptableObject.CreateInstance<ShopInventorySO>();
            var item = MakeItem("empanada", 17, maxStack: 3);
            so.Items = new[] { item };
            so.DirtyPriceMultiplier = 1.25f;
            var shop = MakeShop(so);
            try
            {
                shop.ApplyTemporaryDiscount(0.9f, 10f);
                int price = shop.GetBuyPrice(item, isDirty: true);
                Assert.AreEqual(Mathf.RoundToInt(17 * 1.25f * 0.9f), price);
                Assert.AreEqual(19, price);

                var exactWallet = new WalletSystem(price);
                var bag = new InventoryBag(2);
                Assert.IsTrue(shop.TryBuyItem(item, exactWallet, bag, isDirty: true));
                Assert.AreEqual(0, exactWallet.Balance);
                Assert.AreEqual(1, bag.GetCount("empanada"));

                var shortWallet = new WalletSystem(price - 1);
                Assert.IsFalse(shop.TryBuyItem(item, shortWallet, bag, isDirty: true));
                Assert.AreEqual(price - 1, shortWallet.Balance);
            }
            finally
            {
                Object.DestroyImmediate(shop.gameObject);
                Object.DestroyImmediate(so);
                Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void Shop_SellStolenGoods_RejectedByNormalShop_AcceptedByFence()
        {
            var normalSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            normalSo.ShopId = "almacen_mala_fama";
            normalSo.AcceptsStolenGoods = false;
            var fenceSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            fenceSo.ShopId = "kiosco_reducidor";
            fenceSo.AcceptsStolenGoods = true;
            fenceSo.SellPriceMultiplier = 1f;
            var radio = MakeItem("radio", 100, sellValue: 60, stolen: true, maxStack: 1);
            var normal = MakeShop(normalSo);
            var fence = MakeShop(fenceSo);
            try
            {
                var bag = new InventoryBag(3);
                Assert.IsTrue(bag.TryAdd(radio, 1));
                var wallet = new WalletSystem(0);
                var soldEvents = new List<ItemSoldEvent>();
                var moneyEvents = new List<MoneyChangedEvent>();
                EventBus.Subscribe<ItemSoldEvent>(soldEvents.Add);
                EventBus.Subscribe<MoneyChangedEvent>(moneyEvents.Add);

                Assert.IsFalse(normal.TrySellAtSlot(0, 1, wallet, bag));
                Assert.AreEqual(1, bag.GetCount("radio"));
                Assert.AreEqual(0, wallet.Balance);
                Assert.AreEqual(0, soldEvents.Count);

                Assert.AreEqual(60, fence.GetSellPrice(radio));
                Assert.IsTrue(fence.TrySellAtSlot(0, 1, wallet, bag));
                Assert.AreEqual(0, bag.GetCount("radio"));
                Assert.AreEqual(60, wallet.Balance);
                Assert.AreEqual(1, soldEvents.Count);
                Assert.AreEqual("kiosco_reducidor", soldEvents[0].ShopId);
                Assert.AreEqual("radio", soldEvents[0].ItemId);
                Assert.AreEqual(1, soldEvents[0].Quantity);
                Assert.AreEqual(60, soldEvents[0].TotalRevenue);
                Assert.AreEqual(TransactionSource.FenceSale, moneyEvents[moneyEvents.Count - 1].Source);

                EventBus.Unsubscribe<ItemSoldEvent>(soldEvents.Add);
                EventBus.Unsubscribe<MoneyChangedEvent>(moneyEvents.Add);
            }
            finally
            {
                Object.DestroyImmediate(normal.gameObject);
                Object.DestroyImmediate(fence.gameObject);
                Object.DestroyImmediate(normalSo);
                Object.DestroyImmediate(fenceSo);
                Object.DestroyImmediate(radio);
            }
        }

        [Test]
        public void Shop_ItemWithoutSellValue_CannotBeSoldAndIsNotConsumed()
        {
            var so = ScriptableObject.CreateInstance<ShopInventorySO>();
            so.ShopId = "kiosco_reducidor";
            so.AcceptsStolenGoods = true;
            so.SellPriceMultiplier = 1f;
            var junk = MakeItem("junk", 50, sellValue: 0, stolen: true);
            var shop = MakeShop(so);
            try
            {
                var bag = new InventoryBag(2);
                Assert.IsTrue(bag.TryAdd(junk, 1));
                var wallet = new WalletSystem(0);

                Assert.AreEqual(0, shop.GetSellPrice(junk));
                Assert.IsFalse(shop.TrySellAtSlot(0, 1, wallet, bag));
                Assert.AreEqual(1, bag.GetCount("junk"));
                Assert.AreEqual(0, wallet.Balance);
            }
            finally
            {
                Object.DestroyImmediate(shop.gameObject);
                Object.DestroyImmediate(so);
                Object.DestroyImmediate(junk);
            }
        }

        [Test]
        public void Shop_SellAllStolen_SellsOnlyStolenItemsAndLeavesLegalItemsIntact()
        {
            var fenceSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            fenceSo.ShopId = "kiosco_reducidor";
            fenceSo.AcceptsStolenGoods = true;
            fenceSo.SellPriceMultiplier = 1f;
            var watch = MakeItem("watch", 50, sellValue: 40, stolen: true);
            var walletLoot = MakeItem("wallet", 30, sellValue: 25, stolen: true, maxStack: 1);
            var bread = MakeItem("bread", 10, sellValue: 5, stolen: false);
            var fence = MakeShop(fenceSo);
            try
            {
                var bag = new InventoryBag(4);
                Assert.IsTrue(bag.TryAdd(watch, 2));
                Assert.IsTrue(bag.TryAdd(bread, 1));
                Assert.IsTrue(bag.TryAdd(walletLoot, 1));
                var wallet = new WalletSystem(0);

                int soldCount = fence.TrySellAllStolen(wallet, bag);

                Assert.AreEqual(3, soldCount);
                Assert.AreEqual(0, bag.GetCount("watch"));
                Assert.AreEqual(0, bag.GetCount("wallet"));
                Assert.AreEqual(1, bag.GetCount("bread"));
                Assert.AreEqual(40 * 2 + 25, wallet.Balance);

                int soldAgain = fence.TrySellAllStolen(wallet, bag);
                Assert.AreEqual(0, soldAgain);
                Assert.AreEqual(105, wallet.Balance);
            }
            finally
            {
                Object.DestroyImmediate(fence.gameObject);
                Object.DestroyImmediate(fenceSo);
                Object.DestroyImmediate(watch);
                Object.DestroyImmediate(walletLoot);
                Object.DestroyImmediate(bread);
            }
        }
    }
}
