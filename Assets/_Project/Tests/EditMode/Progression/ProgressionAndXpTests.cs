using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Progression;

namespace Cuidacoches.Tests.EditMode.Progression
{
    public class ProgressionAndXpTests
    {
        private ProgressionConfigSO _cfg;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _cfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
        }

        [TearDown]
        public void TearDown()
        {
            if (_cfg != null) Object.DestroyImmediate(_cfg);
        }

        [Test]
        public void XpCurve_MatchesExactFormula()
        {
            var state = new ProgressionState(_cfg);
            Assert.AreEqual(Mathf.RoundToInt(100f * Mathf.Pow(1, 1.45f)), state.GetXpNeededForLevel(1));
            Assert.AreEqual(100, state.GetXpNeededForLevel(1));
            Assert.AreEqual(273, state.GetXpNeededForLevel(2));
            Assert.AreEqual(492, state.GetXpNeededForLevel(3));
            Assert.AreEqual(Mathf.RoundToInt(100f * Mathf.Pow(20, 1.45f)), state.GetXpNeededForLevel(20));
        }

        [Test]
        public void GainXp_LargeBurstLevelsMultipleTimesInOrderAndAwardsAllPoints()
        {
            var state = new ProgressionState(_cfg);
            int gained = state.GainXp(600);
            Assert.AreEqual(2, gained);
            Assert.AreEqual(3, state.Level);
            Assert.AreEqual(227, state.Xp);
            Assert.AreEqual(2, state.SkillPoints);
        }

        [Test]
        public void GainXp_StopsCleanlyAtMaxLevelWithoutInfiniteLoop()
        {
            var state = new ProgressionState(_cfg);
            state.SetRaw(19, 0, 0);
            int gained = state.GainXp(1000000);
            Assert.AreEqual(1, gained);
            Assert.AreEqual(20, state.Level);
            Assert.AreEqual(0, state.Xp);
            Assert.AreEqual(1, state.SkillPoints);

            Assert.AreEqual(0, state.GainXp(5000));
            Assert.AreEqual(20, state.Level);
            Assert.AreEqual(0, state.Xp);

            state.SetRaw(20, 3000, 0);
            Assert.AreEqual(20, state.Level);
            Assert.AreEqual(0, state.Xp);
        }

        [Test]
        public void ProgressionRuntime_LargeXpBurstPublishesLevelUpsInOrderWithIncrementalPoints()
        {
            var go = new GameObject("ProgressionRuntime");
            try
            {
                var levelEvents = new List<LevelUpEvent>();
                EventBus.Subscribe<LevelUpEvent>(e => levelEvents.Add(e));
                var runtime = go.AddComponent<ProgressionRuntime>();
                runtime.Configure(_cfg);

                runtime.AwardXp(600);

                Assert.AreEqual(3, runtime.State.Level);
                Assert.AreEqual(2, runtime.State.SkillPoints);
                Assert.AreEqual(2, levelEvents.Count);
                Assert.AreEqual(2, levelEvents[0].NewLevel);
                Assert.AreEqual(1, levelEvents[0].SkillPoints);
                Assert.AreEqual(3, levelEvents[1].NewLevel);
                Assert.AreEqual(2, levelEvents[1].SkillPoints);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ProgressionRuntime_AwardsXpFromGameEventsAndPublishesLevelUpsInOrder()
        {
            var go = new GameObject("ProgressionRuntime");
            try
            {
                var gainedEvents = new List<XpGainedEvent>();
                var levelEvents = new List<LevelUpEvent>();
                EventBus.Subscribe<XpGainedEvent>(e => gainedEvents.Add(e));
                EventBus.Subscribe<LevelUpEvent>(e => levelEvents.Add(e));

                var runtime = go.AddComponent<ProgressionRuntime>();
                runtime.Configure(_cfg);

                EventBus.Publish(new WindshieldCleanedEvent("car_1", 10, false, false));
                EventBus.Publish(new CarScratchedEvent("car_1", Vector3.zero));
                EventBus.Publish(new NpcDamagedEvent("rival_1", NpcRole.Cuidacoches, 20f, true, "Player"));
                EventBus.Publish(new NpcDamagedEvent("ped_1", NpcRole.Pedestrian, 20f, true, "Player"));
                EventBus.Publish(new ParkingCompletedEvent("cuadra_1", ParkingGrade.Millimetric, 20, 25, false));

                Assert.AreEqual(85, runtime.State.Xp);
                Assert.AreEqual(1, runtime.State.Level);
                Assert.AreEqual(4, gainedEvents.Count);
                Assert.AreEqual(0, levelEvents.Count);

                EventBus.Publish(new ValetCompletedEvent("car_2", ParkingGrade.Good, 30, 25, false));
                EventBus.Publish(new ValetCompletedEvent("car_3", ParkingGrade.Good, 0, 0, caughtStealing: true));

                Assert.AreEqual(2, runtime.State.Level);
                Assert.AreEqual(25, runtime.State.Xp);
                Assert.AreEqual(1, runtime.State.SkillPoints);
                Assert.AreEqual(1, levelEvents.Count);
                Assert.AreEqual(2, levelEvents[0].NewLevel);
                Assert.AreEqual(1, levelEvents[0].SkillPoints);

                EventBus.Publish(new CityEventEndedEvent("event_nightclub", "cuadra_2"));
                Assert.AreEqual(25 + 60, runtime.State.Xp);
                Assert.AreEqual(6, gainedEvents.Count);
                Assert.AreEqual(60, gainedEvents[gainedEvents.Count - 1].Amount);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
