using System.Collections.Generic;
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

namespace Cuidacoches.Tests.EditMode.Crime
{
    public class MinigamesFixesTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ItemSO MakeLockpickItem()
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = "item_lockpick";
            item.Category = ItemCategory.Tool;
            item.MaxStack = 5;
            item.Price = 10;
            item.SellValue = 5;
            return item;
        }

        [Test]
        public void Lockpick_AllowsImmediateStrikeNextFrame_AndPreventsDoubleFireSameFrame()
        {
            var go = new GameObject("LockpickImmediateTest");
            try
            {
                var minigame = go.AddComponent<SimpleLockpickMinigame>();
                int strikes = 0;
                minigame.OnStrikeResolved += _ => strikes++;
                minigame.StartLockpick("car_fast", null, null);

                int openedFrame = Time.frameCount;

                // En el mismo frame de apertura se ignora para evitar click residual
                Assert.IsFalse(minigame.ProcessFrameInput(strikePressed: true, cancelPressed: false, openedFrame));
                Assert.AreEqual(0, strikes);

                // En el frame siguiente responde inmediatamente sin esperas
                Assert.IsTrue(minigame.ProcessFrameInput(strikePressed: true, cancelPressed: false, openedFrame + 1));
                Assert.AreEqual(1, strikes);

                // Segundo intento en el mismo frame (p. ej. action + fallback) no dispara doble
                Assert.IsFalse(minigame.ProcessFrameInput(strikePressed: true, cancelPressed: false, openedFrame + 1));
                Assert.AreEqual(1, strikes);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Lockpick_LocksAndRestoresFirstPersonControllerState()
        {
            var playerGo = new GameObject("PlayerLockpickLock");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var minigame = playerGo.AddComponent<SimpleLockpickMinigame>();
            try
            {
                fps.SetMovementLocked(false);
                fps.SetPauseSuppressed(false);

                minigame.StartLockpick("car_lock", null, null);
                Assert.IsTrue(fps.IsMovementLocked);
                Assert.IsTrue(fps.IsPauseSuppressed);

                minigame.CancelLockpick();
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsFalse(fps.IsPauseSuppressed);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
            }
        }

        [Test]
        public void LockpickLogic_RandomizeNextPinZone_AndStartFromPosition_BehaveCorrectly()
        {
            var logic = new LockpickMinigameLogic(2, LockpickMinigameLogic.UrbanGreenZoneWidth01, 0.9f);
            Assert.AreEqual(0.5f, logic.GreenZoneCenter01, 0.001f);
            Assert.AreEqual(0f, logic.Pointer01, 0.001f);

            logic.RandomizeNextPinZone(0f);
            Assert.GreaterOrEqual(logic.GreenZoneCenter01, LockpickMinigameLogic.MinRandomZoneCenter01 - 0.001f);
            Assert.LessOrEqual(logic.GreenZoneCenter01, LockpickMinigameLogic.MaxRandomZoneCenter01 + 0.001f);

            logic.RandomizeNextPinZone(1f);
            Assert.GreaterOrEqual(logic.GreenZoneCenter01, LockpickMinigameLogic.MinRandomZoneCenter01 - 0.001f);
            Assert.LessOrEqual(logic.GreenZoneCenter01, LockpickMinigameLogic.MaxRandomZoneCenter01 + 0.001f);

            logic.SetGreenZoneCenter(0.5f);
            logic.StartFromPosition(0.25f);
            Assert.AreEqual(0.25f, logic.Pointer01, 0.001f);
            Assert.AreEqual(1f, logic.PointerDirection, 0.001f);

            logic.StartFromPosition(0.75f);
            Assert.AreEqual(0.75f, logic.Pointer01, 0.001f);
            Assert.AreEqual(-1f, logic.PointerDirection, 0.001f);
        }

        [Test]
        public void VehicleBreakIn_CancelLockpick_ReleasesCarIsBeingLootedAndRestoresState()
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = "cuadra_cancel";
            cfg.NeighborhoodId = "urbano";
            cfg.DefaultOwnerId = "Player";
            var zoneGo = new GameObject("Zone_Cancel");
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(cfg, zoneGo.transform, 36f, new List<CurbSegmentDef>());
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.LengthMeters = 4.2f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            var carGo = new GameObject("CarCancel");
            var playerGo = new GameObject("PlayerCancel");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var lockpickItem = MakeLockpickItem();

            try
            {
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                car.ForceWaitingForSpotForTest();
                var spot = zone.CurbSolver.EvaluateSpot(6f, veh.LengthMeters);
                Assert.IsTrue(car.StartAutoPark(spot, null));
                car.TickAutoPark(10f);
                Assert.AreEqual(CarState.Parked, car.State);

                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(lockpickItem, 1));
                var equip = new PlayerEquipmentState(bag);
                equip.SelectHotbarSlot(0);

                var minigame = playerGo.AddComponent<SimpleLockpickMinigame>();
                var controller = playerGo.AddComponent<VehicleBreakInController>();
                controller.Configure(minigame);

                Assert.IsTrue(controller.TryStartBreakIn(car, equip, new WalletSystem(0), bag));
                Assert.IsTrue(controller.IsLockpicking);
                Assert.IsTrue(car.IsBeingLooted);
                Assert.IsTrue(fps.IsMovementLocked);

                minigame.CancelLockpick();

                Assert.IsFalse(controller.IsLockpicking);
                Assert.IsFalse(controller.IsInInterior);
                Assert.IsFalse(car.IsBeingLooted);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsFalse(fps.IsPauseSuppressed);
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
            }
        }

        [Test]
        public void WindshieldCleaner_ForceCancelWithDestroyedCar_RestoresControlAndClearsState()
        {
            var playerGo = new GameObject("PlayerCleaner");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var carGo = new GameObject("TrafficCarToDestroy");
            var cleanerGo = new GameObject("CleanerController");

            try
            {
                var cleaner = cleanerGo.AddComponent<WindshieldCleaner>();
                cleaner.ConfigureRuntime(fps, new WalletSystem(0), null);
                var zone = carGo.AddComponent<WindshieldZone>();
                zone.Configure("traffic_destroy", isAtTrafficLight: true, tipAmount: 15, dirtRenderer: null);

                cleaner.BeginCleaning(zone);
                Assert.IsTrue(cleaner.IsCleaning);
                Assert.IsFalse(fps.enabled);

                Object.DestroyImmediate(carGo);
                carGo = null;

                cleaner.ForceCancel(honk: false);
                Assert.IsFalse(cleaner.IsCleaning);
                Assert.IsTrue(fps.enabled);
                Assert.IsFalse(fps.IsMovementLocked);
            }
            finally
            {
                Object.DestroyImmediate(cleanerGo);
                if (carGo != null) Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(playerGo);
            }
        }

        [Test]
        public void ParkingGuideController_AbortGuiding_RestoresFlagsAndCancelsCar()
        {
            var zoneGo = new GameObject("ZoneGuideCancel");
            var carGo = new GameObject("CarGuideCancel");
            var guideGo = new GameObject("GuidePlayer");
            guideGo.AddComponent<CharacterController>();
            var fps = guideGo.AddComponent<FirstPersonController>();
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact";
            veh.LengthMeters = 3.6f;
            veh.WidthMeters = 1.7f;
            veh.BaseTipAmount = 20;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal";
            drv.ReverseSpeed = 2f;
            drv.BrakeDelaySeconds = 0.15f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                Assert.IsTrue(car.AssignParkingSpot(spot));
                car.ForceBeginGuidedReverseForTest();

                var guide = guideGo.AddComponent<ParkingGuideController>();
                guide.ConfigureRuntime(zone, new WalletSystem(0), null, null, null, null, fps);
                guide.BeginGuiding(car);

                Assert.IsTrue(guide.IsGuiding);
                Assert.IsTrue(fps.IsJumpSuppressed);
                Assert.IsTrue(fps.IsPauseSuppressed);

                guide.AbortGuiding();

                Assert.IsFalse(guide.IsGuiding);
                Assert.IsNull(guide.ActiveCar);
                Assert.IsFalse(fps.IsJumpSuppressed);
                Assert.IsFalse(fps.IsPauseSuppressed);
                Assert.AreEqual(CarState.Leaving, car.State);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(guideGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void FirstPersonController_SuppressPauseForCurrentFrame_OnlyBlocksCurrentFrame()
        {
            var playerGo = new GameObject("PlayerPauseSuppress");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            try
            {
                int frame = Time.frameCount;
                Assert.IsFalse(fps.IsPauseSuppressedForFrame(frame));

                fps.SuppressPauseForCurrentFrame();
                Assert.IsTrue(fps.IsPauseSuppressedForFrame(frame));
                Assert.IsFalse(fps.IsPauseSuppressedForFrame(frame + 1));
                Assert.IsFalse(fps.IsPauseSuppressed);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
            }
        }

        [Test]
        public void LockpickLogic_RandomizeNextPinZoneAhead_PlacesZoneAheadOrFlipsDirection()
        {
            var logic = new LockpickMinigameLogic(2, LockpickMinigameLogic.UrbanGreenZoneWidth01, 0.9f);
            logic.SetGreenZoneCenter(0.5f);
            logic.StartFromPosition(0.45f);
            Assert.AreEqual(1f, logic.PointerDirection, 0.001f);

            logic.RandomizeNextPinZoneAhead(0.5f);
            Assert.IsFalse(logic.PointerInGreenZone);
            Assert.Greater(logic.GreenZoneCenter01, logic.Pointer01);
            Assert.AreEqual(1f, logic.PointerDirection, 0.001f);
            Assert.GreaterOrEqual(logic.GreenZoneCenter01, LockpickMinigameLogic.MinRandomZoneCenter01 - 0.001f);
            Assert.LessOrEqual(logic.GreenZoneCenter01, LockpickMinigameLogic.MaxRandomZoneCenter01 + 0.001f);

            // Desde el lado derecho moviendose a la derecha: invierte direccion hacia la nueva zona
            logic.StartFromPosition(0.2f);
            while (logic.Pointer01 < 0.72f) logic.Tick(0.01f);
            Assert.AreEqual(1f, logic.PointerDirection, 0.001f);

            logic.RandomizeNextPinZoneAhead(0.5f);
            Assert.IsFalse(logic.PointerInGreenZone);
            Assert.Less(logic.GreenZoneCenter01, logic.Pointer01);
            Assert.AreEqual(-1f, logic.PointerDirection, 0.001f);
        }

        [Test]
        public void Lockpick_PrisonEnteredEvent_CancelsActiveLockpickAndClearsActiveInstance()
        {
            var playerGo = new GameObject("PlayerLockpickPrison");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var minigame = playerGo.AddComponent<SimpleLockpickMinigame>();
            try
            {
                minigame.StartLockpick("car_prison", null, null);
                Assert.IsTrue(minigame.IsActive);
                Assert.AreSame(minigame, SimpleLockpickMinigame.ActiveInstance);

                EventBus.Publish(new PrisonEnteredEvent(ArrestReason.WitnessedCrime, 50, 30f));

                Assert.IsFalse(minigame.IsActive);
                Assert.IsNull(SimpleLockpickMinigame.ActiveInstance);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsFalse(fps.IsPauseSuppressed);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
            }
        }

        [Test]
        public void VehicleBreakIn_PrisonEnteredEvent_ReleasesCarAndCancelsLockpick()
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = "cuadra_prison";
            cfg.NeighborhoodId = "urbano";
            cfg.DefaultOwnerId = "Player";
            var zoneGo = new GameObject("Zone_Prison");
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(cfg, zoneGo.transform, 36f, new List<CurbSegmentDef>());
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.LengthMeters = 4.2f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            var carGo = new GameObject("CarPrison");
            var playerGo = new GameObject("PlayerBreakInPrison");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var lockpickItem = MakeLockpickItem();

            try
            {
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                car.ForceWaitingForSpotForTest();
                var spot = zone.CurbSolver.EvaluateSpot(6f, veh.LengthMeters);
                Assert.IsTrue(car.StartAutoPark(spot, null));
                car.TickAutoPark(10f);

                var bag = new InventoryBag(6);
                Assert.IsTrue(bag.TryAdd(lockpickItem, 1));
                var equip = new PlayerEquipmentState(bag);
                equip.SelectHotbarSlot(0);

                var minigame = playerGo.AddComponent<SimpleLockpickMinigame>();
                var controller = playerGo.AddComponent<VehicleBreakInController>();
                controller.Configure(minigame);

                Assert.IsTrue(controller.TryStartBreakIn(car, equip, new WalletSystem(0), bag));
                Assert.IsTrue(controller.IsLockpicking);
                Assert.IsTrue(car.IsBeingLooted);
                Assert.AreSame(minigame, SimpleLockpickMinigame.ActiveInstance);

                EventBus.Publish(new PrisonEnteredEvent(ArrestReason.WitnessedCrime, 50, 30f));

                Assert.IsFalse(controller.IsLockpicking);
                Assert.IsFalse(controller.IsInInterior);
                Assert.IsFalse(car.IsBeingLooted);
                Assert.IsFalse(minigame.IsActive);
                Assert.IsNull(SimpleLockpickMinigame.ActiveInstance);
                Assert.IsFalse(fps.IsMovementLocked);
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
            }
        }

        [Test]
        public void Lockpick_RestartOnSecondCar_CancelsPreviousSessionAndUpdatesActiveInstance()
        {
            var go = new GameObject("LockpickRestartTest");
            try
            {
                var minigame = go.AddComponent<SimpleLockpickMinigame>();
                int cancelledCount = 0;
                minigame.OnCancelled += () => cancelledCount++;

                minigame.StartLockpickForNeighborhood("car_first", "urbano", null, null);
                Assert.AreEqual("car_first", minigame.ActiveCarId);
                Assert.AreSame(minigame, SimpleLockpickMinigame.ActiveInstance);

                minigame.StartLockpickForNeighborhood("car_second", "ricos", null, null);
                Assert.AreEqual(1, cancelledCount);
                Assert.IsTrue(minigame.IsActive);
                Assert.AreEqual("car_second", minigame.ActiveCarId);
                Assert.AreSame(minigame, SimpleLockpickMinigame.ActiveInstance);

                minigame.CancelLockpick();
                Assert.IsNull(SimpleLockpickMinigame.ActiveInstance);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ParkingGuideController_RestoresPreviousJumpAndPauseFlags()
        {
            var zoneGo = new GameObject("ZoneGuideFlags");
            var carGo = new GameObject("CarGuideFlags");
            var guideGo = new GameObject("GuidePlayerFlags");
            guideGo.AddComponent<CharacterController>();
            var fps = guideGo.AddComponent<FirstPersonController>();
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact";
            veh.LengthMeters = 3.6f;
            veh.WidthMeters = 1.7f;
            veh.BaseTipAmount = 20;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal";
            drv.ReverseSpeed = 2f;
            drv.BrakeDelaySeconds = 0.15f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                Assert.IsTrue(car.AssignParkingSpot(spot));
                car.ForceBeginGuidedReverseForTest();

                fps.SetJumpSuppressed(true);
                fps.SetPauseSuppressed(true);

                var guide = guideGo.AddComponent<ParkingGuideController>();
                guide.ConfigureRuntime(zone, new WalletSystem(0), null, null, null, null, fps);
                guide.BeginGuiding(car);
                guide.AbortGuiding();

                Assert.IsTrue(fps.IsJumpSuppressed);
                Assert.IsTrue(fps.IsPauseSuppressed);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(guideGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
