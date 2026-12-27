using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.World
{
    public class EventCrowdAndTrafficSurgeTests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown()
        {
            EventBus.ClearAll();
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            }
            _cleanup.Clear();
        }

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null) _cleanup.Add(obj);
            return obj;
        }

        private CityEventSO MakeEvent(string id, string targetZone, TimeBlock[] blocks, float trafficMult = 2f, float duration = 4f)
        {
            var evt = Track(ScriptableObject.CreateInstance<CityEventSO>());
            evt.EventId = id;
            evt.EventKind = CityEventKind.Scheduled;
            evt.TargetZoneId = targetZone;
            evt.ValidTimeBlocks = blocks;
            evt.TrafficMultiplier = trafficMult;
            evt.TipMultiplier = 1.4f;
            evt.ValetChanceBonus = 0.1f;
            evt.DurationGameHours = duration;
            return evt;
        }

        private NeighborhoodConfigSO MakeNeighborhood(string id, float trafficMult, bool hasStadium = false, bool hasClubs = false)
        {
            var cfg = Track(ScriptableObject.CreateInstance<NeighborhoodConfigSO>());
            cfg.NeighborhoodId = id;
            cfg.TrafficMultiplier = trafficMult;
            cfg.TipMultiplier = 1f;
            cfg.HasStadium = hasStadium;
            cfg.HasAlwaysOpenClubs = hasClubs;
            cfg.StadiumMatchDayTrafficMultiplier = 2.6f;
            cfg.StadiumMatchDayTipMultiplier = 1.5f;
            return cfg;
        }

        private TimeOfDaySystem MakeTimeSystem(int day, float hour)
        {
            var cfg = Track(ScriptableObject.CreateInstance<TimeConfigSO>());
            cfg.RealSecondsPerGameDay = 1000f;
            cfg.MorningStartHour = 7f;
            cfg.AfternoonStartHour = 13f;
            cfg.NightStartHour = 20f;
            cfg.DayEndHour = 28f;

            var go = Track(new GameObject($"TimeSystem_D{day}_H{hour}"));
            var sys = go.AddComponent<TimeOfDaySystem>();
            sys.Configure(cfg, null, null);
            sys.Clock.SetTime(day, hour);
            return sys;
        }

        private static void InvokeOnEnable(MonoBehaviour mb)
        {
            mb.GetType().GetMethod("OnEnable", BindingFlags.Instance | BindingFlags.NonPublic)?.Invoke(mb, null);
        }

        private List<RoadWaypointNode> MakeRoadNodes(int count, float spacing = 20f)
        {
            var list = new List<RoadWaypointNode>();
            for (int i = 0; i < count; i++)
            {
                var go = Track(new GameObject($"Node_{i}"));
                go.transform.position = new Vector3(i * spacing, 0f, 0f);
                var node = go.AddComponent<RoadWaypointNode>();
                list.Add(node);
            }
            for (int i = 0; i < list.Count; i++)
            {
                var next = list[(i + 1) % list.Count];
                list[i].AddNextNode(next);
            }
            return list;
        }

        [Test]
        public void EvaluateStartupEvents_TriggersMatchDayOnStadiumDay_AndBlockEventsInNight()
        {
            var match = MakeEvent("event_match_day", "cuadra_3", new[] { TimeBlock.Afternoon }, 2.5f, 2f);
            var nightclub = MakeEvent("event_nightclub", "cuadra_2", new[] { TimeBlock.Night }, 2.0f, 4f);
            var concert = MakeEvent("event_concert", "cuadra_3", new[] { TimeBlock.Night }, 1.8f, 4f);

            var startedIds = new List<string>();
            EventBus.Subscribe<CityEventStartedEvent>(e => startedIds.Add(e.EventId));

            // Day 2 Morning (stadium match day): must auto-start event_match_day, not night events
            var timeMatchMorning = MakeTimeSystem(2, 8f);
            var sysGo1 = Track(new GameObject("CityEventSystem_Match"));
            var sys1 = sysGo1.AddComponent<CityEventSystem>();
            sys1.Configure(new[] { match, nightclub, concert }, timeMatchMorning);
            sys1.EvaluateStartupEvents();

            Assert.IsNotNull(sys1.Scheduler.FindActive("event_match_day"));
            Assert.IsNull(sys1.Scheduler.FindActive("event_nightclub"));
            Assert.IsNull(sys1.Scheduler.FindActive("event_concert"));
            Assert.Contains("event_match_day", startedIds);

            // Day 3 Night (not a stadium day): must auto-start nightclub + concert, not match day
            startedIds.Clear();
            var timeNight = MakeTimeSystem(3, 21f);
            var sysGo2 = Track(new GameObject("CityEventSystem_Night"));
            var sys2 = sysGo2.AddComponent<CityEventSystem>();
            sys2.Configure(new[] { match, nightclub, concert }, timeNight);
            sys2.EvaluateStartupEvents();

            Assert.IsNull(sys2.Scheduler.FindActive("event_match_day"));
            Assert.IsNotNull(sys2.Scheduler.FindActive("event_nightclub"));
            Assert.IsNotNull(sys2.Scheduler.FindActive("event_concert"));
            Assert.AreEqual(2, sys2.GetActiveCrowdEvents().Count);
        }

        [Test]
        public void TrafficMultiplierForZone_AppliesByNeighborhoodAndStadiumCalendar()
        {
            var match = MakeEvent("event_match_day", "cuadra_3", new[] { TimeBlock.Afternoon }, 2.5f, 2f);
            var concert = MakeEvent("event_concert", "cuadra_3", new[] { TimeBlock.Night }, 1.8f, 4f);
            var nightclub = MakeEvent("event_nightclub", "cuadra_2", new[] { TimeBlock.Night }, 2.0f, 4f);

            var estadio = MakeNeighborhood("estadio", 0.55f, hasStadium: true);
            var peligroso = MakeNeighborhood("peligroso", 1.0f, hasClubs: true);
            var urbano = MakeNeighborhood("urbano", 1.0f);

            var timeSys = MakeTimeSystem(2, 14f); // Day 2 Afternoon (match day)
            var sysGo = Track(new GameObject("CityEventSystem_Mult"));
            var sys = sysGo.AddComponent<CityEventSystem>();
            sys.Configure(new[] { match, concert, nightclub }, timeSys);
            sys.ConfigureNeighborhoods(new[] { estadio, peligroso, urbano });

            sys.ForceStartEvent("event_match_day");

            // zone_estadio_01 belongs to "estadio": event_match_day (2.5x) does NOT stack with stadium calendar (2.6x) -> Max = 2.6x
            Assert.AreEqual(2.6f, sys.TrafficMultiplierForZone("zone_estadio_01", "estadio", 2, TimeBlock.Afternoon), 0.001f);
            Assert.AreEqual(2.5f, sys.GetCrowdMultiplierForZone("zone_estadio_01", "estadio"), 0.001f);

            // Urbano zone (even with legacy TargetZoneId="cuadra_3") must NOT be inflated by match day event
            Assert.AreEqual(1.0f, sys.TrafficMultiplierForZone("cuadra_3", "urbano", 2, TimeBlock.Afternoon), 0.001f);
            Assert.AreEqual(1.0f, sys.TrafficMultiplierForZone("zone_urbano_01", "urbano", 2, TimeBlock.Afternoon), 0.001f);
            Assert.AreEqual(1.0f, sys.GetCrowdMultiplierForZone("zone_urbano_01", "urbano"), 0.001f);

            // Nightclub applies to peligroso: does NOT double-multiply with always-open clubs bonus (1.4x) -> Max(2.0, 1.4) = 2.0x
            sys.ForceStartEvent("event_nightclub");
            Assert.AreEqual(2.0f, sys.TrafficMultiplierForZone("zone_peligroso_01", "peligroso", 3, TimeBlock.Night), 0.001f);
            Assert.AreEqual(2.0f, sys.GetCrowdMultiplierForZone("zone_peligroso_01", "peligroso"), 0.001f);
            Assert.AreEqual(1.0f, sys.TrafficMultiplierForZone("cuadra_2", "urbano", 3, TimeBlock.Night), 0.001f);

            // Concert applies to estadio zones (non-match day Day 3 uses base 0.55x neighborhood traffic)
            sys.ForceStartEvent("event_concert");
            Assert.AreEqual(2.5f * 1.8f * 0.55f, sys.TrafficMultiplierForZone("zone_estadio_02", "estadio", 3, TimeBlock.Night), 0.001f);
        }

        [Test]
        public void TrafficSpawner_ScalesCapsAndReducesIntervalDuringTrafficSurge()
        {
            var spawnerGo = Track(new GameObject("TrafficSpawner"));
            var spawner = spawnerGo.AddComponent<TrafficSpawner>();
            spawner.ConfigureLimits(8f, 2, 8);

            // Baseline 1.0x
            spawner.GetEffectiveSpawnLimits(1.0f, out int waitBase, out int activeBase, out float intBase);
            Assert.AreEqual(2, waitBase);
            Assert.AreEqual(8, activeBase);
            Assert.AreEqual(8f, intBase, 0.001f);

            // Match day 2.5x: waiting scales with sqrt (2*1.58=3), active clamps to 14, interval drops safely
            spawner.GetEffectiveSpawnLimits(2.5f, out int waitSurge, out int activeSurge, out float intSurge);
            Assert.AreEqual(3, waitSurge);
            Assert.AreEqual(14, activeSurge);
            Assert.AreEqual(3.2f, intSurge, 0.001f);

            // Extreme 6.5x: waiting clamps to 3 (so cars don't overflow the corner), active clamps to 14, interval clamps to 2.0f minimum
            spawner.GetEffectiveSpawnLimits(6.5f, out int waitExtreme, out int activeExtreme, out float intExtreme);
            Assert.AreEqual(3, waitExtreme);
            Assert.AreEqual(14, activeExtreme);
            Assert.AreEqual(2.0f, intExtreme, 0.001f);
        }

        [Test]
        public void RoadTrafficManager_SpawnsBonusCarsOnEventStart_AndCleansUpOnEventEnd()
        {
            var prefab = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            prefab.name = "TestCarPrefab";
            prefab.SetActive(false);

            var nodes = MakeRoadNodes(16, 18f);
            var mgrGo = Track(new GameObject("RoadTrafficManager"));
            var mgr = mgrGo.AddComponent<RoadTrafficManager>();
            mgr.Configure(new[] { prefab }, nodes, count: 4);
            InvokeOnEnable(mgr);
            mgr.SpawnInitialTraffic();

            Assert.AreEqual(4, mgr.ActiveCount);
            Assert.AreEqual(0, mgr.BonusAgentCount);
            Assert.AreEqual(4, mgr.EffectiveTargetTrafficCars);

            // Trigger match day event (+8 cars)
            EventBus.Publish(new CityEventStartedEvent("event_match_day", "cuadra_3"));
            Assert.AreEqual(12, mgr.EffectiveTargetTrafficCars);
            Assert.AreEqual(8, mgr.PendingBonusSpawns);

            // Progressive spawn: 2 now, then remaining 6
            Assert.AreEqual(2, mgr.ProcessPendingBonusSpawns(2));
            Assert.AreEqual(6, mgr.ActiveCount);
            Assert.AreEqual(2, mgr.BonusAgentCount);
            Assert.AreEqual(6, mgr.PendingBonusSpawns);

            Assert.AreEqual(6, mgr.ProcessPendingBonusSpawns(10));
            Assert.AreEqual(12, mgr.ActiveCount);
            Assert.AreEqual(8, mgr.BonusAgentCount);
            Assert.AreEqual(8, mgr.GetBonusCountForEvent("event_match_day"));
            Assert.AreEqual(0, mgr.PendingBonusSpawns);

            // End event: all 8 bonus cars removed, base 4 intact
            EventBus.Publish(new CityEventEndedEvent("event_match_day", "cuadra_3"));
            Assert.AreEqual(4, mgr.ActiveCount);
            Assert.AreEqual(0, mgr.BonusAgentCount);
            Assert.AreEqual(4, mgr.EffectiveTargetTrafficCars);
        }

        [Test]
        public void EventCrowdController_RespectsGlobalCap_ColorsDistinctly_AndCleansUpWithoutLeaks()
        {
            var ctrlGo = Track(new GameObject("EventCrowdController"));
            var ctrl = ctrlGo.AddComponent<EventCrowdController>();
            ctrl.Configure(prefabs: null, maxTotal: 24);
            InvokeOnEnable(ctrl);

            // Match day spawns 14
            int matchSpawned = ctrl.SpawnCrowdForEvent("event_match_day", "zone_estadio_01", Vector3.zero);
            Assert.AreEqual(14, matchSpawned);
            Assert.AreEqual(14, ctrl.ActiveCrowdCount);
            Assert.AreEqual(14, ctrl.GetCrowdCountForEvent("event_match_day"));

            // Duplicate call is idempotent
            Assert.AreEqual(0, ctrl.SpawnCrowdForEvent("event_match_day", "zone_estadio_01", Vector3.zero));
            Assert.AreEqual(14, ctrl.ActiveCrowdCount);

            // Concert wants 12, capped at remaining budget (24 - 14 = 10)
            int concertSpawned = ctrl.SpawnCrowdForEvent("event_concert", "zone_estadio_02", new Vector3(30f, 0f, 0f));
            Assert.AreEqual(10, concertSpawned);
            Assert.AreEqual(24, ctrl.ActiveCrowdCount);

            // Nightclub gets 0 because global cap (24) is full
            Assert.AreEqual(0, ctrl.SpawnCrowdForEvent("event_nightclub", "zone_peligroso_01", new Vector3(60f, 0f, 0f)));
            Assert.AreEqual(24, ctrl.ActiveCrowdCount);

            // Colors are distinct per event
            Assert.AreNotEqual(
                EventCrowdController.GetEventColor("event_match_day", 0),
                EventCrowdController.GetEventColor("event_nightclub", 0));
            Assert.AreNotEqual(
                EventCrowdController.GetEventColor("event_nightclub", 0),
                EventCrowdController.GetEventColor("event_concert", 0));

            // Ending match day frees 14 NPCs cleanly
            EventBus.Publish(new CityEventEndedEvent("event_match_day", "zone_estadio_01"));
            Assert.AreEqual(10, ctrl.ActiveCrowdCount);
            Assert.AreEqual(0, ctrl.GetCrowdCountForEvent("event_match_day"));
            Assert.AreEqual(10, ctrl.GetCrowdCountForEvent("event_concert"));

            // Ending concert cleans the rest
            EventBus.Publish(new CityEventEndedEvent("event_concert", "zone_estadio_02"));
            Assert.AreEqual(0, ctrl.ActiveCrowdCount);
            Assert.AreEqual(0, ctrlGo.transform.childCount);
        }

        [Test]
        public void EventCrowdController_AutoSpawnsForNeighborhoodZoneOnEventBus()
        {
            var zoneCfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            zoneCfg.ZoneId = "zone_peligroso_01";
            zoneCfg.NeighborhoodId = "peligroso";

            var zoneGo = Track(new GameObject("Zone_Peligroso_01"));
            zoneGo.transform.position = new Vector3(50f, 0f, 50f);
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(zoneCfg, zoneGo.transform, 30f, null);

            var ctrlGo = Track(new GameObject("EventCrowdController_Bus"));
            var ctrl = ctrlGo.AddComponent<EventCrowdController>();
            ctrl.Configure(prefabs: null, maxTotal: 24);
            InvokeOnEnable(ctrl);

            // Event targets legacy "cuadra_2", controller resolves zone_peligroso_01 by neighborhood
            EventBus.Publish(new CityEventStartedEvent("event_nightclub", "cuadra_2"));
            Assert.AreEqual(10, ctrl.ActiveCrowdCount);
            Assert.AreEqual(10, ctrl.GetCrowdCountForEvent("event_nightclub"));

            EventBus.Publish(new CityEventEndedEvent("event_nightclub", "cuadra_2"));
            Assert.AreEqual(0, ctrl.ActiveCrowdCount);
            Assert.AreEqual(0, ctrlGo.transform.childCount);
        }

        [Test]
        public void EventCrowdController_PrefersNeighborhoodOverLegacyUrbanoZones_WhenBothCoexist()
        {
            var urbano2Cfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            urbano2Cfg.ZoneId = "cuadra_2";
            urbano2Cfg.NeighborhoodId = "urbano";
            var urbano2Go = Track(new GameObject("Cuadra_2_Urbano"));
            urbano2Go.transform.position = new Vector3(0f, 0f, 0f);
            var urbano2 = urbano2Go.AddComponent<StreetZone>();
            urbano2.ConfigureForSetup(urbano2Cfg, urbano2Go.transform, 30f, null);

            var urbano3Cfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            urbano3Cfg.ZoneId = "cuadra_3";
            urbano3Cfg.NeighborhoodId = "urbano";
            var urbano3Go = Track(new GameObject("Cuadra_3_Urbano"));
            urbano3Go.transform.position = new Vector3(20f, 0f, 0f);
            var urbano3 = urbano3Go.AddComponent<StreetZone>();
            urbano3.ConfigureForSetup(urbano3Cfg, urbano3Go.transform, 30f, null);

            var estadioCfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            estadioCfg.ZoneId = "zone_estadio_01";
            estadioCfg.NeighborhoodId = "estadio";
            var estadioGo = Track(new GameObject("Zone_Estadio_01"));
            estadioGo.transform.position = new Vector3(120f, 0f, 0f);
            var estadio = estadioGo.AddComponent<StreetZone>();
            estadio.ConfigureForSetup(estadioCfg, estadioGo.transform, 30f, null);

            var peligrosoCfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            peligrosoCfg.ZoneId = "zone_peligroso_01";
            peligrosoCfg.NeighborhoodId = "peligroso";
            var peligrosoGo = Track(new GameObject("Zone_Peligroso_01"));
            peligrosoGo.transform.position = new Vector3(240f, 0f, 0f);
            var peligroso = peligrosoGo.AddComponent<StreetZone>();
            peligroso.ConfigureForSetup(peligrosoCfg, peligrosoGo.transform, 30f, null);

            var ctrlGo = Track(new GameObject("EventCrowdController_Coexist"));
            var ctrl = ctrlGo.AddComponent<EventCrowdController>();
            ctrl.Configure(prefabs: null, maxTotal: 30);
            InvokeOnEnable(ctrl);

            EventBus.Publish(new CityEventStartedEvent("event_match_day", "cuadra_3"));
            EventBus.Publish(new CityEventStartedEvent("event_nightclub", "cuadra_2"));

            Assert.AreEqual(14, ctrl.GetCrowdCountForEvent("event_match_day"));
            Assert.AreEqual(10, ctrl.GetCrowdCountForEvent("event_nightclub"));

            for (int i = 0; i < ctrl.Entries.Count; i++)
            {
                var entry = ctrl.Entries[i];
                if (entry.EventId == "event_match_day")
                {
                    Assert.AreEqual("zone_estadio_01", entry.TargetZoneId);
                }
                else if (entry.EventId == "event_nightclub")
                {
                    Assert.AreEqual("zone_peligroso_01", entry.TargetZoneId);
                }
            }
        }

        [Test]
        public void RoadTrafficManager_RemoveEventTrafficSurge_HasNoDriftAfterExternalBonusCarDestruction()
        {
            var prefab = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            prefab.name = "TestCarPrefab_Drift";
            prefab.SetActive(false);

            var nodes = MakeRoadNodes(16, 18f);
            var mgrGo = Track(new GameObject("RoadTrafficManager_Drift"));
            var mgr = mgrGo.AddComponent<RoadTrafficManager>();
            mgr.Configure(new[] { prefab }, nodes, count: 4);
            InvokeOnEnable(mgr);
            mgr.SpawnInitialTraffic();

            EventBus.Publish(new CityEventStartedEvent("event_match_day", "cuadra_3"));
            Assert.AreEqual(12, mgr.EffectiveTargetTrafficCars);
            Assert.AreEqual(8, mgr.ProcessPendingBonusSpawns(8));
            Assert.AreEqual(12, mgr.ActiveCount);

            // Destroy one bonus car externally
            var externalCar = mgrGo.transform.Find("EventCar_event_match_day_04");
            if (externalCar == null)
            {
                for (int i = 0; i < mgrGo.transform.childCount; i++)
                {
                    var child = mgrGo.transform.GetChild(i);
                    if (child.name.StartsWith("EventCar_event_match_day_"))
                    {
                        externalCar = child;
                        break;
                    }
                }
            }
            Assert.IsNotNull(externalCar);
            Object.DestroyImmediate(externalCar.gameObject);

            EventBus.Publish(new CityEventEndedEvent("event_match_day", "cuadra_3"));
            Assert.AreEqual(4, mgr.ActiveCount);
            Assert.AreEqual(0, mgr.BonusAgentCount);
            Assert.AreEqual(4, mgr.EffectiveTargetTrafficCars);
        }

        [Test]
        public void EvaluateStartupEvents_MatchDayDoesNotDoubleTriggerFromMorningToAfternoon_OrForceInNight()
        {
            var match = MakeEvent("event_match_day", "cuadra_3", new[] { TimeBlock.Afternoon }, 2.5f, 2f);
            var nightclub = MakeEvent("event_nightclub", "cuadra_2", new[] { TimeBlock.Night }, 2.0f, 4f);
            var concert = MakeEvent("event_concert", "cuadra_3", new[] { TimeBlock.Night }, 1.8f, 4f);

            int matchStartCount = 0;
            EventBus.Subscribe<CityEventStartedEvent>(e =>
            {
                if (e.EventId == "event_match_day") matchStartCount++;
            });

            var timeSys = MakeTimeSystem(2, 8f); // Day 2 Morning (stadium match day)
            var sysGo = Track(new GameObject("CityEventSystem_NoDouble"));
            var sys = sysGo.AddComponent<CityEventSystem>();
            sys.Configure(new[] { match, nightclub, concert }, timeSys);
            sys.EvaluateStartupEvents();
            Assert.AreEqual(1, matchStartCount);

            // Morning match expires before Afternoon begins
            sys.TickEvents(2.5f);
            Assert.IsNull(sys.Scheduler.FindActive("event_match_day"));

            // Transition to Day 2 Afternoon must NOT re-trigger match day on the same day
            timeSys.Clock.SetTime(2, 14f);
            EventBus.Publish(new TimeBlockChangedEvent(2, TimeBlock.Afternoon));
            Assert.AreEqual(1, matchStartCount);
            Assert.IsNull(sys.Scheduler.FindActive("event_match_day"));

            // Day 2 Night startup must NOT force match day when nightclub/concert run
            var timeNightMatch = MakeTimeSystem(2, 21f);
            var sysNightGo = Track(new GameObject("CityEventSystem_NightMatch"));
            var sysNight = sysNightGo.AddComponent<CityEventSystem>();
            sysNight.Configure(new[] { match, nightclub, concert }, timeNightMatch);
            sysNight.EvaluateStartupEvents();
            Assert.IsNull(sysNight.Scheduler.FindActive("event_match_day"));
            Assert.IsNotNull(sysNight.Scheduler.FindActive("event_nightclub"));
            Assert.IsNotNull(sysNight.Scheduler.FindActive("event_concert"));
        }

        [Test]
        public void EventCrowdController_SpawnsOnSidewalk_AndEmitsBarkFromZone()
        {
            var zoneCfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            zoneCfg.ZoneId = "zone_estadio_01";
            zoneCfg.NeighborhoodId = "estadio";

            var zoneGo = Track(new GameObject("Zone_Estadio_Sidewalk"));
            zoneGo.transform.position = new Vector3(40f, 0f, 60f);
            zoneGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(zoneCfg, zoneGo.transform, 32f, null);

            var barks = new List<DriverBarkEvent>();
            EventBus.Subscribe<DriverBarkEvent>(b => barks.Add(b));

            var ctrlGo = Track(new GameObject("EventCrowdController_Sidewalk"));
            var ctrl = ctrlGo.AddComponent<EventCrowdController>();
            ctrl.Configure(prefabs: null, maxTotal: 24);
            InvokeOnEnable(ctrl);

            EventBus.Publish(new CityEventStartedEvent("event_match_day", "zone_estadio_01"));
            Assert.AreEqual(14, ctrl.ActiveCrowdCount);

            for (int i = 0; i < ctrl.Entries.Count; i++)
            {
                var entry = ctrl.Entries[i];
                Vector3 localPos = zone.CurbOrigin.InverseTransformPoint(entry.Instance.transform.position);
                Assert.Less(localPos.x, 0f, "NPC must spawn on the sidewalk (negative lateralOffset), not in the street.");
                Assert.GreaterOrEqual(localPos.x, -3.25f);
                Assert.LessOrEqual(localPos.x, -1.25f);
                Assert.GreaterOrEqual(localPos.z, 0.95f);
                Assert.LessOrEqual(localPos.z, zone.CurbLengthMeters - 0.95f);

                Vector3 localTarget = zone.CurbOrigin.InverseTransformPoint(entry.TargetPoint);
                Assert.Less(localTarget.x, 0f, "NPC wander target must stay on the sidewalk.");
            }

            Assert.AreEqual(1, barks.Count);
            Assert.AreEqual("Barks_Strings", barks[0].TableName);
            Assert.AreEqual("bark_event_hype", barks[0].EntryKey);
            Assert.AreEqual(zone.transform.position.x, barks[0].WorldPosition.x, 0.01f);
            Assert.AreEqual(zone.transform.position.z, barks[0].WorldPosition.z, 0.01f);
        }
    }
}
