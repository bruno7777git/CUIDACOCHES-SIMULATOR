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
                var ko = survivalRuntime != null
                    ? survivalRuntime.GetComponent<Cuidacoches.Gameplay.Combat.PlayerKoHandler>()
                    : FindFirstObjectByType<Cuidacoches.Gameplay.Combat.PlayerKoHandler>();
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
            var shops = FindObjectsByType<ShopInteractable>(FindObjectsSortMode.None);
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

        private void ApplyLighting()
        {
            if (sunLight == null || Clock == null) return;
            switch (Clock.CurrentBlock)
            {
                case TimeBlock.Morning:
                    sunLight.color = morningColor;
                    sunLight.intensity = 1.12f;
                    break;
                case TimeBlock.Afternoon:
                    sunLight.color = afternoonColor;
                    sunLight.intensity = 1.25f;
                    break;
                default:
                    sunLight.color = nightColor;
                    sunLight.intensity = 0.35f;
                    break;
            }
        }
    }
}
