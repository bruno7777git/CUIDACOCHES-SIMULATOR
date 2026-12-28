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
    public class DeferredPaymentAndEvaluatorTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void ExitPaymentEvaluator_GoodPark_NoIssues_OffersTipWhenRngAboveRefuseChance()
        {
            var baseEval = new ParkingEvaluationResult(ParkingGrade.Good, 0.4f, false, 40, 12, false, false);
            var data = new PendingParkingData(baseEval);
            var decision = ExitPaymentEvaluator.Evaluate(data, refusePayChance: 0.1f, crashedOnExit: false, rngRoll01Pay: 0.5f);
            Assert.IsTrue(decision.WillPay);
            Assert.AreEqual(40, decision.FinalTipAmount);
        }

        [Test]
        public void ExitPaymentEvaluator_CrashedOnExit_OrScratched_OrOwnerAttacked_OrTheftSucceeded_RefusesPayment()
        {
            var baseEval = new ParkingEvaluationResult(ParkingGrade.Millimetric, 0.2f, false, 60, 25, false, false);
            Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval), 0f, crashedOnExit: true, 0.99f).WillPay);
            Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval) { IsScratched = true }, 0f, false, 0.99f).WillPay);
            Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval) { OwnerAttacked = true }, 0f, false, 0.99f).WillPay);
            Assert.IsFalse(ExitPaymentEvaluator.Evaluate(new PendingParkingData(baseEval) { TheftSucceeded = true }, 0f, false, 0.99f).WillPay);
        }

        [Test]
        public void ExitPaymentEvaluator_DefendedByPlayer_AddsDefenseBonusAndHalvesRefuseChance()
        {
            var baseEval = new ParkingEvaluationResult(ParkingGrade.Good, 0.4f, false, 40, 12, false, false);
            var data = new PendingParkingData(baseEval) { WasDefendedByPlayer = true, DefenseBonusAmount = 35 };
            var decision = ExitPaymentEvaluator.Evaluate(data, refusePayChance: 0.4f, crashedOnExit: false, rngRoll01Pay: 0.25f);
            Assert.IsTrue(decision.WillPay);
            Assert.AreEqual(75, decision.FinalTipAmount);
        }

        [Test]
        public void AutoPark_DoesNotAddMoneyToWalletOnPark_StoresPendingTip_AndPublishesZeroTip()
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
                var wallet = new WalletSystem(0);
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);

                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                Assert.IsTrue(car.StartAutoPark(spot, wallet));
                car.TickAutoPark(3.2f);

                Assert.AreEqual(CarState.Parked, car.State);
                Assert.AreEqual(1, completedCount);
                Assert.AreEqual(0, wallet.Balance);
                Assert.AreEqual(0, completedEvt.TipAmount);
                Assert.Greater(car.PendingPayment.BaseEvaluation.TipAmount, 0);
                Assert.IsFalse(car.PendingPayment.BaseEvaluation.RefusedPayment);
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
        public void CompleteParking_WhenCrashed_GoesDirectlyToLeaving()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "sedan"; veh.LengthMeters = 4.2f; veh.WidthMeters = 1.8f; veh.BaseTipAmount = 25; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.TipMultiplier = 1f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                car.EnterExternalFirstPersonPark(spot);

                var crashed = new ParkingEvaluationResult(ParkingGrade.Crashed, 0f, false, 0, 0, true, true);
                car.CompleteExternalFirstPersonPark(crashed, null);

                Assert.AreEqual(CarState.Leaving, car.State);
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
        public void ValetOffers_DisabledByDefault_InCarInitializeAndDispatch()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var dispatchGo = new GameObject("Dispatch");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "sedan"; veh.LengthMeters = 4.2f; veh.WidthMeters = 1.8f; veh.BaseTipAmount = 30; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "vip"; drv.ValetOfferChance = 1f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv, 0);

                var dispatch = dispatchGo.AddComponent<ParkingDispatchController>();
                Assert.IsFalse(dispatch.ValetOffersEnabled);
                Assert.IsFalse(car.IsValetOffered);
                Assert.IsFalse(dispatch.AcceptValetOffer(car));
            }
            finally
            {
                Object.DestroyImmediate(dispatchGo);
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
