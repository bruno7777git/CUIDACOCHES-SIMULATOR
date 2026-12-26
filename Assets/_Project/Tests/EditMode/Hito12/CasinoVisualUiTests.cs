using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Gambling;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.Gameplay.Player;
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

        [Test]
        public void BlackjackUI_CloseAndRaidMidRound_ClearsAllCardsAndPreservesBetFeedback()
        {
            var playerGo = new GameObject("BjRaidPlayer");
            var panelGo = new GameObject("BjRaidPanel");
            var raidGo = new GameObject("BjRaidCtrl");
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                var raid = raidGo.AddComponent<GaritoRaidController>();
                var engine = new BlackjackEngine();
                engine.LoadDeckForTesting(new[]
                {
                    C(PlayingCardRank.Seven, PlayingCardSuit.Hearts),
                    C(PlayingCardRank.Eight, PlayingCardSuit.Spades),
                    C(PlayingCardRank.Five, PlayingCardSuit.Diamonds),
                    C(PlayingCardRank.Nine, PlayingCardSuit.Clubs),
                    C(PlayingCardRank.Four, PlayingCardSuit.Hearts),
                    C(PlayingCardRank.Six, PlayingCardSuit.Clubs),
                    C(PlayingCardRank.Three, PlayingCardSuit.Diamonds),
                    C(PlayingCardRank.Ten, PlayingCardSuit.Spades)
                });
                var wallet = new WalletSystem(100);
                var panel = panelGo.AddComponent<BlackjackPanelUI>();
                panel.Configure(engine, wallet, fps, raid, null);

                // Close mid-round clears cards
                panel.Open();
                Assert.IsTrue(panel.StartBet(25));
                Assert.AreEqual(2, panel.PlayerCardCount);
                Assert.AreEqual(2, panel.DealerCardCount);
                panel.Close();
                Assert.IsFalse(panel.IsOpen);
                Assert.AreEqual(0, panel.PlayerCardCount, "Al cerrar deben limpiarse las cartas del jugador");
                Assert.AreEqual(0, panel.DealerCardCount, "Al cerrar deben limpiarse las cartas del croupier");
                Assert.IsFalse(fps.IsMovementLocked);

                // Raid mid-round clears cards and unlocks movement
                panel.Open();
                Assert.IsTrue(panel.StartBet(25));
                Assert.AreEqual(2, panel.PlayerCardCount);
                Assert.AreEqual(2, panel.DealerCardCount);
                raid.TriggerRaid(8f);
                Assert.IsFalse(panel.IsOpen);
                Assert.AreEqual(0, panel.PlayerCardCount, "Una redada debe limpiar las cartas del jugador");
                Assert.AreEqual(0, panel.DealerCardCount, "Una redada debe limpiar las cartas del croupier");
                Assert.IsFalse(fps.IsMovementLocked);

                // Insufficient funds does not overwrite selectedBet and shows clear feedback
                raid.NotifyPlayerExitedBackDoor();
                panel.Open();
                var selectedBetField = typeof(BlackjackPanelUI).GetField("_selectedBet", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.IsNotNull(selectedBetField);
                int previousBet = (int)selectedBetField.GetValue(panel);
                Assert.IsFalse(panel.StartBet(250));
                Assert.AreEqual(previousBet, (int)selectedBetField.GetValue(panel), "Saldo insuficiente no debe sobrescribir la apuesta elegida");
                Assert.AreEqual("Saldo insuficiente", FindTextByName(panelGo, "Result"));
                panel.Close();
            }
            finally
            {
                Object.DestroyImmediate(raidGo);
                Object.DestroyImmediate(panelGo);
                Object.DestroyImmediate(playerGo);
            }
        }

        [Test]
        public void BlackjackUI_HitBustAndTryDouble_RevealHoleCardAndUpdateResult()
        {
            var go = new GameObject("BlackjackOutcomesTest");
            try
            {
                // 1) Immediate Hit bust: Player 10 + 6 + 9 = 25; Dealer 9 + 7 = 16
                var bustEngine = new BlackjackEngine();
                bustEngine.LoadDeckForTesting(new[]
                {
                    C(PlayingCardRank.Ten, PlayingCardSuit.Hearts),
                    C(PlayingCardRank.Nine, PlayingCardSuit.Spades),
                    C(PlayingCardRank.Six, PlayingCardSuit.Diamonds),
                    C(PlayingCardRank.Seven, PlayingCardSuit.Clubs),
                    C(PlayingCardRank.Nine, PlayingCardSuit.Clubs)
                });
                var wallet1 = new WalletSystem(200);
                var panel = go.AddComponent<BlackjackPanelUI>();
                panel.Configure(bustEngine, wallet1);
                panel.Open();

                Assert.IsTrue(panel.StartBet(50));
                Assert.IsTrue(panel.IsDealerHoleCardHidden);
                Assert.IsTrue(panel.Hit());
                Assert.IsFalse(bustEngine.IsRoundActive);
                Assert.AreEqual(3, panel.PlayerCardCount, "Debe mostrarse la carta con la que se pasó");
                Assert.IsFalse(panel.IsDealerHoleCardHidden, "Al pasarse debe revelarse la carta oculta del croupier");
                StringAssert.Contains("TE PASASTE", FindTextByName(go, "Result"));
                Assert.AreEqual(150, wallet1.Balance);

                // 2) TryDouble win: Player 5 + 6 + 10 = 21; Dealer 9 + 8 = 17
                var doubleEngine = new BlackjackEngine();
                doubleEngine.LoadDeckForTesting(new[]
                {
                    C(PlayingCardRank.Five, PlayingCardSuit.Hearts),
                    C(PlayingCardRank.Nine, PlayingCardSuit.Spades),
                    C(PlayingCardRank.Six, PlayingCardSuit.Diamonds),
                    C(PlayingCardRank.Eight, PlayingCardSuit.Clubs),
                    C(PlayingCardRank.Ten, PlayingCardSuit.Clubs)
                });
                var wallet2 = new WalletSystem(300);
                panel.Configure(doubleEngine, wallet2);

                Assert.IsTrue(panel.StartBet(50));
                Assert.AreEqual(250, wallet2.Balance);
                Assert.IsTrue(panel.IsDealerHoleCardHidden);
                Assert.IsTrue(panel.TryDouble());
                Assert.IsFalse(doubleEngine.IsRoundActive);
                Assert.AreEqual(3, panel.PlayerCardCount, "Doblar debe mostrar la tercera carta del jugador");
                Assert.IsFalse(panel.IsDealerHoleCardHidden, "Al doblar debe revelarse la carta oculta del croupier");
                StringAssert.Contains("GANASTE", FindTextByName(go, "Result"));
                Assert.AreEqual(400, wallet2.Balance, "Doblar apuesta 50 -> 100 ganada debe pagar 200 (300 - 100 + 200)");

                panel.Close();
                Assert.AreEqual(0, panel.PlayerCardCount);
                Assert.AreEqual(0, panel.DealerCardCount);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SlotMachineUI_RaidMidSpin_StopsSpinUnlocksMovementAndResetsFrameColorOnReopen()
        {
            var playerGo = new GameObject("SlotRaidPlayer");
            var panelGo = new GameObject("SlotRaidPanel");
            var raidGo = new GameObject("SlotRaidCtrl");
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                var raid = raidGo.AddComponent<GaritoRaidController>();
                var engine = new SlotMachineEngine(null, 15);
                var wallet = new WalletSystem(100);
                var panel = panelGo.AddComponent<SlotMachinePanelUI>();
                panel.Configure(engine, wallet, fps, raid, null);

                panel.Open();
                Assert.IsTrue(panel.IsOpen);
                Assert.IsTrue(fps.IsMovementLocked);

                // Simulate active spin and highlighted win/stop reel frame
                var spinningField = typeof(SlotMachinePanelUI).GetField("_isSpinning", BindingFlags.Instance | BindingFlags.NonPublic);
                var defaultFrameField = typeof(SlotMachinePanelUI).GetField("DefaultReelFrameColor", BindingFlags.Static | BindingFlags.NonPublic);
                Assert.IsNotNull(spinningField);
                Assert.IsNotNull(defaultFrameField);
                Color defaultFrameColor = (Color)defaultFrameField.GetValue(null);

                spinningField.SetValue(panel, true);
                var reel0 = panelGo.transform.Find("SlotMachinePanel/ReelBezel/ReelWindow_0");
                Assert.IsNotNull(reel0);
                var reel0Outline = reel0.GetComponent<Outline>();
                Assert.IsNotNull(reel0Outline);
                reel0Outline.effectColor = Color.red;

                raid.TriggerRaid(8f);

                Assert.IsFalse(panel.IsOpen);
                Assert.IsFalse(panel.IsSpinning, "Una redada mid-spin debe detener el giro");
                Assert.IsFalse(fps.IsMovementLocked, "Una redada mid-spin debe liberar el movimiento");

                raid.NotifyPlayerExitedBackDoor();
                panel.Open();
                Assert.AreEqual(defaultFrameColor, reel0Outline.effectColor, "Al reabrir el marco del rodillo debe resetearse al color por defecto");
                panel.Close();
            }
            finally
            {
                Object.DestroyImmediate(raidGo);
                Object.DestroyImmediate(panelGo);
                Object.DestroyImmediate(playerGo);
            }
        }

        private static string FindTextByName(GameObject root, string objectName)
        {
            var texts = root.GetComponentsInChildren<Text>(true);
            for (int i = 0; i < texts.Length; i++)
            {
                if (texts[i].gameObject.name == objectName) return texts[i].text;
            }
            return null;
        }
    }
}
