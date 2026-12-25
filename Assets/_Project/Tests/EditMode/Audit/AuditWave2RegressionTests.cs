using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Survival;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Audio;
using Cuidacoches.Gameplay.Cheats;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Empire;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Prison;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Audit
{
    public class AuditWave2RegressionTests
    {
        private readonly List<UnityEngine.Object> _created = new List<UnityEngine.Object>();

        private T Track<T>(T obj) where T : UnityEngine.Object
        {
            if (obj != null) _created.Add(obj);
            return obj;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null) UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
            EventBus.ClearAll();
            ZoneAcquisitionService.Shared.ClearPurchasedZones();
        }

        [Test]
        public void EventBus_ThrowingSubscriberDoesNotAbortOtherSubscribers()
        {
            int secondCalls = 0;
            void BadHandler(MoneyChangedEvent _) => throw new InvalidOperationException("boom");
            void GoodHandler(MoneyChangedEvent _) => secondCalls++;

            EventBus.Subscribe<MoneyChangedEvent>(BadHandler);
            EventBus.Subscribe<MoneyChangedEvent>(GoodHandler);
            try
            {
                UnityEngine.TestTools.LogAssert.Expect(LogType.Exception, "InvalidOperationException: boom");
                EventBus.Publish(new MoneyChangedEvent(100, 10, TransactionSource.ParkingTip));
                Assert.AreEqual(1, secondCalls);
            }
            finally
            {
                EventBus.Unsubscribe<MoneyChangedEvent>(BadHandler);
                EventBus.Unsubscribe<MoneyChangedEvent>(GoodHandler);
            }
        }

        [Test]
        public void PlayerEquipmentState_RestoreEquipmentState_FindsExactMaskIdAndClearsInvalidWeapon()
        {
            var bag = new InventoryBag(6);
            var maskA = Track(ScriptableObject.CreateInstance<ItemSO>());
            maskA.Id = "mask_a"; maskA.GearSlot = GearSlot.FaceMask;
            var maskB = Track(ScriptableObject.CreateInstance<ItemSO>());
            maskB.Id = "mask_b"; maskB.GearSlot = GearSlot.FaceMask;
            var weapon = Track(ScriptableObject.CreateInstance<ItemSO>());
            weapon.Id = "bat"; weapon.Category = ItemCategory.Weapon;
            bag.TryAdd(maskA, 1);
            bag.TryAdd(maskB, 1);
            bag.TryAdd(weapon, 1);

            var eq = new PlayerEquipmentState(bag);
            eq.SelectHotbarSlot(2);
            Assert.IsTrue(eq.HasWeaponEquipped);

            eq.RestoreEquipmentState(bag, 99, "mask_b");
            Assert.IsFalse(eq.HasWeaponEquipped, "Invalid weapon index should clear previous weapon.");
            Assert.AreEqual(-1, eq.SelectedSlotIndex);
            Assert.IsTrue(eq.IsMasked);
            Assert.AreEqual("mask_b", eq.EquippedMaskItemId);
        }

        [Test]
        public void SaveManager_TryLoad_RecoversFromTmpWhenPrimaryMissing()
        {
            string basePath = Path.Combine(Path.GetTempPath(), $"cuidacoches_atomic_{Guid.NewGuid():N}.json");
            string tmpPath = basePath + ".tmp";
            try
            {
                var mgr = new SaveManager(basePath);
                var data = new GameSaveData { walletCash = 777, dayNumber = 4 };
                File.WriteAllText(tmpPath, JsonUtility.ToJson(data, true));

                Assert.IsTrue(mgr.TryLoad(out var loaded));
                Assert.AreEqual(777, loaded.walletCash);
                Assert.AreEqual(4, loaded.dayNumber);
            }
            finally
            {
                if (File.Exists(basePath)) File.Delete(basePath);
                if (File.Exists(tmpPath)) File.Delete(tmpPath);
            }
        }

        [Test]
        public void WindshieldCleaner_ForceCancelAfterZoneDestroyed_RestoresPlayerControl()
        {
            var playerGo = Track(new GameObject("W2_Player"));
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var cleaner = playerGo.AddComponent<WindshieldCleaner>();
            cleaner.ConfigureRuntime(fps, new WalletSystem(0), null);

            var zoneGo = new GameObject("W2_Zone");
            var zone = zoneGo.AddComponent<WindshieldZone>();
            zone.Configure("car_1", false, 15, null);

            cleaner.BeginCleaning(zone);
            Assert.IsTrue(cleaner.IsCleaning);
            Assert.IsFalse(fps.enabled);

            UnityEngine.Object.DestroyImmediate(zoneGo);
            cleaner.ForceCancel(false);

            Assert.IsFalse(cleaner.IsCleaning);
            Assert.IsTrue(fps.enabled);
        }

        [Test]
        public void ParkingGuideSession_SpontaneousPauseRequiresFreshBeckonPress()
        {
            var session = new ParkingGuideSession(10f, 0f, 2f, 0.1f, spontaneousPauseEnabled: true, pauseIntervalSeconds: 0.5f);
            session.SetBeckonHeld(true);
            session.Tick(0.6f);
            Assert.AreEqual(ParkingGuideState.PausedByDriver, session.State);

            // Still holding LMB must NOT immediately resume
            session.SetBeckonHeld(true);
            Assert.AreEqual(ParkingGuideState.PausedByDriver, session.State);

            // Releasing and pressing again resumes reversing
            session.SetBeckonHeld(false);
            Assert.AreEqual(ParkingGuideState.PausedByDriver, session.State);
            session.SetBeckonHeld(true);
            Assert.AreEqual(ParkingGuideState.Reversing, session.State);
        }

        [Test]
        public void PedestrianAI_ApplyReaction_SurvivesTickRoutine()
        {
            var pedGo = Track(new GameObject("W2_Ped"));
            pedGo.AddComponent<NpcBrain>();
            pedGo.AddComponent<Damageable>();
            pedGo.AddComponent<PerceptionSensor>();
            var ped = pedGo.AddComponent<PedestrianAI>();
            var brain = pedGo.GetComponent<NpcBrain>();

            ped.ApplyReaction(NpcBrainState.ReactToPlayer, Vector3.zero, 4f);
            ped.TickRoutine(0.1f);
            Assert.AreEqual(NpcBrainState.ReactToPlayer, brain.CurrentState);
        }

        [Test]
        public void SurvivalRuntime_ConfigureRuntime_AppliesConfigAfterPreInit()
        {
            var go = Track(new GameObject("W2_Surv"));
            var rt = go.AddComponent<SurvivalRuntime>();
            rt.EnsureRuntimeInitialized(); // Initialized with null config

            var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            cfg.HungerDrainPerSec = 5f;
            rt.ConfigureRuntime(cfg, null, null);

            float before = rt.Survival.Hunger;
            rt.Survival.Tick(1f, 1f, out _, out _);
            Assert.Less(rt.Survival.Hunger, before);
        }

        [Test]
        public void PrisonSessionState_TryPerformActivityBlocksSpamAndTickReducesSentence()
        {
            var ctx = new ArrestContext("cop", ArrestReason.WitnessedCrime, CrimeType.Assault, 40, true, false);
            var session = new PrisonSessionState(ctx, 0);
            float initial = session.RemainingSentenceSeconds;

            Assert.IsTrue(session.TryPerformActivity("weights", 12f, 15, out _));
            Assert.IsFalse(session.TryPerformActivity("weights", 12f, 15, out _), "Same activity should not be spammable.");
            Assert.AreEqual(15, session.TotalXpAwarded);

            float afterActivity = session.RemainingSentenceSeconds;
            Assert.Less(afterActivity, initial);

            session.Tick(5f);
            Assert.AreEqual(afterActivity - 5f, session.RemainingSentenceSeconds, 0.01f);
        }

        [Test]
        public void PrisonSceneJailHandler_CompletePrisonExit_IsIdempotentAndRejectsFailure()
        {
            int hoursAdvanced = 0;
            var handler = new PrisonSceneJailHandler(new WalletSystem(500), new InventoryBag(6))
            {
                LoadPrisonScene = _ => { },
                UnloadPrisonScene = _ => { },
                AdvanceHours = h => hoursAdvanced += h
            };
            handler.HandleArrest(new ArrestContext("cop", ArrestReason.WitnessedCrime, CrimeType.Assault, 40, true, false));

            handler.CompletePrisonExit(new PrisonExitOutcome(false, PrisonExitMethod.Bail, 0, 2, 0));
            Assert.IsTrue(handler.IsPlayerInPrison, "Failed outcome must not exit prison.");
            Assert.AreEqual(0, hoursAdvanced);

            var ok = new PrisonExitOutcome(true, PrisonExitMethod.ServeSentence, 0, 2, 0);
            handler.CompletePrisonExit(ok);
            handler.CompletePrisonExit(ok);
            Assert.IsFalse(handler.IsPlayerInPrison);
            Assert.AreEqual(2, hoursAdvanced, "CompletePrisonExit must be idempotent.");
        }

        [Test]
        public void ZoneAcquisitionService_PreviouslyPurchasedZoneReclaimsForFree()
        {
            var zoneGo = Track(new GameObject("W2_Zone"));
            var zone = zoneGo.AddComponent<StreetZone>();
            var cfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            cfg.ZoneId = "zone_reclaim_test";
            cfg.AcquisitionMode = ZoneAcquisitionMode.CashPurchase;
            cfg.PurchasePrice = 100;
            zone.ConfigureForSetup(cfg, zoneGo.transform, 20f, new List<CurbSegmentDef>());
            zone.SetOwner("Broker");

            var wallet = new WalletSystem(120);
            Assert.IsTrue(ZoneAcquisitionService.Shared.TryPurchaseZone(zone, wallet));
            Assert.AreEqual(20, wallet.Balance);

            // Lost to invasion, then reclaimed without paying again
            zone.SetOwner("rival_invader");
            Assert.IsTrue(ZoneAcquisitionService.Shared.TryPurchaseZone(zone, wallet));
            Assert.AreEqual(20, wallet.Balance);
            Assert.AreEqual("Player", zone.OwnerId);
        }

        [Test]
        public void TrafficLightCycle_TickIgnoresNaNAndInfinity()
        {
            var cycle = new TrafficLightCycle(10f, 10f, 3f);
            float before = cycle.RemainingSeconds;
            Assert.IsFalse(cycle.Tick(float.NaN));
            Assert.IsFalse(cycle.Tick(float.PositiveInfinity));
            Assert.AreEqual(before, cycle.RemainingSeconds, 0.001f);
        }

        [Test]
        public void DiegeticRadio_ConfigureRegeneratesClipWithNewFrequency()
        {
            var go = Track(new GameObject("W2_Radio"));
            var radio = go.AddComponent<DiegeticRadio>();
            radio.EnsureSource();
            var firstClip = radio.Source.clip;
            radio.Configure(440f);
            Assert.AreNotSame(firstClip, radio.Source.clip);
            Assert.AreEqual("radio_440", radio.Source.clip.name);
        }

        [Test]
        public void WorkerSupervisionService_NullWalletDoesNotWipeDeclaredCash()
        {
            var service = new WorkerSupervisionService();
            var worker = new WorkerRecord { WorkerId = "w1", DeclaredCash = 80, SkimmedCash = 30 };
            Assert.AreEqual(0, service.CollectDeclaredCash(worker, null));
            Assert.AreEqual(80, worker.DeclaredCash);
            Assert.AreEqual(0, service.RecoverSkimmedAfterFight(worker, null));
            Assert.AreEqual(30, worker.SkimmedCash);
        }

        [Test]
        public void GodModeController_GiveMaxMoney_TopUpNeverSubtractsExcess()
        {
            var go = Track(new GameObject("W2_God"));
            var god = go.AddComponent<GodModeController>();
            var wallet = new WalletSystem(GodModeState.GodMoney + 500);
            god.Configure(wallet, null, null, null, null, null, null);
            god.GiveMaxMoney();
            Assert.AreEqual(GodModeState.GodMoney + 500, wallet.Balance);
        }
    }
}
