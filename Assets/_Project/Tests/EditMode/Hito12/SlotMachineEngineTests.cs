using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Gambling;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;

namespace Cuidacoches.Tests.EditMode.Hito12
{
    public class SlotMachineEngineTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static SlotMachineConfigSO MakeFlatConfig()
        {
            var config = ScriptableObject.CreateInstance<SlotMachineConfigSO>();
            config.GameId = "slots";
            config.MinBet = 5;
            config.MaxBet = 50;
            config.SymbolWeights = new[] { 1, 1, 1, 1, 1, 1, 1 };
            return config;
        }

        [Test]
        public void Slots_InsufficientBalance_ReturnsFalseAndDoesNotCharge()
        {
            var config = MakeFlatConfig();
            try
            {
                var engine = new SlotMachineEngine(config, 7);
                var wallet = new WalletSystem(10);
                var events = new List<GamblingRoundResolvedEvent>();
                EventBus.Subscribe<GamblingRoundResolvedEvent>(events.Add);

                var result = engine.TrySpin(25, wallet, _ => 6);

                Assert.IsFalse(result.Success);
                Assert.AreEqual(0, result.Payout);
                Assert.AreEqual(10, wallet.Balance);
                Assert.AreEqual(0, events.Count);

                var badBet = engine.TrySpin(0, wallet, _ => 6);
                Assert.IsFalse(badBet.Success);
                Assert.AreEqual(10, wallet.Balance);
                EventBus.Unsubscribe<GamblingRoundResolvedEvent>(events.Add);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Slots_Three777Croto_Pays40xJackpotWithGamblingSource()
        {
            var config = MakeFlatConfig();
            try
            {
                var engine = new SlotMachineEngine(config, 7);
                var wallet = new WalletSystem(100);
                var resolved = new List<GamblingRoundResolvedEvent>();
                var money = new List<MoneyChangedEvent>();
                EventBus.Subscribe<GamblingRoundResolvedEvent>(resolved.Add);
                EventBus.Subscribe<MoneyChangedEvent>(money.Add);

                var result = engine.TrySpin(25, wallet, _ => (int)SlotSymbol.SevenCroto);

                Assert.IsTrue(result.Success);
                Assert.IsTrue(result.IsJackpot);
                Assert.AreEqual(SlotSymbol.SevenCroto, result.Symbols[0]);
                Assert.AreEqual(SlotSymbol.SevenCroto, result.Symbols[1]);
                Assert.AreEqual(SlotSymbol.SevenCroto, result.Symbols[2]);
                Assert.AreEqual(25, result.Bet);
                Assert.AreEqual(40f, result.Multiplier, 0.001f);
                Assert.AreEqual(1000, result.Payout);
                Assert.AreEqual(1075, wallet.Balance);
                Assert.AreEqual(1, resolved.Count);
                Assert.AreEqual("slots", resolved[0].GameId);
                Assert.AreEqual(25, resolved[0].BetAmount);
                Assert.AreEqual(1000, resolved[0].PayoutAmount);
                Assert.AreEqual(TransactionSource.Gambling, money[0].Source);
                Assert.AreEqual(TransactionSource.Gambling, money[money.Count - 1].Source);
                EventBus.Unsubscribe<GamblingRoundResolvedEvent>(resolved.Add);
                EventBus.Unsubscribe<MoneyChangedEvent>(money.Add);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }

        [Test]
        public void Slots_TwoMatchingMediumSymbols_Pays1xTo15x_AndThreeDifferentPaysZero()
        {
            var config = MakeFlatConfig();
            try
            {
                var engine = new SlotMachineEngine(config, 7);
                Assert.AreEqual(0f, engine.EvaluatePayoutMultiplier(SlotSymbol.Limon, SlotSymbol.Birra, SlotSymbol.Auto), 0.001f);
                Assert.AreEqual(15f, engine.EvaluatePayoutMultiplier(SlotSymbol.Billete, SlotSymbol.Billete, SlotSymbol.Billete), 0.001f);
                Assert.AreEqual(4f, engine.EvaluatePayoutMultiplier(SlotSymbol.Limon, SlotSymbol.Limon, SlotSymbol.Limon), 0.001f);

                int call = 0;
                int[] pairRolls = { 0, 0, 1 };
                var walletPair = new WalletSystem(100);
                var pair = engine.TrySpin(5, walletPair, _ => pairRolls[call++]);
                Assert.IsTrue(pair.Success);
                Assert.GreaterOrEqual(pair.Multiplier, 1f);
                Assert.LessOrEqual(pair.Multiplier, 1.5f);
                Assert.AreEqual(Mathf.RoundToInt(5 * pair.Multiplier), pair.Payout);
                Assert.AreEqual(100 - 5 + pair.Payout, walletPair.Balance);

                int call2 = 0;
                int[] distinctRolls = { 0, 1, 2 };
                var walletDifferent = new WalletSystem(100);
                var different = engine.TrySpin(5, walletDifferent, _ => distinctRolls[call2++]);
                Assert.IsTrue(different.Success);
                Assert.AreEqual(0f, different.Multiplier, 0.001f);
                Assert.AreEqual(0, different.Payout);
                Assert.AreEqual(95, walletDifferent.Balance);
                Assert.IsFalse(different.IsJackpot);
            }
            finally
            {
                Object.DestroyImmediate(config);
            }
        }
    }
}
