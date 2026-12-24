using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Hito9
{
    public class WorkerSupervisionTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static WorkerRecord MakeWorker(int declared = 0, int skimmed = 0, int loyalty = WorkerRecord.DefaultLoyalty)
        {
            return new WorkerRecord
            {
                WorkerId = "worker_sup",
                AssignedZoneId = "cuadra_2",
                Personality = WorkerPersonality.Skimmer,
                DeclaredCash = declared,
                SkimmedCash = skimmed,
                Loyalty = loyalty,
                WorkState = WorkerWorkState.Working
            };
        }

        [Test]
        public void Supervision_CollectDeclared_PaysPlayerAndResetsDeclaredCash()
        {
            var worker = MakeWorker(declared: 45, skimmed: 12);
            var wallet = new WalletSystem(10);
            var moneyEvents = new List<MoneyChangedEvent>();
            var collected = new List<WorkerCollectedEvent>();
            EventBus.Subscribe<MoneyChangedEvent>(moneyEvents.Add);
            EventBus.Subscribe<WorkerCollectedEvent>(collected.Add);
            try
            {
                var service = new WorkerSupervisionService();

                int paid = service.CollectDeclaredCash(worker, wallet);

                Assert.AreEqual(45, paid);
                Assert.AreEqual(55, wallet.Balance);
                Assert.AreEqual(0, worker.DeclaredCash);
                Assert.AreEqual(12, worker.SkimmedCash, "Cobrar la caja declarada no toca la plata afanada");
                Assert.AreEqual(1, moneyEvents.Count);
                Assert.AreEqual(TransactionSource.WorkerIncome, moneyEvents[0].Source);
                Assert.AreEqual(45, moneyEvents[0].Delta);
                Assert.AreEqual(1, collected.Count);
                Assert.AreEqual("worker_sup", collected[0].WorkerId);
                Assert.AreEqual(45, collected[0].DeclaredPaid);
                Assert.AreEqual(0, collected[0].SkimmedRecovered);
            }
            finally
            {
                EventBus.Unsubscribe<MoneyChangedEvent>(moneyEvents.Add);
                EventBus.Unsubscribe<WorkerCollectedEvent>(collected.Add);
            }
        }

        [Test]
        public void Supervision_ScoldSlacker_RestoresWorkingAndSuppressesSlacking()
        {
            var worker = MakeWorker();
            worker.WorkState = WorkerWorkState.Slacking;
            var service = new WorkerSupervisionService();

            bool result = service.ScoldWorker(worker, 14f);

            Assert.IsTrue(result);
            Assert.AreEqual(WorkerWorkState.Working, worker.WorkState);
            Assert.Greater(worker.SlackingSuppressedUntilHour, 14f);
            int loyaltyBefore = worker.Loyalty;
            Assert.AreEqual(loyaltyBefore, worker.Loyalty, "Apurar a un vago no le baja la lealtad");

            worker.WorkState = WorkerWorkState.Working;
            Assert.IsTrue(service.ScoldWorker(worker, 15f));
            Assert.Less(worker.Loyalty, loyaltyBefore, "Puteárselo laburando bien baja la lealtad");
        }

        [Test]
        public void Supervision_ConfrontSkimmer_RecoversSkimmedOrStartsFight()
        {
            var service = new WorkerSupervisionService();

            var scared = MakeWorker(skimmed: 40, loyalty: 80);
            var wallet = new WalletSystem(0);
            var collected = new List<WorkerCollectedEvent>();
            EventBus.Subscribe<WorkerCollectedEvent>(collected.Add);
            try
            {
                var recovered = service.ConfrontSkimming(scared, wallet, 0.1f);
                Assert.AreEqual(SkimmingConfrontationOutcome.Recovered, recovered.Outcome);
                Assert.IsFalse(recovered.FightStarted);
                Assert.AreEqual(40, recovered.RecoveredAmount);
                Assert.AreEqual(40, wallet.Balance);
                Assert.AreEqual(0, scared.SkimmedCash);
                Assert.AreEqual(1, collected.Count);
                Assert.AreEqual(40, collected[0].SkimmedRecovered);

                var fighter = MakeWorker(skimmed: 35, loyalty: 80);
                fighter.Personality = WorkerPersonality.Tough;
                var fight = service.ConfrontSkimming(fighter, wallet, 0.99f);
                Assert.AreEqual(SkimmingConfrontationOutcome.FightStarted, fight.Outcome);
                Assert.IsTrue(fight.FightStarted);
                Assert.AreEqual(0, fight.RecoveredAmount);
                Assert.AreEqual(35, fighter.SkimmedCash, "La plata sigue en el empleado hasta ganarle la pelea");
                Assert.AreEqual(40, wallet.Balance);

                int afterFight = service.RecoverSkimmedAfterFight(fighter, wallet);
                Assert.AreEqual(35, afterFight);
                Assert.AreEqual(75, wallet.Balance);
                Assert.AreEqual(0, fighter.SkimmedCash);
            }
            finally
            {
                EventBus.Unsubscribe<WorkerCollectedEvent>(collected.Add);
            }
        }

        [Test]
        public void Supervision_FalseAccusation_PenalizesLoyaltyAndCanQuit()
        {
            var service = new WorkerSupervisionService();

            var honest = MakeWorker(skimmed: 0, loyalty: 50);
            var wallet = new WalletSystem(100);
            var result = service.ConfrontSkimming(honest, wallet, 0.1f);

            Assert.AreEqual(SkimmingConfrontationOutcome.FalseAccusation, result.Outcome);
            Assert.AreEqual(0, result.RecoveredAmount);
            Assert.IsFalse(result.WorkerQuit);
            Assert.AreEqual(25, honest.Loyalty);
            Assert.AreEqual(0, honest.SkimmedCash);
            Assert.AreEqual(100, wallet.Balance, "Una acusacion falsa no regala dinero fantasma");

            var fragile = MakeWorker(skimmed: 0, loyalty: 25);
            var quit = service.ConfrontSkimming(fragile, wallet, 0.1f);

            Assert.AreEqual(SkimmingConfrontationOutcome.FalseAccusation, quit.Outcome);
            Assert.AreEqual(0, quit.RecoveredAmount);
            Assert.IsTrue(quit.WorkerQuit);
            Assert.AreEqual(0, fragile.Loyalty);
            Assert.AreEqual(100, wallet.Balance);
        }

        [Test]
        public void Supervision_FalseAccusationQuit_FiresWorkerFromRosterAndZone()
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = "cuadra_2";
            cfg.NeighborhoodId = "urbano";
            cfg.DefaultOwnerId = "Player";
            cfg.AcquisitionMode = ZoneAcquisitionMode.ViolentLeader;
            var zoneGo = new GameObject("Zone_quit_test");
            var zone = zoneGo.AddComponent<StreetZone>();
            zone.ConfigureForSetup(cfg, zoneGo.transform, 36f, new List<CurbSegmentDef>());
            var fired = new List<WorkerFiredEvent>();
            EventBus.Subscribe<WorkerFiredEvent>(fired.Add);
            try
            {
                var roster = new WorkerRosterState();
                var worker = MakeWorker(skimmed: 0, loyalty: 25);
                Assert.IsTrue(roster.TryHireAndAssign(worker, zone));
                var service = new WorkerSupervisionService();

                var result = service.ConfrontSkimming(worker, new WalletSystem(10), 0.1f, roster, zone);

                Assert.IsTrue(result.WorkerQuit);
                Assert.IsNull(roster.GetWorker(worker.WorkerId));
                Assert.IsNull(roster.GetWorkerForZone("cuadra_2"));
                Assert.AreEqual(0, zone.AssignedWorkerIds.Count);
                Assert.AreEqual(1, fired.Count);
                Assert.AreEqual("worker_sup", fired[0].WorkerId);
            }
            finally
            {
                EventBus.Unsubscribe<WorkerFiredEvent>(fired.Add);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
