using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Hito8
{
    public class TerritoryAcquisitionAndInvasionTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static StreetZoneConfigSO MakeConfig(string zoneId, string owner, ZoneAcquisitionMode mode, int price)
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = zoneId;
            cfg.NeighborhoodId = "urbano";
            cfg.DefaultOwnerId = owner;
            cfg.AcquisitionMode = mode;
            cfg.PurchasePrice = price;
            return cfg;
        }

        private static StreetZone MakeZone(StreetZoneConfigSO cfg)
        {
            var go = new GameObject("Zone_" + cfg.ZoneId);
            var zone = go.AddComponent<StreetZone>();
            zone.ConfigureForSetup(cfg, go.transform, 36f, new List<CurbSegmentDef>());
            return zone;
        }

        [Test]
        public void ZoneAcquisition_CashPurchase_DeductsMoneyAndTransfersOwner()
        {
            var cfg = MakeConfig("zone_ricos_01", "RivalCrew", ZoneAcquisitionMode.CashPurchase, 600);
            var zone = MakeZone(cfg);
            var events = new List<ZonePurchasedEvent>();
            EventBus.Subscribe<ZonePurchasedEvent>(events.Add);
            try
            {
                var service = new ZoneAcquisitionService();
                var wallet = new WalletSystem(1000);
                var poorWallet = new WalletSystem(599);

                Assert.IsFalse(service.TryPurchaseZone(zone, poorWallet));
                Assert.AreEqual(599, poorWallet.Balance);
                Assert.AreEqual("RivalCrew", zone.OwnerId);

                Assert.IsTrue(service.TryPurchaseZone(zone, wallet));
                Assert.AreEqual(400, wallet.Balance);
                Assert.AreEqual("Player", zone.OwnerId);
                Assert.IsTrue(service.HasPurchasedBefore("zone_ricos_01"));
                Assert.IsFalse(service.HasPurchasedBefore("zone_ricos_02"));
                Assert.AreEqual(1, events.Count);
                Assert.AreEqual("zone_ricos_01", events[0].ZoneId);
                Assert.AreEqual(600, events[0].PricePaid);
            }
            finally
            {
                EventBus.Unsubscribe<ZonePurchasedEvent>(events.Add);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void TerritoryInvasion_VulnerableZoneExpired_FlipsOwnerBackToRival()
        {
            var cfg = MakeConfig("zone_peligroso_01", "RivalCrew", ZoneAcquisitionMode.ViolentLeader, 0);
            var zone = MakeZone(cfg);
            zone.SetOwner("Player");
            var schedulerGo = new GameObject("InvasionScheduler");
            try
            {
                var scheduler = schedulerGo.AddComponent<TerritoryInvasionScheduler>();
                scheduler.Configure(new[] { zone }, 60f);
                var started = new List<TerritoryInvasionStartedEvent>();
                var resolved = new List<TerritoryInvasionResolvedEvent>();
                EventBus.Subscribe<TerritoryInvasionStartedEvent>(started.Add);
                EventBus.Subscribe<TerritoryInvasionResolvedEvent>(resolved.Add);

                Assert.IsTrue(scheduler.IsZoneVulnerable(zone, false, false, false));
                Assert.IsTrue(scheduler.TryStartInvasion(zone, "rival_invader"));
                Assert.AreEqual(1, started.Count);
                Assert.AreEqual(60f, started[0].DefenseWindowSeconds, 0.001f);

                scheduler.Tick(30f);
                Assert.AreEqual("Player", zone.OwnerId);
                scheduler.Tick(31f);
                Assert.AreEqual("rival_invader", zone.OwnerId);
                Assert.AreEqual(1, resolved.Count);
                Assert.IsFalse(resolved[0].Defended);
                Assert.AreEqual("rival_invader", resolved[0].NewOwnerId);

                EventBus.Unsubscribe<TerritoryInvasionStartedEvent>(started.Add);
                EventBus.Unsubscribe<TerritoryInvasionResolvedEvent>(resolved.Add);
            }
            finally
            {
                Object.DestroyImmediate(schedulerGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void TerritoryInvasion_PurchasedZoneLost_ReclaimedByFightingFree()
        {
            var cfg = MakeConfig("zone_estadio_02", "RivalCrew", ZoneAcquisitionMode.CashPurchase, 600);
            var zone = MakeZone(cfg);
            var schedulerGo = new GameObject("InvasionScheduler");
            try
            {
                var service = new ZoneAcquisitionService();
                var wallet = new WalletSystem(1000);
                Assert.IsTrue(service.TryPurchaseZone(zone, wallet));
                Assert.AreEqual(400, wallet.Balance);

                var scheduler = schedulerGo.AddComponent<TerritoryInvasionScheduler>();
                scheduler.Configure(new[] { zone }, 60f);
                Assert.IsTrue(scheduler.TryStartInvasion(zone, "rival_invader"));
                scheduler.Tick(61f);
                Assert.AreEqual("rival_invader", zone.OwnerId);
                Assert.IsTrue(service.HasPurchasedBefore("zone_estadio_02"));

                Assert.IsTrue(service.ConquerZoneByLeaderKo(zone));
                Assert.AreEqual("Player", zone.OwnerId);
                Assert.AreEqual(400, wallet.Balance, "Recuperar una cuadra comprada no debe cobrar de nuevo");
                Assert.IsFalse(service.TryPurchaseZone(zone, wallet));
            }
            finally
            {
                Object.DestroyImmediate(schedulerGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void TerritoryInvasion_HomeZoneNeverSoftlocks()
        {
            var cfg = MakeConfig("cuadra_1", "Player", ZoneAcquisitionMode.Free, 0);
            var zone = MakeZone(cfg);
            var schedulerGo = new GameObject("InvasionScheduler");
            try
            {
                var scheduler = schedulerGo.AddComponent<TerritoryInvasionScheduler>();
                scheduler.Configure(new[] { zone }, 60f);
                int resolvedCount = 0;
                EventBus.Subscribe<TerritoryInvasionResolvedEvent>(_ => resolvedCount++);

                Assert.AreEqual("Player", zone.OwnerId);
                Assert.IsFalse(scheduler.IsZoneVulnerable(zone, false, false, false));
                Assert.IsFalse(scheduler.TryStartInvasion(zone, "rival_invader"));
                scheduler.Tick(120f);

                Assert.AreEqual("Player", zone.OwnerId);
                Assert.AreEqual(0, resolvedCount);
            }
            finally
            {
                Object.DestroyImmediate(schedulerGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void TerritoryInvasion_ToughWorkingEmployee_AutoRepels()
        {
            var cfg = MakeConfig("zone_peligroso_02", "RivalCrew", ZoneAcquisitionMode.ViolentLeader, 0);
            var zone = MakeZone(cfg);
            zone.SetOwner("Player");
            var schedulerGo = new GameObject("InvasionScheduler");
            try
            {
                var scheduler = schedulerGo.AddComponent<TerritoryInvasionScheduler>();
                scheduler.Configure(new[] { zone }, 60f);

                Assert.IsFalse(scheduler.IsZoneVulnerable(zone, false, true, true));
                Assert.IsFalse(scheduler.IsZoneVulnerable(zone, false, true, false));
                Assert.IsFalse(scheduler.TryStartInvasion(zone, "rival_invader", hasWorkingWorker: true, hasToughWorker: true));
                scheduler.Tick(120f);

                Assert.AreEqual("Player", zone.OwnerId);
            }
            finally
            {
                Object.DestroyImmediate(schedulerGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void TerritoryInvasion_PlayerDefenseWon_KeepsOwnerAndPublishesDefended()
        {
            var cfg = MakeConfig("zone_ricos_02", "RivalCrew", ZoneAcquisitionMode.CashPurchase, 2200);
            var zone = MakeZone(cfg);
            zone.SetOwner("Player");
            var schedulerGo = new GameObject("InvasionScheduler");
            try
            {
                var scheduler = schedulerGo.AddComponent<TerritoryInvasionScheduler>();
                scheduler.Configure(new[] { zone }, 60f);
                var resolved = new List<TerritoryInvasionResolvedEvent>();
                EventBus.Subscribe<TerritoryInvasionResolvedEvent>(resolved.Add);

                Assert.IsTrue(scheduler.TryStartInvasion(zone, "rival_invader"));
                scheduler.ResolvePlayerDefense("zone_ricos_02", playerWon: true);

                Assert.AreEqual("Player", zone.OwnerId);
                Assert.AreEqual(1, resolved.Count);
                Assert.IsTrue(resolved[0].Defended);
                Assert.AreEqual("Player", resolved[0].NewOwnerId);
                scheduler.Tick(120f);
                Assert.AreEqual("Player", zone.OwnerId);

                EventBus.Unsubscribe<TerritoryInvasionResolvedEvent>(resolved.Add);
            }
            finally
            {
                Object.DestroyImmediate(schedulerGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
