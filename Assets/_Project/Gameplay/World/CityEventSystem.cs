using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Save;

namespace Cuidacoches.Gameplay.World
{
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public class CityEventSystem : MonoBehaviour
    {
        public const float EmergentIntervalGameHours = 1f;

        [SerializeField] private CityEventSO[] eventCatalog;
        [SerializeField] private TimeOfDaySystem timeOfDaySystem;
        [SerializeField] private ShopInteractable almacenShop;
        [SerializeField] private NeighborhoodConfigSO[] neighborhoodConfigs;

        private WalletSystem _wallet;
        private bool _subscribed;
        private float _emergentAccumulator;
        private int _recentCrimeCount;
        private System.Random _emergentRng = new System.Random(20261222);
        private readonly HashSet<string> _scheduledTriggeredThisBlock = new HashSet<string>();
        private readonly Dictionary<string, NeighborhoodConfigSO> _neighborhoodCache = new Dictionary<string, NeighborhoodConfigSO>(System.StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, StreetZone> _zoneCache = new Dictionary<string, StreetZone>();
        private float _zoneCacheTimestamp = -999f;
        private int _trackedDay = -1;
        private TimeBlock _trackedBlock;
        private int _matchDayTriggeredForDay = -1;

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

        public static float GetTrafficMultiplierForZone(string zoneId, string neighborhoodId)
        {
            return Instance != null ? Instance.TrafficMultiplierForZone(zoneId, neighborhoodId) : 1f;
        }

        public static float GetTrafficMultiplierForZone(string zoneId, string neighborhoodId, int dayNumber, TimeBlock block)
        {
            return Instance != null ? Instance.TrafficMultiplierForZone(zoneId, neighborhoodId, dayNumber, block) : 1f;
        }

        public static bool IsCrowdEvent(string eventId)
        {
            return eventId == "event_match_day"
                || eventId == "event_concert"
                || eventId == "event_nightclub";
        }

        public static string GetNeighborhoodForEvent(string eventId)
        {
            switch (eventId)
            {
                case "event_match_day":
                case "event_concert":
                    return "estadio";
                case "event_nightclub":
                    return "peligroso";
                default:
                    return null;
            }
        }

        public CityEventScheduler Scheduler { get; private set; }
        public float TrafficMultiplier => Scheduler != null ? Scheduler.TrafficMultiplier : 1f;
        public float TipMultiplier => Scheduler != null ? Scheduler.TipMultiplier : 1f;
        public float ValetChanceBonus => Scheduler != null ? Scheduler.ValetChanceBonus : 0f;

        private void Awake()
        {
            Instance = this;
            EnsureScheduler();
            EnsureNeighborhoodCache();
            if (timeOfDaySystem == null) timeOfDaySystem = FindAnyObjectByType<TimeOfDaySystem>();
            if (Application.isPlaying
                && GetComponent<EventCrowdController>() == null
                && FindAnyObjectByType<EventCrowdController>() == null)
            {
                gameObject.AddComponent<EventCrowdController>();
            }
        }

        private void Start()
        {
            EvaluateStartupEvents();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public void EvaluateStartupEvents()
        {
            EnsureScheduler();
            if (timeOfDaySystem == null) timeOfDaySystem = FindAnyObjectByType<TimeOfDaySystem>();
            TimeBlock currentBlock = GetCurrentTimeBlock();
            int day = GetCurrentDayNumber();

            TriggerScheduledEventsForBlock(currentBlock);
            if (StadiumEventCalendar.IsStadiumMatchDay(day)
                && currentBlock != TimeBlock.Night
                && _matchDayTriggeredForDay != day
                && Scheduler.FindActive("event_match_day") == null
                && Scheduler.FindEvent("event_match_day") != null)
            {
                ForceStartEvent("event_match_day");
            }
        }

        public void ConfigureNeighborhoods(IEnumerable<NeighborhoodConfigSO> configs)
        {
            _neighborhoodCache.Clear();
            if (configs == null) return;
            var list = new List<NeighborhoodConfigSO>();
            foreach (var cfg in configs)
            {
                if (cfg == null || string.IsNullOrEmpty(cfg.NeighborhoodId)) continue;
                _neighborhoodCache[cfg.NeighborhoodId] = cfg;
                list.Add(cfg);
            }
            neighborhoodConfigs = list.ToArray();
        }

        public float TrafficMultiplierForZone(string zoneId)
        {
            string neighborhoodId = ResolveNeighborhoodIdForZone(zoneId);
            return TrafficMultiplierForZone(zoneId, neighborhoodId, GetCurrentDayNumber(), GetCurrentTimeBlock());
        }

        public float TrafficMultiplierForZone(string zoneId, string neighborhoodId)
        {
            if (string.IsNullOrEmpty(neighborhoodId))
            {
                neighborhoodId = ResolveNeighborhoodIdForZone(zoneId);
            }
            return TrafficMultiplierForZone(zoneId, neighborhoodId, GetCurrentDayNumber(), GetCurrentTimeBlock());
        }

        public float TrafficMultiplierForZone(string zoneId, string neighborhoodId, int dayNumber, TimeBlock block)
        {
            EnsureScheduler();
            if (string.IsNullOrEmpty(neighborhoodId))
            {
                neighborhoodId = ResolveNeighborhoodIdForZone(zoneId);
            }
            float mult = 1f;
            bool hasMatchDayEvent = false;
            bool hasNightclubEvent = false;
            var active = Scheduler.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                var def = active[i].Definition;
                if (def == null) continue;
                if (EventAppliesToZone(def, zoneId, neighborhoodId))
                {
                    mult *= Mathf.Max(0f, def.TrafficMultiplier);
                    if (def.EventId == "event_match_day") hasMatchDayEvent = true;
                    if (def.EventId == "event_nightclub") hasNightclubEvent = true;
                }
            }

            var neighborhood = ResolveNeighborhoodConfig(neighborhoodId);
            if (neighborhood != null)
            {
                int effectiveDay = dayNumber > 0 ? dayNumber : GetCurrentDayNumber();
                float calendarMult = Mathf.Max(0f, StadiumEventCalendar.GetEffectiveTrafficMultiplier(neighborhood, effectiveDay, block));
                bool overlapsMatchDay = hasMatchDayEvent
                    && StadiumEventCalendar.IsStadium(neighborhood)
                    && StadiumEventCalendar.IsStadiumMatchDay(effectiveDay);
                bool overlapsNightclub = hasNightclubEvent
                    && neighborhood.HasAlwaysOpenClubs
                    && block == TimeBlock.Night;

                if (overlapsMatchDay || overlapsNightclub)
                {
                    mult = Mathf.Max(mult, calendarMult);
                }
                else
                {
                    mult *= calendarMult;
                }
            }
            return mult;
        }

        public float GetCrowdMultiplierForZone(string zoneId, string neighborhoodId = null)
        {
            EnsureScheduler();
            if (string.IsNullOrEmpty(neighborhoodId))
            {
                neighborhoodId = ResolveNeighborhoodIdForZone(zoneId);
            }
            float mult = 1f;
            var active = Scheduler.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                var def = active[i].Definition;
                if (def == null || !IsCrowdEvent(def.EventId)) continue;
                if (EventAppliesToZone(def, zoneId, neighborhoodId))
                {
                    mult *= Mathf.Max(1f, def.TrafficMultiplier);
                }
            }
            return mult;
        }

        public List<CityEventSO> GetActiveCrowdEvents()
        {
            EnsureScheduler();
            var result = new List<CityEventSO>();
            var active = Scheduler.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                var def = active[i].Definition;
                if (def != null && IsCrowdEvent(def.EventId))
                {
                    result.Add(def);
                }
            }
            return result;
        }

        private static bool EventAppliesToZone(CityEventSO def, string zoneId, string neighborhoodId)
        {
            if (def == null) return false;
            string preferred = GetNeighborhoodForEvent(def.EventId);
            if (!string.IsNullOrEmpty(preferred) && !string.IsNullOrEmpty(neighborhoodId))
            {
                return string.Equals(neighborhoodId, preferred, System.StringComparison.OrdinalIgnoreCase);
            }
            return string.IsNullOrEmpty(def.TargetZoneId) || def.TargetZoneId == zoneId;
        }

        private int GetCurrentDayNumber()
        {
            if (timeOfDaySystem != null && timeOfDaySystem.Clock != null) return timeOfDaySystem.Clock.DayNumber;
            return _trackedDay > 0 ? _trackedDay : 1;
        }

        private TimeBlock GetCurrentTimeBlock()
        {
            if (timeOfDaySystem != null && timeOfDaySystem.Clock != null) return timeOfDaySystem.Clock.CurrentBlock;
            return _trackedDay > 0 ? _trackedBlock : TimeBlock.Morning;
        }

        private void EnsureNeighborhoodCache()
        {
            if (_neighborhoodCache.Count == 0 && neighborhoodConfigs != null)
            {
                for (int i = 0; i < neighborhoodConfigs.Length; i++)
                {
                    var cfg = neighborhoodConfigs[i];
                    if (cfg != null && !string.IsNullOrEmpty(cfg.NeighborhoodId))
                    {
                        _neighborhoodCache[cfg.NeighborhoodId] = cfg;
                    }
                }
            }
        }

        private NeighborhoodConfigSO ResolveNeighborhoodConfig(string neighborhoodId)
        {
            if (string.IsNullOrEmpty(neighborhoodId)) return null;
            EnsureNeighborhoodCache();
            if (_neighborhoodCache.TryGetValue(neighborhoodId, out var cached) && cached != null)
            {
                return cached;
            }
            var empire = EmpireRuntime.Instance;
            if (empire != null && empire.Neighborhoods != null)
            {
                for (int i = 0; i < empire.Neighborhoods.Length; i++)
                {
                    var cfg = empire.Neighborhoods[i];
                    if (cfg == null || string.IsNullOrEmpty(cfg.NeighborhoodId)) continue;
                    _neighborhoodCache[cfg.NeighborhoodId] = cfg;
                    if (string.Equals(cfg.NeighborhoodId, neighborhoodId, System.StringComparison.OrdinalIgnoreCase))
                    {
                        return cfg;
                    }
                }
            }
            return null;
        }

        private string ResolveNeighborhoodIdForZone(string zoneId)
        {
            if (string.IsNullOrEmpty(zoneId)) return null;
            if (!_zoneCache.TryGetValue(zoneId, out var zone) || zone == null)
            {
                float now = Time.realtimeSinceStartup;
                if (now - _zoneCacheTimestamp > 2f || _zoneCache.Count == 0)
                {
                    _zoneCacheTimestamp = now;
                    _zoneCache.Clear();
                    var zones = FindObjectsByType<StreetZone>();
                    for (int i = 0; i < zones.Length; i++)
                    {
                        if (zones[i] != null && !string.IsNullOrEmpty(zones[i].ZoneId))
                        {
                            _zoneCache[zones[i].ZoneId] = zones[i];
                        }
                    }
                }
                _zoneCache.TryGetValue(zoneId, out zone);
            }
            return zone != null && zone.Config != null ? zone.Config.NeighborhoodId : null;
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
            _zoneCache.Clear();
            _zoneCacheTimestamp = -999f;
            _trackedDay = -1;
            _matchDayTriggeredForDay = -1;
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
                if (evt.EventId == "event_match_day" && _matchDayTriggeredForDay == day) continue;
                if (!Scheduler.IsValidForBlock(evt, block)) continue;
                if (!_scheduledTriggeredThisBlock.Add(evt.EventId)) continue;
                var activated = Scheduler.TryActivate(evt.EventId, block);
                if (activated == null) continue;
                if (activated.EventId == "event_match_day") _matchDayTriggeredForDay = day;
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
                if (activated.EventId == "event_match_day") _matchDayTriggeredForDay = GetCurrentDayNumber();
                PublishStarted(activated);
                return true;
            }
            return false;
        }

        /// <summary>Vuelca los eventos activos (id + horas de juego restantes) al payload de save.</summary>
        public void ExportActiveEvents(List<SavedActiveCityEvent> target)
        {
            if (target == null) return;
            target.Clear();
            EnsureScheduler();
            var active = Scheduler.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                var def = active[i].Definition;
                if (def == null || string.IsNullOrEmpty(def.EventId)) continue;
                target.Add(new SavedActiveCityEvent
                {
                    eventId = def.EventId,
                    remainingGameHours = active[i].RemainingGameHours
                });
            }
        }

        /// <summary>
        /// Reemplaza los eventos activos por los del save. Debe llamarse despues de restaurar el reloj:
        /// publica Started para los restaurados (para crowds/raid/Progression) y Ended para los que ya no estan.
        /// </summary>
        public void RestoreActiveEvents(IReadOnlyList<SavedActiveCityEvent> saved, int dayNumber, TimeBlock block)
        {
            EnsureScheduler();
            var previous = new List<CityEventSO>();
            var active = Scheduler.ActiveEvents;
            for (int i = 0; i < active.Count; i++)
            {
                if (active[i].Definition != null) previous.Add(active[i].Definition);
            }

            Scheduler.ClearActive();
            var restoredIds = new HashSet<string>();
            if (saved != null)
            {
                for (int i = 0; i < saved.Count; i++)
                {
                    var entry = saved[i];
                    if (string.IsNullOrEmpty(entry.eventId)) continue;
                    if (!Scheduler.RestoreActive(entry.eventId, entry.remainingGameHours)) continue;
                    restoredIds.Add(entry.eventId);
                    var def = Scheduler.FindActive(entry.eventId);
                    if (def == null) continue;
                    if (def.EventId == "event_match_day" && dayNumber > 0) _matchDayTriggeredForDay = dayNumber;
                    EventBus.Publish(new CityEventStartedEvent(def.EventId, def.TargetZoneId));
                }
            }

            for (int i = 0; i < previous.Count; i++)
            {
                var def = previous[i];
                if (def == null || restoredIds.Contains(def.EventId)) continue;
                EventBus.Publish(new CityEventEndedEvent(def.EventId, def.TargetZoneId));
            }

            _trackedDay = dayNumber;
            _trackedBlock = block;
            _scheduledTriggeredThisBlock.Clear();
        }

        /// <summary>Deja el calendario de eventos como recién iniciado (partida nueva).</summary>
        public void ResetForNewGame()
        {
            EnsureScheduler();
            RestoreActiveEvents(System.Array.Empty<SavedActiveCityEvent>(), 1, TimeBlock.Morning);
            _matchDayTriggeredForDay = -1;
            _recentCrimeCount = 0;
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
            if (!IsCrowdEvent(evt.EventId))
            {
                EventBus.Publish(new DriverBarkEvent(transform.position + Vector3.up * 2f, "Barks_Strings", "bark_event_hype", 2.4f));
            }
        }
    }
}
