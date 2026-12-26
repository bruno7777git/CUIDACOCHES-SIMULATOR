using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Track7
{
    public class MunicipalClampStateTests
    {
        private ItemSO _clampIron;

        [SetUp]
        public void SetUp()
        {
            _clampIron = ScriptableObject.CreateInstance<ItemSO>();
            _clampIron.Id = MunicipalClampState.ClampIronItemId;
            _clampIron.SellValue = MunicipalClampState.ClampIronSellValue;
            _clampIron.IsIllegal = true;
            _clampIron.MaxStack = 3;
        }

        [TearDown]
        public void TearDown()
        {
            if (_clampIron != null) Object.DestroyImmediate(_clampIron);
        }

        [Test]
        public void ClampState_StartWarning_IsIdempotentPerCarId()
        {
            var state = new MunicipalClampState();
            var first = state.StartWarning("car_1", "z1", Vector3.zero, 10f);
            var second = state.StartWarning("car_1", "z1", Vector3.one, 10f);

            Assert.AreSame(first, second);
            Assert.AreEqual(1, state.ActiveWarningCount);
        }

        [Test]
        public void ClampState_TickTransitionsWarningToClampedAfter10Seconds()
        {
            var state = new MunicipalClampState();
            state.StartWarning("car_1", "z1", Vector3.zero, 10f);

            var early = state.Tick(6f);
            Assert.AreEqual(0, early.Count);
            Assert.AreEqual(ClampPhase.Warning, state.GetRecord("car_1").Phase);

            var clamped = state.Tick(4f);
            Assert.AreEqual(1, clamped.Count);
            Assert.AreEqual(ClampPhase.Clamped, state.GetRecord("car_1").Phase);
            Assert.AreEqual(0, state.ActiveWarningCount);
            Assert.AreEqual(1, state.ActiveClampedCount);
        }

        [Test]
        public void ClampState_SweetTalk_ResolvesWithHighTrustOrFallbackCash()
        {
            var state = new MunicipalClampState();
            state.StartWarning("car_1", "z1", Vector3.zero);
            var ok = state.TryResolveSweetTalk("car_1", 90, true, roll01Override: 0.2f);
            Assert.IsTrue(ok.Success);
            Assert.AreEqual(0, ok.CashPaid);
            Assert.AreEqual(ClampPhase.Resolved, state.GetRecord("car_1").Phase);

            state.StartWarning("car_2", "z1", Vector3.zero);
            var wallet = new WalletSystem(25);
            var paid = state.TryResolveSweetTalk("car_2", 0, false, roll01Override: 0.99f, wallet: wallet);
            Assert.IsTrue(paid.Success);
            Assert.AreEqual(MunicipalClampState.SweetTalkFallbackCost, paid.CashPaid);
            Assert.AreEqual(5, wallet.Balance);

            state.StartWarning("car_3", "z1", Vector3.zero);
            var broke = state.TryResolveSweetTalk("car_3", 0, false, roll01Override: 0.99f, wallet: wallet);
            Assert.IsFalse(broke.Success);
            Assert.AreEqual(ClampPhase.Warning, state.GetRecord("car_3").Phase);
        }

        [Test]
        public void ClampState_ValetReposition_SucceedsOnlyInWarningPhase()
        {
            var state = new MunicipalClampState();
            state.StartWarning("car_warn", "z1", Vector3.zero);
            var ok = state.TryResolveValetReposition("car_warn");
            Assert.IsTrue(ok.Success);
            Assert.AreEqual(ClampResolutionMethod.ValetReposition, state.GetRecord("car_warn").ResolvedBy);

            state.StartWarning("car_clamp", "z1", Vector3.zero);
            state.Tick(10f);
            var fail = state.TryResolveValetReposition("car_clamp");
            Assert.IsFalse(fail.Success);
            Assert.AreEqual(ClampPhase.Clamped, state.GetRecord("car_clamp").Phase);
        }

        [Test]
        public void ClampState_BeginSawClamp_SucceedsOnlyInClampedPhase_AndReusesLockpickLogic()
        {
            var state = new MunicipalClampState();
            state.StartWarning("car_1", "z1", Vector3.zero);
            Assert.IsNull(state.BeginSawClamp("car_1"));

            state.Tick(10f);
            var logic = state.BeginSawClamp("car_1");
            Assert.IsNotNull(logic);
            Assert.IsInstanceOf<LockpickMinigameLogic>(logic);
            Assert.AreEqual(MunicipalClampState.ClampLockpickPins, logic.PinsRequired);
        }

        [Test]
        public void ClampState_SawClampSuccess_DropsClampIronOrRecordsPendingId()
        {
            var state = new MunicipalClampState();
            var bag = new InventoryBag(4);

            // With asset
            state.StartWarning("car_inv", "z1", Vector3.zero);
            state.Tick(10f);
            var logic1 = state.BeginSawClamp("car_inv", pins: 1, greenZone: 0.9f, speed: 1f);
            logic1.Tick(0.5f);
            var res1 = state.ResolveSawClampStrike("car_inv", hasWitness: false, inventory: bag, clampIronAsset: _clampIron);
            Assert.IsTrue(res1.Success);
            Assert.AreEqual(MunicipalClampState.ClampIronItemId, res1.DroppedItemId);
            Assert.AreEqual(1, bag.GetCount(MunicipalClampState.ClampIronItemId));

            // Without asset -> pending fallback
            state.StartWarning("car_pending", "z1", Vector3.zero);
            state.Tick(10f);
            var logic2 = state.BeginSawClamp("car_pending", pins: 1, greenZone: 0.9f, speed: 1f);
            logic2.Tick(0.5f);
            var res2 = state.ResolveSawClampStrike("car_pending", hasWitness: false, inventory: null, clampIronAsset: null);
            Assert.IsTrue(res2.Success);
            Assert.AreEqual(1, state.PendingDroppedItemIds.Count);
            Assert.AreEqual(MunicipalClampState.ClampIronItemId, state.PendingDroppedItemIds[0]);
        }

        [Test]
        public void ClampState_SawClampSuccess_FlagsCrimeOnlyWhenWitnessed()
        {
            var state = new MunicipalClampState();

            state.StartWarning("car_quiet", "z1", Vector3.zero);
            state.Tick(10f);
            var l1 = state.BeginSawClamp("car_quiet", pins: 1, greenZone: 0.9f, speed: 1f);
            l1.Tick(0.5f);
            Assert.IsFalse(state.ResolveSawClampStrike("car_quiet", hasWitness: false).EmittedCrime);

            state.StartWarning("car_seen", "z1", Vector3.zero);
            state.Tick(10f);
            var l2 = state.BeginSawClamp("car_seen", pins: 1, greenZone: 0.9f, speed: 1f);
            l2.Tick(0.5f);
            Assert.IsTrue(state.ResolveSawClampStrike("car_seen", hasWitness: true).EmittedCrime);
        }

        [Test]
        public void ClampState_SawClampFailure_TriggersAlarmAndAllowsRetry()
        {
            var state = new MunicipalClampState();
            state.StartWarning("car_1", "z1", Vector3.zero);
            state.Tick(10f);

            var logic = state.BeginSawClamp("car_1", pins: 2, greenZone: 0.2f, speed: 1f);
            logic.AlarmChance = 1f;
            logic.AlarmRollOverride = 0f;

            // Pointer starts at 0 -> outside center 0.5 +/- 0.1
            var miss1 = state.ResolveSawClampStrike("car_1", hasWitness: false);
            Assert.IsFalse(miss1.Success);
            Assert.IsFalse(miss1.TriggeredAlarm);

            var miss2 = state.ResolveSawClampStrike("car_1", hasWitness: false);
            Assert.IsFalse(miss2.Success);
            Assert.IsTrue(miss2.TriggeredAlarm);
            Assert.IsNull(state.GetRecord("car_1").ActiveSawLogic);

            // Retry allowed
            var retry = state.BeginSawClamp("car_1");
            Assert.IsNotNull(retry);
        }

        [Test]
        public void ClampState_DrainPendingDroppedItemIds_ReturnsAndClearsList()
        {
            var state = new MunicipalClampState();
            state.StartWarning("car_p", "z1", Vector3.zero);
            state.Tick(10f);
            var logic = state.BeginSawClamp("car_p", pins: 1, greenZone: 0.9f, speed: 1f);
            logic.Tick(0.5f);
            Assert.IsTrue(state.ResolveSawClampStrike("car_p", hasWitness: false).Success);

            var drained = state.DrainPendingDroppedItemIds();
            Assert.AreEqual(1, drained.Count);
            Assert.AreEqual(MunicipalClampState.ClampIronItemId, drained[0]);
            Assert.AreEqual(0, state.PendingDroppedItemIds.Count);
        }
    }
}
