using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Parking;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Hito10
{
    public class CarInteriorLootTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ItemSO MakeItem(string id, ItemCategory category, int sellValue = 20)
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = id;
            item.Category = category;
            item.MaxStack = 1;
            item.SellValue = sellValue;
            item.Price = sellValue;
            return item;
        }

        [Test]
        public void CarInterior_SupportsAllFourLootCombinations_AndBlocksDoubleLoot()
        {
            var walletItem = MakeItem("item_loot_wallet", ItemCategory.StolenLoot, 30);
            var radioItem = MakeItem("item_loot_radio", ItemCategory.StolenLoot, 40);
            try
            {
                var both = CarInteriorLootState.Generate("urbano", 0.1f, 0.1f);
                Assert.IsTrue(both.HasGloveboxLoot);
                Assert.IsTrue(both.HasRadio);
                Assert.IsNotNull(both.GloveboxItemId);
                Assert.AreEqual("item_loot_radio", both.RadioItemId);

                var bag = new InventoryBag(6);
                var wallet = new WalletSystem(0);
                var lootEvents = new System.Collections.Generic.List<CarLootedEvent>();
                EventBus.Subscribe<CarLootedEvent>(lootEvents.Add);

                var glove = both.TryLootGlovebox(bag, wallet, walletItem);
                Assert.IsTrue(glove.Success);
                Assert.Greater(glove.CashFound, 0);
                Assert.AreEqual(glove.CashFound, wallet.Balance);
                Assert.AreEqual(1, bag.GetCount("item_loot_wallet"));
                Assert.AreEqual(1, lootEvents.Count);
                Assert.IsTrue(lootEvents[0].LootedGlovebox);

                var gloveAgain = both.TryLootGlovebox(bag, wallet, walletItem);
                Assert.IsFalse(gloveAgain.Success);
                Assert.AreEqual(1, lootEvents.Count);

                var radio = both.TryLootRadio(bag, radioItem);
                Assert.IsTrue(radio.Success);
                Assert.AreEqual(1, bag.GetCount("item_loot_radio"));
                Assert.AreEqual(2, lootEvents.Count);
                Assert.IsTrue(lootEvents[1].LootedRadio);

                var radioAgain = both.TryLootRadio(bag, radioItem);
                Assert.IsFalse(radioAgain.Success);

                var onlyGlove = CarInteriorLootState.Generate("urbano", 0.1f, 0.99f);
                Assert.IsTrue(onlyGlove.HasGloveboxLoot);
                Assert.IsFalse(onlyGlove.HasRadio);
                Assert.IsFalse(onlyGlove.TryLootRadio(new InventoryBag(2), radioItem).Success);
                Assert.IsTrue(onlyGlove.TryLootGlovebox(new InventoryBag(2), new WalletSystem(0), walletItem).Success);

                var onlyRadio = CarInteriorLootState.Generate("urbano", 0.99f, 0.1f);
                Assert.IsFalse(onlyRadio.HasGloveboxLoot);
                Assert.IsTrue(onlyRadio.HasRadio);
                Assert.IsFalse(onlyRadio.TryLootGlovebox(new InventoryBag(2), new WalletSystem(0), walletItem).Success);
                Assert.IsTrue(onlyRadio.TryLootRadio(new InventoryBag(2), radioItem).Success);

                var none = CarInteriorLootState.Generate("urbano", 0.99f, 0.99f);
                Assert.IsFalse(none.HasGloveboxLoot);
                Assert.IsFalse(none.HasRadio);
                Assert.IsFalse(none.TryLootGlovebox(new InventoryBag(2), new WalletSystem(0), walletItem).Success);
                Assert.IsFalse(none.TryLootRadio(new InventoryBag(2), radioItem).Success);

                EventBus.Unsubscribe<CarLootedEvent>(lootEvents.Add);
            }
            finally
            {
                Object.DestroyImmediate(walletItem);
                Object.DestroyImmediate(radioItem);
            }
        }

        [Test]
        public void CarBreakIn_RequiresLockpickSelected_AndNeverActivatesDriving()
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = "cuadra_2";
            cfg.NeighborhoodId = "urbano";
            cfg.DefaultOwnerId = "Player";
            var zoneGo = new GameObject("Zone_BreakIn");
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(cfg, zoneGo.transform, 36f, new System.Collections.Generic.List<CurbSegmentDef>());
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.LengthMeters = 4.2f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            var carGo = new GameObject("CarBreakIn");
            var lockpickItem = MakeItem("item_lockpick", ItemCategory.Tool, 10);
            var junk = MakeItem("item_water", ItemCategory.Food, 5);
            var playerGo = new GameObject("PlayerBreakIn");
            try
            {
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                car.ForceWaitingForSpotForTest();
                var spot = zone.CurbSolver.EvaluateSpot(5f, veh.LengthMeters);
                Assert.IsTrue(spot.Fits);
                Assert.IsTrue(car.StartAutoPark(spot, null));
                car.TickAutoPark(10f);
                Assert.AreEqual(CarState.Parked, car.State);

                var bagNoPick = new InventoryBag(6);
                Assert.IsTrue(bagNoPick.TryAdd(junk, 1));
                var equipNoPick = new PlayerEquipmentState(bagNoPick);
                equipNoPick.SelectHotbarSlot(0);

                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(lockpickItem, 1));
                var equipment = new PlayerEquipmentState(bag);
                equipment.SelectHotbarSlot(0);
                Assert.IsTrue(equipment.IsLockpickActive);

                var controller = playerGo.AddComponent<VehicleBreakInController>();
                var minigame = playerGo.AddComponent<SimpleLockpickMinigame>();
                var valet = playerGo.AddComponent<ValetDriveController>();
                controller.Configure(minigame, valet);

                Assert.IsFalse(controller.CanStartBreakIn(car, equipNoPick));
                Assert.IsTrue(controller.CanStartBreakIn(car, equipment));
                Assert.IsFalse(valet.IsDriving);

                Assert.IsTrue(controller.TryStartBreakIn(car, equipment, new WalletSystem(0), bag));
                Assert.IsTrue(car.IsBeingLooted, "El auto queda pausado para despawn durante el saqueo");
                Assert.IsFalse(valet.IsDriving);

                var logic = minigame.Logic;
                for (int i = 0; i < 2; i++)
                {
                    int guard = 0;
                    while (!logic.PointerInGreenZone && guard++ < 10000) logic.Tick(0.01f);
                    Assert.IsTrue(minigame.TryStrikePin().Success);
                }

                Assert.IsTrue(controller.IsInInterior);
                Assert.IsNotNull(controller.CurrentLoot);
                Assert.IsTrue(car.IsBeingLooted);
                Assert.IsFalse(valet.IsDriving, "El robo de interior nunca debe activar conduccion");

                controller.ExitInterior();
                Assert.IsFalse(controller.IsInInterior);
                Assert.IsFalse(car.IsBeingLooted);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
                Object.DestroyImmediate(lockpickItem);
                Object.DestroyImmediate(junk);
            }
        }

        [Test]
        public void CarKeying_YieldsToLockpickWhenSelected()
        {
            var lockpick = MakeItem("item_lockpick", ItemCategory.Tool, 10);
            var bagWithLockpick = new InventoryBag(6);
            var playerGo = new GameObject("PlayerKeyingPriority");
            var keyableGo = new GameObject("KeyableTarget");
            try
            {
                Assert.IsTrue(bagWithLockpick.TryAdd(lockpick, 1));
                var equipment = new PlayerEquipmentState(bagWithLockpick);
                equipment.SelectHotbarSlot(0);
                Assert.IsTrue(equipment.IsLockpickActive);

                var keyable = keyableGo.AddComponent<CarKeyingInteractable>();
                keyable.Configure(null, null);
                var keying = playerGo.AddComponent<CarKeyingController>();
                keying.BindEquipment(equipment);

                Assert.IsFalse(keying.ApplyHold(keyable, true, 3f));
                Assert.IsFalse(keyable.IsScratched);

                var otherItem = MakeItem("item_water", ItemCategory.Food, 5);
                var bagOther = new InventoryBag(6);
                Assert.IsTrue(bagOther.TryAdd(otherItem, 1));
                var otherEquip = new PlayerEquipmentState(bagOther);
                otherEquip.SelectHotbarSlot(0);
                keying.BindEquipment(otherEquip);
                Assert.IsTrue(keying.ApplyHold(keyable, true, 3f));
                Assert.IsTrue(keyable.IsScratched);
                Object.DestroyImmediate(otherItem);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(keyableGo);
                Object.DestroyImmediate(lockpick);
            }
        }
    }
}
