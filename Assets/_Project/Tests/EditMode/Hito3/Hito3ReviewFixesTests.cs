using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Hito3
{
    public class Hito3ReviewFixesTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        // Critical #1, #3, #4: ShopQuickBuyHandler gates SurvivalRuntime hotbar & Esc pause, and auto-binds cleanly
        [Test]
        public void Finding1_3_4_ShopOpen_SuppressesPauseAndHotbarConsume_AndClosesCleanly()
        {
            var go = new GameObject("Player");
            var shopGo = new GameObject("Shop");
            var shopSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            var item = ScriptableObject.CreateInstance<ConsumableItemSO>();
            item.Id = "water"; item.Price = 15; item.MaxStack = 5;
            shopSo.ShopId = "almacen_mala_fama";
            shopSo.Items = new ItemSO[] { item };

            try
            {
                go.AddComponent<CharacterController>();
                var fps = go.AddComponent<FirstPersonController>();
                var surv = go.AddComponent<SurvivalRuntime>();
                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(shopSo);
                var handler = go.AddComponent<ShopQuickBuyHandler>();
                handler.ConfigureRuntime(shop, new WalletSystem(50), surv, fps, null);

                EventBus.Publish(new ShopToggledEvent(true, "almacen_mala_fama"));
                Assert.IsTrue(handler.IsOpen);
                Assert.IsTrue(fps.IsPauseSuppressed);
                Assert.IsTrue(surv.IsHotbarSuppressed);

                handler.CloseShop();
                Assert.IsFalse(handler.IsOpen);
                Assert.IsFalse(fps.IsPauseSuppressed);
                Assert.IsFalse(surv.IsHotbarSuppressed);
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(shopSo);
                Object.DestroyImmediate(item);
            }
        }

        // Critical #5: ShopQuickBuyHandler supports all 7 items in Shop_Almacen (including Item_FuelCan)
        [Test]
        public void Finding5_Shop_CanBuy7thItem_FuelCan()
        {
            var shopSo = AssetDatabase.LoadAssetAtPath<ShopInventorySO>("Assets/_Project/ScriptableObjects/Shops/Shop_Almacen.asset");
            Assert.IsNotNull(shopSo);
            Assert.AreEqual(7, shopSo.Items.Length);

            var shopGo = new GameObject("Shop");
            try
            {
                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(shopSo);
                var wallet = new WalletSystem(100);
                var bag = new InventoryBag(6);
                var fuel = shopSo.Items[6];
                Assert.AreEqual("fuel_can", fuel.Id);
                Assert.IsTrue(shop.TryBuyItem(fuel, wallet, bag));
                Assert.AreEqual(1, bag.GetCount("fuel_can"));
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
            }
        }

        // Important #6: SaveManager rejects future saveVersion > CurrentSaveVersion and writes atomically
        [Test]
        public void Finding6_SaveManager_RejectsFutureVersion_AndNeverLeavesTempFile()
        {
            string dir = Path.Combine(Path.GetTempPath(), "cc_fix_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string path = Path.Combine(dir, "slot_0.json");
                var mgr = new SaveManager(path);
                Assert.IsTrue(mgr.Save(new GameSaveData { dayNumber = 3 }));
                Assert.IsFalse(File.Exists(path + ".tmp"));

                File.WriteAllText(path, "{\"saveVersion\": 99, \"dayNumber\": 3}");
                Assert.IsFalse(mgr.TryLoad(out _));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        // Important #10: ShopInteractable rejects items NOT in its catalog
        [Test]
        public void Finding10_Shop_RejectsForeignItemNotInCatalog()
        {
            var shopGo = new GameObject("Shop");
            var shopSo = ScriptableObject.CreateInstance<ShopInventorySO>();
            var allowed = ScriptableObject.CreateInstance<ItemSO>();
            allowed.Id = "water"; allowed.Price = 10; allowed.MaxStack = 5;
            var foreign = ScriptableObject.CreateInstance<ItemSO>();
            foreign.Id = "stimulant"; foreign.Price = 10; foreign.MaxStack = 5;
            shopSo.Items = new[] { allowed };

            try
            {
                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(shopSo);
                var wallet = new WalletSystem(100);
                var bag = new InventoryBag(6);
                Assert.IsFalse(shop.TryBuyItem(foreign, wallet, bag));
                Assert.AreEqual(100, wallet.Balance);
                Assert.AreEqual(0, bag.GetCount("stimulant"));
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
                Object.DestroyImmediate(shopSo);
                Object.DestroyImmediate(allowed);
                Object.DestroyImmediate(foreign);
            }
        }

        // Important #10b: Item_Coat exists
        [Test]
        public void Finding10b_ItemCoatAsset_Exists()
        {
            var coat = AssetDatabase.LoadAssetAtPath<ItemSO>("Assets/_Project/ScriptableObjects/Items/Item_Coat.asset");
            Assert.IsNotNull(coat);
            Assert.AreEqual(GearSlot.Coat, coat.GearSlot);
        }
    }
}
