using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class AutoParkUnlockDispatchTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Dispatch_DefaultsToManualGuide_UntilAutoParkIsUnlockedByProgression()
        {
            var zoneGo = new GameObject("Zone");
            var dispatchGo = new GameObject("Dispatch");
            var guideGo = new GameObject("Guide");
            var car1Go = new GameObject("Car1");
            var car2Go = new GameObject("Car2");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.ReverseSpeed = 2.2f; drv.BrakeDelaySeconds = 0.15f; drv.TipMultiplier = 1f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var wallet = new WalletSystem();
                var guide = guideGo.AddComponent<ParkingGuideController>();
                guide.ConfigureRuntime(zone, wallet, null, null, null);
                var dispatch = dispatchGo.AddComponent<ParkingDispatchController>();
                dispatch.ConfigureRuntime(zone, wallet, null, null, null, null);
                dispatch.SetManualGuideController(guide);

                // Default: Auto-Park is LOCKED at game start -> dispatches manual "dale… ¡PARÁ!" guide
                Assert.IsFalse(dispatch.AutoParkUnlocked);
                var car1 = car1Go.AddComponent<CarAIController>();
                car1.Initialize(zone, veh, drv, 0, offerValet: false);
                var spot1 = zone.CurbSolver.EvaluateSpot(10f, veh.LengthMeters);
                Assert.IsTrue(dispatch.DispatchNonValetCar(car1, spot1));
                Assert.AreEqual(CarState.Aligning, car1.State);

                // Simulate unlocking "Seña Automática" via XP / Level up -> dispatches fast Auto-Park (~3s)
                dispatch.SetAutoParkUnlocked(true);
                Assert.IsTrue(dispatch.AutoParkUnlocked);
                var car2 = car2Go.AddComponent<CarAIController>();
                car2.Initialize(zone, veh, drv, 1, offerValet: true);
                var spot2 = zone.CurbSolver.EvaluateSpot(22f, veh.LengthMeters);
                Assert.IsTrue(dispatch.RejectValetOffer(car2, spot2));
                Assert.AreEqual(CarState.AutoParking, car2.State);
            }
            finally
            {
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(guideGo);
                Object.DestroyImmediate(dispatchGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
