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

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class CarExitGuideAndWindowPaymentTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static (StreetZone zone, CarAIController car, WalletSystem wallet, VehicleArchetypeSO veh, DriverProfileSO drv)
            CreateParkedCarInState(CarState desiredState)
        {
            var zoneGo = new GameObject("Zone");
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());

            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 45; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f; drv.RefusePayChance = 0f; drv.BrakeDelaySeconds = 0.05f;

            var wallet = new WalletSystem(0);
            var carGo = new GameObject("Car");
            var car = carGo.AddComponent<CarAIController>();
            car.Initialize(zone, veh, drv);
            var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
            car.StartAutoPark(spot, wallet);
            car.TickAutoPark(3.2f);
            car.BeginOwnerReturn();
            car.NotifyOwnerBoarded();

            if (desiredState == CarState.OfferingPayment)
            {
                car.StartGuidedExit();
                for (int i = 0; i < 80 && car.State == CarState.GuidedExiting; i++)
                {
                    car.TickGuidedExit(0.1f, beckoning: true, isMoveBlocked: null);
                }
            }

            return (zone, car, wallet, veh, drv);
        }

        [Test]
        public void DriverWindowPaymentInteractable_CollectsTipOnce_AndPreventsDoubleCollect()
        {
            var (zone, car, wallet, veh, drv) = CreateParkedCarInState(CarState.OfferingPayment);
            var playerGo = new GameObject("Player");
            try
            {
                var window = car.GetComponentInChildren<DriverWindowPaymentInteractable>(true);
                Assert.IsNotNull(window);
                Assert.IsTrue(window.CanInteract);
                window.SetWallet(wallet);

                int collectedEvents = 0;
                int lastTip = 0;
                EventBus.Subscribe<ParkingTipCollectedEvent>(e => { collectedEvents++; lastTip = e.TipAmount; });

                window.Interact(playerGo);
                int firstBalance = wallet.Balance;
                Assert.Greater(firstBalance, 0);
                Assert.AreEqual(firstBalance, lastTip);
                Assert.AreEqual(1, collectedEvents);
                Assert.IsFalse(window.CanInteract);
                Assert.AreEqual(CarState.Leaving, car.State);

                // Second interaction must NOT pay again
                window.Interact(playerGo);
                Assert.AreEqual(firstBalance, wallet.Balance);
                Assert.AreEqual(1, collectedEvents);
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
        public void DriverWindowPaymentInteractable_RaycastFromSidewalk_HitsTriggerBeforeSolidCarBody()
        {
            var (zone, car, wallet, veh, drv) = CreateParkedCarInState(CarState.OfferingPayment);
            try
            {
                var window = car.GetComponentInChildren<DriverWindowPaymentInteractable>(true);
                Assert.IsNotNull(window);
                window.RefreshState();
                Physics.SyncTransforms();

                Vector3 origin = car.transform.position + new Vector3(-3.0f, 1.3f, 0f);
                Vector3 dir = (car.transform.position + new Vector3(0f, 1.0f, 0f) - origin).normalized;
                var hits = Physics.RaycastAll(origin, dir, 5f, ~0, QueryTriggerInteraction.Collide);
                System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

                Assert.Greater(hits.Length, 0);
                var firstInteractable = hits[0].collider.GetComponentInParent<DriverWindowPaymentInteractable>();
                Assert.AreSame(window, firstInteractable, "El hitbox de propina debe sobresalir de la carrocería para no quedar tapado por el BoxCollider sólido");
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
        public void CarExitGuideController_BeckonAdvancesToOfferingPayment_AndCancelRestoresPlayerState()
        {
            var (zone, car, wallet, veh, drv) = CreateParkedCarInState(CarState.WaitingForExitGuide);
            var playerGo = new GameObject("Player");
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform, false);
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(camGo.transform, null);
                var cam = camGo.AddComponent<Camera>();
                var dispatch = playerGo.AddComponent<ParkingDispatchController>();
                dispatch.ConfigureRuntime(zone, wallet, null, null, cam, null);

                var guide = playerGo.AddComponent<CarExitGuideController>();
                guide.ConfigureRuntime(fps, cam, dispatch, wallet);

                Assert.IsTrue(guide.BeginGuidingExit(car));
                Assert.IsTrue(guide.IsGuiding);
                Assert.IsTrue(fps.IsMovementLocked);
                Assert.AreEqual(CarState.GuidedExiting, car.State);

                // Cancel restores player flags cleanly
                guide.CancelGuiding();
                Assert.IsFalse(guide.IsGuiding);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.AreEqual(CarState.WaitingForExitGuide, car.State);

                // Re-enter and beckon to completion without collision
                Assert.IsTrue(guide.BeginGuidingExit(car));
                for (int i = 0; i < 80 && guide.IsGuiding; i++)
                {
                    guide.TickGuideInput(0.1f, beckonPressed: true, cancelPressed: false, isMoveBlockedOverride: (_, __, ___, ____) => false);
                }
                Assert.IsFalse(guide.IsGuiding);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.AreEqual(CarState.OfferingPayment, car.State);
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
        public void CarExitGuideController_CollisionDuringExit_CancelsTipAndPublishesVandalism()
        {
            var (zone, car, wallet, veh, drv) = CreateParkedCarInState(CarState.WaitingForExitGuide);
            var playerGo = new GameObject("Player");
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform, false);
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                fps.ConfigureForSetup(camGo.transform, null);
                var cam = camGo.AddComponent<Camera>();
                var dispatch = playerGo.AddComponent<ParkingDispatchController>();
                var guide = playerGo.AddComponent<CarExitGuideController>();
                guide.ConfigureRuntime(fps, cam, dispatch, wallet);

                int vandalismCount = 0;
                EventBus.Subscribe<CrimeCommittedEvent>(e =>
                {
                    if (e.CrimeType == CrimeType.Vandalism) vandalismCount++;
                });

                Assert.IsTrue(guide.BeginGuidingExit(car));
                guide.TickGuideInput(0.2f, beckonPressed: true, cancelPressed: false, isMoveBlockedOverride: (_, __, ___, ____) => true);

                Assert.IsFalse(guide.IsGuiding);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.AreEqual(CarState.Leaving, car.State);
                Assert.AreEqual(0, wallet.Balance);
                Assert.AreEqual(0, car.PendingOfferedTipAmount);
                Assert.AreEqual(1, vandalismCount);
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
    }
}
