using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Vehicles
{
    public class PoorVehiclesAndSaveTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "cuidacoches_hito5_test_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir)) Directory.Delete(_tempDir, true);
        }

        private static PlayerVehicleSO MakeVehicle(PoorVehicleType type, float maxSpeed, int storage, bool usesFuel, float failChance = 0f, float burn = 0f)
        {
            var v = ScriptableObject.CreateInstance<PlayerVehicleSO>();
            v.Id = "test_" + type;
            v.VehicleType = type;
            v.MaxSpeed = maxSpeed;
            v.StorageSlots = storage;
            v.UsesFuel = usesFuel;
            v.FailStartChance = failChance;
            v.FuelBurnPerSecond = burn;
            return v;
        }

        [Test]
        public void MotoWithoutFuel_DoesNotMoveAndDoesNotProduceNaN()
        {
            var moto = MakeVehicle(PoorVehicleType.Moped, 9f, 0, true, 0f, 0.01f);
            try
            {
                var state = new PoorVehicleState(moto, fuel01: 0f);
                Assert.IsFalse(state.TryStartKick(null));
                float speed = state.Step(1f, 1f);
                Assert.AreEqual(0f, speed, 0.0001f);
                Assert.AreEqual(0f, state.CurrentSpeed, 0.0001f);
                Assert.IsFalse(float.IsNaN(state.Fuel01));
                Assert.IsFalse(float.IsNaN(speed));
                Assert.AreEqual(0f, state.Fuel01, 0.0001f);
            }
            finally
            {
                Object.DestroyImmediate(moto);
            }
        }

        [Test]
        public void Moto_RefillWithFuelCanConsumesItemFillsTankAndBurnsFuel()
        {
            var moto = MakeVehicle(PoorVehicleType.Moped, 9f, 0, true, 0.2f, 0.01f);
            var fuelCan = ScriptableObject.CreateInstance<ItemSO>();
            fuelCan.Id = "fuel_can";
            fuelCan.MaxStack = 2;
            try
            {
                var state = new PoorVehicleState(moto, fuel01: 0f);
                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(fuelCan, 1));
                Assert.AreEqual(1, bag.GetCount("fuel_can"));

                Assert.IsTrue(state.RefillWithFuelCan(bag, fuelCan));
                Assert.AreEqual(0, bag.GetCount("fuel_can"));
                Assert.AreEqual(1f, state.Fuel01, 0.001f);

                var rng = new System.Random(42);
                bool started = state.TryStartKick(rng);
                if (!started) started = state.TryStartKick(rng);
                Assert.IsTrue(started);
                float speed = state.Step(1f, 1f);
                Assert.Greater(speed, 0f);
                Assert.Less(state.Fuel01, 1f);
            }
            finally
            {
                Object.DestroyImmediate(fuelCan);
                Object.DestroyImmediate(moto);
            }
        }

        [Test]
        public void Cart_TrunkPersistsItemsAndAccumulatesDrift()
        {
            var cart = MakeVehicle(PoorVehicleType.ShoppingCart, 2.5f, 4, false);
            var water = ScriptableObject.CreateInstance<ItemSO>();
            water.Id = "water";
            water.MaxStack = 5;
            try
            {
                var state = new PoorVehicleState(cart);
                Assert.IsNotNull(state.Trunk);
                Assert.IsTrue(state.Trunk.TryAdd(water, 2));
                Assert.AreEqual(2, state.Trunk.GetCount("water"));

                float speed = state.Step(1f, 1f);
                Assert.Greater(speed, 0f);
                Assert.AreNotEqual(0f, state.LateralDrift);

                var save = new GameSaveData();
                var savedVehicle = new SavedPoorVehicle
                {
                    vehicleId = "poor_cart",
                    vehicleType = PoorVehicleType.ShoppingCart,
                    posX = 1f,
                    posY = 0f,
                    posZ = 2f,
                    fuel01 = 1f
                };
                savedVehicle.trunkItems.Add(new SavedItemStack { itemId = "water", count = 2 });
                save.ownedVehicles.Add(savedVehicle);

                string path = Path.Combine(_tempDir, "cart.json");
                var mgr = new SaveManager(path);
                Assert.IsTrue(mgr.Save(save));
                Assert.IsTrue(mgr.TryLoad(out var loaded));
                Assert.AreEqual(1, loaded.ownedVehicles.Count);
                Assert.AreEqual("poor_cart", loaded.ownedVehicles[0].vehicleId);
                Assert.AreEqual(PoorVehicleType.ShoppingCart, loaded.ownedVehicles[0].vehicleType);
                Assert.AreEqual(1, loaded.ownedVehicles[0].trunkItems.Count);
                Assert.AreEqual("water", loaded.ownedVehicles[0].trunkItems[0].itemId);
                Assert.AreEqual(2, loaded.ownedVehicles[0].trunkItems[0].count);
            }
            finally
            {
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(cart);
            }
        }

        [Test]
        public void Cart_DoesNotDriftAtRestAndDriftFollowsDirection()
        {
            var cart = MakeVehicle(PoorVehicleType.ShoppingCart, 2.5f, 4, false);
            try
            {
                var state = new PoorVehicleState(cart);
                Assert.AreEqual(0f, state.Step(1f, 0f), 0.001f);
                Assert.AreEqual(0f, state.LateralDrift, 0.001f);

                Assert.Greater(state.Step(1f, 1f), 0f);
                Assert.Greater(state.LateralDrift, 0f);

                state.Step(1f, -0.2f);
                Assert.Less(state.LateralDrift, 0f);
            }
            finally
            {
                Object.DestroyImmediate(cart);
            }
        }

        [Test]
        public void RestoreTrunkItems_DoesNotWipeExistingTrunkWhenSavedDoesNotFit()
        {
            var cart = MakeVehicle(PoorVehicleType.ShoppingCart, 2.5f, 2, false);
            var water = ScriptableObject.CreateInstance<ItemSO>();
            water.Id = "water";
            water.MaxStack = 2;
            try
            {
                var state = new PoorVehicleState(cart);
                Assert.IsTrue(state.Trunk.TryAdd(water, 1));

                var tooBig = new List<SavedItemStack> { new SavedItemStack { itemId = "water", count = 5 } };
                state.RestoreTrunkItems(tooBig, id => id == "water" ? water : null);
                Assert.AreEqual(1, state.Trunk.GetCount("water"));

                var fits = new List<SavedItemStack> { new SavedItemStack { itemId = "water", count = 2 } };
                state.RestoreTrunkItems(fits, id => id == "water" ? water : null);
                Assert.AreEqual(2, state.Trunk.GetCount("water"));
            }
            finally
            {
                Object.DestroyImmediate(water);
                Object.DestroyImmediate(cart);
            }
        }

        [Test]
        public void VehicleOwnership_DefaultsToOwnedAndCanBeMarkedUnowned()
        {
            var cart = MakeVehicle(PoorVehicleType.ShoppingCart, 2.5f, 4, false);
            var go = new GameObject("Vehicle");
            try
            {
                var ctrl = go.AddComponent<PlayerPoorVehicleController>();
                ctrl.Configure(cart);
                Assert.IsTrue(ctrl.IsOwned);
                ctrl.SetOwned(false);
                Assert.IsFalse(ctrl.IsOwned);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cart);
            }
        }

        [Test]
        public void Skateboard_TripsAfterSustainedRoughTerrainAndBikeNeedsNoFuel()
        {
            var skate = MakeVehicle(PoorVehicleType.Skateboard, 5f, 0, false);
            var bike = MakeVehicle(PoorVehicleType.Bike, 6f, 0, false);
            try
            {
                var skateState = new PoorVehicleState(skate);
                Assert.Greater(skateState.Step(0.6f, 1f, onRoughTerrain: true), 0f);
                Assert.IsFalse(skateState.TrippedThisStep);
                Assert.AreEqual(0f, skateState.Step(0.7f, 1f, onRoughTerrain: true), 0.0001f);
                Assert.IsTrue(skateState.TrippedThisStep);

                var bikeState = new PoorVehicleState(bike);
                Assert.IsFalse(bikeState.UsesFuel);
                Assert.AreEqual(1f, bikeState.Fuel01, 0.001f);
                Assert.Greater(bikeState.Step(1f, 1f), 0f);
            }
            finally
            {
                Object.DestroyImmediate(skate);
                Object.DestroyImmediate(bike);
            }
        }

        [Test]
        public void Mount_KeepsCameraLookEnabledWhileMovementIsLocked()
        {
            var cart = MakeVehicle(PoorVehicleType.ShoppingCart, 2.5f, 4, false);
            var playerGo = new GameObject("Player");
            var vehicleGo = new GameObject("Vehicle");
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<Cuidacoches.Gameplay.Player.FirstPersonController>();
                var controller = vehicleGo.AddComponent<PlayerPoorVehicleController>();
                controller.Configure(cart);

                controller.Mount(playerGo.transform);

                Assert.IsTrue(controller.IsMounted);
                Assert.IsTrue(fps.IsMovementLocked);
                Assert.IsTrue(fps.IsLookWhileLockedEnabled);
                Assert.AreEqual(CursorLockMode.Locked, Cursor.lockState);

                controller.Dismount();

                Assert.IsFalse(controller.IsMounted);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsFalse(fps.IsLookWhileLockedEnabled);
            }
            finally
            {
                Object.DestroyImmediate(vehicleGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cart);
            }
        }

        [Test]
        public void SaveRoundTrip_PreservesTimeBlockWeatherAndOwnedVehicles()
        {
            string path = Path.Combine(_tempDir, "full.json");
            var mgr = new SaveManager(path);
            var data = new GameSaveData
            {
                dayNumber = 6,
                currentHour = 21.5f,
                timeBlock = TimeBlock.Night,
                weatherType = WeatherType.Rain,
                walletCash = 333
            };
            var veh = new SavedPoorVehicle
            {
                vehicleId = "poor_moto",
                vehicleType = PoorVehicleType.Moped,
                posX = 3f,
                posY = 0.1f,
                posZ = -4f,
                fuel01 = 0.42f
            };
            veh.trunkItems.Add(new SavedItemStack { itemId = "fuel_can", count = 1 });
            data.ownedVehicles.Add(veh);

            Assert.IsTrue(mgr.Save(data));
            Assert.IsTrue(mgr.TryLoad(out var loaded));
            Assert.AreEqual(SaveManager.CurrentSaveVersion, loaded.saveVersion);
            Assert.AreEqual(6, loaded.dayNumber);
            Assert.AreEqual(21.5f, loaded.currentHour, 0.001f);
            Assert.AreEqual(TimeBlock.Night, loaded.timeBlock);
            Assert.AreEqual(WeatherType.Rain, loaded.weatherType);
            Assert.AreEqual(1, loaded.ownedVehicles.Count);
            Assert.AreEqual("poor_moto", loaded.ownedVehicles[0].vehicleId);
            Assert.AreEqual(0.42f, loaded.ownedVehicles[0].fuel01, 0.001f);
            Assert.AreEqual(1, loaded.ownedVehicles[0].trunkItems.Count);
        }

        [Test]
        public void LegacyHito4Json_LoadsWithDefaultTimeWeatherAndEmptyVehicles()
        {
            string legacyJson = "{\"saveVersion\":1,\"dayNumber\":2,\"walletCash\":10}";
            var loaded = JsonUtility.FromJson<GameSaveData>(legacyJson);
            Assert.AreEqual(2, loaded.dayNumber);
            Assert.AreEqual(10, loaded.walletCash);
            Assert.AreEqual(7f, loaded.currentHour, 0.01f);
            Assert.AreEqual(TimeBlock.Morning, loaded.timeBlock);
            Assert.AreEqual(WeatherType.Clear, loaded.weatherType);
            Assert.IsNotNull(loaded.ownedVehicles);
            Assert.AreEqual(0, loaded.ownedVehicles.Count);
        }
    }
}
