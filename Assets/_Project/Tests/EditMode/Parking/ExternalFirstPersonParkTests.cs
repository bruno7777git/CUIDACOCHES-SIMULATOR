using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class ExternalFirstPersonParkTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Session_ForwardAcceleratesAndHandbrakeAndCoastDecelerate()
        {
            var session = new ExternalParkSession(Vector3.zero, startYawDegrees: 0f, maxRadiusFromOrigin: 30f);

            for (int i = 0; i < 10; i++) session.Step(throttle: 1f, steer: 0f, handbrake: false, dt: 0.05f);
            Assert.Greater(session.Speed, 2f);
            Assert.Greater(session.Position.z, 0.5f);

            float speedBeforeCoast = session.Speed;
            for (int i = 0; i < 4; i++) session.Step(throttle: 0f, steer: 0f, handbrake: false, dt: 0.05f);
            Assert.Less(session.Speed, speedBeforeCoast);

            float speedBeforeBrake = session.Speed;
            for (int i = 0; i < 5; i++) session.Step(throttle: 0f, steer: 0f, handbrake: true, dt: 0.05f);
            Assert.Less(session.Speed, speedBeforeBrake);
            Assert.AreEqual(0f, session.Speed, 0.01f);
        }

        [Test]
        public void Session_SteeringInvertsRealisticallyInReverse()
        {
            var fwd = new ExternalParkSession(Vector3.zero, startYawDegrees: 0f);
            for (int i = 0; i < 10; i++) fwd.Step(throttle: 1f, steer: 1f, handbrake: false, dt: 0.05f);
            float fwdSignedYaw = Mathf.DeltaAngle(0f, fwd.YawDegrees);
            Assert.Greater(fwdSignedYaw, 1f, "Forward + right steer should rotate yaw positively (turn right).");

            var rev = new ExternalParkSession(Vector3.zero, startYawDegrees: 0f);
            for (int i = 0; i < 10; i++) rev.Step(throttle: -1f, steer: 1f, handbrake: false, dt: 0.05f);
            float revSignedYaw = Mathf.DeltaAngle(0f, rev.YawDegrees);
            Assert.Less(revSignedYaw, -1f, "Reverse + right steer should swing nose left (negative yaw).");
        }

        [Test]
        public void Session_RegisterCollision_AccumulatesDamageWithCooldownAndBouncesSpeed()
        {
            var session = new ExternalParkSession(Vector3.zero, startYawDegrees: 0f);
            for (int i = 0; i < 10; i++) session.Step(1f, 0f, false, 0.05f);
            float preImpactSpeed = session.Speed;
            Assert.Greater(preImpactSpeed, 1f);

            session.RegisterCollision(preImpactSpeed);
            Assert.IsTrue(session.HasCollided);
            Assert.AreEqual(1, session.CollisionCount);
            Assert.Greater(session.DamageRatio, 0f);
            Assert.Less(session.Speed, 0f, "Soft collision bounce should reverse speed direction.");

            // Immediate hit inside 0.4s cooldown must not stack a second severe collision
            float damageAfterFirst = session.DamageRatio;
            session.RegisterCollision(4f);
            Assert.AreEqual(1, session.CollisionCount);
            Assert.AreEqual(damageAfterFirst, session.DamageRatio, 0.0001f);

            // Advance past cooldown -> second severe impact registers normally
            session.Step(0f, 0f, false, ExternalParkSession.CollisionCooldownSeconds + 0.05f);
            session.RegisterCollision(4f);
            Assert.Greater(session.DamageRatio, damageAfterFirst);
            Assert.AreEqual(2, session.CollisionCount);
        }

        [Test]
        public void Session_SoftBrushBelowThreshold_DoesNotCountCollisionOrCrash()
        {
            var zoneGo = new GameObject("Zone");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "sedan"; veh.LengthMeters = 4.2f; veh.WidthMeters = 1.8f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "chill"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.InsultChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                Vector3 center = zone.CurbMetersToWorld((spot.StartMeters + spot.EndMeters) * 0.5f, 0f);

                var session = new ExternalParkSession(center, startYawDegrees: 0f);
                session.RegisterCollision(0.5f);
                session.Step(0f, 0f, false, 0.5f);
                session.RegisterCollision(0.75f);
                session.Step(0f, 0f, false, 0.5f);
                session.RegisterCollision(0.8f); // Boundary is strictly > 0.8

                Assert.IsFalse(session.HasCollided);
                Assert.AreEqual(0, session.CollisionCount);
                Assert.AreEqual(0f, session.DamageRatio, 0.0001f);

                var eval = session.ComputeEvaluation(zone, spot, veh, drv, vestEquipped: false, rngPay: 0.99f, rngInsult: 0.99f);
                Assert.AreNotEqual(ParkingGrade.Crashed, eval.Grade);
                Assert.AreEqual(ParkingGrade.Millimetric, eval.Grade);
            }
            finally
            {
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Session_IsOutOfBounds_TriggersAndClampsAtMaxRadius()
        {
            var session = new ExternalParkSession(Vector3.zero, startYawDegrees: 0f, maxRadiusFromOrigin: 8f);
            for (int i = 0; i < 60; i++) session.Step(1f, 0f, false, 0.1f);

            Assert.IsTrue(session.IsOutOfBounds);
            session.ClampToMaxRadius();
            Assert.IsFalse(session.IsOutOfBounds);
            Assert.AreEqual(8f, Vector3.Distance(Vector3.zero, session.Position), 0.05f);
            Assert.AreEqual(0f, session.Speed, 0.001f);
        }

        [Test]
        public void Session_EvaluateAlignment_AndComputeEvaluation_ProduceExpectedGrades()
        {
            var zoneGo = new GameObject("Zone");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "sedan"; veh.LengthMeters = 4.2f; veh.WidthMeters = 1.8f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "chill"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.InsultChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                float centerMeters = (spot.StartMeters + spot.EndMeters) * 0.5f;
                Vector3 center = zone.CurbMetersToWorld(centerMeters, 0f);

                // Perfect alignment -> Millimetric + vest bonus
                var perfect = new ExternalParkSession(center + new Vector3(0.08f, 0f, 0.4f), startYawDegrees: 2f);
                var alignOk = perfect.EvaluateAlignment(center, 0f, 0.55f, 12f);
                Assert.IsTrue(alignOk.IsAligned);
                Assert.Greater(alignOk.AlignmentScore01, 0.85f);
                Assert.Greater(alignOk.SignedLongitudinalErrorMeters, 0.3f);

                var evalPerfect = perfect.ComputeEvaluation(zone, spot, veh, drv, vestEquipped: true, rngPay: 0.99f, rngInsult: 0.99f);
                Assert.AreEqual(ParkingGrade.Millimetric, evalPerfect.Grade);
                Assert.AreEqual(54, evalPerfect.TipAmount); // 30 * 1.5 * 1.2 = 54

                // Misaligned far away -> Poor
                var bad = new ExternalParkSession(center + new Vector3(2.8f, 0f, 0f), startYawDegrees: 42f);
                var alignBad = bad.EvaluateAlignment(center, 0f, 0.55f, 12f);
                Assert.IsFalse(alignBad.IsAligned);
                var evalBad = bad.ComputeEvaluation(zone, spot, veh, drv, vestEquipped: false, rngPay: 0.99f, rngInsult: 0.99f);
                Assert.AreEqual(ParkingGrade.Poor, evalBad.Grade);

                // Minor bumps below 100% damage do NOT crash the car
                var bumped = new ExternalParkSession(center, startYawDegrees: 0f);
                bumped.RegisterCollision(2.5f);
                bumped.Step(0f, 0f, false, 0.5f);
                bumped.RegisterCollision(2.5f);
                Assert.IsFalse(bumped.IsMaxDamaged);
                var evalBumped = bumped.ComputeEvaluation(zone, spot, veh, drv, vestEquipped: true, rngPay: 0.99f, rngInsult: 0.99f);
                Assert.AreNotEqual(ParkingGrade.Crashed, evalBumped.Grade);

                // Crashed only when damage bar reaches 100% -> Crashed with zero tip and zero XP
                var crashed = new ExternalParkSession(center, startYawDegrees: 0f);
                for (int i = 0; i < 4; i++)
                {
                    crashed.RegisterCollision(5f);
                    crashed.Step(0f, 0f, false, 0.5f);
                }
                Assert.IsTrue(crashed.IsMaxDamaged);
                var evalCrashed = crashed.ComputeEvaluation(zone, spot, veh, drv, vestEquipped: true, rngPay: 0.99f, rngInsult: 0.99f);
                Assert.AreEqual(ParkingGrade.Crashed, evalCrashed.Grade);
                Assert.AreEqual(0, evalCrashed.TipAmount);
                Assert.AreEqual(0, evalCrashed.XpAwarded);
            }
            finally
            {
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Session_ComputeEvaluation_RespectsCustomTolerances()
        {
            var zoneGo = new GameObject("Zone");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "sedan"; veh.LengthMeters = 4.2f; veh.WidthMeters = 1.8f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "chill"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.InsultChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                Vector3 center = zone.CurbMetersToWorld((spot.StartMeters + spot.EndMeters) * 0.5f, 0f);

                // 0.35m lateral offset, 8 deg yaw: passes default tolerance, fails strict custom tolerance
                var session = new ExternalParkSession(center + new Vector3(0.35f, 0f, 0.2f), startYawDegrees: 8f);

                var strictEval = session.ComputeEvaluation(
                    zone, spot, veh, drv, vestEquipped: false, rngPay: 0.99f, rngInsult: 0.99f,
                    lateralTol: 0.20f, angleTolDeg: 5f, longitudinalTol: 0.5f);
                Assert.AreEqual(ParkingGrade.Poor, strictEval.Grade);

                var looseEval = session.ComputeEvaluation(
                    zone, spot, veh, drv, vestEquipped: false, rngPay: 0.99f, rngInsult: 0.99f,
                    lateralTol: 0.80f, angleTolDeg: 15f, longitudinalTol: 2.0f);
                Assert.AreNotEqual(ParkingGrade.Poor, looseEval.Grade);
                Assert.AreNotEqual(ParkingGrade.Crashed, looseEval.Grade);
            }
            finally
            {
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void IsTraversableSurface_AcceptsCityRoadAndCurbNames_RejectsObstacles()
        {
            string[] allowedNames =
            {
                "Road_Main",
                "Sidewalk_North",
                "Av_Belgrano",
                "Ring_Outer_01",
                "Roundabout_Center",
                "SW_Corner_A",
                "Curb_East_02",
                "ParkingLot_Surface",
                "VIP_Bay_01"
            };
            string[] blockedNames =
            {
                "Building_Kiosco",
                "Lamppost_03",
                "Tree_Trunk",
                "Car_Sedan_02",
                "NPC_Pedestrian"
            };

            foreach (string name in allowedNames)
            {
                var go = new GameObject(name);
                try
                {
                    var col = go.AddComponent<BoxCollider>();
                    Assert.IsTrue(ExternalFirstPersonParkController.IsTraversableSurface(col), $"Expected traversable: {name}");
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }

            foreach (string name in blockedNames)
            {
                var go = new GameObject(name);
                try
                {
                    var col = go.AddComponent<BoxCollider>();
                    Assert.IsFalse(ExternalFirstPersonParkController.IsTraversableSurface(col), $"Expected blocked: {name}");
                }
                finally
                {
                    Object.DestroyImmediate(go);
                }
            }
        }

        [Test]
        public void Controller_PreservesSidewalkCameraAndPlayerPosition_ConfirmAndCancelWorkCleanly()
        {
            var zoneGo = new GameObject("Zone");
            var playerGo = new GameObject("Player");
            var camRootGo = new GameObject("CameraRoot");
            var camGo = new GameObject("MainCamera");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.8f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.InsultChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());

                playerGo.transform.position = new Vector3(-3.2f, 0f, 12f);
                camRootGo.transform.SetParent(playerGo.transform, false);
                camRootGo.transform.localPosition = new Vector3(0f, 1.65f, 0f);
                camGo.transform.SetParent(camRootGo.transform, false);
                camGo.transform.localPosition = Vector3.zero;
                var cam = camGo.AddComponent<Camera>();

                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(camRootGo.transform, null);

                var keying = playerGo.AddComponent<CarKeyingController>();
                var raycaster = playerGo.AddComponent<InteractionRaycaster>();

                var wallet = new WalletSystem();
                var dispatch = playerGo.AddComponent<ParkingDispatchController>();
                dispatch.ConfigureRuntime(zone, wallet, null, null, cam, null);

                var extPark = playerGo.AddComponent<ExternalFirstPersonParkController>();
                extPark.ConfigureRuntime(fps, cam, dispatch, null, wallet);
                dispatch.SetExternalParkController(extPark);

                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv, 0, offerValet: false);
                var spot = zone.CurbSolver.EvaluateSpot(12f, veh.LengthMeters);
                float spotCenterZ = (spot.StartMeters + spot.EndMeters) * 0.5f;
                car.transform.position = zone.CurbMetersToWorld(spotCenterZ - 1.5f, 0f);
                car.transform.rotation = zone.CurbOrigin.rotation;

                Vector3 expectedPlayerPos = playerGo.transform.position;
                Transform expectedCamParent = cam.transform.parent;
                Vector3 expectedCamLocalPos = cam.transform.localPosition;

                ParkingCompletedEvent lastCompleted = default;
                int completedCount = 0;
                EventBus.Subscribe<ParkingCompletedEvent>(e => { lastCompleted = e; completedCount++; });

                Assert.IsTrue(dispatch.StartExternalFirstPersonPark(car, spot));
                Assert.IsTrue(extPark.IsActive);
                Assert.AreEqual(CarState.ValetActive, car.State);
                Assert.IsTrue(fps.IsMovementLocked);
                Assert.IsTrue(fps.IsLookWhileLockedEnabled);
                Assert.IsFalse(keying.enabled);
                Assert.IsFalse(raycaster.enabled);

                // Spot is really reserved in CurbSolver while parking
                Assert.IsFalse(zone.CurbSolver.TryReserveSpot("other_car", spot.StartMeters, spot.EndMeters));

                // Drive forward while turning head freely with mouse look delta
                for (int i = 0; i < 12; i++)
                {
                    extPark.TickSimulation(throttle: 1f, steer: 0f, handbrake: false, dt: 0.05f, lookDelta: new Vector2(10f, -2f));
                }

                // Player position & camera parent/localPosition must NEVER change
                Assert.AreEqual(expectedPlayerPos, playerGo.transform.position);
                Assert.AreSame(expectedCamParent, cam.transform.parent);
                Assert.AreEqual(expectedCamLocalPos, cam.transform.localPosition);
                Assert.Greater(car.transform.position.z, spotCenterZ - 1.5f);

                // Confirm parking
                extPark.ConfirmPark();
                Assert.IsFalse(extPark.IsActive);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsFalse(fps.IsLookWhileLockedEnabled);
                Assert.IsTrue(keying.enabled);
                Assert.IsTrue(raycaster.enabled);
                Assert.AreEqual(CarState.Parked, car.State);
                Assert.AreEqual(1, completedCount);
                Assert.AreEqual(0, lastCompleted.TipAmount);
                Assert.AreEqual(0, wallet.Balance);
                Assert.Greater(car.PendingPayment.BaseEvaluation.TipAmount, 0);

                // Second car: verify clean cancellation
                var car2Go = new GameObject("Car2");
                try
                {
                    var car2 = car2Go.AddComponent<CarAIController>();
                    car2.Initialize(zone, veh, drv, 0, offerValet: false);
                    var spot2 = zone.CurbSolver.EvaluateSpot(24f, veh.LengthMeters);
                    Assert.IsTrue(extPark.StartExternalPark(car2, spot2, zone));
                    Assert.IsTrue(extPark.IsActive);
                    Assert.AreSame(expectedCamParent, cam.transform.parent);
                    Assert.AreEqual(expectedPlayerPos, playerGo.transform.position);

                    extPark.CancelPark();
                    Assert.IsFalse(extPark.IsActive);
                    Assert.IsFalse(fps.IsMovementLocked);
                    Assert.IsTrue(keying.enabled);
                    Assert.AreEqual(CarState.Leaving, car2.State);
                    Assert.AreSame(expectedCamParent, cam.transform.parent);
                    Assert.AreEqual(expectedPlayerPos, playerGo.transform.position);
                }
                finally
                {
                    Object.DestroyImmediate(car2Go);
                }
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Controller_ConfirmParkFarFromSpot_DoesNotReserveTargetSpot()
        {
            var zoneGo = new GameObject("Zone");
            var playerGo = new GameObject("Player");
            var camGo = new GameObject("MainCamera");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.8f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.InsultChance = 0f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var cam = camGo.AddComponent<Camera>();
                camGo.transform.SetParent(playerGo.transform, false);
                var extPark = playerGo.AddComponent<ExternalFirstPersonParkController>();
                extPark.ConfigureRuntime(null, cam, null, null, null);

                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv, 0, offerValet: false);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                car.transform.position = zone.CurbMetersToWorld((spot.StartMeters + spot.EndMeters) * 0.5f, lateralOffset: 6.5f);

                Assert.IsTrue(extPark.StartExternalPark(car, spot, zone));
                // Reserved while actively driving
                Assert.IsFalse(zone.CurbSolver.TryReserveSpot("other_car", spot.StartMeters, spot.EndMeters));

                extPark.ConfirmPark();
                // Left 6.5m away from the curb (>2.4m): targetSpot must be released and reservable again
                Assert.IsTrue(zone.CurbSolver.TryReserveSpot("other_car", spot.StartMeters, spot.EndMeters));
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Controller_TickSimulation_WhenCarDestroyedOrStateChanges_RestoresPlayerState()
        {
            var zoneGo = new GameObject("Zone");
            var playerGo = new GameObject("Player");
            var camRootGo = new GameObject("CameraRoot");
            var camGo = new GameObject("MainCamera");
            var car1Go = new GameObject("Car1");
            var car2Go = new GameObject("Car2");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.8f; veh.WidthMeters = 1.7f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal";

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                camRootGo.transform.SetParent(playerGo.transform, false);
                camGo.transform.SetParent(camRootGo.transform, false);
                var cam = camGo.AddComponent<Camera>();
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(camRootGo.transform, null);
                var keying = playerGo.AddComponent<CarKeyingController>();
                var raycaster = playerGo.AddComponent<InteractionRaycaster>();
                var extPark = playerGo.AddComponent<ExternalFirstPersonParkController>();
                extPark.ConfigureRuntime(fps, cam, null, null, null);

                // Case 1: car state changes away from ValetActive
                var car1 = car1Go.AddComponent<CarAIController>();
                car1.Initialize(zone, veh, drv, 0, offerValet: false);
                var spot1 = zone.CurbSolver.EvaluateSpot(10f, veh.LengthMeters);
                Assert.IsTrue(extPark.StartExternalPark(car1, spot1, zone));
                car1.CancelAndDepart();
                extPark.TickSimulation(1f, 0f, false, 0.05f, Vector2.zero);
                Assert.IsFalse(extPark.IsActive);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsTrue(keying.enabled);
                Assert.IsTrue(raycaster.enabled);

                // Case 2: car GameObject destroyed externally
                var car2 = car2Go.AddComponent<CarAIController>();
                car2.Initialize(zone, veh, drv, 0, offerValet: false);
                var spot2 = zone.CurbSolver.EvaluateSpot(22f, veh.LengthMeters);
                Assert.IsTrue(extPark.StartExternalPark(car2, spot2, zone));
                Object.DestroyImmediate(car2Go);
                extPark.TickSimulation(1f, 0f, false, 0.05f, Vector2.zero);
                Assert.IsFalse(extPark.IsActive);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.IsTrue(keying.enabled);
                Assert.IsTrue(raycaster.enabled);
            }
            finally
            {
                if (car2Go != null) Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Controller_CancelParkDeferredPauseRestore_RestoresPauseSuppressedOnNextUpdate()
        {
            var zoneGo = new GameObject("Zone");
            var playerGo = new GameObject("Player");
            var camRootGo = new GameObject("CameraRoot");
            var camGo = new GameObject("MainCamera");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.8f; veh.WidthMeters = 1.7f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal";

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                camRootGo.transform.SetParent(playerGo.transform, false);
                camGo.transform.SetParent(camRootGo.transform, false);
                var cam = camGo.AddComponent<Camera>();
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(camRootGo.transform, null);
                var extPark = playerGo.AddComponent<ExternalFirstPersonParkController>();
                extPark.ConfigureRuntime(fps, cam, null, null, null);

                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv, 0, offerValet: false);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);

                Assert.IsTrue(extPark.StartExternalPark(car, spot, zone));
                Assert.IsTrue(fps.IsPauseSuppressed);

                extPark.CancelPark(deferPauseRestore: true);
                Assert.IsFalse(extPark.IsActive);
                Assert.IsTrue(extPark.HasPendingPauseRestore);
                Assert.IsTrue(fps.IsPauseSuppressed, "Pause must remain suppressed on the same frame Esc cancels.");

                MethodInfo updateMethod = typeof(ExternalFirstPersonParkController)
                    .GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(updateMethod);
                updateMethod.Invoke(extPark, null);

                Assert.IsFalse(extPark.HasPendingPauseRestore);
                Assert.IsFalse(fps.IsPauseSuppressed, "Pause suppression must restore on the following Update.");
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
