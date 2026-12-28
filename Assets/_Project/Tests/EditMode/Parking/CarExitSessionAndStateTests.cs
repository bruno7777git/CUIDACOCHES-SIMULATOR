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
    public class CarExitSessionAndStateTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void CarExitSession_AdvancesOnlyWhileBeckoning_AndCompletesInLane()
        {
            var session = new CarExitSession(Vector3.zero, Quaternion.identity, new Vector3(2.6f, 0f, 5f), Quaternion.identity, 2.5f, 0.1f);
            session.Tick(0.5f, beckoning: false, isMoveBlocked: null);
            Assert.AreEqual(0f, session.Progress01, 0.001f);

            for (int i = 0; i < 60 && !session.IsCompleted; i++)
            {
                session.Tick(0.1f, beckoning: true, isMoveBlocked: null);
            }
            Assert.IsTrue(session.IsCompleted);
            Assert.AreEqual(2.6f, session.CurrentPosition.x, 0.15f);
            Assert.AreEqual(5f, session.CurrentPosition.z, 0.15f);
        }

        [Test]
        public void CarExitSession_WhenMoveBlocked_MarksCollidedAndStops()
        {
            var session = new CarExitSession(Vector3.zero, Quaternion.identity, new Vector3(2.6f, 0f, 5f), Quaternion.identity, 2.5f, 0f);
            session.Tick(0.2f, beckoning: true, isMoveBlocked: (_, __, ___, ____) => true);
            Assert.IsTrue(session.Collided);
            Assert.IsFalse(session.IsCompleted);
            Assert.IsFalse(session.IsMoving);
        }

        [Test]
        public void CarAIController_ParkedWithSuppressAutoDespawn_DoesNotTriggerOwnerReturning()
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
                Assert.AreEqual(CarState.Parked, car.State);

                car.IsUnderTheftAttack = true;
                car.TickMovement(60f);
                Assert.AreEqual(CarState.Parked, car.State);

                car.IsUnderTheftAttack = false;
                car.IsBeingLooted = true;
                car.TickMovement(60f);
                Assert.AreEqual(CarState.Parked, car.State);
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
        public void CarAIController_WaitingForExitGuide_Timeout_RunsAutonomousExitToLeaving_AndReleasesCurb()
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

                car.BeginOwnerReturn();
                car.NotifyOwnerBoarded();
                Assert.AreEqual(CarState.WaitingForExitGuide, car.State);

                // Timeout de paciencia (~15s) -> salida autonoma 2D -> Leaving y libera cordon
                car.TickMovement(16f);
                for (int i = 0; i < 60 && car.State != CarState.Leaving && car.State != CarState.Despawned; i++)
                {
                    car.TickMovement(0.1f);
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
        public void CarAIController_OfferingPayment_Timeout_DepartsWithoutPaying()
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
                var wallet = new WalletSystem(0);
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                car.StartAutoPark(spot, wallet);
                car.TickAutoPark(3.2f);
                car.BeginOwnerReturn();
                car.NotifyOwnerBoarded();
                Assert.IsTrue(car.StartGuidedExit());

                for (int i = 0; i < 80 && car.State == CarState.GuidedExiting; i++)
                {
                    car.TickGuidedExit(0.1f, beckoning: true, isMoveBlocked: null);
                }
                Assert.AreEqual(CarState.OfferingPayment, car.State);
                Assert.Greater(car.PendingOfferedTipAmount, 0);

                car.TickMovement(12f);
                Assert.AreEqual(CarState.Leaving, car.State);
                Assert.AreEqual(0, wallet.Balance);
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
        public void RoadTrafficAgent_ManeuveringState_IncludesOfferingPayment_ExcludesGuidedExiting()
        {
            Assert.IsTrue(RoadTrafficAgent.IsManeuveringState(CarState.OfferingPayment));
            Assert.IsFalse(RoadTrafficAgent.IsManeuveringState(CarState.GuidedExiting));
        }
    }
}
