using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Survival;

namespace Cuidacoches.Gameplay.World
{
    public class TimeOfDaySystem : MonoBehaviour
    {
        [SerializeField] private TimeConfigSO config;
        [SerializeField] private Light sunLight;
        [SerializeField] private SurvivalRuntime survivalRuntime;
        [SerializeField] private Color morningColor = new Color(0.95f, 0.90f, 0.82f);
        [SerializeField] private Color afternoonColor = new Color(1f, 0.82f, 0.62f);
        [SerializeField] private Color nightColor = new Color(0.28f, 0.34f, 0.55f);

        public TimeOfDayClock Clock { get; private set; }
        private bool _subscribed;

        private void Awake()
        {
            EnsureClock();
            SyncDay();
            ApplyLighting();
            UpdateShops(reopen: false);
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Subscribe<PlayerKnockedOutEvent>(HandlePlayerKnockedOut);
            EventBus.Subscribe<PlayerArrestedEvent>(HandlePlayerArrested);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<PlayerSleptEvent>(HandlePlayerSlept);
            EventBus.Unsubscribe<PlayerKnockedOutEvent>(HandlePlayerKnockedOut);
            EventBus.Unsubscribe<PlayerArrestedEvent>(HandlePlayerArrested);
        }

        private void Update()
        {
            TickTime(Time.deltaTime);
        }

        public void Configure(TimeConfigSO cfg, Light sun, SurvivalRuntime survival = null)
        {
            config = cfg;
            sunLight = sun;
            if (survival != null) survivalRuntime = survival;
            Clock = new TimeOfDayClock(config);
            SubscribeEvents();
            SyncDay();
            ApplyLighting();
            UpdateShops(reopen: false);
        }

        private void EnsureClock()
        {
            if (Clock == null) Clock = new TimeOfDayClock(config);
        }

        public bool TickTime(float deltaTime)
        {
            EnsureClock();
            bool changed = Clock.Tick(deltaTime);
            if (Clock.DayEndedThisTick && Application.isPlaying)
            {
                WeatherSystem.Instance?.SelectWeatherForDay(Clock.DayNumber);
                var ko = survivalRuntime != null
                    ? survivalRuntime.GetComponent<Cuidacoches.Gameplay.Combat.PlayerKoHandler>()
                    : FindAnyObjectByType<Cuidacoches.Gameplay.Combat.PlayerKoHandler>();
                if (ko != null && !ko.IsInvulnerable)
                {
                    ko.TriggerEnvironmentalKo("LateNightExhaustion");
                }
            }
            SyncDay();
            ApplyLighting();
            if (changed) HandleBlockChanged();
            return changed;
        }

        /// <summary>Avanza el reloj una cantidad exacta de horas y refresca luz/tienda/dia.</summary>
        public void AdvanceHours(float hours)
        {
            if (hours <= 0f) return;
            EnsureClock();
            TimeBlock previous = Clock.CurrentBlock;
            Clock.AdvanceHours(hours);
            SyncDay();
            ApplyLighting();
            if (Clock.CurrentBlock != previous) HandleBlockChanged();
            UpdateShops(reopen: false);
        }

        public void SetBlock(TimeBlock block)
        {
            EnsureClock();
            float hour = config != null ? config.MorningStartHour : 7f;
            if (block == TimeBlock.Afternoon) hour = config != null ? config.AfternoonStartHour : 13f;
            else if (block == TimeBlock.Night) hour = config != null ? config.NightStartHour : 20f;
            Clock.SetTime(Clock.DayNumber, hour);
            SyncDay();
            ApplyLighting();
            EventBus.Publish(new TimeBlockChangedEvent(Clock.DayNumber, Clock.CurrentBlock));
            UpdateShops(reopen: true);
        }

        private void HandleBlockChanged()
        {
            EventBus.Publish(new TimeBlockChangedEvent(Clock.DayNumber, Clock.CurrentBlock));
            UpdateShops(reopen: true);
        }

        private void HandlePlayerSlept(PlayerSleptEvent evt)
        {
            EnsureClock();
            Clock.SyncToMorning(evt.DayNumber);
            SyncDay();
            ApplyLighting();
            EventBus.Publish(new TimeBlockChangedEvent(Clock.DayNumber, Clock.CurrentBlock));
            UpdateShops(reopen: true);
        }

        private void HandlePlayerKnockedOut(PlayerKnockedOutEvent evt)
        {
            AdvanceHours(1f);
        }

        private void HandlePlayerArrested(PlayerArrestedEvent evt)
        {
            if (evt.HoursLost > 0)
            {
                AdvanceHours(evt.HoursLost);
            }
        }

        private void UpdateShops(bool reopen)
        {
            var shops = FindObjectsByType<ShopInteractable>();
            for (int i = 0; i < shops.Length; i++)
            {
                if (shops[i] == null) continue;
                shops[i].SetTimeBlock(Clock.CurrentBlock);
                if (reopen) shops[i].ReopenShop();
            }
        }

        private void SyncDay()
        {
            if (survivalRuntime != null && Clock != null)
            {
                survivalRuntime.CurrentDay = Clock.DayNumber;
            }
        }

        public static void EvaluateLighting(
            float currentHour,
            out Color sunColor,
            out float sunIntensity,
            out float sunPitchDegrees,
            out Color ambientColor)
        {
            float h = currentHour;
            if (h < 7f) h += 24f; // Treat 00:00-04:00 as 24:00-28:00 continuous night

            Color dawnCol = new Color(0.98f, 0.84f, 0.68f);
            Color noonCol = new Color(1.00f, 0.97f, 0.91f);
            Color sunsetCol = new Color(1.00f, 0.62f, 0.34f);
            Color nightCol = new Color(0.24f, 0.32f, 0.56f);

            Color dawnAmb = new Color(0.36f, 0.34f, 0.36f);
            Color noonAmb = new Color(0.52f, 0.54f, 0.58f);
            Color sunsetAmb = new Color(0.42f, 0.30f, 0.26f);
            Color nightAmb = new Color(0.11f, 0.14f, 0.22f);

            if (h <= 12.5f)
            {
                float t = Mathf.InverseLerp(7f, 12.5f, h);
                sunColor = Color.Lerp(dawnCol, noonCol, t);
                sunIntensity = Mathf.Lerp(0.92f, 1.32f, t);
                sunPitchDegrees = Mathf.Lerp(20f, 64f, t);
                ambientColor = Color.Lerp(dawnAmb, noonAmb, t);
            }
            else if (h <= 18.0f)
            {
                float t = Mathf.InverseLerp(12.5f, 18.0f, h);
                sunColor = Color.Lerp(noonCol, sunsetCol, t);
                sunIntensity = Mathf.Lerp(1.32f, 1.05f, t);
                sunPitchDegrees = Mathf.Lerp(64f, 18f, t);
                ambientColor = Color.Lerp(noonAmb, sunsetAmb, t);
            }
            else if (h <= 20.5f)
            {
                float t = Mathf.InverseLerp(18.0f, 20.5f, h);
                sunColor = Color.Lerp(sunsetCol, nightCol, t);
                sunIntensity = Mathf.Lerp(1.05f, 0.30f, t);
                sunPitchDegrees = Mathf.Lerp(18f, 32f, t);
                ambientColor = Color.Lerp(sunsetAmb, nightAmb, t);
            }
            else
            {
                sunColor = nightCol;
                sunIntensity = 0.28f;
                sunPitchDegrees = 35f;
                ambientColor = nightAmb;
            }
        }

        private void ApplyLighting()
        {
            if (sunLight == null || Clock == null) return;
            EvaluateLighting(Clock.CurrentHour, out Color sCol, out float sInt, out float pitch, out Color amb);
            sunLight.color = sCol;
            sunLight.intensity = sInt;
            sunLight.transform.rotation = Quaternion.Euler(pitch, -32f, 0f);
            RenderSettings.ambientLight = amb;
        }
    }
}
