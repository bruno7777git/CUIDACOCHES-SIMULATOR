using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Combat;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Hito7
{
    public class SaveV2MigrationTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _tempDir = Path.Combine(Path.GetTempPath(), "cuidacoches_v2_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        [Test]
        public void SaveManager_LoadsLegacyV1Json_RestoresInventoryTentAndDefaultsV2Fields()
        {
            string path = Path.Combine(_tempDir, "legacy_v1.json");
            const string legacyJson = "{\"saveVersion\":1,\"dayNumber\":4,\"walletCash\":123,\"tentStoredCash\":77,\"tentState\":1," +
                                     "\"inventoryItems\":[{\"itemId\":\"water\",\"count\":2}]," +
                                     "\"tentStashItems\":[{\"itemId\":\"pancho\",\"count\":1}]}";
            File.WriteAllText(path, legacyJson);
            var mgr = new SaveManager(path);

            Assert.IsTrue(mgr.TryLoad(out var loaded));
            Assert.AreEqual(2, loaded.saveVersion);
            Assert.AreEqual(4, loaded.dayNumber);
            Assert.AreEqual(123, loaded.walletCash);
            Assert.AreEqual(77, loaded.tentStoredCash);
            Assert.AreEqual(TentState.Damaged, loaded.tentState);
            Assert.AreEqual(1, loaded.inventoryItems.Count);
            Assert.AreEqual("water", loaded.inventoryItems[0].itemId);
            Assert.AreEqual(2, loaded.inventoryItems[0].count);
            Assert.AreEqual(1, loaded.tentStashItems.Count);
            Assert.AreEqual("pancho", loaded.tentStashItems[0].itemId);
            Assert.AreEqual(string.Empty, loaded.equippedMaskItemId);
            Assert.AreEqual(-1, loaded.activeWeaponHotbarIndex);
            Assert.IsNotNull(loaded.equippedGearIds);
            Assert.AreEqual(0, loaded.equippedGearIds.Count);
            Assert.IsNotNull(loaded.hiredWorkers);
            Assert.AreEqual(0, loaded.hiredWorkers.Count);
            Assert.AreEqual(0, loaded.wantedStars);
        }

        [Test]
        public void SaveManager_RoundTripV2_PreservesMaskWeaponAndStolenItems()
        {
            string path = Path.Combine(_tempDir, "slot_0.json");
            var mgr = new SaveManager(path);
            var data = new GameSaveData
            {
                equippedMaskItemId = "mask",
                activeWeaponHotbarIndex = 1,
                wantedStars = 2
            };
            data.equippedGearIds.Add("mask");
            data.inventoryItems.Add(new SavedItemStack { itemId = "stick", count = 1 });
            data.inventoryItems.Add(new SavedItemStack { itemId = "radio", count = 1 });
            data.hiredWorkers.Add(new SavedHiredWorker
            {
                workerId = "worker_1",
                assignedZoneId = "zona_1",
                personality = WorkerPersonality.Slacker,
                declaredCash = 30,
                skimmedCash = 5,
                loyalty = 10,
                slackingSuppressedUntilHour = 18f
            });

            Assert.IsTrue(mgr.Save(data));
            Assert.IsTrue(mgr.TryLoad(out var loaded));
            Assert.AreEqual(SaveManager.CurrentSaveVersion, loaded.saveVersion);
            Assert.AreEqual(2, loaded.saveVersion);
            Assert.AreEqual("mask", loaded.equippedMaskItemId);
            Assert.AreEqual(1, loaded.activeWeaponHotbarIndex);
            Assert.AreEqual(2, loaded.wantedStars);
            Assert.IsTrue(loaded.equippedGearIds.Contains("mask"));
            Assert.AreEqual("stick", loaded.inventoryItems[0].itemId);
            Assert.AreEqual("radio", loaded.inventoryItems[1].itemId);
            Assert.AreEqual(1, loaded.hiredWorkers.Count);
            Assert.AreEqual("worker_1", loaded.hiredWorkers[0].workerId);
            Assert.AreEqual(WorkerPersonality.Slacker, loaded.hiredWorkers[0].personality);
        }

        [Test]
        public void GameBootstrap_RestoreLoadedState_RestoresInventoryStashTentAndEquipment()
        {
            var playerGo = new GameObject("PlayerRestoreTest");
            var bootstrapGo = new GameObject("BootstrapRestoreTest");
            var water = ScriptableObject.CreateInstance<ItemSO>();
            water.Id = "water";
            water.MaxStack = 5;
            var mask = ScriptableObject.CreateInstance<ItemSO>();
            mask.Id = "mask";
            mask.Category = ItemCategory.Gear;
            mask.GearSlot = GearSlot.FaceMask;
            mask.MaxStack = 1;
            var stick = ScriptableObject.CreateInstance<WeaponSO>();
            stick.Id = "stick";
            stick.Category = ItemCategory.Weapon;
            stick.MaxStack = 1;
            try
            {
                var survival = playerGo.AddComponent<SurvivalRuntime>();
                survival.ConfigureRuntime(null, null, null);
                var bootstrap = bootstrapGo.AddComponent<GameBootstrap>();
                bootstrap.ConfigureHito3(survival);
                bootstrap.ConfigureHito5(null, null, null, new ItemSO[] { water, mask, stick });

                var data = new GameSaveData
                {
                    walletCash = 200,
                    tentStoredCash = 50,
                    tentState = TentState.Damaged,
                    equippedMaskItemId = "mask",
                    activeWeaponHotbarIndex = 2
                };
                data.inventoryItems.Add(new SavedItemStack { itemId = "water", count = 2 });
                data.inventoryItems.Add(new SavedItemStack { itemId = "mask", count = 1 });
                data.inventoryItems.Add(new SavedItemStack { itemId = "stick", count = 1 });
                data.tentStashItems.Add(new SavedItemStack { itemId = "water", count = 1 });

                Assert.IsTrue(bootstrap.RestoreLoadedState(data));
                Assert.AreEqual(200, bootstrap.Wallet.Balance);
                Assert.AreEqual(50, bootstrap.TentStash.StoredCash);
                Assert.AreEqual(1, bootstrap.TentStash.Items.GetCount("water"));
                Assert.AreEqual(2, survival.Inventory.GetCount("water"));
                Assert.AreEqual(1, survival.Inventory.GetCount("mask"));
                Assert.IsTrue(survival.Equipment.IsMasked);
                Assert.AreEqual("mask", survival.Equipment.EquippedMaskItemId);
                Assert.IsTrue(survival.Equipment.HasWeaponEquipped);
                Assert.AreEqual(2, survival.Equipment.SelectedSlotIndex);
                Assert.AreEqual("stick", survival.Equipment.GetEquippedWeapon().Id);
            }
            finally
            {
                Object.DestroyImmediate(bootstrapGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(mask);
                Object.DestroyImmediate(stick);
            }
        }
    }
}
