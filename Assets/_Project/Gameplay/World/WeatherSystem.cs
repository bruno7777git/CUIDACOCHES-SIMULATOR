using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.World
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class WeatherSystem : MonoBehaviour
    {
        [SerializeField] private WeatherProfileSO[] profiles;
        [SerializeField] private SurvivalRuntime survivalRuntime;
        [SerializeField] private ExcretionController excretionController;
        [SerializeField] private int dailyWeatherSeed = 2026;

        private PerceptionSensor[] _sensors;
        private bool _subscribed;

        public static WeatherSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
        public WeatherState State { get; private set; }
        public WeatherType CurrentWeather => State != null ? State.CurrentType : WeatherType.Clear;
        public float CurrentTipMultiplier => State != null ? State.GetTipMultiplier() : 1f;
        public float BrakeDistanceMultiplier => State != null ? State.GetBrakeDistanceMultiplier() : 1f;
        public float WindshieldDirtRate => State != null ? State.GetWindshieldDirtRate() : 0f;

        private void Awake()
        {
            Instance = this;
            EnsureState();
            CacheReferences();
            SubscribeEvents();
            ApplyCurrentWeather();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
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
            Instance = this;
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
            if (survivalRuntime == null) survivalRuntime = FindAnyObjectByType<SurvivalRuntime>();
            if (excretionController == null) excretionController = FindAnyObjectByType<ExcretionController>();
            if (_sensors == null) _sensors = FindObjectsByType<PerceptionSensor>();
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Subscribe<InventoryChangedEvent>(HandleInventoryChanged);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            ApplyCurrentWeather();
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
                && (survivalRuntime.Inventory.GetCount("coat") > 0 || survivalRuntime.Inventory.GetCount("poncho") > 0);
            bool hasColdResist = survivalRuntime != null
                && survivalRuntime.Effects != null
                && survivalRuntime.Effects.ColdResist >= 0.5f;

            if (survivalRuntime != null)
            {
                survivalRuntime.SetWeatherModifiers(
                    State.GetThirstMultiplier(),
                    State.GetEnergyDrainMultiplier(hasCoat || hasColdResist));
            }

            if (_sensors == null) _sensors = FindObjectsByType<PerceptionSensor>();
            float visionMult = State.GetNpcVisionMultiplier();
            for (int i = 0; i < _sensors.Length; i++)
            {
                if (_sensors[i] != null) _sensors[i].VisibilityMultiplier = visionMult;
            }

            if (State.ClearsPoopProps && excretionController != null)
            {
                excretionController.ClearPoopsOnRain();
            }

            var visuals = GetComponent<WeatherVisualEffects>();
            if (visuals == null && Application.isPlaying) visuals = gameObject.AddComponent<WeatherVisualEffects>();
            if (visuals != null) visuals.ApplyWeather(State.CurrentType);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            SelectWeatherForDay(evt.DayNumber);
        }
    }
}
