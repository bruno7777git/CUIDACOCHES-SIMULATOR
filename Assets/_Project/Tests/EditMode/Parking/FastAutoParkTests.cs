using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class FastAutoParkTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void AutoPark_CompletesInApprox3Seconds_ConfirmsCurb_AndPaysTip()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.InsultChance = 0f;

            ParkingCompletedEvent completedEvt = default;
            int completedCount = 0;
            EventBus.Subscribe<ParkingCompletedEvent>(e => { completedEvt = e; completedCount++; });

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var wallet = new WalletSystem();
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);

                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                Assert.IsTrue(car.StartAutoPark(spot, wallet));
                Assert.AreEqual(CarState.AutoParking, car.State);

                // After 1.5s still parking
                car.TickAutoPark(1.5f);
                Assert.AreEqual(CarState.AutoParking, car.State);

                // After ~3.0s total -> parked, event fired, tip deferred until exit window collection
                car.TickAutoPark(1.6f);
                Assert.AreEqual(CarState.Parked, car.State);
                Assert.AreEqual(1, completedCount);
                Assert.AreEqual(0, wallet.Balance);
                Assert.AreEqual(0, completedEvt.TipAmount);
                Assert.Greater(car.PendingPayment.BaseEvaluation.TipAmount, 0);
                Assert.IsFalse(zone.CurbSolver.TryReserveSpot("overlap_car", spot.StartMeters, spot.EndMeters));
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
        public void Dispatch_RejectValetOffer_FallsBackToAutoPark_AndAllowsConcurrentCars()
        {
            var zoneGo = new GameObject("Zone");
            var car1Go = new GameObject("Car1");
            var car2Go = new GameObject("Car2");
            var dispatchGo = new GameObject("Dispatch");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "sedan"; veh.LengthMeters = 4.2f; veh.WidthMeters = 1.8f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "vip"; drv.TipMultiplier = 1.2f; drv.RefusePayChance = 0f; drv.ValetOfferChance = 1f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var wallet = new WalletSystem();
                var car1 = car1Go.AddComponent<CarAIController>();
                var car2 = car2Go.AddComponent<CarAIController>();
                car1.Initialize(zone, veh, drv, 0, offerValet: true);
                car2.Initialize(zone, veh, drv, 1, offerValet: false);

                var dispatch = dispatchGo.AddComponent<ParkingDispatchController>();
                dispatch.ConfigureRuntime(zone, wallet, null, null, null, null);
                dispatch.SetAutoParkUnlocked(true);

                var spot1 = zone.CurbSolver.EvaluateSpot(8f, veh.LengthMeters);
                var spot2 = zone.CurbSolver.EvaluateSpot(20f, veh.LengthMeters);

                Assert.IsTrue(dispatch.RejectValetOffer(car1, spot1));
                Assert.AreEqual(CarState.AutoParking, car1.State);

                // Player is NOT locked during auto-park -> can immediately dispatch car2!
                Assert.IsTrue(dispatch.DispatchAutoPark(car2, spot2));
                Assert.AreEqual(CarState.AutoParking, car2.State);
            }
            finally
            {
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(dispatchGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
