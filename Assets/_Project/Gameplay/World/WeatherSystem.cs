using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.World
{
    public class WeatherSystem : MonoBehaviour
    {
        [SerializeField] private WeatherProfileSO[] profiles;
        [SerializeField] private SurvivalRuntime survivalRuntime;
        [SerializeField] private ExcretionController excretionController;
        [SerializeField] private int dailyWeatherSeed = 2026;

        private PerceptionSensor[] _sensors;
        private bool _subscribed;

        public WeatherState State { get; private set; }
        public WeatherType CurrentWeather => State != null ? State.CurrentType : WeatherType.Clear;
        public float CurrentTipMultiplier => State != null ? State.GetTipMultiplier() : 1f;

        private void Awake()
        {
            EnsureState();
            CacheReferences();
            SubscribeEvents();
            ApplyCurrentWeather();
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void Configure(WeatherProfileSO[] weatherProfiles, SurvivalRuntime survival, ExcretionController excretion = null, PerceptionSensor[] sensors = null)
        {
            profiles = weatherProfiles;
            survivalRuntime = survival;
            excretionController = excretion;
            State = new WeatherState(profiles);
            if (sensors != null) _sensors = sensors;
            else CacheReferences();
            SubscribeEvents();
            ApplyCurrentWeather();
        }

        private void EnsureState()
        {
            if (State == null) State = new WeatherState(profiles);
        }

        private void CacheReferences()
        {
            if (survivalRuntime == null) survivalRuntime = FindFirstObjectByType<SurvivalRuntime>();
            if (excretionController == null) excretionController = FindFirstObjectByType<ExcretionController>();
            if (_sensors == null) _sensors = FindObjectsByType<PerceptionSensor>(FindObjectsSortMode.None);
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
        }

        public bool SetWeather(WeatherType type)
        {
            EnsureState();
            if (!State.HasProfile(type)) return false;
            State.SetWeather(type);
            ApplyCurrentWeather();
            EventBus.Publish(new WeatherChangedEvent(type));
            return true;
        }

        public void SelectWeatherForDay(int dayNumber)
        {
            EnsureState();
            WeatherType type = WeatherState.SelectDailyWeather(dayNumber, dailyWeatherSeed);
            if (!State.HasProfile(type)) type = WeatherType.Clear;
            SetWeather(type);
        }

        public void ApplyCurrentWeather()
        {
            EnsureState();
            bool hasCoat = survivalRuntime != null
                && survivalRuntime.Inventory != null
                && survivalRuntime.Inventory.GetCount("coat") > 0;

            if (survivalRuntime != null)
            {
                survivalRuntime.SetWeatherModifiers(
                    State.GetThirstMultiplier(),
                    State.GetEnergyDrainMultiplier(hasCoat));
            }

            if (_sensors == null) _sensors = FindObjectsByType<PerceptionSensor>(FindObjectsSortMode.None);
            float visionMult = State.GetNpcVisionMultiplier();
            for (int i = 0; i < _sensors.Length; i++)
            {
                if (_sensors[i] != null) _sensors[i].VisibilityMultiplier = visionMult;
            }

            if (State.ClearsPoopProps && excretionController != null)
            {
                excretionController.ClearPoopsOnRain();
            }
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            SelectWeatherForDay(evt.DayNumber);
        }
    }
}
