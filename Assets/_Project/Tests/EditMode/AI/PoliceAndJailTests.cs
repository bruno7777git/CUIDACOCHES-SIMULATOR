using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Tests.EditMode.AI
{
    public class PoliceAndJailTests
    {
        [Test]
        public void Harass_RespectsGlobalCooldownAndSkipsLowHealthOrRecentRelease()
        {
            var police = new PoliceBrainState();
            Assert.IsFalse(police.TryTriggerHarass(100f, playerHealth: 20f, justReleasedFromJail: false, startFrisk: true));
            Assert.IsFalse(police.TryTriggerHarass(100f, playerHealth: 90f, justReleasedFromJail: true, startFrisk: true));
            Assert.IsTrue(police.TryTriggerHarass(500f, playerHealth: 90f, justReleasedFromJail: false, startFrisk: false));
            Assert.IsFalse(police.TryTriggerHarass(600f, playerHealth: 90f, justReleasedFromJail: false, startFrisk: false));
            Assert.IsTrue(police.TryTriggerHarass(1000f, playerHealth: 90f, justReleasedFromJail: false, startFrisk: true));
        }

        [Test]
        public void FriskCheck_CleanPlayerGetsReleasedAfter3Seconds()
        {
            var police = new PoliceBrainState();
            Assert.IsTrue(police.TryTriggerHarass(500f, 100f, false, startFrisk: true));
            Assert.AreEqual(FriskOutcome.InProgress, police.TickFrisk(1.5f, playerStayedStill: true, hasContraband: false));
            Assert.AreEqual(FriskOutcome.CleanReleased, police.TickFrisk(2.0f, playerStayedStill: true, hasContraband: false));
            Assert.AreEqual(NpcBrainState.Patrol, police.State);
        }

        [Test]
        public void FriskCheck_WithIllegalItemTriggersArrest()
        {
            var police = new PoliceBrainState();
            police.TryTriggerHarass(500f, 100f, false, startFrisk: true);
            Assert.AreEqual(FriskOutcome.ContrabandArrest, police.TickFrisk(3.1f, playerStayedStill: true, hasContraband: true));
            Assert.GreaterOrEqual(police.WantedLevel, 1);
        }

        [Test]
        public void FriskCheck_FleeingTriggersChase()
        {
            var police = new PoliceBrainState();
            police.TryTriggerHarass(500f, 100f, false, startFrisk: true);
            Assert.AreEqual(FriskOutcome.FledChase, police.TickFrisk(0.5f, playerStayedStill: false, hasContraband: false));
            Assert.AreEqual(NpcBrainState.Chase, police.State);
        }

        [Test]
        public void SearchState_ClearsAlertAfterLosingLineOfSightFor25Seconds()
        {
            var police = new PoliceBrainState();
            police.RegisterCrime(CrimeType.Vandalism);
            police.TickSearch(10f, hasLineOfSight: false);
            Assert.AreEqual(NpcBrainState.InvestigateCrime, police.State);
            Assert.Greater(police.WantedLevel, 0);

            police.TickSearch(16f, hasLineOfSight: false);
            Assert.AreEqual(NpcBrainState.Patrol, police.State);
            Assert.AreEqual(0, police.WantedLevel);
        }

        [Test]
        public void PoliceAssault_RequestsReinforcements()
        {
            var police = new PoliceBrainState();
            police.RegisterCrime(CrimeType.PoliceAssault);
            Assert.IsTrue(police.ReinforcementsRequested);
            Assert.GreaterOrEqual(police.WantedLevel, 2);
        }

        [Test]
        public void QuickFineJailHandler_WithZeroCashNeverGoesNegativeAndKeepsTentStash()
        {
            var wallet = new WalletSystem(0);
            var bag = new InventoryBag(6);
            var illegal = ScriptableObject.CreateInstance<ItemSO>();
            illegal.Id = "illegal_test";
            illegal.IsIllegal = true;
            illegal.MaxStack = 5;
            bag.TryAdd(illegal, 2);

            var stash = new TentStash();
            stash.SetStoredCashRaw(120);

            var handler = new QuickFineJailHandler(wallet, bag);
            ArrestResult result = handler.HandleArrest(new ArrestContext("cop_1", ArrestReason.FriskContraband, CrimeType.IllegalPossession, 50));

            Assert.AreEqual(0, result.FinePaid);
            Assert.AreEqual(0, wallet.Balance);
            Assert.AreEqual(2, result.ConfiscatedCount);
            Assert.AreEqual(0, bag.CountIllegalItems());
            Assert.AreEqual(120, stash.StoredCash);

            Object.DestroyImmediate(illegal);
        }
    }
}
