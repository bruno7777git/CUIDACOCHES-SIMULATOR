using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.AI;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Progression;
using Cuidacoches.Data.Survival;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Crime;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.Gameplay.Save;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Audit
{
    public class AuditFixesRegressionTests
    {
        private readonly List<Object> _created = new List<Object>();

        private T Track<T>(T obj) where T : Object
        {
            if (obj != null) _created.Add(obj);
            return obj;
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = _created.Count - 1; i >= 0; i--)
            {
                if (_created[i] != null) Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
            EventBus.ClearAll();
            StartingTraitApplier.Apply(StartingTraitId.None, null, null, null);
        }

        [Test]
        public void SurvivalState_RegeneratesStaminaInTickAndSleep()
        {
            var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            var state = new SurvivalState(cfg);
            state.Stamina = 10f;
            state.Tick(2f, 1f, out _, out _);
            Assert.Greater(state.Stamina, 10f);

            state.Stamina = 0f;
            state.Sleep(100f);
            Assert.AreEqual(100f, state.Stamina, 0.001f);
        }

        [Test]
        public void WalletSystem_RestoreBalance_DoesNotPublishMoneyChangedEvent()
        {
            int eventsFired = 0;
            void OnMoney(MoneyChangedEvent _) => eventsFired++;
            EventBus.Subscribe<MoneyChangedEvent>(OnMoney);
            try
            {
                var wallet = new WalletSystem(0);
                wallet.RestoreBalance(250);
                Assert.AreEqual(250, wallet.Balance);
                Assert.AreEqual(0, eventsFired);
            }
            finally
            {
                EventBus.Unsubscribe<MoneyChangedEvent>(OnMoney);
            }
        }

        [Test]
        public void PlayerEquipmentState_TogglesAndRestoresVestAndMask()
        {
            var bag = new InventoryBag(6);
            var vest = Track(ScriptableObject.CreateInstance<ItemSO>());
            vest.Id = "test_vest";
            vest.GearSlot = GearSlot.Vest;
            var mask = Track(ScriptableObject.CreateInstance<ItemSO>());
            mask.Id = "test_mask";
            mask.GearSlot = GearSlot.FaceMask;
            bag.TryAdd(vest, 1);
            bag.TryAdd(mask, 1);

            var eq = new PlayerEquipmentState(bag);
            Assert.IsTrue(eq.ToggleGear(GearSlot.Vest));
            Assert.IsTrue(eq.IsGearEquipped(GearSlot.Vest));
            Assert.IsTrue(eq.ToggleMask());
            Assert.IsTrue(eq.IsMasked);

            var eq2 = new PlayerEquipmentState(bag);
            eq2.RestoreEquipmentState(bag, -1, "test_mask", new[] { "test_vest", "test_mask" });
            Assert.IsTrue(eq2.IsMasked);
            Assert.IsTrue(eq2.IsGearEquipped(GearSlot.Vest));
        }

        [Test]
        public void Skateboard_DoesNotTripWhenExplicitSmoothTerrain_TripsOnRough()
        {
            var skateData = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Skateboard.asset");
            Assert.IsNotNull(skateData);
            var playerGo = Track(new GameObject("Audit_Player"));
            var skateGo = Track(new GameObject("Audit_Skate"));
            var skate = skateGo.AddComponent<PlayerPoorVehicleController>();
            skate.Configure(skateData);
            skate.Mount(playerGo.transform);

            skate.TickMovement(1f, 0f, 1.5f, overrideRoughTerrain: false);
            Assert.IsTrue(skate.IsMounted, "Skateboard should not trip on smooth asphalt.");

            skate.TickMovement(1f, 0f, 1.5f, overrideRoughTerrain: true);
            Assert.IsFalse(skate.IsMounted, "Skateboard should trip on rough terrain after 1.2s.");
        }

        [Test]
        public void ProgressionRuntime_ApplySkillEffects_PreservesExBoxerMaxHealthBonus()
        {
            var playerGo = Track(new GameObject("Audit_BoxerPlayer"));
            var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            var survival = playerGo.AddComponent<SurvivalRuntime>();
            survival.ConfigureRuntime(cfg, null, null);

            StartingTraitApplier.Apply(StartingTraitId.ExBoxer, survival, null, null);
            Assert.AreEqual(120f, survival.Survival.MaxHealth, 0.01f);

            var progGo = Track(new GameObject("Audit_Prog"));
            var prog = progGo.AddComponent<ProgressionRuntime>();
            var skill = Track(ScriptableObject.CreateInstance<SkillNodeSO>());
            skill.SkillId = "skill_test_hp";
            skill.RequiredLevel = 1;
            skill.CostPoints = 1;
            skill.MaxHealthBonus = 15f;
            prog.Configure(null, new[] { skill });
            prog.State.SetRaw(2, 0, 2);
            Assert.IsTrue(prog.TryUnlockSkill("skill_test_hp"));
            Assert.AreEqual(135f, survival.Survival.MaxHealth, 0.01f);
        }

        [Test]
        public void SkillTreeState_DedicatedSkillModifiers_ApplyCorrectly()
        {
            var prog = new ProgressionState(null);
            prog.SetRaw(10, 0, 20);
            var fastRag = Track(ScriptableObject.CreateInstance<SkillNodeSO>());
            fastRag.SkillId = "skill_fast_rag";
            var goodFace = Track(ScriptableObject.CreateInstance<SkillNodeSO>());
            goodFace.SkillId = "skill_good_face";
            var leadStomach = Track(ScriptableObject.CreateInstance<SkillNodeSO>());
            leadStomach.SkillId = "skill_lead_stomach";

            var tree = new SkillTreeState(prog, new[] { fastRag, goodFace, leadStomach });
            Assert.IsTrue(tree.TryUnlock("skill_fast_rag"));
            Assert.IsTrue(tree.TryUnlock("skill_good_face"));
            Assert.IsTrue(tree.TryUnlock("skill_lead_stomach"));

            Assert.Greater(tree.Modifiers.WindshieldScrubMultiplier, 1f);
            Assert.Less(tree.Modifiers.WindshieldInsultMultiplier, 1f);
            Assert.Less(tree.Modifiers.FoodPoisonMultiplier, 1f);
        }

        [Test]
        public void BurnerPhoneUI_SelectSkillByIdAndUnlockSelectedSkill_UnlocksChosenNode()
        {
            var progGo = Track(new GameObject("Audit_PhoneProg"));
            var prog = progGo.AddComponent<ProgressionRuntime>();
            var s1 = Track(ScriptableObject.CreateInstance<SkillNodeSO>());
            s1.SkillId = "skill_a"; s1.RequiredLevel = 1; s1.CostPoints = 1;
            var s2 = Track(ScriptableObject.CreateInstance<SkillNodeSO>());
            s2.SkillId = "skill_b"; s2.RequiredLevel = 1; s2.CostPoints = 1;
            prog.Configure(null, new[] { s1, s2 });
            prog.State.SetRaw(2, 0, 1);

            var phoneGo = Track(new GameObject("Audit_Phone"));
            var ui = phoneGo.AddComponent<BurnerPhoneUI>();
            ui.Configure(new BurnerPhoneState(), null, null, null, prog, null, null, null);
            ui.SelectSkillById("skill_b");
            Assert.AreEqual("skill_b", ui.GetSelectedSkillId());
            Assert.IsTrue(ui.UnlockSelectedSkill());
            Assert.IsTrue(prog.SkillTree.IsUnlocked("skill_b"));
            Assert.IsFalse(prog.SkillTree.IsUnlocked("skill_a"));
        }

        [Test]
        public void PoliceRaidController_SpawnPatrols_RegistersSensorsAndPatrolPoints()
        {
            var witnessGo = Track(new GameObject("Audit_Witness"));
            var witness = witnessGo.AddComponent<CrimeWitnessSystem>();

            var raidGo = Track(new GameObject("Audit_Raid"));
            var raid = raidGo.AddComponent<PoliceRaidController>();
            raid.Configure(null, raidGo.transform, 2);

            int spawned = raid.SpawnPatrols();
            Assert.AreEqual(2, spawned);
            Assert.GreaterOrEqual(witness.Router.WitnessCount, 2);

            raid.Despawn();
            Assert.AreEqual(0, raid.ActiveSpawnedCount);
        }

        [Test]
        public void TerritoryInvasionScheduler_SpawnsInvaderAndResolvesDefenseOnKo()
        {
            var zoneGo = Track(new GameObject("Audit_Zone"));
            var zone = zoneGo.AddComponent<StreetZone>();
            var zoneCfg = Track(ScriptableObject.CreateInstance<StreetZoneConfigSO>());
            zoneCfg.ZoneId = "cuadra_2";
            zoneCfg.DefaultOwnerId = "Player";
            zone.ConfigureForSetup(zoneCfg, zoneGo.transform, 20f, new List<CurbSegmentDef>());
            zone.SetOwner("Player");

            var schedGo = Track(new GameObject("Audit_InvasionSched"));
            var sched = schedGo.AddComponent<TerritoryInvasionScheduler>();
            sched.Configure(new[] { zone }, 60f);

            Assert.IsTrue(sched.TryStartInvasion(zone, "rival_test"));
            Assert.AreEqual(1, sched.ActiveInvasionCount);

            var invaderGo = GameObject.Find("Invader_cuadra_2");
            Assert.IsNotNull(invaderGo, "Expected physical invader to be spawned.");
            var dmg = invaderGo.GetComponent<Damageable>();
            Assert.IsNotNull(dmg);
            dmg.TakeDamage(500f, "Player", Vector3.forward, 0f);

            Assert.AreEqual(0, sched.ActiveInvasionCount);
            Assert.AreEqual("Player", zone.OwnerId);
        }

        [Test]
        public void TimeOfDaySystem_AdvancesClockOnPlayerKoAndArrest()
        {
            var timeGo = Track(new GameObject("Audit_Time"));
            var time = timeGo.AddComponent<TimeOfDaySystem>();
            time.Configure(null, null);
            float startHour = time.Clock.CurrentHour;

            EventBus.Publish(new PlayerKnockedOutEvent("rival", 10, 0));
            Assert.AreEqual(startHour + 1f, time.Clock.CurrentHour, 0.01f);

            EventBus.Publish(new PlayerArrestedEvent(30, 0, 2, ArrestReason.FriskContraband));
            Assert.AreEqual(startHour + 3f, time.Clock.CurrentHour, 0.01f);
        }

        [Test]
        public void PlayerKoHandler_TriggerDirectArrest_PreservesReasonAndNoDoubleFine()
        {
            var playerGo = Track(new GameObject("Audit_ArrestPlayer"));
            var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            var survival = playerGo.AddComponent<SurvivalRuntime>();
            survival.ConfigureRuntime(cfg, null, null);
            var wallet = new WalletSystem(200);
            var ko = playerGo.AddComponent<PlayerKoHandler>();
            ko.Configure(survival, wallet);

            ArrestReason? capturedReason = null;
            int capturedFine = -1;
            void OnArrest(PlayerArrestedEvent e) { capturedReason = e.Reason; capturedFine = e.FineAmount; }
            EventBus.Subscribe<PlayerArrestedEvent>(OnArrest);
            try
            {
                ko.TriggerDirectArrest(ArrestReason.FriskContraband, CrimeType.IllegalPossession, "cop_1");
                Assert.AreEqual(ArrestReason.FriskContraband, capturedReason);
                Assert.AreEqual(30, capturedFine, "Contraband arrest should not apply PoliceAssault double fine.");
            }
            finally
            {
                EventBus.Unsubscribe<PlayerArrestedEvent>(OnArrest);
            }
        }

        [Test]
        public void GameBootstrap_SaveAndLoadCurrentState_RoundTripsCountersAndCash()
        {
            string tempPath = Path.Combine(Path.GetTempPath(), $"cuidacoches_audit_{System.Guid.NewGuid():N}.json");
            try
            {
                var go = Track(new GameObject("Audit_Bootstrap"));
                var boot = go.AddComponent<GameBootstrap>();
                boot.SetSaveManager(new SaveManager(tempPath));
                // Trigger OnEnable subscriptions in EditMode
                boot.enabled = false;
                boot.enabled = true;
                boot.Wallet.AddMoney(345, TransactionSource.ParkingTip);
                EventBus.Publish(new PlayerArrestedEvent(30, 0, 1, ArrestReason.WitnessedCrime));
                EventBus.Publish(new CarTheftAttemptResolvedEvent("car_1", "cuadra_1", true, false));
                EventBus.Publish(new CarLootedEvent("car_2", true, false, 20));

                Assert.IsTrue(boot.SaveCurrentState());

                boot.Wallet.RestoreBalance(0);
                Assert.IsTrue(boot.LoadCurrentState());
                Assert.AreEqual(345, boot.Wallet.Balance);
                Assert.AreEqual(1, boot.TimesArrested);
                Assert.AreEqual(1, boot.CarsSavedCount);
                Assert.AreEqual(1, boot.CarsLootedCount);
            }
            finally
            {
                if (File.Exists(tempPath)) File.Delete(tempPath);
            }
        }
    }
}
