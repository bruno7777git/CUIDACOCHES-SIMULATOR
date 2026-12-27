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

        [Test]
        public void StreetLamps_CullByDistanceFadeAndShutOffDuringDaytime()
        {
            var cfg = MakeConfig();
            var systemGo = new GameObject("TimeOfDaySystem_LampTest");
            var nearGo = new GameObject("Test_StreetLampLight_Near");
            var fadeGo = new GameObject("Test_StreetLampLight_Fade");
            var farGo = new GameObject("Test_StreetLampLight_Far");
            try
            {
                var nearLight = nearGo.AddComponent<Light>();
                nearLight.type = LightType.Point;
                nearGo.transform.position = new Vector3(0f, 5f, 10f);
                var nearProfile = nearGo.AddComponent<StreetLampProfile>();
                nearProfile.Configure(12f, new Color(0.95f, 0.85f, 0.70f, 1f), 60f);

                var fadeLight = fadeGo.AddComponent<Light>();
                fadeLight.type = LightType.Point;
                fadeGo.transform.position = new Vector3(0f, 5f, 52.5f); // mitad de la zona de fade [45..60]
                var fadeProfile = fadeGo.AddComponent<StreetLampProfile>();
                fadeProfile.Configure(10f, StreetLampProfile.DefaultSodiumColor, 60f);

                var farLight = farGo.AddComponent<Light>();
                farLight.type = LightType.Point;
                farGo.transform.position = new Vector3(0f, 5f, 95f);
                var farProfile = farGo.AddComponent<StreetLampProfile>();
                farProfile.Configure(10f, StreetLampProfile.DefaultSodiumColor, 60f);

                var system = systemGo.AddComponent<TimeOfDaySystem>();
                system.Configure(cfg, null, null);

                // Noche (21:30) con foco en (0, 5, 0)
                system.Clock.SetTime(1, 21.5f);
                system.ApplyCurrentAtmosphere(new Vector3(0f, 5f, 0f));

                Assert.IsTrue(nearLight.enabled, "Farol cercano debe encenderse de noche.");
                Assert.AreEqual(12f, nearLight.intensity, 0.05f, "Debe respetar maxIntensity del StreetLampProfile.");
                Assert.AreEqual(0.95f, nearLight.color.r, 0.01f, "Debe aplicar lampColor del StreetLampProfile.");

                Assert.IsTrue(fadeLight.enabled, "Farol en zona de transición debe seguir encendido.");
                Assert.Greater(fadeLight.intensity, 0.5f, "Intensidad en fade debe ser positiva.");
                Assert.Less(fadeLight.intensity, 9.5f, "Intensidad en fade debe estar atenuada respecto a maxIntensity.");

                Assert.IsFalse(farLight.enabled, "Farol fuera de cullDistance debe apagarse.");
                Assert.AreEqual(0f, farLight.intensity, 0.001f);

                // Día (10:30) -> todos apagados independientemente de la distancia
                system.Clock.SetTime(1, 10.5f);
                system.ApplyCurrentAtmosphere(new Vector3(0f, 5f, 0f));

                Assert.IsFalse(nearLight.enabled, "De día todos los faroles deben quedar apagados.");
                Assert.IsFalse(fadeLight.enabled, "De día todos los faroles deben quedar apagados.");
                Assert.IsFalse(farLight.enabled, "De día todos los faroles deben quedar apagados.");
            }
            finally
            {
                Object.DestroyImmediate(farGo);
                Object.DestroyImmediate(fadeGo);
                Object.DestroyImmediate(nearGo);
                Object.DestroyImmediate(systemGo);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void StreetLamps_WithoutProfile_UseDefaultFallbackIntensityColorAndDistance()
        {
            var cfg = MakeConfig();
            var systemGo = new GameObject("TimeOfDaySystem_FallbackTest");
            var legacyNearGo = new GameObject("Legacy_StreetLampLight_Near");
            var legacyFarGo = new GameObject("Legacy_StreetLampLight_Far");
            try
            {
                Color customLegacyColor = new Color(1f, 0.68f, 0.30f, 1f);
                var nearLight = legacyNearGo.AddComponent<Light>();
                nearLight.type = LightType.Point;
                nearLight.color = customLegacyColor;
                legacyNearGo.transform.position = new Vector3(0f, 5f, 20f);

                var farLight = legacyFarGo.AddComponent<Light>();
                farLight.type = LightType.Point;
                farLight.color = customLegacyColor;
                legacyFarGo.transform.position = new Vector3(0f, 5f, 100f); // > 88m default

                var system = systemGo.AddComponent<TimeOfDaySystem>();
                system.Configure(cfg, null, null);

                system.Clock.SetTime(1, 22.0f);
                system.ApplyCurrentAtmosphere(new Vector3(0f, 5f, 0f));

                Assert.IsTrue(nearLight.enabled, "Farol legacy sin StreetLampProfile dentro de 88m debe encenderse.");
                Assert.AreEqual(StreetLampProfile.DefaultMaxIntensity, nearLight.intensity, 0.05f);
                Assert.AreEqual(customLegacyColor.g, nearLight.color.g, 0.01f, "Sin StreetLampProfile debe conservar su color original.");

                Assert.IsFalse(farLight.enabled, "Farol legacy fuera de 88m por defecto debe apagarse.");
            }
            finally
            {
                Object.DestroyImmediate(legacyFarGo);
                Object.DestroyImmediate(legacyNearGo);
                Object.DestroyImmediate(systemGo);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
