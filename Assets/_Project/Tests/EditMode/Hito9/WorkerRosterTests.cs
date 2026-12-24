using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Hito9
{
    public class WorkerRosterTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static StreetZoneConfigSO MakeConfig(string zoneId, string owner)
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = zoneId;
            cfg.NeighborhoodId = "urbano";
            cfg.DefaultOwnerId = owner;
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

        private static WorkerRecord MakeWorker(string id, WorkerPersonality personality = WorkerPersonality.Reliable)
        {
            return new WorkerRecord { WorkerId = id, Personality = personality };
        }

        private static void Cleanup(params Object[] objects)
        {
            for (int i = 0; i < objects.Length; i++)
            {
                if (objects[i] != null) Object.DestroyImmediate(objects[i]);
            }
        }

        [Test]
        public void Roster_CannotAssignToUnownedOrOccupiedZone()
        {
            var ownedCfg = MakeConfig("cuadra_2", "Player");
            var rivalCfg = MakeConfig("cuadra_3", "RivalCrew");
            var owned = MakeZone(ownedCfg);
            var rival = MakeZone(rivalCfg);
            try
            {
                var roster = new WorkerRosterState();
                var workerA = MakeWorker("worker_a");
                var workerB = MakeWorker("worker_b");
                var workerC = MakeWorker("worker_c");

                Assert.IsFalse(roster.TryHireAndAssign(workerA, rival));
                Assert.IsNull(roster.GetWorker("worker_a"));
                Assert.AreEqual(0, rival.AssignedWorkerIds.Count);
                Assert.IsFalse(workerA.IsAssigned);

                Assert.IsTrue(roster.TryHireAndAssign(workerB, owned));
                Assert.AreEqual("cuadra_2", workerB.AssignedZoneId);
                Assert.AreEqual(1, owned.AssignedWorkerIds.Count);

                Assert.IsFalse(roster.TryHireAndAssign(workerC, owned));
                Assert.IsNull(roster.GetWorker("worker_c"));
                Assert.AreEqual(1, owned.AssignedWorkerIds.Count);
                Assert.AreEqual(1, roster.Workers.Count);
            }
            finally
            {
                Cleanup(owned.gameObject, rival.gameObject, ownedCfg, rivalCfg);
            }
        }

        [Test]
        public void Roster_FireWorker_CleansZoneAssignmentAndRoster()
        {
            var cfg = MakeConfig("cuadra_2", "Player");
            var zone = MakeZone(cfg);
            try
            {
                var roster = new WorkerRosterState();
                var worker = MakeWorker("worker_fire");
                var hired = new List<WorkerHiredEvent>();
                var fired = new List<WorkerFiredEvent>();
                EventBus.Subscribe<WorkerHiredEvent>(hired.Add);
                EventBus.Subscribe<WorkerFiredEvent>(fired.Add);

                Assert.IsTrue(roster.TryHireAndAssign(worker, zone));
                Assert.AreEqual(1, hired.Count);
                Assert.AreEqual("worker_fire", hired[0].WorkerId);
                Assert.AreEqual("cuadra_2", hired[0].AssignedZoneId);

                Assert.IsTrue(roster.FireWorker("worker_fire", zone));

                Assert.AreEqual(0, zone.AssignedWorkerIds.Count);
                Assert.IsNull(roster.GetWorkerForZone("cuadra_2"));
                Assert.IsNull(roster.GetWorker("worker_fire"));
                Assert.AreEqual(0, roster.Workers.Count);
                Assert.IsFalse(worker.IsAssigned);
                Assert.AreEqual(WorkerWorkState.Idle, worker.WorkState);
                Assert.AreEqual(1, fired.Count);
                Assert.AreEqual("worker_fire", fired[0].WorkerId);
                Assert.AreEqual("cuadra_2", fired[0].ZoneId);

                Assert.IsFalse(roster.FireWorker("worker_fire", zone));
                Assert.AreEqual(1, fired.Count);
                EventBus.Unsubscribe<WorkerHiredEvent>(hired.Add);
                EventBus.Unsubscribe<WorkerFiredEvent>(fired.Add);
            }
            finally
            {
                Cleanup(zone.gameObject, cfg);
            }
        }

        [Test]
        public void Roster_Reassign_MovesWorkerBetweenOwnedZonesCleanly()
        {
            var cfgA = MakeConfig("cuadra_2", "Player");
            var cfgB = MakeConfig("estadio_01", "Player");
            var zoneA = MakeZone(cfgA);
            var zoneB = MakeZone(cfgB);
            try
            {
                var roster = new WorkerRosterState();
                var worker = MakeWorker("worker_move");
                Assert.IsTrue(roster.TryHireAndAssign(worker, zoneA));

                var blocker = MakeWorker("worker_block");
                Assert.IsTrue(roster.TryHireAndAssign(blocker, zoneB));

                Assert.IsFalse(roster.TryReassign("worker_move", zoneA, zoneB));
                Assert.AreEqual("cuadra_2", worker.AssignedZoneId);
                Assert.AreEqual(1, zoneA.AssignedWorkerIds.Count);
                Assert.AreEqual(1, zoneB.AssignedWorkerIds.Count);

                Assert.IsTrue(roster.FireWorker("worker_block", zoneB));
                Assert.IsTrue(roster.TryReassign("worker_move", zoneA, zoneB));

                Assert.AreEqual("estadio_01", worker.AssignedZoneId);
                Assert.AreEqual(0, zoneA.AssignedWorkerIds.Count);
                Assert.AreEqual(1, zoneB.AssignedWorkerIds.Count);
                Assert.AreEqual("worker_move", zoneB.AssignedWorkerIds[0]);
                Assert.AreSame(worker, roster.GetWorkerForZone("estadio_01"));
                Assert.IsNull(roster.GetWorkerForZone("cuadra_2"));
                Assert.IsFalse(roster.TryReassign("worker_move", zoneA, zoneB));
            }
            finally
            {
                Cleanup(zoneA.gameObject, zoneB.gameObject, cfgA, cfgB);
            }
        }

        [Test]
        public void Roster_FireWorker_RemoteTicksAfterFireDoNotCrashOrResurrectWorker()
        {
            var cfg = MakeConfig("cuadra_2", "Player");
            var zone = MakeZone(cfg);
            try
            {
                var roster = new WorkerRosterState();
                var worker = MakeWorker("worker_after_fire");
                Assert.IsTrue(roster.TryHireAndAssign(worker, zone));
                worker.DeclaredCash = 30;
                Assert.IsTrue(roster.FireWorker("worker_after_fire", zone));

                var simulator = new StreetIncomeSimulator(roster);
                Assert.DoesNotThrow(() => simulator.TickRemoteSimulation(30f, false));
                Assert.AreEqual(0, roster.Workers.Count);
                Assert.AreEqual(30, worker.DeclaredCash, "Un empleado despedido no debe seguir generando caja");
                Assert.AreEqual(0, zone.AssignedWorkerIds.Count);
            }
            finally
            {
                Cleanup(zone.gameObject, cfg);
            }
        }

        [Test]
        public void TerritoryInvasion_UsesRosterWorkStateAndPersonality()
        {
            var cfg = MakeConfig("cuadra_2", "Player");
            var zone = MakeZone(cfg);
            var schedulerGo = new GameObject("SchedulerRosterTest");
            try
            {
                var roster = new WorkerRosterState();
                var worker = MakeWorker("worker_tough", WorkerPersonality.Tough);
                Assert.IsTrue(roster.TryHireAndAssign(worker, zone));
                var scheduler = schedulerGo.AddComponent<TerritoryInvasionScheduler>();
                scheduler.Configure(new[] { zone }, 60f);
                scheduler.SetRoster(roster);

                worker.WorkState = WorkerWorkState.Working;
                Assert.IsFalse(scheduler.IsZoneVulnerable(zone, false, roster));

                worker.WorkState = WorkerWorkState.Defending;
                Assert.IsFalse(scheduler.IsZoneVulnerable(zone, false, roster));

                worker.WorkState = WorkerWorkState.Slacking;
                Assert.IsTrue(scheduler.IsZoneVulnerable(zone, false, roster));

                worker.WorkState = WorkerWorkState.Idle;
                Assert.IsTrue(scheduler.IsZoneVulnerable(zone, false, roster));
            }
            finally
            {
                Cleanup(schedulerGo, zone.gameObject, cfg);
            }
        }
    }
}
