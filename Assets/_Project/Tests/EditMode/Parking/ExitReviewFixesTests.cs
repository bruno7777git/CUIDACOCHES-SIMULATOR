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
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class ExitReviewFixesTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static (StreetZone zone, CarAIController car, WalletSystem wallet, VehicleArchetypeSO veh, DriverProfileSO drv)
            CreateCar(float curbZ, float length = 3.6f, float width = 1.7f)
        {
            var zoneGo = new GameObject("Zone");
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = length; veh.WidthMeters = width; veh.BaseTipAmount = 40; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.BrakeDelaySeconds = 0.05f;
            var wallet = new WalletSystem(0);
            var carGo = new GameObject("Car");
            var car = carGo.AddComponent<CarAIController>();
            car.Initialize(zone, veh, drv);
            var spot = zone.CurbSolver.EvaluateSpot(curbZ, veh.LengthMeters);
            car.StartAutoPark(spot, wallet);
            car.TickAutoPark(3.2f);
            return (zone, car, wallet, veh, drv);
        }

        [Test]
        public void Critical1_CarExitSession_WithReversePullOut_BacksUpBeforeTurningIntoLane()
        {
            var session = new CarExitSession(
                Vector3.zero,
                Quaternion.identity,
                new Vector3(2.6f, 0f, 5.5f),
                Quaternion.identity,
                exitSpeedMetersPerSec: 2.5f,
                brakeDelaySeconds: 0f,
                reversePullOutMeters: 1.0f);

            Assert.IsTrue(session.HasReversePullOut);
            session.Tick(0.25f, beckoning: true, isMoveBlocked: null);
            Assert.Less(session.CurrentPosition.z, 0f, "El auto debe retroceder primero cuando tiene poco margen adelante");

            for (int i = 0; i < 80 && !session.IsCompleted; i++)
            {
                session.Tick(0.1f, beckoning: true, isMoveBlocked: null);
            }
            Assert.IsTrue(session.IsCompleted);
            Assert.AreEqual(2.6f, session.CurrentPosition.x, 0.15f);
            Assert.AreEqual(5.5f, session.CurrentPosition.z, 0.15f);
        }

        [Test]
        public void Important1_DoubleParkClampRuntime_AwardsBonusOnManualWindowTipCollected()
        {
            var go = new GameObject("DP");
            var wallet = new WalletSystem(0);
            try
            {
                var witness = go.AddComponent<CrimeWitnessSystem>();
                var dp = go.AddComponent<DoubleParkClampRuntime>();
                dp.Configure(wallet, new InventoryBag(4), new BribeLedger(), witness, null, 42);
                dp.InspectorRollOverride = 0.99f;
                dp.SetWorldContext(TimeBlock.Afternoon, isMatchDay: true, isPoliceRaidActive: false, isRaining: false);

                // Park in illegal zone publishes TipAmount = 0 (deferred)
                EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Good, 0, 10, isIllegalZone: true));
                Assert.AreEqual(0, wallet.Balance);

                // Manual window collection on illegal zone triggers double-park bonus (+1.2x on 20 = 24)
                EventBus.Publish(new ParkingTipCollectedEvent("z1", "car_1", 20, false, isIllegalZone: true));
                Assert.AreEqual(24, dp.GetLastBonusTip());
                Assert.AreEqual(24, wallet.Balance);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Important2_OwnerKnockedOutDuringOwnerReturning_KeepsBodyAndRuns18sClearTimer()
        {
            var (zone, car, wallet, veh, drv) = CreateCar(14f);
            try
            {
                var ownerCtrl = car.GetComponent<CarDriverNpcController>();
                for (int i = 0; i < 60 && !ownerCtrl.IsAway; i++) ownerCtrl.TickOwner(0.25f);
                car.BeginOwnerReturn();
                Assert.AreEqual(CarState.OwnerReturning, car.State);

                var dmg = ownerCtrl.OwnerNpcObject.GetComponent<Damageable>();
                dmg.TakeDamage(100f, "Player", Vector3.zero, 0f);
                Assert.IsTrue(ownerCtrl.IsOwnerKnockedOut);

                // Next tick must NOT hide the knocked-out owner or jump to WaitingForExitGuide
                car.TickMovement(0.1f);
                Assert.AreEqual(CarState.OwnerReturning, car.State);
                Assert.IsTrue(ownerCtrl.OwnerNpcObject.activeSelf);
                Assert.Greater(ownerCtrl.KoClearTimerRemaining, 17f);

                // After 18s+ the car clears autonomously
                for (int i = 0; i < 80; i++) car.TickMovement(0.3f);
                Assert.AreEqual(CarState.Leaving, car.State);
            }
            finally
            {
                Object.DestroyImmediate(car.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Important3_BeginAutonomousClearAfterOwnerKo_RespectsSuppressAutoDespawn()
        {
            var (zone, car, wallet, veh, drv) = CreateCar(14f);
            try
            {
                car.IsBeingLooted = true;
                car.BeginAutonomousClearAfterOwnerKo();
                Assert.AreEqual(CarState.Parked, car.State);
                Assert.IsFalse(car.IsRunningAutonomousExit);

                car.IsBeingLooted = false;
                car.BeginAutonomousClearAfterOwnerKo();
                Assert.AreEqual(CarState.WaitingForExitGuide, car.State);
                Assert.IsTrue(car.IsRunningAutonomousExit);
            }
            finally
            {
                Object.DestroyImmediate(car.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Important5_InteractionRaycaster_DoesNotEraseExitGuidePrompt()
        {
            var (zone, car, wallet, veh, drv) = CreateCar(14f);
            var playerGo = new GameObject("Player");
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform, false);
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(camGo.transform, null);
                var cam = camGo.AddComponent<Camera>();
                var raycaster = playerGo.AddComponent<InteractionRaycaster>();
                var dispatch = playerGo.AddComponent<ParkingDispatchController>();
                var guide = playerGo.AddComponent<CarExitGuideController>();
                guide.ConfigureRuntime(fps, cam, dispatch, wallet);

                car.BeginOwnerReturn();
                car.NotifyOwnerBoarded();

                int hideCount = 0;
                EventBus.Subscribe<InteractionPromptEvent>(e => { if (!e.Visible) hideCount++; });

                Assert.IsTrue(guide.BeginGuidingExit(car));
                Assert.IsTrue(raycaster.ShouldYieldToExitGuide());
                Assert.AreEqual(0, hideCount);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(car.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Important6_CancelGuidedExit_PastMidCurve_ContinuesAutonomousExit()
        {
            var (zone, car, wallet, veh, drv) = CreateCar(14f);
            try
            {
                car.BeginOwnerReturn();
                car.NotifyOwnerBoarded();
                Assert.IsTrue(car.StartGuidedExit());

                // Advance past 35% of the curve into traffic lane
                for (int i = 0; i < 25 && car.ExitSession.Progress01 < 0.45f; i++)
                {
                    car.TickGuidedExit(0.1f, beckoning: true, isMoveBlocked: null);
                }
                Assert.GreaterOrEqual(car.ExitSession.Progress01, 0.35f);

                car.CancelGuidedExit();
                Assert.AreEqual(CarState.WaitingForExitGuide, car.State);
                Assert.IsTrue(car.IsRunningAutonomousExit);
            }
            finally
            {
                Object.DestroyImmediate(car.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void Important7_Leaving_RotatesCarTowardExitHeading()
        {
            var (zone, car, wallet, veh, drv) = CreateCar(14f);
            try
            {
                car.transform.position = zone.CurbMetersToWorld(16f, 0.8f);
                car.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
                car.CancelAndDepart();
                Assert.AreEqual(CarState.Leaving, car.State);

                float initialYaw = Mathf.DeltaAngle(0f, car.transform.eulerAngles.y);
                car.TickMovement(0.2f);
                float nextYaw = Mathf.DeltaAngle(0f, car.transform.eulerAngles.y);
                Assert.Less(Mathf.Abs(nextYaw - 4.2f), Mathf.Abs(initialYaw - 4.2f), "El auto debe girar hacia su rumbo de salida en Leaving");
            }
            finally
            {
                Object.DestroyImmediate(car.gameObject);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
