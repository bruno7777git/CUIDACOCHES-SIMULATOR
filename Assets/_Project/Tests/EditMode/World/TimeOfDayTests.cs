using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.World
{
    public class TimeOfDayTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static TimeConfigSO MakeConfig()
        {
            var cfg = ScriptableObject.CreateInstance<TimeConfigSO>();
            cfg.RealSecondsPerGameDay = 1000f;
            cfg.MorningStartHour = 7f;
            cfg.AfternoonStartHour = 13f;
            cfg.NightStartHour = 20f;
            cfg.DayEndHour = 28f;
            return cfg;
        }

        [Test]
        public void Clock_TransitionsMorningAfternoonNightAtConfiguredHours()
        {
            var cfg = MakeConfig();
            try
            {
                var clock = new TimeOfDayClock(cfg);
                Assert.AreEqual(1, clock.DayNumber);
                Assert.AreEqual(7f, clock.CurrentHour, 0.01f);
                Assert.AreEqual(TimeBlock.Morning, clock.CurrentBlock);

                float secPerHour = cfg.RealSecondsPerGameDay / (cfg.DayEndHour - cfg.MorningStartHour);
                Assert.IsFalse(clock.Tick(secPerHour * 5.9f));
                Assert.AreEqual(TimeBlock.Morning, clock.CurrentBlock);

                Assert.IsTrue(clock.Tick(secPerHour * 0.2f));
                Assert.AreEqual(TimeBlock.Afternoon, clock.CurrentBlock);

                Assert.IsTrue(clock.Tick(secPerHour * 7f));
                Assert.AreEqual(TimeBlock.Night, clock.CurrentBlock);
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Clock_At0400_WrapsToNextMorningWithoutNegativeHoursOrLoop()
        {
            var cfg = MakeConfig();
            try
            {
                var clock = new TimeOfDayClock(cfg);
                float secPerHour = cfg.RealSecondsPerGameDay / (cfg.DayEndHour - cfg.MorningStartHour);

                // Advance from 07:00 to 04:00 (21 hours) -> next day 07:00
                clock.Tick(secPerHour * 21.05f);
                Assert.AreEqual(2, clock.DayNumber);
                Assert.GreaterOrEqual(clock.CurrentHour, 7f);
                Assert.Less(clock.CurrentHour, 28f);
                Assert.AreEqual(TimeBlock.Morning, clock.CurrentBlock);
                Assert.IsTrue(clock.DayEndedThisTick);

                // Huge delta must terminate with finite, valid hour in one day range
                clock.Tick(100000f);
                Assert.GreaterOrEqual(clock.CurrentHour, 7f);
                Assert.Less(clock.CurrentHour, 28f);
                Assert.Greater(clock.DayNumber, 2);
                Assert.IsFalse(float.IsNaN(clock.CurrentHour));
                Assert.IsFalse(float.IsInfinity(clock.CurrentHour));
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void SleepAndSync_AlwaysResetTo07MorningOfRequestedDay()
        {
            var cfg = MakeConfig();
            try
            {
                var clock = new TimeOfDayClock(cfg);
                float secPerHour = cfg.RealSecondsPerGameDay / (cfg.DayEndHour - cfg.MorningStartHour);
                clock.Tick(secPerHour * 15f); // Night
                Assert.AreEqual(TimeBlock.Night, clock.CurrentBlock);

                clock.AdvanceToNextMorning();
                Assert.AreEqual(2, clock.DayNumber);
                Assert.AreEqual(7f, clock.CurrentHour, 0.01f);
                Assert.AreEqual(TimeBlock.Morning, clock.CurrentBlock);

                clock.SyncToMorning(5);
                Assert.AreEqual(5, clock.DayNumber);
                Assert.AreEqual(7f, clock.CurrentHour, 0.01f);
                Assert.AreEqual(TimeBlock.Morning, clock.CurrentBlock);
            }
            finally
            {
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void TimeOfDaySystem_PublishesBlockChangeAndReopensTemporarilyClosedShops()
        {
            var cfg = MakeConfig();
            var systemGo = new GameObject("TimeOfDaySystem");
            var shopGo = new GameObject("Shop");
            try
            {
                int events = 0;
                TimeBlockChangedEvent last = default;
                EventBus.Subscribe<TimeBlockChangedEvent>(e => { events++; last = e; });

                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.CloseTemporarily();
                Assert.IsTrue(shop.IsTemporarilyClosed);

                var system = systemGo.AddComponent<TimeOfDaySystem>();
                system.Configure(cfg, null, null);
                float secPerHour = cfg.RealSecondsPerGameDay / (cfg.DayEndHour - cfg.MorningStartHour);

                bool changed = system.TickTime(secPerHour * 6.1f);
                Assert.IsTrue(changed);
                Assert.AreEqual(1, events);
                Assert.AreEqual(TimeBlock.Afternoon, last.TimeBlock);
                Assert.IsFalse(shop.IsTemporarilyClosed);
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
                Object.DestroyImmediate(systemGo);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void TimeOfDaySystem_OnPlayerSlept_ResetsClockToMorningOfNewDay()
        {
            var cfg = MakeConfig();
            var systemGo = new GameObject("TimeOfDaySystem");
            try
            {
                var system = systemGo.AddComponent<TimeOfDaySystem>();
                system.Configure(cfg, null, null);
                EventBus.Publish(new PlayerSleptEvent(4, 100f, false));
                Assert.AreEqual(4, system.Clock.DayNumber);
                Assert.AreEqual(7f, system.Clock.CurrentHour, 0.01f);
                Assert.AreEqual(TimeBlock.Morning, system.Clock.CurrentBlock);
            }
            finally
            {
                Object.DestroyImmediate(systemGo);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
