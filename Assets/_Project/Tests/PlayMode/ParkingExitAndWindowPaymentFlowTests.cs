using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.PlayMode
{
    public class ParkingExitAndWindowPaymentFlowTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static (GameObject root, StreetZone zone, CarAIController car, WalletSystem wallet,
            CarExitGuideController guide, ExternalFirstPersonParkController extPark,
            GameObject playerGo, VehicleArchetypeSO veh, DriverProfileSO drv) BuildFlowRig()
        {
            var root = new GameObject("ExitFlowRig");
            root.transform.position = new Vector3(500f, 0f, 500f);
            var zoneGo = new GameObject("Zone");
            zoneGo.transform.SetParent(root.transform, false);
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());

            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact";
            veh.LengthMeters = 3.6f;
            veh.WidthMeters = 1.7f;
            veh.BaseTipAmount = 40;
            veh.BaseTipMultiplier = 1f;

            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal";
            drv.TipMultiplier = 1f;
            drv.RefusePayChance = 0f;
            drv.BrakeDelaySeconds = 0.05f;

            var wallet = new WalletSystem(0);

            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(root.transform, false);
            playerGo.transform.position = root.transform.position + new Vector3(-2.5f, 0f, 12f);
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform, false);
            var cam = camGo.AddComponent<Camera>();
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            fps.ConfigureForSetup(camGo.transform, null);
            var dispatch = playerGo.AddComponent<ParkingDispatchController>();
            dispatch.ConfigureRuntime(zone, wallet, null, null, cam, null);
            var extPark = playerGo.AddComponent<ExternalFirstPersonParkController>();
            extPark.ConfigureRuntime(fps, cam, dispatch, null, wallet);
            dispatch.SetExternalParkController(extPark);
            var guide = playerGo.AddComponent<CarExitGuideController>();
            guide.ConfigureRuntime(fps, cam, dispatch, wallet);
            dispatch.SetExitGuideController(guide);

            var carGo = new GameObject("Car");
            carGo.transform.SetParent(root.transform, false);
            var car = carGo.AddComponent<CarAIController>();
            car.Initialize(zone, veh, drv, 0, offerValet: false);

            return (root, zone, car, wallet, guide, extPark, playerGo, veh, drv);
        }

        [UnityTest]
        public IEnumerator FullCycle_ParkPov_OwnerWalksAndReturns_GuidedExit_ManualWindowPayment()
        {
            var (root, zone, car, wallet, guide, extPark, playerGo, veh, drv) = BuildFlowRig();
            try
            {
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                float centerZ = (spot.StartMeters + spot.EndMeters) * 0.5f;
                car.transform.position = zone.CurbMetersToWorld(centerZ, 0f);
                car.transform.rotation = zone.CurbOrigin.rotation;

                Assert.IsTrue(extPark.StartExternalPark(car, spot, zone));
                extPark.ConfirmPark();
                yield return null;

                // 1. No auto-payment on park; car is Parked and owner NPC spawned walking away
                Assert.AreEqual(CarState.Parked, car.State);
                Assert.AreEqual(0, wallet.Balance);
                var ownerCtrl = car.GetComponent<CarDriverNpcController>();
                Assert.IsNotNull(ownerCtrl);
                Assert.IsNotNull(ownerCtrl.OwnerNpcObject);

                for (int i = 0; i < 60 && !ownerCtrl.IsAway; i++)
                {
                    ownerCtrl.TickOwner(0.25f);
                }
                Assert.IsTrue(ownerCtrl.IsAway);

                // 2. Owner returns and boards -> WaitingForExitGuide
                car.BeginOwnerReturn();
                Assert.AreEqual(CarState.OwnerReturning, car.State);
                for (int i = 0; i < 80 && car.State == CarState.OwnerReturning; i++)
                {
                    car.TickMovement(0.2f);
                }
                Assert.AreEqual(CarState.WaitingForExitGuide, car.State);

                // 3. Player guides exit with "dale, dale" until car reaches lane -> OfferingPayment
                var exitInteractable = car.GetComponentInChildren<CarExitInteractable>(true);
                Assert.IsNotNull(exitInteractable);
                Assert.IsTrue(exitInteractable.CanInteract);
                exitInteractable.Interact(playerGo);
                Assert.IsTrue(guide.IsGuiding);
                Assert.AreEqual(CarState.GuidedExiting, car.State);

                for (int i = 0; i < 80 && guide.IsGuiding; i++)
                {
                    guide.TickGuideInput(0.1f, beckonPressed: true, cancelPressed: false, isMoveBlockedOverride: (_, __, ___, ____) => false);
                    yield return null;
                }
                Assert.IsFalse(guide.IsGuiding);
                Assert.AreEqual(CarState.OfferingPayment, car.State);
                Assert.AreEqual(0, wallet.Balance);

                // 4. Player collects tip at driver's window -> Wallet credited & car Leaves
                var window = car.GetComponentInChildren<DriverWindowPaymentInteractable>(true);
                Assert.IsNotNull(window);
                Assert.IsTrue(window.CanInteract);
                window.SetWallet(wallet);
                window.Interact(playerGo);
                yield return null;

                Assert.Greater(wallet.Balance, 0);
                Assert.IsFalse(window.CanInteract);
                Assert.AreEqual(CarState.Leaving, car.State);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(veh);
                Object.Destroy(drv);
            }
        }

        [UnityTest]
        public IEnumerator ExitFlow_BusyPlayerMissesExit_CarDepartsAutonomouslyAndFreesSpot()
        {
            var (root, zone, car, wallet, _, extPark, _, veh, drv) = BuildFlowRig();
            try
            {
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                float centerZ = (spot.StartMeters + spot.EndMeters) * 0.5f;
                car.transform.position = zone.CurbMetersToWorld(centerZ, 0f);
                car.transform.rotation = zone.CurbOrigin.rotation;

                Assert.IsTrue(extPark.StartExternalPark(car, spot, zone));
                extPark.ConfirmPark();
                yield return null;

                car.BeginOwnerReturn();
                car.NotifyOwnerBoarded();
                Assert.AreEqual(CarState.WaitingForExitGuide, car.State);

                // Let patience expire without guiding -> car exits autonomously and frees curb
                car.TickMovement(16f);
                for (int i = 0; i < 60 && car.State != CarState.Leaving && car.State != CarState.Despawned; i++)
                {
                    car.TickMovement(0.1f);
                    yield return null;
                }

                Assert.AreEqual(CarState.Leaving, car.State);
                Assert.AreEqual(0, wallet.Balance);
                Assert.IsTrue(zone.CurbSolver.TryReserveSpot("replacement_car", spot.StartMeters, spot.EndMeters));
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(veh);
                Object.Destroy(drv);
            }
        }
    }
}
