using System.Collections.Generic;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Economy;

namespace Cuidacoches.Gameplay.World
{
    public class CityEventSystem : MonoBehaviour
    {
        [SerializeField] private CityEventSO[] eventCatalog;
        [SerializeField] private TimeOfDaySystem timeOfDaySystem;
        [SerializeField] private ShopInteractable almacenShop;

        private WalletSystem _wallet;
        private bool _subscribed;

        public CityEventScheduler Scheduler { get; private set; }

        private void Awake()
        {
            EnsureScheduler();
            if (timeOfDaySystem == null) timeOfDaySystem = FindFirstObjectByType<TimeOfDaySystem>();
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
            eventCatalog = catalog;
            timeOfDaySystem = timeOfDay;
            almacenShop = almacen;
            _wallet = wallet;
            Scheduler = new CityEventScheduler(eventCatalog);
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
        }

        private void UnsubscribeEvents()
        {
            if (!_subscribed) return;
            _subscribed = false;
            EventBus.Unsubscribe<TimeBlockChangedEvent>(HandleTimeBlockChanged);
        }

        private void HandleTimeBlockChanged(TimeBlockChangedEvent evt)
        {
            TriggerScheduledEventsForBlock(evt.TimeBlock);
        }

        private void Update()
        {
            if (timeOfDaySystem == null || timeOfDaySystem.Clock == null) return;
            float gameHours = Time.deltaTime * timeOfDaySystem.Clock.HoursPerRealSecond;
            TickEvents(gameHours);
        }

        public int TriggerScheduledEventsForBlock(TimeBlock block)
        {
            EnsureScheduler();
            int count = 0;
            if (eventCatalog == null) return 0;
            for (int i = 0; i < eventCatalog.Length; i++)
            {
                var evt = eventCatalog[i];
                if (evt == null || evt.EventKind != CityEventKind.Scheduled) continue;
                if (!Scheduler.IsValidForBlock(evt, block)) continue;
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
                    var bootstrap = FindFirstObjectByType<GameBootstrap>();
                    if (bootstrap != null) _wallet = bootstrap.Wallet;
                }
                if (_wallet != null) _wallet.AddMoney(resolution.CashGained, TransactionSource.CombatLoot);
            }
            if (resolution.CommittedCrime)
            {
                EventBus.Publish(new CrimeCommittedEvent(resolution.CrimeType, transform.position, "Player", 12f, false));
            }
            if (resolution.ShopDiscountGranted && almacenShop != null)
            {
                almacenShop.ApplyTemporaryDiscount(resolution.ShopDiscountMultiplier, StoreRobberyLogic.HelpDiscountDurationSeconds);
            }

            Scheduler.Cancel("event_store_robbery");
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
