using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Jobs;

namespace Cuidacoches.Tests.EditMode.Track7
{
    public class CorruptCopTipoffTests
    {
        private GameObject _go;
        private PoliceBribeRuntime _runtime;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _go = new GameObject("PoliceBribeRuntime_Test");
            _runtime = _go.AddComponent<PoliceBribeRuntime>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_go != null) Object.DestroyImmediate(_go);
            EventBus.ClearAll();
        }

        [Test]
        public void Tipoff_SendsSmsBeforePoliceRaid_WhenCaboSosaTrustAtLeast30()
        {
            var logic = new CorruptCopTipoffLogic();
            var decision = logic.EvaluateRaidTipoff(
                CorruptCopTipoffLogic.PoliceRaidEventId,
                "zone_centro",
                30,
                new BribeLedger(),
                1,
                TimeBlock.Morning);

            Assert.IsTrue(decision.ShouldSend);
            Assert.IsFalse(decision.ViaProtectionLedger);
            Assert.AreEqual(CorruptCopTipoffLogic.TipoffMessageKey, decision.MessageKey);
        }

        [Test]
        public void Tipoff_SendsSmsBeforePoliceRaid_WhenZoneIsProtectedInLedger()
        {
            var logic = new CorruptCopTipoffLogic();
            var ledger = new BribeLedger();
            ledger.GrantProtectionDirect("zone_centro", 2, 45);

            var decision = logic.EvaluateRaidTipoff(
                CorruptCopTipoffLogic.PoliceRaidEventId,
                "zone_centro",
                0,
                ledger,
                1,
                TimeBlock.Afternoon);

            Assert.IsTrue(decision.ShouldSend);
            Assert.IsTrue(decision.ViaProtectionLedger);
            Assert.AreEqual(CorruptCopTipoffLogic.TipoffMessageKey, decision.MessageKey);
        }

        [Test]
        public void Tipoff_DoesNotSend_WhenLowTrustAndNoProtection()
        {
            var logic = new CorruptCopTipoffLogic();
            var decision = logic.EvaluateRaidTipoff(
                CorruptCopTipoffLogic.PoliceRaidEventId,
                "zone_centro",
                15,
                new BribeLedger(),
                1,
                TimeBlock.Morning);

            Assert.IsFalse(decision.ShouldSend);
        }

        [Test]
        public void Tipoff_DoesNotSendForOtherEvents_AndRespectsBlockCooldown()
        {
            var logic = new CorruptCopTipoffLogic();
            var other = logic.EvaluateRaidTipoff("event_match_day", "zone_centro", 80, new BribeLedger(), 1, TimeBlock.Morning);
            Assert.IsFalse(other.ShouldSend);

            var first = logic.EvaluateRaidTipoff(CorruptCopTipoffLogic.PoliceRaidEventId, "zone_centro", 80, new BribeLedger(), 1, TimeBlock.Morning);
            var duplicate = logic.EvaluateRaidTipoff(CorruptCopTipoffLogic.PoliceRaidEventId, "zone_centro", 80, new BribeLedger(), 1, TimeBlock.Morning);
            var nextBlock = logic.EvaluateRaidTipoff(CorruptCopTipoffLogic.PoliceRaidEventId, "zone_centro", 80, new BribeLedger(), 1, TimeBlock.Afternoon);

            Assert.IsTrue(first.ShouldSend);
            Assert.IsFalse(duplicate.ShouldSend);
            Assert.IsTrue(nextBlock.ShouldSend);
        }

        [Test]
        public void PoliceBribeRuntime_PublishesTipoffAndPhoneMessage_OnPoliceRaidEvent()
        {
            var trust = new ContactTrustState();
            trust.SetTrust(ContactTrustState.ContactCaboSosa, 45);
            _runtime.Configure(new WalletSystem(100), new InventoryBag(4), trust);

            var tipoffs = new List<PoliceTipoffReceivedEvent>();
            var messages = new List<PhoneMessageReceivedEvent>();
            EventBus.Subscribe<PoliceTipoffReceivedEvent>(e => tipoffs.Add(e));
            EventBus.Subscribe<PhoneMessageReceivedEvent>(e => messages.Add(e));

            EventBus.Publish(new CityEventStartedEvent(CorruptCopTipoffLogic.PoliceRaidEventId, "zone_sur"));

            Assert.AreEqual(1, tipoffs.Count);
            Assert.AreEqual("zone_sur", tipoffs[0].ZoneId);
            Assert.AreEqual(45, tipoffs[0].TrustLevel);
            Assert.IsFalse(tipoffs[0].ViaProtectionLedger);
            Assert.AreEqual(1, messages.Count);
            Assert.AreEqual("El Cabo Sosa", messages[0].Sender);
            Assert.AreEqual(CorruptCopTipoffLogic.TipoffMessageKey, messages[0].MessageKey);
        }
    }
}
