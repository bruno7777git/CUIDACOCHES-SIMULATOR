using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Jobs;

namespace Cuidacoches.Tests.EditMode.Track7
{
    public class StreetJobsRuntimeTests
    {
        private GameObject _go;
        private StreetJobsRuntime _runtime;
        private WalletSystem _wallet;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _wallet = new WalletSystem(0);
            _go = new GameObject("StreetJobsRuntime_Test");
            _runtime = _go.AddComponent<StreetJobsRuntime>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            EventBus.ClearAll();
        }

        [Test]
        public void Runtime_SubscribesToAllGameplayEvents_AndAdvancesJobs()
        {
            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("j_park", ContactTrustState.ContactLaBeba, StreetJobObjectiveType.ParkCars, 1, 20, 10, 5),
                new StreetJobDefinition("j_clean", ContactTrustState.ContactElNegro, StreetJobObjectiveType.CleanWindshields, 1, 20, 10, 5),
                new StreetJobDefinition("j_scratch", ContactTrustState.ContactElNegro, StreetJobObjectiveType.ScratchCars, 1, 20, 10, 5),
                new StreetJobDefinition("j_loot", ContactTrustState.ContactElNegro, StreetJobObjectiveType.LootCars, 1, 20, 10, 5),
                new StreetJobDefinition("j_sell", ContactTrustState.ContactLaBeba, StreetJobObjectiveType.SellItems, 2, 20, 10, 5)
            };
            _runtime.Configure(_wallet, new ContactTrustState(), catalog);

            Assert.IsTrue(_runtime.DebugForceAssign("j_park"));
            Assert.IsTrue(_runtime.DebugForceAssign("j_clean"));
            EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Good, 15, 10, false));
            EventBus.Publish(new WindshieldCleanedEvent("c1", 10, false, true));
            Assert.AreEqual(2, _runtime.Board.CompletedCount);

            Assert.IsTrue(_runtime.DebugForceAssign("j_scratch"));
            Assert.IsTrue(_runtime.DebugForceAssign("j_loot"));
            EventBus.Publish(new CarScratchedEvent("c2", Vector3.zero));
            EventBus.Publish(new CarLootedEvent("c3", true, false, 15));
            Assert.AreEqual(4, _runtime.Board.CompletedCount);

            Assert.IsTrue(_runtime.DebugForceAssign("j_sell"));
            EventBus.Publish(new ItemSoldEvent("fence", "item_radio", 2, 40));
            Assert.AreEqual(5, _runtime.Board.CompletedCount);
            Assert.AreEqual(100, _wallet.Balance);
        }

        [Test]
        public void Runtime_IgnoresCrashedParkingAndInsultedZeroTipWindshield()
        {
            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("j_park", ContactTrustState.ContactLaBeba, StreetJobObjectiveType.ParkCars, 1, 20, 10, 5),
                new StreetJobDefinition("j_clean", ContactTrustState.ContactElNegro, StreetJobObjectiveType.CleanWindshields, 1, 20, 10, 5)
            };
            _runtime.Configure(_wallet, new ContactTrustState(), catalog);
            _runtime.DebugForceAssign("j_park");
            _runtime.DebugForceAssign("j_clean");

            EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Crashed, 0, 0, true));
            EventBus.Publish(new WindshieldCleanedEvent("c1", 0, true, true));

            Assert.AreEqual(0, _runtime.Board.CompletedCount);
            Assert.AreEqual(2, _runtime.Board.ActiveJobs.Count);
        }

        [Test]
        public void Runtime_BribeResolvedAndClampRemovedEvents_CompleteMatchingJobs()
        {
            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("j_bribe", ContactTrustState.ContactCaboSosa, StreetJobObjectiveType.ResolveBribe, 1, 50, 15, 10, requireAcceptedBribe: true),
                new StreetJobDefinition("j_clamp", ContactTrustState.ContactElNegro, StreetJobObjectiveType.RemoveClamp, 1, 65, 20, 12)
            };
            _runtime.Configure(_wallet, new ContactTrustState(), catalog);
            _runtime.DebugForceAssign("j_bribe");
            _runtime.DebugForceAssign("j_clamp");

            EventBus.Publish(new BribeResolvedEvent("z1", "RejectedHigherFine", 40, 0, 1, false));
            Assert.AreEqual(0, _runtime.Board.CompletedCount);

            EventBus.Publish(new BribeResolvedEvent("z1", "Accepted", 35, 0, 1, true));
            EventBus.Publish(new ClampRemovedEvent("car_1", "z1", "SawClamp", "item_clamp_iron", false));

            Assert.AreEqual(2, _runtime.Board.CompletedCount);
            Assert.AreEqual(115, _wallet.Balance);
        }

        [Test]
        public void Runtime_UnsubscribesCleanlyOnDisable()
        {
            var catalog = new List<StreetJobDefinition>
            {
                new StreetJobDefinition("j_scratch", ContactTrustState.ContactElNegro, StreetJobObjectiveType.ScratchCars, 1, 20, 10, 5)
            };
            _runtime.Configure(_wallet, new ContactTrustState(), catalog);
            _runtime.DebugForceAssign("j_scratch");

            typeof(StreetJobsRuntime).GetMethod("OnDisable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(_runtime, null);
            _go.SetActive(false);
            EventBus.Publish(new CarScratchedEvent("c2", Vector3.zero));

            Assert.AreEqual(0, _runtime.Board.CompletedCount);
            Assert.AreEqual(1, _runtime.Board.ActiveJobs.Count);
        }
    }
}
