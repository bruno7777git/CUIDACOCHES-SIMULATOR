using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Hito12
{
    public class BlackjackEngineTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static PlayingCard C(PlayingCardRank rank) => new PlayingCard(rank, PlayingCardSuit.Spades);

        [Test]
        public void Blackjack_MultipleAces_DowngradesSoftAcesCorrectly()
        {
            Assert.AreEqual(21, BlackjackEngine.EvaluateHandValue(new List<PlayingCard> { C(PlayingCardRank.Ace), C(PlayingCardRank.Ace), C(PlayingCardRank.Nine) }));
            Assert.AreEqual(20, BlackjackEngine.EvaluateHandValue(new List<PlayingCard> { C(PlayingCardRank.Ace), C(PlayingCardRank.Nine), C(PlayingCardRank.King) }));
            Assert.AreEqual(12, BlackjackEngine.EvaluateHandValue(new List<PlayingCard> { C(PlayingCardRank.Ace), C(PlayingCardRank.Ace) }));
            Assert.AreEqual(25, BlackjackEngine.EvaluateHandValue(new List<PlayingCard> { C(PlayingCardRank.King), C(PlayingCardRank.Queen), C(PlayingCardRank.Five) }));
        }

        [Test]
        public void Blackjack_Natural21Pays3To2_ThreeCard21Pays1To1_PushRefunds()
        {
            var naturalEngine = new BlackjackEngine();
            naturalEngine.LoadDeckForTesting(new[]
            {
                C(PlayingCardRank.Ace), C(PlayingCardRank.Nine),
                C(PlayingCardRank.King), C(PlayingCardRank.Seven)
            });
            var wallet = new WalletSystem(200);
            var resolved = new List<GamblingRoundResolvedEvent>();
            var money = new List<MoneyChangedEvent>();
            EventBus.Subscribe<GamblingRoundResolvedEvent>(resolved.Add);
            EventBus.Subscribe<MoneyChangedEvent>(money.Add);

            Assert.IsTrue(naturalEngine.StartRound(100, wallet));
            Assert.AreEqual(100, wallet.Balance);
            var natural = naturalEngine.Stand(wallet);
            Assert.AreEqual(BlackjackOutcome.PlayerBlackjack, natural.Outcome);
            Assert.AreEqual(100, natural.Bet);
            Assert.AreEqual(250, natural.Payout);
            Assert.AreEqual(350, wallet.Balance);
            Assert.AreEqual(1, resolved.Count);
            Assert.AreEqual("blackjack", resolved[0].GameId);
            Assert.AreEqual(100, resolved[0].BetAmount);
            Assert.AreEqual(250, resolved[0].PayoutAmount);
            Assert.AreEqual(TransactionSource.Gambling, money[money.Count - 1].Source);
            EventBus.Unsubscribe<GamblingRoundResolvedEvent>(resolved.Add);
            EventBus.Unsubscribe<MoneyChangedEvent>(money.Add);

            var threeCard = new BlackjackEngine();
            threeCard.LoadDeckForTesting(new[]
            {
                C(PlayingCardRank.Five), C(PlayingCardRank.Nine),
                C(PlayingCardRank.Five), C(PlayingCardRank.Seven),
                C(PlayingCardRank.Ace), C(PlayingCardRank.Ten)
            });
            var walletThree = new WalletSystem(400);
            Assert.IsTrue(threeCard.StartRound(100, walletThree));
            Assert.AreEqual(BlackjackRoundState.PlayerTurn, threeCard.Hit());
            Assert.AreEqual(21, threeCard.PlayerScore);
            var threeResult = threeCard.Stand(walletThree);
            Assert.AreEqual(BlackjackOutcome.PlayerWin, threeResult.Outcome);
            Assert.AreEqual(200, threeResult.Payout);
            Assert.AreEqual(500, walletThree.Balance);

            var push = new BlackjackEngine();
            push.LoadDeckForTesting(new[]
            {
                C(PlayingCardRank.Ten), C(PlayingCardRank.Ten),
                C(PlayingCardRank.Eight), C(PlayingCardRank.Eight)
            });
            var walletPush = new WalletSystem(200);
            Assert.IsTrue(push.StartRound(100, walletPush));
            var pushResult = push.Stand(walletPush);
            Assert.AreEqual(BlackjackOutcome.Push, pushResult.Outcome);
            Assert.AreEqual(100, pushResult.Payout);
            Assert.AreEqual(200, walletPush.Balance);
        }

        [Test]
        public void Blackjack_DoubleWithoutSufficientBalance_ReturnsFalseAndPreservesRound()
        {
            var engine = new BlackjackEngine();
            engine.LoadDeckForTesting(new[]
            {
                C(PlayingCardRank.Five), C(PlayingCardRank.Nine),
                C(PlayingCardRank.Six), C(PlayingCardRank.Seven),
                C(PlayingCardRank.Ten)
            });
            var wallet = new WalletSystem(50);
            Assert.IsTrue(engine.StartRound(50, wallet));
            Assert.AreEqual(0, wallet.Balance);
            Assert.IsTrue(engine.IsRoundActive);
            Assert.AreEqual(2, engine.PlayerHand.Count);

            Assert.IsFalse(engine.TryDouble(wallet));
            Assert.AreEqual(50, engine.CurrentBet);
            Assert.IsTrue(engine.IsRoundActive);
            Assert.AreEqual(2, engine.PlayerHand.Count);
            Assert.AreEqual(0, wallet.Balance);
            Assert.GreaterOrEqual(wallet.Balance, 0);

            var result = engine.Stand(wallet);
            Assert.AreEqual(BlackjackOutcome.PlayerWin, result.Outcome);
            Assert.AreEqual(100, result.Payout);

            var okEngine = new BlackjackEngine();
            okEngine.LoadDeckForTesting(new[]
            {
                C(PlayingCardRank.Five), C(PlayingCardRank.Nine),
                C(PlayingCardRank.Six), C(PlayingCardRank.Seven),
                C(PlayingCardRank.Ten), C(PlayingCardRank.Two)
            });
            var okWallet = new WalletSystem(200);
            Assert.IsTrue(okEngine.StartRound(100, okWallet));
            Assert.IsTrue(okEngine.TryDouble(okWallet));
            Assert.IsFalse(okEngine.IsRoundActive);
            Assert.AreEqual(BlackjackOutcome.PlayerWin, okEngine.LastResult.Outcome);
            Assert.AreEqual(400, okEngine.LastResult.Payout);
            Assert.AreEqual(400, okWallet.Balance);
        }

        [Test]
        public void Blackjack_DealerHitsUntil17AndStandsAt17()
        {
            var hits = new BlackjackEngine();
            hits.LoadDeckForTesting(new[]
            {
                C(PlayingCardRank.Ten), C(PlayingCardRank.Two),
                C(PlayingCardRank.Six), C(PlayingCardRank.Three),
                C(PlayingCardRank.Five), C(PlayingCardRank.Seven)
            });
            var wallet = new WalletSystem(100);
            Assert.IsTrue(hits.StartRound(100, wallet));
            var hitResult = hits.Stand(wallet);
            Assert.AreEqual(17, hits.DealerScore);
            Assert.AreEqual(4, hits.DealerHand.Count);
            Assert.AreEqual(BlackjackOutcome.DealerWin, hitResult.Outcome);
            Assert.AreEqual(0, hitResult.Payout);

            var stands = new BlackjackEngine();
            stands.LoadDeckForTesting(new[]
            {
                C(PlayingCardRank.Ten), C(PlayingCardRank.Ten),
                C(PlayingCardRank.Nine), C(PlayingCardRank.Seven),
                C(PlayingCardRank.Two)
            });
            var walletStands = new WalletSystem(100);
            Assert.IsTrue(stands.StartRound(100, walletStands));
            var standResult = stands.Stand(walletStands);
            Assert.AreEqual(17, stands.DealerScore);
            Assert.AreEqual(2, stands.DealerHand.Count);
            Assert.AreEqual(BlackjackOutcome.PlayerWin, standResult.Outcome);
            Assert.AreEqual(200, standResult.Payout);
        }

        [Test]
        public void BlackjackPanelUI_AutoClearsTableAfterThreeSeconds_OnWinOrLoss()
        {
            var canvasGo = new GameObject("BJ_TestCanvas");
            try
            {
                var panel = canvasGo.AddComponent<BlackjackPanelUI>();
                var engine = new BlackjackEngine();
                engine.LoadDeckForTesting(new[]
                {
                    C(PlayingCardRank.Ten), C(PlayingCardRank.Ten),
                    C(PlayingCardRank.Nine), C(PlayingCardRank.Seven)
                });
                var wallet = new WalletSystem(200);
                panel.Configure(engine, wallet);
                panel.Open();

                Assert.IsTrue(panel.StartBet(25));
                Assert.IsTrue(panel.Stand());
                Assert.IsFalse(engine.IsRoundActive);
                Assert.Greater(panel.PlayerCardCount, 0);
                Assert.Greater(panel.DealerCardCount, 0);

                // Antes de los 3 segundos las cartas siguen visibles para leer el resultado
                panel.TickAutoClear(2.5f);
                Assert.Greater(panel.PlayerCardCount, 0);
                Assert.Greater(panel.DealerCardCount, 0);

                // Al cumplirse los 3 segundos la mesa se limpia automáticamente
                panel.TickAutoClear(0.6f);
                Assert.AreEqual(0, panel.PlayerCardCount);
                Assert.AreEqual(0, panel.DealerCardCount);
            }
            finally
            {
                Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
