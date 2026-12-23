using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Tests.EditMode.Camp
{
    public class CampTentTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void TentStash_DepositsAndWithdrawsCashSafely()
        {
            var wallet = new WalletSystem(100);
            var stash = new TentStash();

            Assert.IsTrue(stash.DepositCash(wallet, 60));
            Assert.AreEqual(40, wallet.Balance);
            Assert.AreEqual(60, stash.StoredCash);

            Assert.IsFalse(stash.DepositCash(wallet, 50)); // more than wallet
            Assert.AreEqual(60, stash.StoredCash);

            Assert.IsTrue(stash.WithdrawCash(wallet, 25));
            Assert.AreEqual(65, wallet.Balance);
            Assert.AreEqual(35, stash.StoredCash);
        }

        [Test]
        public void SleepSpot_TentRecovers100_CardboardFallbackRecovers60_AndBothAdvanceDay()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var playerGo = new GameObject("Player");
            var tentGo = new GameObject("Tent");
            var cardboardGo = new GameObject("Cardboard");

            PlayerSleptEvent lastSleep = default;
            EventBus.Subscribe<PlayerSleptEvent>(e => lastSleep = e);

            try
            {
                var rt = playerGo.AddComponent<SurvivalRuntime>();
                rt.ConfigureRuntime(cfg, null, null);
                rt.Survival.Energy = 20f;

                var tent = tentGo.AddComponent<SleepSpotInteractable>();
                tent.Configure(isCardboardFallback: false, tentState: TentState.Pitched);
                Assert.IsTrue(tent.TrySleep(rt));
                Assert.AreEqual(100f, rt.Survival.Energy, 0.01f);
                Assert.AreEqual(2, rt.CurrentDay);
                Assert.IsFalse(lastSleep.UsedCardboard);

                // Tent damaged -> cannot sleep directly in tent, must use cardboard fallback (Review Focus #4)
                tent.SetTentState(TentState.Damaged);
                Assert.IsFalse(tent.CanInteract);

                rt.Survival.Energy = 10f;
                var cardboard = cardboardGo.AddComponent<SleepSpotInteractable>();
                cardboard.Configure(isCardboardFallback: true, tentState: TentState.None);
                Assert.IsTrue(cardboard.CanInteract);
                Assert.IsTrue(cardboard.TrySleep(rt));
                Assert.AreEqual(60f, rt.Survival.Energy, 0.01f);
                Assert.AreEqual(3, rt.CurrentDay);
                Assert.IsTrue(lastSleep.UsedCardboard);
            }
            finally
            {
                Object.DestroyImmediate(cardboardGo);
                Object.DestroyImmediate(tentGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
