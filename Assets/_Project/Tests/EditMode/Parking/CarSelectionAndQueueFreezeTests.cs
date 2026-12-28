using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class CarSelectionAndQueueFreezeTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static (StreetZone zone, TrafficSpawner spawner, CarAIController car1, CarAIController car2, VehicleArchetypeSO veh, DriverProfileSO drv)
            CreateTwoCarQueue()
        {
            var zoneGo = new GameObject("Zone");
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(null, zoneGo.transform, 38f, new List<CurbSegmentDef>());

            var spawnerGo = new GameObject("Spawner");
            var spawner = spawnerGo.AddComponent<TrafficSpawner>();
            spawner.ConfigureForSetup(zone);

            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 25; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.PatienceSeconds = 30f;

            var c1Go = new GameObject("Car1");
            var c2Go = new GameObject("Car2");
            var c1 = c1Go.AddComponent<CarAIController>();
            var c2 = c2Go.AddComponent<CarAIController>();

            var list = new List<CarAIController> { c1, c2 };
            c1.SetPeerCarsProvider(list);
            c2.SetPeerCarsProvider(list);

            c1.Initialize(zone, veh, drv, 0, offerValet: false);
            c2.Initialize(zone, veh, drv, 1, offerValet: false);
            c1.SetInitialSpawnMeters(24f);
            c1.SetWaitTargetMeters(24f);
            c2.SetInitialSpawnMeters(12f);
            c2.SetWaitTargetMeters(16f);

            spawner.RegisterActiveCarForTest(c1);
            spawner.RegisterActiveCarForTest(c2);

            return (zone, spawner, c1, c2, veh, drv);
        }

        [Test]
        public void QueueFreeze_WhileCarIsValetActive_DoesNotAdvanceWaitTargetsOrMoveApproachingCars()
        {
            var (zone, spawner, car1, car2, veh, drv) = CreateTwoCarQueue();
            try
            {
                var spot = zone.CurbSolver.EvaluateSpot(24f, veh.LengthMeters);
                Assert.IsTrue(car1.EnterExternalFirstPersonPark(spot));
                Assert.AreEqual(CarState.ValetActive, car1.State);
                Assert.IsTrue(spawner.HasActivelyManeuveringCar());

                float prevTarget = car2.WaitTargetCurbMeters;
                Vector3 prevPos = car2.transform.position;

                spawner.RefreshWaitingQueuePositions();
                Assert.AreEqual(prevTarget, car2.WaitTargetCurbMeters, 0.001f);

                car2.TickMovement(1.0f);
                Assert.AreEqual(prevPos, car2.transform.position);

                // When car1 finishes parking, car2 resumes moving normally
                var ok = new ParkingEvaluationResult(ParkingGrade.Good, 0.3f, false, 25, 10, false, false);
                car1.CompleteExternalFirstPersonPark(ok, spot);
                Assert.IsFalse(spawner.HasActivelyManeuveringCar());

                car2.TickMovement(0.5f);
                Assert.Greater(Vector3.Distance(prevPos, car2.transform.position), 0.1f);
            }
            finally
            {
                Object.DestroyImmediate(car1.gameObject);
                Object.DestroyImmediate(car2.gameObject);
                Object.DestroyImmediate(spawner.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void QueueFreeze_WhileCarIsGuidedExiting_PausesApproachingCars()
        {
            var (zone, spawner, car1, car2, veh, drv) = CreateTwoCarQueue();
            try
            {
                var spot = zone.CurbSolver.EvaluateSpot(24f, veh.LengthMeters);
                car1.EnterExternalFirstPersonPark(spot);
                car1.CompleteExternalFirstPersonPark(new ParkingEvaluationResult(ParkingGrade.Good, 0.3f, false, 25, 10, false, false), spot);
                car1.BeginOwnerReturn();
                car1.NotifyOwnerBoarded();
                Assert.IsTrue(car1.StartGuidedExit());

                Assert.IsTrue(spawner.HasActivelyManeuveringCar());
                Vector3 prevPos = car2.transform.position;
                car2.TickMovement(0.8f);
                Assert.AreEqual(prevPos, car2.transform.position);
            }
            finally
            {
                Object.DestroyImmediate(car1.gameObject);
                Object.DestroyImmediate(car2.gameObject);
                Object.DestroyImmediate(spawner.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void SelectionAndHighlight_SelectSecondCar_ClearsOnDeselectAndWhenCarLeaves()
        {
            var (zone, spawner, car1, car2, veh, drv) = CreateTwoCarQueue();
            var playerGo = new GameObject("Player");
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform, false);
            try
            {
                var cam = camGo.AddComponent<Camera>();
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(camGo.transform, null);
                var wallet = new WalletSystem(0);
                var dispatch = playerGo.AddComponent<ParkingDispatchController>();
                dispatch.ConfigureRuntime(zone, wallet, spawner, null, cam, null);
                var extPark = playerGo.AddComponent<ExternalFirstPersonParkController>();
                extPark.ConfigureRuntime(fps, cam, dispatch, null, wallet);
                dispatch.SetExternalParkController(extPark);

                // Select 2nd car directly
                Assert.IsTrue(dispatch.SelectCar(car2));
                Assert.AreSame(car2, dispatch.SelectedCar);

                var hl2 = car2.GetComponent<CarSelectionHighlight>();
                Assert.IsNotNull(hl2);
                Assert.AreEqual(CarHighlightMode.Selected, hl2.CurrentMode);
                var outlineFrame = hl2.transform.Find("SelectionOutlineFrame");
                Assert.IsNotNull(outlineFrame);
                Assert.AreEqual(0, outlineFrame.GetComponentsInChildren<Collider>(true).Length);

                // Deselect clears highlight
                dispatch.ClearSelectedCar();
                Assert.IsNull(dispatch.SelectedCar);
                Assert.AreEqual(CarHighlightMode.None, hl2.CurrentMode);

                // Re-select and let car depart -> selection auto-clears
                Assert.IsTrue(dispatch.SelectCar(car2));
                car2.CancelAndDepart();
                dispatch.ValidateSelection();
                Assert.IsNull(dispatch.SelectedCar);
                Assert.AreEqual(CarHighlightMode.None, hl2.CurrentMode);

                // Select 2nd car and start POV park without touching 1st car
                var c3Go = new GameObject("Car3");
                var c3 = c3Go.AddComponent<CarAIController>();
                c3.Initialize(zone, veh, drv, 2, offerValet: false);
                Assert.IsTrue(dispatch.SelectCar(c3));
                var spot = zone.CurbSolver.EvaluateSpot(10f, veh.LengthMeters);
                Assert.IsTrue(dispatch.StartExternalFirstPersonPark(c3, spot));
                Assert.AreEqual(CarState.ValetActive, c3.State);
                Assert.AreEqual(CarState.Approaching, car1.State);
                Assert.IsNull(dispatch.SelectedCar);
                Object.DestroyImmediate(c3Go);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(car1.gameObject);
                Object.DestroyImmediate(car2.gameObject);
                Object.DestroyImmediate(spawner.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void DismissCar_SendsCarToLeaving_AndClearsHighlightAndSelection()
        {
            var (zone, spawner, car1, car2, veh, drv) = CreateTwoCarQueue();
            var playerGo = new GameObject("Player");
            try
            {
                var dispatch = playerGo.AddComponent<ParkingDispatchController>();
                dispatch.ConfigureRuntime(zone, new WalletSystem(0), spawner, null, null, null);

                Assert.IsTrue(dispatch.SelectCar(car1));
                var hl = car1.GetComponent<CarSelectionHighlight>();
                Assert.IsNotNull(hl);
                Assert.AreEqual(CarHighlightMode.Selected, hl.CurrentMode);

                Assert.IsTrue(dispatch.DismissCar(car1));
                Assert.AreEqual(CarState.Leaving, car1.State);
                Assert.IsNull(dispatch.SelectedCar);
                Assert.AreEqual(CarHighlightMode.None, hl.CurrentMode);
                Assert.IsFalse(dispatch.DismissCar(car1));
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(car1.gameObject);
                Object.DestroyImmediate(car2.gameObject);
                Object.DestroyImmediate(spawner.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void CityLayoutSpec_Cuadra1_SpansFullBlockAndPreservesNoParkingWorldCoords()
        {
            Assert.IsTrue(CityLayoutSpec.TryGetStreetZone("cuadra_1", out var c1));
            Assert.AreEqual(38.0f, c1.CurbLengthMeters, 0.01f);
            Assert.AreEqual(44.5f, c1.CurbOriginPos.z, 0.01f);
            Assert.AreEqual(6.5f, c1.EndPos.z, 0.01f);

            // Original NoParking was at start=40.5, seg=(12.0..17.5), yaw=180 -> world Z=28.5..23.0
            Vector3 segStart = c1.CurbMetersToWorld(c1.SpecialZones[0].StartMeters);
            Vector3 segEnd = c1.CurbMetersToWorld(c1.SpecialZones[0].EndMeters);
            Assert.AreEqual(28.5f, segStart.z, 0.01f);
            Assert.AreEqual(23.0f, segEnd.z, 0.01f);
        }
    }
}
