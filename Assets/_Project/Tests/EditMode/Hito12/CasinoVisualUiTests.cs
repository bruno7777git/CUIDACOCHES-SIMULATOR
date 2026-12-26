using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Gambling;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Hito12
{
    public class CasinoVisualUiTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static PlayingCard C(PlayingCardRank rank, PlayingCardSuit suit = PlayingCardSuit.Spades)
            => new PlayingCard(rank, suit);

        [Test]
        public void CasinoSprites_AllSevenSlotSymbolsAndCardAssets_AreGeneratedDistinctly()
        {
            var symbols = new[]
            {
                SlotSymbol.Limon,
                SlotSymbol.Birra,
                SlotSymbol.Pucho,
                SlotSymbol.Auto,
                SlotSymbol.LlaveValet,
                SlotSymbol.Billete,
                SlotSymbol.SevenCroto
            };

            var seen = new HashSet<Sprite>();
            for (int i = 0; i < symbols.Length; i++)
            {
                var sp = CasinoUiSprites.GetSlotSymbolSprite(symbols[i]);
                Assert.IsNotNull(sp, $"Sprite faltante para {symbols[i]}");
                Assert.AreEqual(CasinoUiSprites.SlotIconSize, sp.texture.width);
                Assert.AreEqual(CasinoUiSprites.SlotIconSize, sp.texture.height);
                Assert.IsTrue(seen.Add(sp), $"Sprite duplicado para {symbols[i]}");
            }

            var front = CasinoUiSprites.GetCardFrontSprite();
            var back = CasinoUiSprites.GetCardBackSprite();
            Assert.IsNotNull(front);
            Assert.IsNotNull(back);
            Assert.AreNotSame(front, back);
            Assert.AreEqual(CasinoUiSprites.CardWidth, front.texture.width);
            Assert.AreEqual(CasinoUiSprites.CardHeight, front.texture.height);
            Assert.AreEqual(CasinoUiSprites.CardWidth, back.texture.width);
            Assert.AreEqual(CasinoUiSprites.CardHeight, back.texture.height);

            var suits = new[]
            {
                PlayingCardSuit.Spades,
                PlayingCardSuit.Clubs,
                PlayingCardSuit.Hearts,
                PlayingCardSuit.Diamonds
            };
            var seenSuits = new HashSet<Sprite>();
            for (int i = 0; i < suits.Length; i++)
            {
                var sp = CasinoUiSprites.GetSuitSprite(suits[i]);
                Assert.IsNotNull(sp, $"Sprite de palo faltante para {suits[i]}");
                Assert.AreEqual(CasinoUiSprites.SuitSize, sp.texture.width);
                Assert.AreEqual(CasinoUiSprites.SuitSize, sp.texture.height);
                Assert.IsTrue(seenSuits.Add(sp), $"Sprite de palo duplicado para {suits[i]}");
            }

            var redChip = CasinoUiSprites.GetChipSprite(Color.red);
            var greenChip = CasinoUiSprites.GetChipSprite(Color.green);
            Assert.IsNotNull(redChip);
            Assert.IsNotNull(greenChip);
            Assert.AreNotSame(redChip, greenChip);
            Assert.AreSame(redChip, CasinoUiSprites.GetChipSprite(Color.red));
        }

        [Test]
        public void SlotMachineUI_CreatesThreeMaskedReels_UpdatesExactWinningSymbols()
        {
            var go = new GameObject("SlotMachineVisualTest");
            var config = ScriptableObject.CreateInstance<SlotMachineConfigSO>();
            try
            {
                config.GameId = "slots";
                config.MinBet = 5;
                config.MaxBet = 50;
                // Force 100% Billete so winning symbol is deterministic
                config.SymbolWeights = new[] { 0, 0, 0, 0, 0, 100, 0 };

                var engine = new SlotMachineEngine(config, 42);
                var wallet = new WalletSystem(200);
                var panel = go.AddComponent<SlotMachinePanelUI>();
                panel.Configure(engine, wallet);
                panel.Open();

                Assert.AreEqual(3, panel.ReelCount);
                var masks = go.GetComponentsInChildren<RectMask2D>(true);
                Assert.AreEqual(3, masks.Length, "Cada rodillo debe tener su RectMask2D independiente");

                Assert.IsTrue(panel.SetBet(25));
                Assert.IsTrue(panel.Spin());
                Assert.IsFalse(panel.IsSpinning, "En EditMode el resultado visual se aplica inmediatamente");

                var expectedSprite = CasinoUiSprites.GetSlotSymbolSprite(SlotSymbol.Billete);
                for (int i = 0; i < panel.ReelCount; i++)
                {
                    var img = panel.GetReelSymbolImage(i);
                    Assert.IsNotNull(img, $"Reel {i} debe exponer su Image central");
                    Assert.AreSame(expectedSprite, img.sprite, $"Reel {i} debe clavar el símbolo ganador exacto");
                }

                // 3 Billete pays 15x -> 25 * 15 = 375 payout; 200 - 25 + 375 = 550
                Assert.AreEqual(550, wallet.Balance);

                panel.Close();
                Assert.IsFalse(panel.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(config);
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SlotMachineUI_PreventsDoubleSpendWhileSpinningOrWithoutFunds()
        {
            var go = new GameObject("SlotMachineSpinLockTest");
            try
            {
                var engine = new SlotMachineEngine(null, 9);
                var wallet = new WalletSystem(10);
                var panel = go.AddComponent<SlotMachinePanelUI>();
                panel.Configure(engine, wallet);
                panel.Open();

                // Bet exceeds balance -> fails without deducting
                Assert.IsTrue(panel.SetBet(25));
                Assert.IsFalse(panel.Spin());
                Assert.AreEqual(10, wallet.Balance);

                // Simulate active spin lock and ensure Spin() & SetBet() refuse double spend
                Assert.IsTrue(panel.SetBet(5));
                var spinningField = typeof(SlotMachinePanelUI).GetField("_isSpinning", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(spinningField);
                spinningField.SetValue(panel, true);

                Assert.IsTrue(panel.IsSpinning);
                Assert.IsFalse(panel.Spin(), "No debe permitir girar ni cobrar dos veces mientras gira");
                Assert.IsFalse(panel.SetBet(10), "No debe cambiar la apuesta mientras gira");
                Assert.AreEqual(10, wallet.Balance);

                // Closing cleans up spin lock safely
                panel.Close();
                Assert.IsFalse(panel.IsSpinning);
                Assert.IsFalse(panel.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void BlackjackUI_DealsVisualCards_HidesDealerHoleUntilStand()
        {
            var go = new GameObject("BlackjackVisualTest");
            try
            {
                var engine = new BlackjackEngine();
                // Player: 5 + 6 (+ hit 8 = 19); Dealer: 9 (up) + 7 (hole) = 16 (+ hit 2 = 18)
                engine.LoadDeckForTesting(new[]
                {
                    C(PlayingCardRank.Five, PlayingCardSuit.Hearts),
                    C(PlayingCardRank.Nine, PlayingCardSuit.Spades),
                    C(PlayingCardRank.Six, PlayingCardSuit.Diamonds),
                    C(PlayingCardRank.Seven, PlayingCardSuit.Clubs),
                    C(PlayingCardRank.Eight, PlayingCardSuit.Clubs),
                    C(PlayingCardRank.Two, PlayingCardSuit.Hearts)
                });
                var wallet = new WalletSystem(300);
                var panel = go.AddComponent<BlackjackPanelUI>();
                panel.Configure(engine, wallet);
                panel.Open();

                Assert.AreEqual(0, panel.PlayerCardCount);
                Assert.AreEqual(0, panel.DealerCardCount);
                Assert.IsFalse(panel.IsDealerHoleCardHidden);

                Assert.IsTrue(panel.StartBet(50));
                Assert.AreEqual(2, panel.PlayerCardCount);
                Assert.AreEqual(2, panel.DealerCardCount);
                Assert.IsTrue(panel.IsDealerHoleCardHidden, "La segunda carta del croupier debe estar boca abajo durante la ronda");

                // Dealer badge should only display visible card value + '?'
                var dealerScoreTexts = go.GetComponentsInChildren<Text>(true);
                bool foundHiddenDealerScore = false;
                for (int i = 0; i < dealerScoreTexts.Length; i++)
                {
                    if (dealerScoreTexts[i].gameObject.name == "DealerScore")
                    {
                        Assert.AreEqual("9 + ?", dealerScoreTexts[i].text);
                        foundHiddenDealerScore = true;
                        break;
                    }
                }
                Assert.IsTrue(foundHiddenDealerScore, "Debe existir el badge DealerScore");

                Assert.IsTrue(panel.Hit());
                Assert.AreEqual(3, panel.PlayerCardCount);
                Assert.IsTrue(panel.IsDealerHoleCardHidden);

                Assert.IsTrue(panel.Stand());
                Assert.IsFalse(engine.IsRoundActive);
                Assert.IsFalse(panel.IsDealerHoleCardHidden, "Al plantarse debe revelarse la carta oculta del croupier");
                Assert.AreEqual(3, panel.DealerCardCount, "Croupier pide hasta 17 (9+7+2=18)");

                panel.Close();
                Assert.IsFalse(panel.IsOpen);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
