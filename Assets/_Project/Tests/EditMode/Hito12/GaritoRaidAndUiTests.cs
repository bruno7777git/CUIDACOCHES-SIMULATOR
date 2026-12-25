using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Gambling;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Hito12
{
    public class GaritoRaidAndUiTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static PlayingCard C(PlayingCardRank rank) => new PlayingCard(rank, PlayingCardSuit.Spades);

        [Test]
        public void GaritoRaid_BackDoorEscapeWithin8Seconds_AvoidsPoliceCheck()
        {
            var go = new GameObject("GaritoRaidEscapeTest");
            try
            {
                var raid = go.AddComponent<GaritoRaidController>();
                int caught = 0;
                bool? resolved = null;
                raid.OnRaidCaught = () => caught++;
                raid.RaidResolved += escaped => resolved = escaped;

                Assert.IsFalse(raid.EvaluateRoundRaidChance(0, 0, 0.99f));
                Assert.IsTrue(raid.EvaluateRoundRaidChance(1, 0, 0.01f));
                Assert.IsTrue(raid.EvaluateRoundRaidChance(0, 12, 0.01f));

                raid.TriggerRaid(8f);
                Assert.IsTrue(raid.IsRaidActive);

                raid.TickRaid(3f);
                raid.NotifyPlayerExitedBackDoor();

                Assert.IsFalse(raid.IsRaidActive);
                Assert.IsTrue(raid.PlayerEscaped);
                Assert.IsFalse(raid.RaidConsequenceTriggered);
                Assert.AreEqual(0, caught);
                Assert.AreEqual(true, resolved);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GaritoRaid_StayingInsidePast8Seconds_TriggersRaidConsequence()
        {
            var go = new GameObject("GaritoRaidCaughtTest");
            try
            {
                var raid = go.AddComponent<GaritoRaidController>();
                int caught = 0;
                bool? resolved = null;
                raid.OnRaidCaught = () => caught++;
                raid.RaidResolved += escaped => resolved = escaped;

                raid.TriggerRaid(8f);
                raid.TickRaid(7.5f);
                Assert.AreEqual(0, caught);
                Assert.IsTrue(raid.IsRaidActive);

                raid.TickRaid(0.6f);

                Assert.IsFalse(raid.IsRaidActive);
                Assert.IsTrue(raid.RaidConsequenceTriggered);
                Assert.IsFalse(raid.PlayerEscaped);
                Assert.AreEqual(1, caught);
                Assert.AreEqual(false, resolved);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void GaritoUi_InterruptOrEscapeMidHand_RestoresMovementAndUnlocksCleanly()
        {
            var playerGo = new GameObject("GaritoPlayerUiTest");
            var panelGo = new GameObject("BlackjackPanelUiTest");
            var raidGo = new GameObject("GaritoRaidUiTest");
            try
            {
                playerGo.AddComponent<CharacterController>();
                var fps = playerGo.AddComponent<FirstPersonController>();
                var panel = panelGo.AddComponent<BlackjackPanelUI>();
                var raid = raidGo.AddComponent<GaritoRaidController>();
                var engine = new BlackjackEngine();
                engine.LoadDeckForTesting(new[]
                {
                    C(PlayingCardRank.Ten), C(PlayingCardRank.Nine),
                    C(PlayingCardRank.Eight), C(PlayingCardRank.Seven),
                    C(PlayingCardRank.Five), C(PlayingCardRank.Two)
                });
                var wallet = new WalletSystem(200);
                panel.Configure(engine, wallet, fps, raid, null);

                panel.Open();
                Assert.IsTrue(panel.IsOpen);
                Assert.IsTrue(fps.IsMovementLocked);
                Assert.IsTrue(panel.StartBet(100));
                Assert.IsTrue(engine.IsRoundActive);
                Assert.AreEqual(100, wallet.Balance);

                raid.TriggerRaid(8f);

                Assert.IsFalse(panel.IsOpen, "La mini-redada debe cerrar el panel");
                Assert.IsFalse(engine.IsRoundActive, "La apuesta abierta se resuelve al interrumpir");
                Assert.IsFalse(fps.IsMovementLocked, "El jugador debe poder correr a la puerta trasera");
                Assert.AreEqual(200, wallet.Balance, "La apuesta interrumpida se devuelve sin perder plata");

                raid.NotifyPlayerExitedBackDoor();
                panel.Open();
                Assert.IsTrue(panel.StartBet(100));
                Assert.AreEqual(100, wallet.Balance);
                panel.Close();
                Assert.IsFalse(panel.IsOpen);
                Assert.IsFalse(engine.IsRoundActive);
                Assert.IsFalse(fps.IsMovementLocked);
                Assert.AreEqual(200, wallet.Balance);
            }
            finally
            {
                Object.DestroyImmediate(raidGo);
                Object.DestroyImmediate(panelGo);
                Object.DestroyImmediate(playerGo);
            }
        }
    }
}
