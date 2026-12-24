using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Gameplay.Crime;

namespace Cuidacoches.Tests.EditMode.Hito10
{
    public class LockpickMinigameTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void Lockpick_HittingGreenZoneTwice_CompletesMinigame()
        {
            var go = new GameObject("LockpickMinigameTest");
            try
            {
                var minigame = go.AddComponent<SimpleLockpickMinigame>();
                int successCalls = 0;
                int failCalls = 0;
                minigame.StartLockpick("car_1", () => successCalls++, () => failCalls++);

                var logic = minigame.Logic;
                Assert.IsNotNull(logic);
                Assert.AreEqual(2, logic.PinsRequired);

                StrikeWhenInGreen(minigame);
                Assert.AreEqual(1, logic.PinsCompleted);
                Assert.IsFalse(logic.IsCompleted);

                StrikeWhenInGreen(minigame);
                Assert.IsTrue(logic.IsCompleted);
                Assert.AreEqual(1, successCalls);
                Assert.AreEqual(0, failCalls);
                Assert.IsFalse(logic.IsFailed);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Lockpick_MissingTwice_FailsConsumesLockpickAndCanTriggerAlarm()
        {
            var go = new GameObject("LockpickFailTest");
            try
            {
                var minigame = go.AddComponent<SimpleLockpickMinigame>();
                int successCalls = 0;
                int failCalls = 0;
                minigame.StartLockpick("car_2", () => successCalls++, () => failCalls++);
                var logic = minigame.Logic;
                logic.AlarmChance = 1f;
                logic.AlarmRollOverride = 0f;

                Assert.IsFalse(logic.PointerInGreenZone);
                var miss1 = minigame.TryStrikePin();
                Assert.IsTrue(miss1.Missed);
                Assert.IsFalse(miss1.Failed);
                Assert.AreEqual(1, logic.Failures);
                Assert.IsFalse(logic.TriggeredAlarm);

                var miss2 = minigame.TryStrikePin();
                Assert.IsTrue(miss2.Failed);
                Assert.IsTrue(logic.IsFailed);
                Assert.IsTrue(logic.TriggeredAlarm);
                Assert.AreEqual(1, failCalls);
                Assert.AreEqual(0, successCalls);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void Lockpick_RichBarrioCar_HasNarrowerGreenZoneThanUrban()
        {
            float urban = LockpickMinigameLogic.GetGreenZoneWidth("urbano");
            float rich = LockpickMinigameLogic.GetGreenZoneWidth("ricos");

            Assert.Greater(urban, 0f);
            Assert.Greater(rich, 0f);
            Assert.Less(rich, urban);
            Assert.AreEqual(urban, LockpickMinigameLogic.GetGreenZoneWidth("estadio"));
            Assert.AreEqual(urban, LockpickMinigameLogic.GetGreenZoneWidth("peligroso"));
        }

        private static void StrikeWhenInGreen(SimpleLockpickMinigame minigame)
        {
            var logic = minigame.Logic;
            int guard = 0;
            while (!logic.PointerInGreenZone && guard++ < 10000)
            {
                logic.Tick(0.01f);
            }
            Assert.IsTrue(logic.PointerInGreenZone);
            var result = minigame.TryStrikePin();
            Assert.IsTrue(result.Success);
        }
    }
}
