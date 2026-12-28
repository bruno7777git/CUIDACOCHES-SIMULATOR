using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.World
{
    public class WeatherSystemTests
    {
        private WeatherProfileSO _clear;
        private WeatherProfileSO _heat;
        private WeatherProfileSO _cold;
        private WeatherProfileSO _rain;
        private WeatherProfileSO _snow;

        [SetUp]
        public void SetUp()
        {
            EventBus.ClearAll();
            _clear = Make(WeatherType.Clear, 1f, 1f, 1f, 0f, 1f);
            _heat = Make(WeatherType.Heatwave, 2f, 1.1f, 1f, 0.2f, 1f);
            _cold = Make(WeatherType.Cold, 1f, 1.5f, 1.1f, 0.3f, 1f);
            _rain = Make(WeatherType.Rain, 1f, 1.1f, 1.25f, 2.5f, 0.7f);
            _snow = Make(WeatherType.Snow, 1f, 1.6f, 1.5f, 1.5f, 0.65f);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_clear);
            Object.DestroyImmediate(_heat);
            Object.DestroyImmediate(_cold);
            Object.DestroyImmediate(_rain);
            Object.DestroyImmediate(_snow);
        }

        private static WeatherProfileSO Make(WeatherType type, float thirst, float energy, float brake, float dirt, float vision)
        {
            var w = ScriptableObject.CreateInstance<WeatherProfileSO>();
            w.WeatherType = type;
            w.ThirstDrainMult = thirst;
            w.EnergyDrainMult = energy;
            w.CarBrakeDistanceMult = brake;
            w.WindshieldDirtRate = dirt;
            w.NpcVisionMult = vision;
            return w;
        }

        private WeatherState MakeState() => new WeatherState(new[] { _clear, _heat, _cold, _rain, _snow });

        [Test]
        public void Heatwave_DoublesThirstDrainMultiplier()
        {
            var state = MakeState();
            state.SetWeather(WeatherType.Heatwave);
            Assert.AreEqual(WeatherType.Heatwave, state.CurrentType);
            Assert.AreEqual(2f, state.GetThirstMultiplier(), 0.001f);
        }

        [Test]
        public void ColdAndSnow_IncreaseEnergyDrainButCoatMitigatesIt()
        {
            var state = MakeState();
            state.SetWeather(WeatherType.Cold);
            float coldNoCoat = state.GetEnergyDrainMultiplier(hasCoat: false);
            float coldWithCoat = state.GetEnergyDrainMultiplier(hasCoat: true);
            Assert.AreEqual(1.5f, coldNoCoat, 0.001f);
            Assert.Less(coldWithCoat, coldNoCoat);
            Assert.Greater(coldWithCoat, 1f);

            state.SetWeather(WeatherType.Snow);
            float snowNoCoat = state.GetEnergyDrainMultiplier(hasCoat: false);
            float snowWithCoat = state.GetEnergyDrainMultiplier(hasCoat: true);
            Assert.AreEqual(1.6f, snowNoCoat, 0.001f);
            Assert.Less(snowWithCoat, snowNoCoat);

            state.SetWeather(WeatherType.Heatwave);
            Assert.AreEqual(1.1f, state.GetEnergyDrainMultiplier(hasCoat: true), 0.001f);
        }

        [Test]
        public void RainAndSnow_DriveBrakeDirtAndVisionModifiers()
        {
            var state = MakeState();
            state.SetWeather(WeatherType.Rain);
            Assert.AreEqual(1.25f, state.GetBrakeDistanceMultiplier(), 0.001f);
            Assert.AreEqual(2.5f, state.GetWindshieldDirtRate(), 0.001f);
            Assert.Less(state.GetNpcVisionMultiplier(), 1f);
            Assert.IsTrue(state.ClearsPoopProps);

            state.SetWeather(WeatherType.Snow);
            Assert.AreEqual(1.5f, state.GetBrakeDistanceMultiplier(), 0.001f);
            Assert.IsFalse(state.ClearsPoopProps);
        }

        [Test]
        public void SelectDailyWeather_IsDeterministicForSameDayAndSeed()
        {
            var a = WeatherState.SelectDailyWeather(3, 1234);
            var b = WeatherState.SelectDailyWeather(3, 1234);
            Assert.AreEqual(a, b);
            Assert.IsTrue(System.Enum.IsDefined(typeof(WeatherType), a));
        }

        [Test]
        public void WeatherSystem_RainClearsSpawnedPoopsAndPublishesWeatherChanged()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var playerGo = new GameObject("Player");
            var weatherGo = new GameObject("WeatherSystem");
            var propPrefab = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            try
            {
                int events = 0;
                WeatherType lastType = WeatherType.Clear;
                EventBus.Subscribe<WeatherChangedEvent>(e => { events++; lastType = e.WeatherType; });

                var runtime = playerGo.AddComponent<SurvivalRuntime>();
                runtime.ConfigureRuntime(cfg, null, null);
                var excretion = playerGo.AddComponent<ExcretionController>();
                excretion.ConfigureRuntime(runtime.Survival, null, null, null, null, propPrefab);
                excretion.TickPoopHold(held: true, deltaTime: 4.1f, inPublicView: true);
                Assert.AreEqual(1, excretion.SpawnedPoopCount);

                var weather = weatherGo.AddComponent<WeatherSystem>();
                weather.Configure(new[] { _clear, _heat, _cold, _rain, _snow }, runtime, excretion);
                weather.SetWeather(WeatherType.Rain);

                Assert.AreEqual(WeatherType.Rain, weather.CurrentWeather);
                Assert.AreEqual(1, events);
                Assert.AreEqual(WeatherType.Rain, lastType);
                Assert.AreEqual(0, excretion.SpawnedPoopCount);
                Assert.AreEqual(1f, runtime.WeatherThirstMultiplier, 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(propPrefab);
                Object.DestroyImmediate(weatherGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void WeatherSystem_HeatwaveAppliesThirstAndCoatMitigatesColdEnergyDrain()
        {
            var cfg = ScriptableObject.CreateInstance<SurvivalConfigSO>();
            var playerGo = new GameObject("Player");
            var weatherGo = new GameObject("WeatherSystem");
            var coat = ScriptableObject.CreateInstance<ItemSO>();
            coat.Id = "coat";
            try
            {
                var runtime = playerGo.AddComponent<SurvivalRuntime>();
                runtime.ConfigureRuntime(cfg, null, null);
                var weather = weatherGo.AddComponent<WeatherSystem>();
                weather.Configure(new[] { _clear, _heat, _cold, _rain, _snow }, runtime, null);

                weather.SetWeather(WeatherType.Heatwave);
                Assert.AreEqual(2f, runtime.WeatherThirstMultiplier, 0.001f);

                weather.SetWeather(WeatherType.Cold);
                Assert.AreEqual(1.5f, runtime.WeatherEnergyMultiplier, 0.001f);
                Assert.IsTrue(runtime.Inventory.TryAdd(coat, 1));
                weather.ApplyCurrentWeather();
                Assert.Less(runtime.WeatherEnergyMultiplier, 1.5f);
            }
            finally
            {
                Object.DestroyImmediate(coat);
                Object.DestroyImmediate(weatherGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void WeatherSystem_OnDestroy_UnsubscribesFromEventBus()
        {
            var weatherGo = new GameObject("WeatherSystem_DisabledLeak");
            try
            {
                var weather = weatherGo.AddComponent<WeatherSystem>();
                weather.Configure(new[] { _clear }, null, null);

                // En EditMode Unity no llama Awake/OnDestroy al agregar o destruir componentes,
                // así que se invoca el callback que corre en runtime antes de destruir el objeto.
                typeof(WeatherSystem)
                    .GetMethod("OnDestroy", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)
                    .Invoke(weather, null);
                Object.DestroyImmediate(weatherGo);

                // Sin el unsubscribe en OnDestroy, el handler muerto queda en el EventBus estático
                // y este publish loguea MissingReferenceException (el test falla por log inesperado).
                EventBus.Publish(new InventoryChangedEvent(0, 6));
                LogAssert.NoUnexpectedReceived();
            }
            finally
            {
                if (weatherGo != null) Object.DestroyImmediate(weatherGo);
            }
        }
    }
}
