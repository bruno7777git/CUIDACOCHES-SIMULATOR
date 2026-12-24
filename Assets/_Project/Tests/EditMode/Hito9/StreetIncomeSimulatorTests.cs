using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Hito9
{
    public class StreetIncomeSimulatorTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static StreetZoneConfigSO MakeConfig(string zoneId, string neighborhood = "urbano")
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = zoneId;
            cfg.NeighborhoodId = neighborhood;
            cfg.DefaultOwnerId = "Player";
            cfg.AcquisitionMode = ZoneAcquisitionMode.ViolentLeader;
            return cfg;
        }

        private static StreetZone MakeZone(StreetZoneConfigSO cfg)
        {
            var go = new GameObject("Zone_" + cfg.ZoneId);
            var zone = go.AddComponent<StreetZone>();
            zone.ConfigureForSetup(cfg, go.transform, 36f, new List<CurbSegmentDef>());
            return zone;
        }

        private static WorkerRecord AddWorker(WorkerRosterState roster, StreetZone zone, WorkerPersonality personality, string id)
        {
            var worker = new WorkerRecord { WorkerId = id, Personality = personality };
            Assert.IsTrue(roster.TryHireAndAssign(worker, zone));
            return worker;
        }

        [Test]
        public void Simulator_PausedDuringSleepOrPrison_GeneratesZeroIncome()
        {
            var cfg = MakeConfig("cuadra_2");
            var zone = MakeZone(cfg);
            var neighborhood = ScriptableObject.CreateInstance<NeighborhoodConfigSO>();
            neighborhood.NeighborhoodId = "urbano";
            neighborhood.TrafficMultiplier = 1f;
            neighborhood.TipMultiplier = 1f;
            try
            {
                var roster = new WorkerRosterState();
                var worker = AddWorker(roster, zone, WorkerPersonality.Reliable, "worker_reliable");
                var simulator = new StreetIncomeSimulator(roster, new[] { zone }, new[] { neighborhood });

                simulator.TickRemoteSimulation(40f, true);

                Assert.AreEqual(0, worker.DeclaredCash);
                Assert.AreEqual(0, worker.SkimmedCash);
                Assert.AreEqual(0, worker.ExpectedCarsToday);
                Assert.AreEqual(0, worker.ParkedCarsToday);

                simulator.TickRemoteSimulation(10f, false);
                Assert.Greater(worker.DeclaredCash, 0);
                Assert.Greater(worker.ExpectedCarsToday, 0);
            }
            finally
            {
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(neighborhood);
            }
        }

        [Test]
        public void Simulator_SlackerProfile_DropsParkedCarsAndEntersSlackingState()
        {
            var cfg = MakeConfig("cuadra_2");
            var zone = MakeZone(cfg);
            try
            {
                var roster = new WorkerRosterState();
                var worker = AddWorker(roster, zone, WorkerPersonality.Slacker, "worker_slacker");
                var slackEvents = new List<WorkerSlackDetectedEvent>();
                EventBus.Subscribe<WorkerSlackDetectedEvent>(slackEvents.Add);
                var simulator = new StreetIncomeSimulator(roster);

                simulator.SimulateWorkerStep(worker, 1f, 1f, 0.1f);

                Assert.AreEqual(WorkerWorkState.Slacking, worker.WorkState);
                Assert.Greater(worker.ExpectedCarsToday, 0);
                Assert.Less(worker.ParkedCarsToday, worker.ExpectedCarsToday / 2);
                Assert.AreEqual(0, worker.DeclaredCash);
                Assert.AreEqual(1, slackEvents.Count);
                Assert.AreEqual("worker_slacker", slackEvents[0].WorkerId);
                Assert.AreEqual("cuadra_2", slackEvents[0].ZoneId);

                simulator.SimulateWorkerStep(worker, 1f, 1f, 0.1f);
                Assert.AreEqual(1, slackEvents.Count, "No debe republicar la alerta en cada tick");
                EventBus.Unsubscribe<WorkerSlackDetectedEvent>(slackEvents.Add);
            }
            finally
            {
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Simulator_SkimmerProfile_Hides25To50PercentInSkimmedCash()
        {
            var cfg = MakeConfig("cuadra_2");
            var zone = MakeZone(cfg);
            try
            {
                var roster = new WorkerRosterState();
                var worker = AddWorker(roster, zone, WorkerPersonality.Skimmer, "worker_skimmer");
                var simulator = new StreetIncomeSimulator(roster);

                simulator.SimulateWorkerStep(worker, 1f, 1f, 0.9f);

                Assert.AreEqual(WorkerWorkState.Working, worker.WorkState);
                Assert.AreEqual(worker.ExpectedCarsToday, worker.ParkedCarsToday);
                Assert.Greater(worker.SkimmedCash, 0);

                int totalPlayerCash = worker.DeclaredCash + worker.SkimmedCash;
                Assert.Greater(totalPlayerCash, 0);
                float skimRatio = (float)worker.SkimmedCash / totalPlayerCash;
                Assert.GreaterOrEqual(skimRatio, 0.25f - 0.03f);
                Assert.LessOrEqual(skimRatio, 0.50f + 0.03f);
                Assert.Less(worker.DeclaredCash, worker.ExpectedCashToday * 0.85f);
            }
            finally
            {
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Simulator_ReliableProfile_ReportsFullExpectedShare()
        {
            var cfg = MakeConfig("cuadra_2");
            var zone = MakeZone(cfg);
            try
            {
                var roster = new WorkerRosterState();
                var worker = AddWorker(roster, zone, WorkerPersonality.Reliable, "worker_good");
                var simulator = new StreetIncomeSimulator(roster);

                simulator.SimulateWorkerStep(worker, 1f, 1f, 0.01f);

                Assert.AreEqual(WorkerWorkState.Working, worker.WorkState);
                Assert.AreEqual(worker.ExpectedCarsToday, worker.ParkedCarsToday);
                Assert.AreEqual(worker.ExpectedCashToday, worker.DeclaredCash);
                Assert.Greater(worker.DeclaredCash, 0);
                Assert.AreEqual(0, worker.SkimmedCash);
            }
            finally
            {
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void Simulator_StadiumMatchDay_TrafficMultiplierRaisesExpectedCars()
        {
            var cfg = MakeConfig("estadio_01", "estadio");
            var zone = MakeZone(cfg);
            var neighborhood = ScriptableObject.CreateInstance<NeighborhoodConfigSO>();
            neighborhood.NeighborhoodId = "estadio";
            neighborhood.HasStadium = true;
            neighborhood.TrafficMultiplier = 1f;
            neighborhood.TipMultiplier = 1f;
            neighborhood.StadiumMatchDayTrafficMultiplier = 2.6f;
            try
            {
                var roster = new WorkerRosterState();
                var worker = AddWorker(roster, zone, WorkerPersonality.Reliable, "worker_estadio");
                var simulator = new StreetIncomeSimulator(roster, new[] { zone }, new[] { neighborhood });
                simulator.DayProvider = () => 2;
                simulator.TimeBlockProvider = () => TimeBlock.Morning;
                simulator.RngProvider = () => 0.9f;

                simulator.TickRemoteSimulation(10f, false);

                Assert.Greater(worker.ExpectedCarsToday, 3);
                Assert.Greater(worker.DeclaredCash, 0);
            }
            finally
            {
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(neighborhood);
            }
        }
    }
}
