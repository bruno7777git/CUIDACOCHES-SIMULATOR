using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.World
{
    public class CityEventsTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            }
            _cleanup.Clear();
        }

        private CityEventSO MakeEvent(string id, CityEventKind kind, string zone, TimeBlock[] blocks, float traffic = 1f, float tip = 1f, float valet = 0f, float duration = 4f)
        {
            var evt = ScriptableObject.CreateInstance<CityEventSO>();
            evt.EventId = id;
            evt.EventKind = kind;
            evt.TargetZoneId = zone;
            evt.ValidTimeBlocks = blocks;
            evt.TrafficMultiplier = traffic;
            evt.TipMultiplier = tip;
            evt.ValetChanceBonus = valet;
            evt.DurationGameHours = duration;
            _cleanup.Add(evt);
            return evt;
        }

        [Test]
        public void ScheduledEvents_OnlyActivateInValidTimeBlock()
        {
            var nightclub = MakeEvent("event_nightclub", CityEventKind.Scheduled, "cuadra_2", new[] { TimeBlock.Night }, 2f, 1.35f, 0.25f, 4f);
            var match = MakeEvent("event_match_day", CityEventKind.Scheduled, "cuadra_3", new[] { TimeBlock.Afternoon }, 2.5f, 1.5f, 0.1f, 2f);
            var scheduler = new CityEventScheduler(new[] { nightclub, match });

            Assert.IsNull(scheduler.TryActivate("event_nightclub", TimeBlock.Morning));
            Assert.IsNull(scheduler.TryActivate("event_nightclub", TimeBlock.Afternoon));
            Assert.IsNotNull(scheduler.TryActivate("event_nightclub", TimeBlock.Night));
            Assert.AreEqual(1, scheduler.ActiveEvents.Count);

            Assert.IsNull(scheduler.TryActivate("event_match_day", TimeBlock.Night));
            Assert.IsNotNull(scheduler.TryActivate("event_match_day", TimeBlock.Afternoon));
            Assert.AreEqual(2, scheduler.ActiveEvents.Count);
        }

        [Test]
        public void EventMultipliers_AggregateWhileActiveAndExpireAfterDuration()
        {
            var nightclub = MakeEvent("event_nightclub", CityEventKind.Scheduled, "cuadra_2", new[] { TimeBlock.Night }, 2f, 1.35f, 0.25f, 4f);
            var extra = MakeEvent("extra", CityEventKind.Scheduled, "cuadra_2", new[] { TimeBlock.Night }, 1.5f, 2f, 0.1f, 2f);
            var scheduler = new CityEventScheduler(new[] { nightclub, extra });
            scheduler.TryActivate("event_nightclub", TimeBlock.Night);
            scheduler.TryActivate("extra", TimeBlock.Night);

            Assert.AreEqual(3f, scheduler.TrafficMultiplier, 0.001f);
            Assert.AreEqual(2.7f, scheduler.TipMultiplier, 0.001f);
            Assert.AreEqual(0.35f, scheduler.ValetChanceBonus, 0.001f);

            var ended = new List<CityEventSO>();
            Assert.AreEqual(1, scheduler.Tick(2.1f, ended));
            Assert.AreEqual("extra", ended[0].EventId);
            Assert.AreEqual(2f, scheduler.TrafficMultiplier, 0.001f);

            ended.Clear();
            Assert.AreEqual(1, scheduler.Tick(2.1f, ended));
            Assert.AreEqual(0, scheduler.ActiveEvents.Count);
            Assert.AreEqual(1f, scheduler.TrafficMultiplier, 0.001f);
            Assert.AreEqual(1f, scheduler.TipMultiplier, 0.001f);
            Assert.AreEqual(0f, scheduler.ValetChanceBonus, 0.001f);
        }

        [Test]
        public void EmergentEvents_StoreRobberyHonorsBlockAndRaidRequiresRecentCrimes()
        {
            var robbery = MakeEvent("event_store_robbery", CityEventKind.Emergent, "cuadra_2", new[] { TimeBlock.Afternoon, TimeBlock.Night }, 1f, 1f, 0f, 1f);
            var raid = MakeEvent("event_police_raid", CityEventKind.Emergent, "cuadra_1", new[] { TimeBlock.Morning, TimeBlock.Afternoon, TimeBlock.Night }, 0.8f, 1f, 0f, 2f);
            var scheduler = new CityEventScheduler(new[] { robbery, raid });

            Assert.IsNull(scheduler.TryStartStoreRobbery(TimeBlock.Morning));
            Assert.IsNotNull(scheduler.TryStartStoreRobbery(TimeBlock.Afternoon));

            Assert.IsNull(scheduler.TryStartPoliceRaid(TimeBlock.Night, hasRecentCrimes: false));
            Assert.IsNotNull(scheduler.TryStartPoliceRaid(TimeBlock.Night, hasRecentCrimes: true));
        }

        [Test]
        public void StoreRobbery_IgnoreNoPenalty_GrabWithPoliceWitnessCommitsCrime_HitRobberGrantsDiscount()
        {
            var ignored = StoreRobberyLogic.Resolve(StoreRobberyAction.Ignored, policeWitness: true, lootCash: 30);
            Assert.AreEqual(0, ignored.CashGained);
            Assert.IsFalse(ignored.CommittedCrime);
            Assert.IsFalse(ignored.ShopDiscountGranted);

            var grabbedClean = StoreRobberyLogic.Resolve(StoreRobberyAction.LootGrabbed, policeWitness: false, lootCash: 30);
            Assert.AreEqual(30, grabbedClean.CashGained);
            Assert.IsFalse(grabbedClean.CommittedCrime);

            var grabbedWitnessed = StoreRobberyLogic.Resolve(StoreRobberyAction.LootGrabbed, policeWitness: true, lootCash: 30);
            Assert.AreEqual(30, grabbedWitnessed.CashGained);
            Assert.IsTrue(grabbedWitnessed.CommittedCrime);

            var stopped = StoreRobberyLogic.Resolve(StoreRobberyAction.RobberStopped, policeWitness: false, lootCash: 0);
            Assert.IsFalse(stopped.CommittedCrime);
            Assert.IsTrue(stopped.ShopDiscountGranted);
            Assert.Less(stopped.ShopDiscountMultiplier, 1f);
        }

        [Test]
        public void ShopTemporaryDiscount_ReducesPriceAndResetsAfterExpiry()
        {
            var shopGo = new GameObject("Shop");
            var inv = ScriptableObject.CreateInstance<ShopInventorySO>();
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = "test_item";
            item.Price = 100;
            item.MaxStack = 5;
            inv.Items = new[] { item };
            _cleanup.Add(inv);
            _cleanup.Add(item);
            try
            {
                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(inv);
                var wallet = new WalletSystem(100);
                var bag = new InventoryBag(6);

                shop.ApplyTemporaryDiscount(0.8f, 60f);
                Assert.AreEqual(0.8f, shop.GetPriceMultiplier(false), 0.001f);
                Assert.IsTrue(shop.TryBuyItem(item, wallet, bag));
                Assert.AreEqual(20, wallet.Balance);

                shop.TickDiscount(61f);
                Assert.AreEqual(1f, shop.GetPriceMultiplier(false), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
            }
        }

        [Test]
        public void ScheduledEvents_DoNotReactivateWithinSameBlockAfterExpiry()
        {
            var nightclub = MakeEvent("event_nightclub", CityEventKind.Scheduled, "cuadra_2", new[] { TimeBlock.Night }, 2f, 1.35f, 0.25f, 4f);
            var systemGo = new GameObject("CityEventSystem");
            _cleanup.Add(systemGo);
            int started = 0;
            EventBus.Subscribe<CityEventStartedEvent>(_ => started++);

            var system = systemGo.AddComponent<CityEventSystem>();
            system.Configure(new[] { nightclub }, null, null, null);

            Assert.AreEqual(1, system.TriggerScheduledEventsForBlock(TimeBlock.Night));
            Assert.AreEqual(1, started);
            system.TickEvents(4.1f);
            Assert.IsNull(system.Scheduler.FindActive("event_nightclub"));

            Assert.AreEqual(0, system.TriggerScheduledEventsForBlock(TimeBlock.Night));
            Assert.AreEqual(1, started);

            EventBus.Publish(new TimeBlockChangedEvent(2, TimeBlock.Night));
            Assert.AreEqual(2, started);
        }

        [Test]
        public void EmergentStoreRobbery_TriggersAutomaticallyFromClockTick()
        {
            var cfg = ScriptableObject.CreateInstance<TimeConfigSO>();
            cfg.RealSecondsPerGameDay = 1000f;
            cfg.MorningStartHour = 7f; cfg.AfternoonStartHour = 13f; cfg.NightStartHour = 20f; cfg.DayEndHour = 28f;
            _cleanup.Add(cfg);
            var timeGo = new GameObject("TimeOfDaySystem");
            _cleanup.Add(timeGo);
            var timeSys = timeGo.AddComponent<TimeOfDaySystem>();
            timeSys.Configure(cfg, null, null);
            float secPerHour = cfg.RealSecondsPerGameDay / (cfg.DayEndHour - cfg.MorningStartHour);
            timeSys.TickTime(secPerHour * 6.1f);
            Assert.AreEqual(TimeBlock.Afternoon, timeSys.Clock.CurrentBlock);

            var robbery = MakeEvent("event_store_robbery", CityEventKind.Emergent, "cuadra_2", new[] { TimeBlock.Afternoon, TimeBlock.Night }, 1f, 1f, 0f, 1f);
            var systemGo = new GameObject("CityEventSystem");
            _cleanup.Add(systemGo);
            var started = new HashSet<string>();
            EventBus.Subscribe<CityEventStartedEvent>(e => started.Add(e.EventId));

            var system = systemGo.AddComponent<CityEventSystem>();
            system.Configure(new[] { robbery }, timeSys, null, null);
            for (int i = 0; i < 40; i++) system.TickEmergent(1f);

            Assert.IsTrue(started.Contains("event_store_robbery"));
        }

        [Test]
        public void EmergentPoliceRaid_TriggersAutomaticallyOnlyAfterRecentCrimes()
        {
            var cfg = ScriptableObject.CreateInstance<TimeConfigSO>();
            cfg.RealSecondsPerGameDay = 1000f;
            cfg.MorningStartHour = 7f; cfg.AfternoonStartHour = 13f; cfg.NightStartHour = 20f; cfg.DayEndHour = 28f;
            _cleanup.Add(cfg);
            var timeGo = new GameObject("TimeOfDaySystem");
            _cleanup.Add(timeGo);
            var timeSys = timeGo.AddComponent<TimeOfDaySystem>();
            timeSys.Configure(cfg, null, null);

            var raid = MakeEvent("event_police_raid", CityEventKind.Emergent, "cuadra_1", new[] { TimeBlock.Morning, TimeBlock.Afternoon, TimeBlock.Night }, 0.8f, 1f, 0f, 2f);
            var systemGo = new GameObject("CityEventSystem");
            _cleanup.Add(systemGo);
            var started = new HashSet<string>();
            EventBus.Subscribe<CityEventStartedEvent>(e => started.Add(e.EventId));

            var system = systemGo.AddComponent<CityEventSystem>();
            system.Configure(new[] { raid }, timeSys, null, null);
            for (int i = 0; i < 40; i++) system.TickEmergent(1f);
            Assert.IsFalse(started.Contains("event_police_raid"));

            for (int i = 0; i < 3; i++)
            {
                EventBus.Publish(new CrimeCommittedEvent(CrimeType.Vandalism, Vector3.zero, "Player", 5f, false));
            }
            for (int i = 0; i < 80; i++) system.TickEmergent(1f);
            Assert.IsTrue(started.Contains("event_police_raid"));
        }

        [Test]
        public void CityEventSystem_PublishesStartEndAndStoreRobberyResolution()
        {
            var nightclub = MakeEvent("event_nightclub", CityEventKind.Scheduled, "cuadra_2", new[] { TimeBlock.Night }, 2f, 1.35f, 0.25f, 4f);
            var robbery = MakeEvent("event_store_robbery", CityEventKind.Emergent, "cuadra_2", new[] { TimeBlock.Afternoon, TimeBlock.Night }, 1f, 1f, 0f, 1f);
            var systemGo = new GameObject("CityEventSystem");
            var shopGo = new GameObject("Shop");
            var inv = ScriptableObject.CreateInstance<ShopInventorySO>();
            inv.ShopId = "almacen_mala_fama";
            inv.Items = new ItemSO[0];
            _cleanup.Add(inv);
            try
            {
                int started = 0;
                int ended = 0;
                int resolved = 0;
                StoreRobberyResolvedEvent lastResolved = default;
                EventBus.Subscribe<CityEventStartedEvent>(_ => started++);
                EventBus.Subscribe<CityEventEndedEvent>(_ => ended++);
                EventBus.Subscribe<StoreRobberyResolvedEvent>(e => { resolved++; lastResolved = e; });

                var shop = shopGo.AddComponent<ShopInteractable>();
                shop.Configure(inv);
                var system = systemGo.AddComponent<CityEventSystem>();
                system.Configure(new[] { nightclub, robbery }, null, shop, null);

                Assert.AreEqual(1, system.TriggerScheduledEventsForBlock(TimeBlock.Night));
                Assert.AreEqual(1, started);
                Assert.IsNotNull(system.Scheduler.FindActive("event_nightclub"));

                system.TickEvents(4.1f);
                Assert.AreEqual(1, ended);
                Assert.IsNull(system.Scheduler.FindActive("event_nightclub"));

                Assert.IsTrue(system.TryStartStoreRobbery(TimeBlock.Night));
                var res = system.ResolveStoreRobbery(StoreRobberyAction.RobberStopped, false, 0);
                Assert.IsTrue(res.ShopDiscountGranted);
                Assert.AreEqual(1, resolved);
                Assert.IsTrue(lastResolved.ShopDiscountGranted);
                Assert.Less(shop.GetPriceMultiplier(false), 1f);
            }
            finally
            {
                Object.DestroyImmediate(shopGo);
                Object.DestroyImmediate(systemGo);
            }
        }
    }
}
