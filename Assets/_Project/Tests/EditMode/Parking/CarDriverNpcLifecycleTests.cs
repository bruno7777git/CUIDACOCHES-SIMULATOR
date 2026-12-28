using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class CarDriverNpcLifecycleTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void CarDriverNpc_SpawnsWithoutMugging_WithDamageable_AndWalksAwayOnPark()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                car.StartAutoPark(spot, new WalletSystem(0));
                car.TickAutoPark(3.2f);

                var ownerCtrl = car.GetComponent<CarDriverNpcController>();
                Assert.IsNotNull(ownerCtrl);
                Assert.IsNotNull(ownerCtrl.OwnerNpcObject);
                Assert.IsNotNull(ownerCtrl.OwnerNpcObject.GetComponent<NpcBrain>());
                Assert.IsNotNull(ownerCtrl.OwnerNpcObject.GetComponent<Damageable>());
                Assert.IsNull(ownerCtrl.OwnerNpcObject.GetComponent<PedestrianMuggingController>());
                Assert.IsTrue(ownerCtrl.OwnerNpcObject.activeSelf);

                Vector3 startPos = ownerCtrl.OwnerNpcObject.transform.position;
                ownerCtrl.TickOwner(1.0f);
                Assert.Greater(Vector3.Distance(startPos, ownerCtrl.OwnerNpcObject.transform.position), 0.5f);

                for (int i = 0; i < 60 && !ownerCtrl.IsAway; i++)
                {
                    ownerCtrl.TickOwner(0.25f);
                }
                Assert.IsTrue(ownerCtrl.IsAway);
                Assert.IsFalse(ownerCtrl.OwnerNpcObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void CarDriverNpc_WhenAttacked_MarksCarOwnerAttacked_AndRefusesPayment()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                car.StartAutoPark(spot, new WalletSystem(0));
                car.TickAutoPark(3.2f);

                var ownerCtrl = car.GetComponent<CarDriverNpcController>();
                var dmg = ownerCtrl.OwnerNpcObject.GetComponent<Damageable>();
                dmg.TakeDamage(10f, "Player", Vector3.zero, 0f);

                Assert.IsTrue(car.PendingPayment.OwnerAttacked);
                var decision = ExitPaymentEvaluator.Evaluate(car.PendingPayment, 0f, false, 0.99f);
                Assert.IsFalse(decision.WillPay);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void CarDriverNpc_WhenKnockedOut_TriggersAutonomousCarClearWithin20Seconds()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                car.StartAutoPark(spot, new WalletSystem(0));
                car.TickAutoPark(3.2f);

                var ownerCtrl = car.GetComponent<CarDriverNpcController>();
                var dmg = ownerCtrl.OwnerNpcObject.GetComponent<Damageable>();
                dmg.TakeDamage(100f, "Player", Vector3.zero, 0f);

                Assert.IsTrue(ownerCtrl.IsOwnerKnockedOut);
                for (int i = 0; i < 80; i++)
                {
                    car.TickMovement(0.3f);
                }
                Assert.AreEqual(CarState.Leaving, car.State);
                Assert.IsTrue(zone.CurbSolver.TryReserveSpot("next_car", spot.StartMeters, spot.EndMeters));
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void CarDriverNpc_ReturnTimeout_TeleportsAndBoardsSoSpotNeverLocks()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                car.StartAutoPark(spot, new WalletSystem(0));
                car.TickAutoPark(3.2f);

                var ownerCtrl = car.GetComponent<CarDriverNpcController>();
                for (int i = 0; i < 60 && !ownerCtrl.IsAway; i++)
                {
                    ownerCtrl.TickOwner(0.25f);
                }
                Assert.IsTrue(ownerCtrl.IsAway);

                car.BeginOwnerReturn();
                Assert.AreEqual(CarState.OwnerReturning, car.State);
                Assert.IsTrue(ownerCtrl.IsReturning);

                // Force owner far away on every tick to simulate being stuck on an obstacle
                for (int i = 0; i < 15; i++)
                {
                    ownerCtrl.OwnerNpcObject.transform.position = car.transform.position + new Vector3(-25f, 0f, 30f);
                    car.TickMovement(1.0f);
                }
                Assert.AreEqual(CarState.WaitingForExitGuide, car.State);
                Assert.IsFalse(ownerCtrl.OwnerNpcObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
