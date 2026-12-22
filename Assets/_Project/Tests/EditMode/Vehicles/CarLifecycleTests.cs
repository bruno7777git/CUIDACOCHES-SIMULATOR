using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Vehicles
{
    public class CarLifecycleTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void CancelAndDepart_AlwaysReleasesReservedCurbInterval_PreventingStreetDeadlock()
        {
            var zoneGo = new GameObject("TestZone");
            var carGo = new GameObject("TestCar");
            var vehicleSo = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            vehicleSo.Id = "compact";
            vehicleSo.LengthMeters = 3.6f;
            vehicleSo.WidthMeters = 1.7f;
            vehicleSo.BaseTipAmount = 20;

            var driverSo = ScriptableObject.CreateInstance<DriverProfileSO>();
            driverSo.Id = "normal";
            driverSo.ReverseSpeed = 2.2f;
            driverSo.BrakeDelaySeconds = 0.15f;
            driverSo.PatienceSeconds = 15f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 30f, new List<CurbSegmentDef>());

                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, vehicleSo, driverSo);

                var spot = zone.CurbSolver.EvaluateSpot(12f, vehicleSo.LengthMeters);
                Assert.IsTrue(spot.Fits);
                Assert.IsTrue(car.AssignParkingSpot(spot));
                Assert.AreEqual(CarState.Aligning, car.State);

                // Interval is now reserved -> another car cannot reserve it
                Assert.IsFalse(zone.CurbSolver.TryReserveSpot("other_car", spot.StartMeters, spot.EndMeters));

                // Canceling/departing MUST release the interval
                car.CancelAndDepart();
                Assert.AreEqual(CarState.Leaving, car.State);
                Assert.IsTrue(zone.CurbSolver.TryReserveSpot("other_car", spot.StartMeters, spot.EndMeters));
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(vehicleSo);
                Object.DestroyImmediate(driverSo);
            }
        }

        [Test]
        public void GuideController_CarDestroyedMidGuide_AbortsCleanlyWithoutLockingState()
        {
            var zoneGo = new GameObject("TestZone");
            var carGo = new GameObject("TestCar");
            var guideGo = new GameObject("GuideCtrl");
            var vehicleSo = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            vehicleSo.Id = "sedan";
            vehicleSo.LengthMeters = 4.5f;
            vehicleSo.WidthMeters = 1.85f;
            vehicleSo.BaseTipAmount = 30;

            var driverSo = ScriptableObject.CreateInstance<DriverProfileSO>();
            driverSo.Id = "normal";
            driverSo.ReverseSpeed = 2.2f;
            driverSo.BrakeDelaySeconds = 0.15f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 30f, new List<CurbSegmentDef>());

                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, vehicleSo, driverSo);
                var spot = zone.CurbSolver.EvaluateSpot(14f, vehicleSo.LengthMeters);
                Assert.IsTrue(car.AssignParkingSpot(spot));
                car.ForceBeginGuidedReverseForTest();

                var guide = guideGo.AddComponent<ParkingGuideController>();
                guide.ConfigureRuntime(zone, new WalletSystem(), null, null, null);
                guide.BeginGuiding(car);
                Assert.IsTrue(guide.IsGuiding);

                // Destroy car mid-guide -> TickGuide must recover cleanly without exceptions
                Object.DestroyImmediate(carGo);
                carGo = null;

                Assert.DoesNotThrow(() => guide.TickGuide(0.1f));
                Assert.IsFalse(guide.IsGuiding);
            }
            finally
            {
                if (carGo != null) Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(guideGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(vehicleSo);
                Object.DestroyImmediate(driverSo);
            }
        }
    }
}
