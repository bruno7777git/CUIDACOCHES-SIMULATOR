using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.World
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class CityEventSystem : MonoBehaviour
    {
        public const float EmergentIntervalGameHours = 1f;

        [SerializeField] private CityEventSO[] eventCatalog;
        [SerializeField] private TimeOfDaySystem timeOfDaySystem;
        [SerializeField] private ShopInteractable almacenShop;

        private WalletSystem _wallet;
        private bool _subscribed;
        private float _emergentAccumulator;
        private int _recentCrimeCount;
        private System.Random _emergentRng = new System.Random(20261222);
        private readonly HashSet<string> _scheduledTriggeredThisBlock = new HashSet<string>();
        private int _trackedDay = -1;
        private TimeBlock _trackedBlock;

        public static CityEventSystem Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }
        public static float GlobalTipMultiplier => Instance != null ? Instance.TipMultiplier : 1f;
        public static float GlobalValetChanceBonus => Instance != null ? Instance.ValetChanceBonus : 0f;

        public static float GetTrafficMultiplierForZone(string zoneId)
        {
            return Instance != null ? Instance.TrafficMultiplierForZone(zoneId) : 1f;
        }

        public CityEventScheduler Scheduler { get; private set; }
        public float TrafficMultiplier => Scheduler != null ? Scheduler.TrafficMultiplier : 1f;
        public float TipMultiplier => Scheduler != null ? Scheduler.TipMultiplier : 1f;
        public float ValetChanceBonus => Scheduler != null ? Scheduler.ValetChanceBonus : 0f;

        private void Awake()
        {
            Instance = this;
            EnsureScheduler();
            if (timeOfDaySystem == null) timeOfDaySystem = FindAnyObjectByType<TimeOfDaySystem>();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public float TrafficMultiplierForZone(string zoneId)
        {
            EnsureScheduler();
            float mult = 1f;
            var active = Scheduler.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                var def = active[i].Definition;
                if (def == null) continue;
                bool applies = string.IsNullOrEmpty(def.TargetZoneId) || def.TargetZoneId == zoneId || def.EventId == "event_match_day";
                if (applies) mult *= Mathf.Max(0f, def.TrafficMultiplier);
            }
            return mult;
        }

        private void OnEnable()
        {
            SubscribeEvents();
        }

        private void OnDisable()
        {
            UnsubscribeEvents();
        }

        public void Configure(CityEventSO[] catalog, TimeOfDaySystem timeOfDay, ShopInteractable almacen = null, WalletSystem wallet = null)
        {
            Instance = this;
            eventCatalog = catalog;
            timeOfDaySystem = timeOfDay;
            almacenShop = almacen;
            _wallet = wallet;
            Scheduler = new CityEventScheduler(eventCatalog);
            _emergentRng = new System.Random(20261222);
            _emergentAccumulator = 0f;
            _recentCrimeCount = 0;
            _scheduledTriggeredThisBlock.Clear();
            _trackedDay = -1;
            SubscribeEvents();
        }

        private void EnsureScheduler()
        {
            if (Scheduler == null) Scheduler = new CityEventScheduler(eventCatalog);
        }

        private void SubscribeEvents()
        {
            if (_subscribed) return;
            _subscribed = true;
            EventBus.Subscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Subscribe<CrimeCommittedEvent>(HandleCrimeCommitted);
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
            EventBus.Unsubscribe<CrimeCommittedEvent>(HandleCrimeCommitted);
        }

        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt)
        {
            _trackedDay = evt.DayNumber;
            _trackedBlock = evt.TimeBlock;
            _recentCrimeCount = 0;
            _scheduledTriggeredThisBlock.Clear();
            TriggerScheduledEventsForBlock(evt.TimeBlock);
        }

        private void HandleCrimeCommitted(CrimeCommittedEvent evt)
        {
            if (evt.CulpritId == "Player") _recentCrimeCount++;
        }

        private void Update()
        {
            if (timeOfDaySystem == null || timeOfDaySystem.Clock == null) return;
            float gameHours = Time.deltaTime * timeOfDaySystem.Clock.HoursPerRealSecond;
            TickEvents(gameHours);
            TickEmergent(gameHours);
        }

        public int TriggerScheduledEventsForBlock(TimeBlock block)
        {
            EnsureScheduler();
            int count = 0;
            if (eventCatalog == null) return 0;

            int day = timeOfDaySystem != null && timeOfDaySystem.Clock != null
                ? timeOfDaySystem.Clock.DayNumber
                : (_trackedDay > 0 ? _trackedDay : 1);
            if (_trackedDay != day || _trackedBlock != block)
            {
                _trackedDay = day;
                _trackedBlock = block;
                _scheduledTriggeredThisBlock.Clear();
            }

            for (int i = 0; i < eventCatalog.Length; i++)
            {
                var evt = eventCatalog[i];
                if (evt == null || evt.EventKind != CityEventKind.Scheduled) continue;
                if (!Scheduler.IsValidForBlock(evt, block)) continue;
                if (!_scheduledTriggeredThisBlock.Add(evt.EventId)) continue;
                var activated = Scheduler.TryActivate(evt.EventId, block);
                if (activated == null) continue;
                count++;
                PublishStarted(activated);
            }
            return count;
        }

        public int TickEvents(float gameHoursDelta)
        {
            EnsureScheduler();
            var ended = new List<CityEventSO>();
            int count = Scheduler.Tick(gameHoursDelta, ended);
            for (int i = 0; i < ended.Count; i++)
            {
                EventBus.Publish(new CityEventEndedEvent(ended[i].EventId, ended[i].TargetZoneId));
            }
            return count;
        }

        public void TickEmergent(float deltaGameHours)
        {
            if (deltaGameHours <= 0f || float.IsNaN(deltaGameHours) || float.IsInfinity(deltaGameHours)) return;
            _emergentAccumulator += deltaGameHours;
            int guard = 0;
            while (_emergentAccumulator >= EmergentIntervalGameHours && guard < 1000)
            {
                _emergentAccumulator -= EmergentIntervalGameHours;
                guard++;
                EvaluateEmergentOnce();
            }
        }

        private void EvaluateEmergentOnce()
        {
            EnsureScheduler();
            TimeBlock block = timeOfDaySystem != null && timeOfDaySystem.Clock != null
                ? timeOfDaySystem.Clock.CurrentBlock
                : TimeBlock.Morning;

            if (block != TimeBlock.Morning
                && Scheduler.FindActive("event_store_robbery") == null
                && _emergentRng.NextDouble() < 0.4)
            {
                TryStartStoreRobbery(block);
                return;
            }

            if (_recentCrimeCount >= 3
                && Scheduler.FindActive("event_police_raid") == null
                && _emergentRng.NextDouble() < 0.5)
            {
                if (TryStartPoliceRaid(block, true))
                {
                    _recentCrimeCount = 0;
                }
            }
        }

        public bool ForceStartEvent(string eventId)
        {
            EnsureScheduler();
            if (eventCatalog == null || string.IsNullOrEmpty(eventId)) return false;
            for (int i = 0; i < eventCatalog.Length; i++)
            {
                var evt = eventCatalog[i];
                if (evt == null || evt.EventId != eventId) continue;
                if (Scheduler.FindActive(eventId) != null) return true;
                TimeBlock block = evt.ValidTimeBlocks != null && evt.ValidTimeBlocks.Length > 0
                    ? evt.ValidTimeBlocks[0]
                    : TimeBlock.Morning;
                var activated = Scheduler.TryActivate(eventId, block);
                if (activated == null) return false;
                PublishStarted(activated);
                return true;
            }
            return false;
        }

        public bool TryStartStoreRobbery(TimeBlock block)
        {
            EnsureScheduler();
            var evt = Scheduler.TryStartStoreRobbery(block);
            if (evt == null) return false;
            PublishStarted(evt);
            return true;
        }

        public bool TryStartPoliceRaid(TimeBlock block, bool hasRecentCrimes)
        {
            EnsureScheduler();
            var evt = Scheduler.TryStartPoliceRaid(block, hasRecentCrimes);
            if (evt == null) return false;
            PublishStarted(evt);
            return true;
        }

        public StoreRobberyResolution ResolveStoreRobbery(StoreRobberyAction action, bool policeWitness, int lootCash = 25)
        {
            EnsureScheduler();
            var resolution = StoreRobberyLogic.Resolve(action, policeWitness, lootCash);

            if (resolution.CashGained > 0)
            {
                if (_wallet == null)
                {
                    var bootstrap = FindAnyObjectByType<GameBootstrap>();
                    if (bootstrap != null) _wallet = bootstrap.Wallet;
                }
                if (_wallet != null) _wallet.AddMoney(resolution.CashGained, TransactionSource.CombatLoot);
            }
            if (resolution.CommittedCrime)
            {
                EventBus.Publish(new CrimeCommittedEvent(resolution.CrimeType, transform.position, "Player", 12f, Cuidacoches.Gameplay.Crime.CrimeMaskUtility.IsPlayerMasked()));
            }
            if (resolution.ShopDiscountGranted && almacenShop != null)
            {
                almacenShop.ApplyTemporaryDiscount(resolution.ShopDiscountMultiplier, StoreRobberyLogic.HelpDiscountDurationSeconds);
            }

            bool wasActive = Scheduler.FindActive("event_store_robbery") != null;
            Scheduler.Cancel("event_store_robbery");
            if (wasActive)
            {
                EventBus.Publish(new CityEventEndedEvent("event_store_robbery", "cuadra_1"));
            }
            EventBus.Publish(new StoreRobberyResolvedEvent(
                resolution.Action,
                resolution.CommittedCrime,
                resolution.CashGained,
                resolution.ShopDiscountGranted));
            return resolution;
        }

        private void PublishStarted(CityEventSO evt)
        {
            EventBus.Publish(new CityEventStartedEvent(evt.EventId, evt.TargetZoneId));
            EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_event_hype", 2.4f));
        }
    }
}
