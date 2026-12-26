using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Track7
{
    public class DoubleParkClampRuntimeTests
    {
        private sealed class FakeWitness : IPerceptionWitness
        {
            public string WitnessId => "fake_witness";
            public Vector3 Position => Vector3.zero;
            public bool CanSee { get; set; } = true;

            public bool CanPerceiveEvent(Vector3 eventPosition, float visibilityRadius) => CanSee;
            public bool CanSeeEvent(Vector3 eventPosition, float visibilityRadius) => CanSee;
            public void OnCrimeWitnessed(CrimeCommittedEvent crimeEvent) { }
        }

        private GameObject _go;
        private DoubleParkClampRuntime _runtime;
        private WalletSystem _wallet;
        private BribeLedger _ledger;
        private CrimeWitnessSystem _witnessSystem;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _wallet = new WalletSystem(0);
            _ledger = new BribeLedger();
            _go = new GameObject("DoubleParkClampRuntime_Test");
            _witnessSystem = _go.AddComponent<CrimeWitnessSystem>();
            _runtime = _go.AddComponent<DoubleParkClampRuntime>();
            _runtime.Configure(_wallet, new InventoryBag(4), _ledger, _witnessSystem, null, 123);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            EventBus.ClearAll();
        }

        [Test]
        public void Runtime_IllegalParking_AwardsBonusTipAndSkipsLegalOrCrashed()
        {
            _runtime.InspectorRollOverride = 0.99f; // skip warning
            _runtime.SetWorldContext(TimeBlock.Afternoon, isMatchDay: true, isPoliceRaidActive: false, isRaining: false);

            // Legal ignored
            EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Good, 20, 10, isIllegalZone: false));
            Assert.AreEqual(0, _wallet.Balance);

            // Crashed illegal gives 0 bonus
            EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Crashed, 20, 0, isIllegalZone: true));
            Assert.AreEqual(0, _wallet.Balance);
            Assert.AreEqual(0, _runtime.GetLastBonusTip());

            // Valid illegal gives 2.2x -> bonus +1.2x = 24
            EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Good, 20, 10, isIllegalZone: true));
            Assert.AreEqual(24, _runtime.GetLastBonusTip());
            Assert.AreEqual(24, _wallet.Balance);
        }

        [Test]
        public void Runtime_Tick_PublishesVehicleClampedEventWhenWarningExpires()
        {
            var clampedEvents = new List<VehicleClampedEvent>();
            EventBus.Subscribe<VehicleClampedEvent>(e => clampedEvents.Add(e));

            Assert.IsTrue(_runtime.TriggerWarningForTesting("car_dp", "z1", Vector3.zero, 10f));
            Assert.AreEqual(1, clampedEvents.Count);
            Assert.IsFalse(clampedEvents[0].IsActiveClamp);

            _runtime.TickSimulation(10f);
            Assert.AreEqual(2, clampedEvents.Count);
            Assert.IsTrue(clampedEvents[1].IsActiveClamp);
            Assert.AreEqual("car_dp", clampedEvents[1].CarId);
        }

        [Test]
        public void Runtime_SawClampWithWitness_PublishesVandalismCrimeAndClampRemovedEvent()
        {
            _witnessSystem.Router.RegisterWitness(new FakeWitness { CanSee = true });

            var crimes = new List<CrimeCommittedEvent>();
            var removed = new List<ClampRemovedEvent>();
            EventBus.Subscribe<CrimeCommittedEvent>(e => crimes.Add(e));
            EventBus.Subscribe<ClampRemovedEvent>(e => removed.Add(e));

            _runtime.TriggerWarningForTesting("car_saw", "z1", Vector3.zero, 5f);
            _runtime.TickSimulation(5f);

            var logic = _runtime.BeginSawClamp("car_saw");
            Assert.IsNotNull(logic);

            // Force pointer cleanly into center green zone (0.5)
            float stepToCenter = 0.5f / logic.SpeedPerSec;
            _runtime.TickSimulation(stepToCenter);
            var strike1 = _runtime.StrikeSawClamp("car_saw");
            Assert.IsFalse(strike1.Success);

            var strike2 = _runtime.StrikeSawClamp("car_saw");
            Assert.IsTrue(strike2.Success);
            Assert.IsTrue(strike2.EmittedCrime);
            Assert.AreEqual(1, crimes.Count);
            Assert.AreEqual(CrimeType.Vandalism, crimes[0].CrimeType);
            Assert.AreEqual(1, removed.Count);
            Assert.AreEqual("SawClamp", removed[0].ResolutionMethod);
            Assert.AreEqual(MunicipalClampState.ClampIronItemId, removed[0].DroppedItemId);
            Assert.IsTrue(removed[0].WasWitnessed);
        }

        [Test]
        public void Runtime_IntegratesBribeLedgerRiskMitigationEndToEnd()
        {
            _runtime.SetWorldContext(TimeBlock.Morning, isMatchDay: false, isPoliceRaidActive: false, isRaining: false);
            _runtime.InspectorRollOverride = 0.20f; // below 0.30 base risk, above 0.105 protected risk

            // Protected zone mitigates risk -> no warning triggered
            _ledger.GrantProtectionDirect("z_protected", 3, 45);
            EventBus.Publish(new ParkingCompletedEvent("z_protected", ParkingGrade.Good, 20, 10, isIllegalZone: true));
            Assert.AreEqual(0, _runtime.ClampState.ActiveWarningCount);

            // Unprotected zone -> warning triggered
            EventBus.Publish(new ParkingCompletedEvent("z_hot", ParkingGrade.Good, 20, 10, isIllegalZone: true));
            Assert.AreEqual(1, _runtime.ClampState.ActiveWarningCount);
        }

        [Test]
        public void Runtime_OnDisable_UnsubscribesFromEvents()
        {
            _runtime.SetWorldContext(TimeBlock.Morning, isMatchDay: false, isPoliceRaidActive: false, isRaining: false);
            _runtime.InspectorRollOverride = 0.01f;

            typeof(DoubleParkClampRuntime).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(_runtime, null);
            _go.SetActive(false);
            EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Good, 20, 10, isIllegalZone: true));

            Assert.AreEqual(0, _runtime.ClampState.ActiveWarningCount);
            Assert.AreEqual(0, _wallet.Balance);
        }

        [Test]
        public void Runtime_CancelClamp_RemovesRecordAndClearsSawLogic()
        {
            _runtime.TriggerWarningForTesting("car_cancel", "z1", Vector3.zero, 5f);
            _runtime.TickSimulation(5f);
            Assert.IsNotNull(_runtime.BeginSawClamp("car_cancel"));

            Assert.IsTrue(_runtime.CancelClamp("car_cancel"));
            Assert.IsNull(_runtime.ClampState.GetRecord("car_cancel"));
            Assert.IsFalse(_runtime.CancelClamp("car_cancel"));
        }

        [Test]
        public void Runtime_SawClampWithoutWitness_DoesNotEmitCrimeAndClearsResolvedRecord()
        {
            _witnessSystem.Router.RegisterWitness(new FakeWitness { CanSee = false });

            var crimes = new List<CrimeCommittedEvent>();
            var removed = new List<ClampRemovedEvent>();
            EventBus.Subscribe<CrimeCommittedEvent>(e => crimes.Add(e));
            EventBus.Subscribe<ClampRemovedEvent>(e => removed.Add(e));

            _runtime.TriggerWarningForTesting("car_quiet", "z1", Vector3.zero, 5f);
            _runtime.TickSimulation(5f);

            var logic = _runtime.BeginSawClamp("car_quiet");
            Assert.IsNotNull(logic);

            float stepToCenter = 0.5f / logic.SpeedPerSec;
            _runtime.TickSimulation(stepToCenter);
            _runtime.StrikeSawClamp("car_quiet");
            var strike2 = _runtime.StrikeSawClamp("car_quiet");

            Assert.IsTrue(strike2.Success);
            Assert.IsFalse(strike2.EmittedCrime);
            Assert.AreEqual(0, crimes.Count);
            Assert.AreEqual(1, removed.Count);
            Assert.IsFalse(removed[0].WasWitnessed);
            Assert.IsNull(_runtime.ClampState.GetRecord("car_quiet"));
        }
    }
}
