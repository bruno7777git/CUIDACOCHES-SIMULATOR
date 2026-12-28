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

        private const int AudioSampleRate = 22050;
        private const float RainVolume = 0.16f;
        private const float RainFadeSeconds = 1.0f;

        private PerceptionSensor[] _sensors;
        private bool _subscribed;
        private AudioSource _rainSource;
        private AudioClip _rainClip;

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
            // Configure() suscribe aunque el componente esté deshabilitado, y en ese caso OnDisable
            // nunca corre: sin esta línea el handler queda colgado del EventBus estático y cada
            // InventoryChangedEvent posterior revienta con MissingReferenceException.
            UnsubscribeEvents();
            if (_rainSource != null && _rainSource.isPlaying) _rainSource.Stop();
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
            EventBus.Subscribe<WeatherChangedEvent>(HandleWeatherChanged);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<InventoryChangedEvent>(HandleInventoryChanged);
            EventBus.Unsubscribe<WeatherChangedEvent>(HandleWeatherChanged);
        }

        private void Update()
        {
            if (_rainSource == null) return;
            float target = State != null && State.CurrentType == WeatherType.Rain ? RainVolume : 0f;
            float step = RainVolume / Mathf.Max(0.05f, RainFadeSeconds) * Time.unscaledDeltaTime;
            _rainSource.volume = Mathf.MoveTowards(_rainSource.volume, target, step);
            if (target <= 0f && _rainSource.volume <= 0.0005f && _rainSource.isPlaying)
            {
                _rainSource.Stop();
            }
        }

        private void HandleWeatherChanged(WeatherChangedEvent evt)
        {
            if (this == null) { UnsubscribeEvents(); return; }
            ApplyRainAudio(evt.WeatherType);
        }

        private void ApplyRainAudio(WeatherType type)
        {
            if (!Application.isPlaying) return;
            if (type != WeatherType.Rain) return;
            if (_rainSource == null)
            {
                _rainSource = gameObject.AddComponent<AudioSource>();
                _rainSource.playOnAwake = false;
                _rainSource.loop = true;
                _rainSource.spatialBlend = 0f;
                _rainSource.volume = 0f;
            }
            if (_rainClip == null) _rainClip = GenerateRainLoopClip();
            if (_rainSource.clip != _rainClip) _rainSource.clip = _rainClip;
            if (!_rainSource.isPlaying) _rainSource.Play();
        }

        private static AudioClip GenerateRainLoopClip()
        {
            // Lluvia procedural: ruido filtrado con vaivén lento; borde suavizado para loop limpio.
            const float duration = 4.0f;
            int count = Mathf.CeilToInt(duration * AudioSampleRate);
            var data = new float[count];
            uint seed = 424242u;
            float lpFast = 0f;
            float lpSlow = 0f;
            for (int i = 0; i < count; i++)
            {
                float t = i / (float)AudioSampleRate;
                seed = seed * 1664525u + 1013904223u;
                float n = ((seed >> 8) & 0xFFFF) / 32767.5f - 1f;
                lpFast = Mathf.Lerp(lpFast, n, 0.35f);
                lpSlow = Mathf.Lerp(lpSlow, n, 0.05f);
                float hiss = lpFast - lpSlow;
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * (1f / duration) * t);
                float wind = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (2f / duration) * t + 1.3f);
                float edge = Mathf.Clamp01(t * 20f) * Mathf.Clamp01((duration - t) * 20f);
                data[i] = Mathf.Clamp((hiss * 1.6f + lpSlow * 0.8f) * swell * wind * edge * 0.55f, -0.8f, 0.8f);
            }
            var clip = AudioClip.Create("amb_rain", count, 1, AudioSampleRate, false);
            clip.SetData(data, 0);
            return clip;
        }

        private void HandleInventoryChanged(InventoryChangedEvent evt)
        {
            // En EditMode Unity no llama OnDestroy al destruir un componente, así que un
            // WeatherSystem de un test previo puede seguir suscrito. Se auto-depura en el primer
            // evento en vez de romper con MissingReferenceException.
            if (this == null) { UnsubscribeEvents(); return; }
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
            ApplyRainAudio(State.CurrentType);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            if (this == null) { UnsubscribeEvents(); return; }
            SelectWeatherForDay(evt.DayNumber);
        }
    }
}
