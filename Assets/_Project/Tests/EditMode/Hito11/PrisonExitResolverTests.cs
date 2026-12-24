using System.Collections.Generic;
using System;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Prison;

namespace Cuidacoches.Tests.EditMode.Hito11
{
    public class PrisonExitResolverTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static ArrestContext MakeContext()
        {
            return new ArrestContext("cop_1", ArrestReason.WitnessedCrime, CrimeType.Assault, 60);
        }

        private static PlayerRecognitionState MarkedRecognition()
        {
            var state = new PlayerRecognitionState();
            state.RegisterWitnessedCrime(new CrimeCommittedEvent(CrimeType.Assault, Vector3.zero, "Player", 14f, false), 1);
            return state;
        }

        [Test]
        public void PrisonExit_BrokePlayer_CanAlwaysServeSentenceWithZeroCash()
        {
            var session = new PrisonSessionState(MakeContext(), 0);
            var wallet = new WalletSystem(0);
            var recognition = MarkedRecognition();
            Assert.GreaterOrEqual(recognition.WantedStars, 1);

            var bail = PrisonExitResolver.TryExitByBail(session, wallet, recognition);
            Assert.IsFalse(bail.Success);
            Assert.AreEqual(0, wallet.Balance);
            Assert.GreaterOrEqual(recognition.WantedStars, 1);

            var serve = PrisonExitResolver.ExitByServeSentence(session, recognition);
            Assert.IsTrue(serve.Success);
            Assert.AreEqual(PrisonExitMethod.ServeSentence, serve.Method);
            Assert.AreEqual(0, serve.PaidAmount);
            Assert.AreEqual(0, recognition.WantedStars);
            Assert.AreEqual(4, serve.HoursLost);
            Assert.AreEqual(0, serve.WantedStarsOnExit);
        }

        [Test]
        public void PrisonExit_Bail_PaysFineClearsStarsAndLoses2Hours()
        {
            var session = new PrisonSessionState(MakeContext(), 0);
            int bailCost = session.BailCost;
            Assert.GreaterOrEqual(bailCost, 80);
            var wallet = new WalletSystem(bailCost + 20);
            var recognition = MarkedRecognition();
            var moneyEvents = new List<MoneyChangedEvent>();
            var exitEvents = new List<PrisonExitedEvent>();
            EventBus.Subscribe<MoneyChangedEvent>(moneyEvents.Add);
            EventBus.Subscribe<PrisonExitedEvent>(exitEvents.Add);

            var result = PrisonExitResolver.TryExitByBail(session, wallet, recognition);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(PrisonExitMethod.Bail, result.Method);
            Assert.AreEqual(bailCost, result.PaidAmount);
            Assert.AreEqual(20, wallet.Balance);
            Assert.AreEqual(0, recognition.WantedStars);
            Assert.AreEqual(2, result.HoursLost);
            Assert.Greater(moneyEvents.Count, 0);
            Assert.AreEqual(TransactionSource.PrisonBail, moneyEvents[moneyEvents.Count - 1].Source);
            Assert.AreEqual(1, exitEvents.Count);
            Assert.AreEqual(PrisonExitMethod.Bail, exitEvents[0].Method);
            Assert.AreEqual(bailCost, exitEvents[0].PaidAmount);
            Assert.AreEqual(2, exitEvents[0].HoursLost);
            Assert.AreEqual(0, exitEvents[0].WantedStarsOnExit);

            EventBus.Unsubscribe<MoneyChangedEvent>(moneyEvents.Add);
            EventBus.Unsubscribe<PrisonExitedEvent>(exitEvents.Add);
        }

        [Test]
        public void PrisonExit_EscapeSuccess_CostsZeroAndSets1To2WantedStars()
        {
            var session = new PrisonSessionState(MakeContext(), 0);
            var wallet = new WalletSystem(0);
            var recognition = new PlayerRecognitionState();

            var withoutTool = PrisonExitResolver.TryExitByEscape(session, true, recognition);
            Assert.IsFalse(withoutTool.Success);

            session.GrantEscapeTool();
            var failed = PrisonExitResolver.TryExitByEscape(session, false, recognition);
            Assert.IsFalse(failed.Success);
            session.OnEscapeCaught();

            var exitEvents = new List<PrisonExitedEvent>();
            EventBus.Subscribe<PrisonExitedEvent>(exitEvents.Add);
            var ok = PrisonExitResolver.TryExitByEscape(session, true, recognition);

            Assert.IsTrue(ok.Success);
            Assert.AreEqual(PrisonExitMethod.Escape, ok.Method);
            Assert.AreEqual(0, ok.PaidAmount);
            Assert.AreEqual(0, ok.HoursLost);
            Assert.That(recognition.WantedStars, Is.InRange(1, 2));
            Assert.AreEqual(recognition.WantedStars, ok.WantedStarsOnExit);
            Assert.AreEqual(1, exitEvents.Count);
            Assert.AreEqual(PrisonExitMethod.Escape, exitEvents[0].Method);
            EventBus.Unsubscribe<PrisonExitedEvent>(exitEvents.Add);
        }

        [Test]
        public void PrisonExit_Snitch_ClearsStarsAndAppliesStreetReputationPenalty()
        {
            var session = new PrisonSessionState(MakeContext(), 0);
            var recognition = MarkedRecognition();
            int appliedPenalty = 0;

            var result = PrisonExitResolver.ExitBySnitch(session, recognition, delta => appliedPenalty += delta);

            Assert.IsTrue(result.Success);
            Assert.AreEqual(PrisonExitMethod.Snitch, result.Method);
            Assert.AreEqual(0, result.PaidAmount);
            Assert.AreEqual(0, result.WantedStarsOnExit);
            Assert.AreEqual(0, recognition.WantedStars);
            Assert.AreEqual(-15, appliedPenalty);
            Assert.AreEqual(-15, result.ReputationPenalty);
        }
    }
}
