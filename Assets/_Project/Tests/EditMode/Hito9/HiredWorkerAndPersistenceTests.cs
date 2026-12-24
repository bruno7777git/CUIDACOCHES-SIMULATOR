using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Hito9
{
    public class HiredWorkerAndPersistenceTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static StreetZoneConfigSO MakeConfig(string zoneId)
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = zoneId;
            cfg.NeighborhoodId = "urbano";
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

        private static (GameObject go, HiredWorkerAI ai, NpcBrain brain) MakeWorker(StreetZone zone, WorkerRecord record)
        {
            var go = new GameObject("WorkerAI_" + record.WorkerId);
            var brain = go.AddComponent<NpcBrain>();
            go.AddComponent<Cuidacoches.Gameplay.Combat.Damageable>();
            var ai = go.AddComponent<HiredWorkerAI>();
            ai.Configure(zone);
            ai.SyncFromRecord(record);
            return (go, ai, brain);
        }

        [Test]
        public void HiredWorkerAI_ReenteringBarrio_ReflectsRemoteSlackingState()
        {
            var cfg = MakeConfig("cuadra_2");
            var zone = MakeZone(cfg);
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.LengthMeters = 4.2f;
            veh.BaseTipAmount = 25;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            var carGo = new GameObject("WaitingCarSlack");
            try
            {
                var record = new WorkerRecord
                {
                    WorkerId = "worker_slack",
                    Personality = WorkerPersonality.Slacker,
                    AssignedZoneId = "cuadra_2",
                    WorkState = WorkerWorkState.Slacking
                };
                var (workerGo, ai, brain) = MakeWorker(zone, record);
                try
                {
                    Assert.IsTrue(ai.IsHangout);
                    Assert.AreEqual(NpcBrainState.Hangout, brain.CurrentState);

                    var car = carGo.AddComponent<CarAIController>();
                    car.Initialize(zone, veh, drv);
                    car.ForceWaitingForSpotForTest();
                    Assert.AreEqual(CarState.WaitingForSpot, car.State);

                    Assert.IsFalse(ai.TryServiceWaitingCar(car));
                    Assert.AreEqual(CarState.WaitingForSpot, car.State);
                    Assert.AreEqual(0, record.ParkedCarsToday);
                    Assert.AreEqual(0, record.DeclaredCash);
                }
                finally
                {
                    Object.DestroyImmediate(workerGo);
                }
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void HiredWorkerAI_WorkingState_ParksWaitingCarAndAddsToLedger()
        {
            var cfg = MakeConfig("cuadra_2");
            var zone = MakeZone(cfg);
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.LengthMeters = 4.2f;
            veh.BaseTipAmount = 25;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            var carGo = new GameObject("WaitingCarWork");
            try
            {
                var record = new WorkerRecord
                {
                    WorkerId = "worker_work",
                    Personality = WorkerPersonality.Reliable,
                    AssignedZoneId = "cuadra_2",
                    WorkState = WorkerWorkState.Working
                };
                var (workerGo, ai, brain) = MakeWorker(zone, record);
                try
                {
                    Assert.IsFalse(ai.IsHangout);
                    Assert.AreEqual(NpcBrainState.WorkStreet, brain.CurrentState);

                    var car = carGo.AddComponent<CarAIController>();
                    car.Initialize(zone, veh, drv);
                    car.ForceWaitingForSpotForTest();

                    Assert.IsTrue(ai.TryServiceWaitingCar(car));
                    Assert.AreEqual(CarState.AutoParking, car.State);
                    car.TickAutoPark(10f);
                    Assert.AreEqual(CarState.Parked, car.State);

                    Assert.AreEqual(1, record.ParkedCarsToday);
                    Assert.AreEqual(Mathf.RoundToInt(25 * record.PlayerShare), record.DeclaredCash);
                    Assert.AreEqual(0, record.SkimmedCash);
                }
                finally
                {
                    Object.DestroyImmediate(workerGo);
                }
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void SaveV2_RoundTrip_PreservesHiredWorkersAndLedgers()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "cuidacoches_hito9_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            var cfg = MakeConfig("cuadra_2");
            var zone = MakeZone(cfg);
            try
            {
                var roster = new WorkerRosterState();
                var worker = new WorkerRecord
                {
                    WorkerId = "worker_skimmer",
                    Personality = WorkerPersonality.Skimmer,
                    DeclaredCash = 45,
                    SkimmedCash = 18,
                    Loyalty = 42,
                    SlackingSuppressedUntilHour = 27.5f
                };
                Assert.IsTrue(roster.TryHireAndAssign(worker, zone));
                worker.DeclaredCash = 45;
                worker.SkimmedCash = 18;
                worker.Loyalty = 42;
                worker.SlackingSuppressedUntilHour = 27.5f;

                var data = new GameSaveData();
                GameBootstrap.ExportHiredWorkers(data, roster);

                Assert.AreEqual(1, data.hiredWorkers.Count);
                Assert.AreEqual("worker_skimmer", data.hiredWorkers[0].workerId);
                Assert.AreEqual("cuadra_2", data.hiredWorkers[0].assignedZoneId);

                string path = Path.Combine(tempDir, "slot_0.json");
                var saveManager = new SaveManager(path);
                Assert.IsTrue(saveManager.Save(data));
                Assert.IsTrue(saveManager.TryLoad(out var loaded));
                Assert.AreEqual(1, loaded.hiredWorkers.Count);

                var restoredRoster = new WorkerRosterState();
                GameBootstrap.ImportHiredWorkers(loaded, restoredRoster, new[] { zone });

                var restored = restoredRoster.GetWorker("worker_skimmer");
                Assert.IsNotNull(restored);
                Assert.AreEqual("cuadra_2", restored.AssignedZoneId);
                Assert.AreEqual(WorkerPersonality.Skimmer, restored.Personality);
                Assert.AreEqual(45, restored.DeclaredCash);
                Assert.AreEqual(18, restored.SkimmedCash);
                Assert.AreEqual(42, restored.Loyalty);
                Assert.AreEqual(27.5f, restored.SlackingSuppressedUntilHour, 0.001f);
                Assert.AreEqual(1, zone.AssignedWorkerIds.Count);
                Assert.AreEqual("worker_skimmer", zone.AssignedWorkerIds[0]);
                Assert.AreSame(restored, restoredRoster.GetWorkerForZone("cuadra_2"));
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
