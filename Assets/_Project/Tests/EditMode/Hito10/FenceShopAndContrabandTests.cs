using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Tests.EditMode.Hito10
{
    public class FenceShopAndContrabandTests
    {
        private const string ItemsPath = "Assets/_Project/ScriptableObjects/Items/";
        private const string ShopsPath = "Assets/_Project/ScriptableObjects/Shops/";

        private static readonly string[] LootFiles =
        {
            "Item_Loot_Radio.asset",
            "Item_Loot_StereoPremium.asset",
            "Item_Loot_Watch.asset",
            "Item_Loot_Phone.asset",
            "Item_Loot_Wallet.asset"
        };

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void StolenLoot_IsMarkedIllegal_AndConfiscatedOnArrest()
        {
            var bag = new InventoryBag(12);
            for (int i = 0; i < LootFiles.Length; i++)
            {
                var item = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemsPath + LootFiles[i]);
                Assert.IsNotNull(item, "Falta asset " + LootFiles[i]);
                Assert.IsTrue(item.IsStolenGoods, item.Id + " debe ser IsStolenGoods");
                Assert.IsTrue(item.IsIllegal, item.Id + " debe ser IsIllegal para confiscarse en cacheo/arresto");
                Assert.GreaterOrEqual(item.MaxStack, 1);
                Assert.IsTrue(bag.TryAdd(item, 1));
            }

            Assert.AreEqual(LootFiles.Length, bag.CountIllegalItems());
            Assert.AreEqual(LootFiles.Length, bag.RemoveAllIllegalItems());
            Assert.AreEqual(0, bag.CountIllegalItems());
            Assert.AreEqual(0, bag.OccupiedSlots);

            var radio = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemsPath + "Item_Loot_Radio.asset");
            Assert.IsTrue(bag.TryAdd(radio, 1));
            var wallet = new WalletSystem(50);
            var handler = new QuickFineJailHandler(wallet, bag);
            var result = handler.HandleArrest(new ArrestContext("cop_1", ArrestReason.FriskContraband, CrimeType.IllegalPossession, 30));
            Assert.GreaterOrEqual(result.ConfiscatedCount, 1);
            Assert.AreEqual(0, bag.CountIllegalItems());
        }

        [Test]
        public void FenceShop_BuysStolenLootAndSellsLockpicksAndMasks()
        {
            var shop = AssetDatabase.LoadAssetAtPath<ShopInventorySO>(ShopsPath + "Shop_KioscoReducidor.asset");
            Assert.IsNotNull(shop);
            Assert.IsTrue(shop.AcceptsStolenGoods);
            Assert.AreEqual("kiosco_reducidor", shop.ShopId);
            Assert.IsNotNull(shop.Items);

            var lockpick = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemsPath + "Item_Lockpick.asset");
            var balaclava = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemsPath + "Item_Mask_Balaclava.asset");
            var bandana = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemsPath + "Item_Mask_Bandana.asset");
            var radio = AssetDatabase.LoadAssetAtPath<ItemSO>(ItemsPath + "Item_Loot_Radio.asset");
            Assert.IsNotNull(lockpick);
            Assert.IsNotNull(balaclava);
            Assert.IsNotNull(bandana);
            Assert.IsNotNull(radio);
            Assert.AreEqual(ItemCategory.Tool, lockpick.Category);
            Assert.AreEqual(GearSlot.FaceMask, balaclava.GearSlot);
            Assert.AreEqual(GearSlot.FaceMask, bandana.GearSlot);

            Assert.IsTrue(ContainsShopItem(shop, "item_lockpick"));
            Assert.IsTrue(ContainsShopItem(shop, balaclava.Id));
            Assert.IsTrue(ContainsShopItem(shop, bandana.Id));

            var fenceGo = new GameObject("FenceShopTest");
            try
            {
                var fence = fenceGo.AddComponent<ShopInteractable>();
                fence.Configure(shop, nightOnly: false);
                Assert.IsTrue(fence.CanInteract);

                var bag = new InventoryBag(10);
                var wallet = new WalletSystem(500);
                Assert.IsTrue(fence.TryBuyItem(lockpick, wallet, bag));
                Assert.AreEqual(1, bag.GetCount(lockpick.Id));
                Assert.IsTrue(fence.TryBuyItem(balaclava, wallet, bag));
                Assert.AreEqual(1, bag.GetCount(balaclava.Id));
                Assert.Less(wallet.Balance, 500);

                Assert.IsTrue(bag.TryAdd(radio, 1));
                int slot = bag.FindItemSlot(radio.Id);
                int balanceBefore = wallet.Balance;
                var moneyEvents = new List<MoneyChangedEvent>();
                EventBus.Subscribe<MoneyChangedEvent>(moneyEvents.Add);
                Assert.IsTrue(fence.TrySellAtSlot(slot, 1, wallet, bag));
                Assert.Greater(wallet.Balance, balanceBefore);
                Assert.Greater(moneyEvents.Count, 0);
                Assert.AreEqual(TransactionSource.FenceSale, moneyEvents[moneyEvents.Count - 1].Source);
                Assert.AreEqual(0, bag.GetCount(radio.Id));
                EventBus.Unsubscribe<MoneyChangedEvent>(moneyEvents.Add);

                var almacen = AssetDatabase.LoadAssetAtPath<ShopInventorySO>(ShopsPath + "Shop_Almacen.asset");
                Assert.IsNotNull(almacen);
                Assert.IsFalse(almacen.AcceptsStolenGoods);
                var normalGo = new GameObject("NormalShopTest");
                try
                {
                    var normal = normalGo.AddComponent<ShopInteractable>();
                    normal.Configure(almacen, nightOnly: false);
                    Assert.IsTrue(bag.TryAdd(radio, 1));
                    int normalSlot = bag.FindItemSlot(radio.Id);
                    Assert.IsFalse(normal.TrySellAtSlot(normalSlot, 1, wallet, bag));
                }
                finally
                {
                    Object.DestroyImmediate(normalGo);
                }
            }
            finally
            {
                Object.DestroyImmediate(fenceGo);
            }
        }

        private static bool ContainsShopItem(ShopInventorySO shop, string id)
        {
            for (int i = 0; i < shop.Items.Length; i++)
            {
                if (shop.Items[i] != null && shop.Items[i].Id == id) return true;
            }
            return false;
        }
    }
}
