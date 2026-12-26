using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Survival;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Audio;
using Cuidacoches.Gameplay.Camp;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Core;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Survival;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Fase3
{
    public class Hito17To20Tests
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
            PoliceAI.ResetGlobalHarassCooldownForTest();
        }

        [Test]
        public void Hito17_CarAIController_AttachesCarvingNavMeshObstacle()
        {
            var carGo = Track(new GameObject("H17_Car"));
            var car = carGo.AddComponent<CarAIController>();
            car.MarkAmbientParked();

            var obs = carGo.GetComponent<NavMeshObstacle>();
            Assert.IsNotNull(obs);
            Assert.IsTrue(obs.carving);
            Assert.IsTrue(obs.carveOnlyStationary);
        }

        [Test]
        public void Hito18_AudioManagerAndCameraShake_RespondToStreetEvents()
        {
            var audioGo = Track(new GameObject("H18_Audio"));
            var audio = audioGo.AddComponent<AudioManager>();
            audio.Configure();

            EventBus.Publish(new MoneyChangedEvent(100, 75, TransactionSource.ParkingTip));
            Assert.AreEqual(SfxCueId.CashRegister, audio.LastPlayedCue);

            EventBus.Publish(new DriverBarkEvent(Vector3.zero, "Barks_Strings", "bark_driver_horn_impatient", 1.5f));
            Assert.AreEqual(SfxCueId.CarHorn, audio.LastPlayedCue);

            EventBus.Publish(new PoliceAlertChangedEvent(true, 2, false));
            Assert.IsTrue(audio.IsSirenPlaying);
            EventBus.Publish(new PoliceAlertChangedEvent(false, 0, false));
            Assert.IsFalse(audio.IsSirenPlaying);

            EventBus.Publish(new TimeBlockChangedEvent(1, TimeBlock.Night));
            Assert.AreEqual(TimeBlock.Night, audio.ActiveAmbientBlock);

            var camGo = Track(new GameObject("H18_Cam"));
            camGo.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            var shake = camGo.AddComponent<CameraShakeEffect>();
            shake.TriggerShake(0.12f, 0.2f);
            Assert.IsTrue(shake.IsShaking);
            shake.TickShake(0.05f);
            shake.TickShake(0.30f);
            Assert.IsFalse(shake.IsShaking);
            Assert.AreEqual(new Vector3(0f, 1.6f, 0f), camGo.transform.localPosition);
        }

        [Test]
        public void Hito19_PoliceFriskGlobalCooldown_AndIllegalParkingConsequence()
        {
            PoliceAI.ResetGlobalHarassCooldownForTest();

            var playerGo = Track(new GameObject("H19_Player"));
            var cop1Go = Track(new GameObject("H19_Cop1"));
            var cop2Go = Track(new GameObject("H19_Cop2"));
            var cop1 = cop1Go.AddComponent<PoliceAI>();
            var cop2 = cop2Go.AddComponent<PoliceAI>();
            cop1.ConfigureForSetup(playerGo.transform);
            cop2.ConfigureForSetup(playerGo.transform);

            Assert.IsTrue(cop1.TryTriggerPatrolFrisk(500f));
            Assert.IsTrue(cop1.Logic.IsFriskActive);
            Assert.IsFalse(cop2.TryTriggerPatrolFrisk(510f), "Global frisk cooldown should prevent back-to-back frisks.");

            var zoneGo = Track(new GameObject("H19_Zone"));
            var zone = zoneGo.AddComponent<StreetZone>();
            float repBefore = zone.StreetReputation;

            EventBus.Publish(new ParkingCompletedEvent(zone.ZoneId, ParkingGrade.Good, 30, 10, isIllegalZone: true));
            Assert.Less(zone.StreetReputation, repBefore, "Illegal parking should penalize street reputation.");
            Assert.Greater(cop2.Logic.WantedLevel, 0, "Nearby police should react to illegal/double-park parking.");
        }

        [Test]
        public void Hito19_FriendlyCuidacoches_SendsPhoneAlertOnPoliceAndAssists()
        {
            var friendGo = Track(new GameObject("H19_Friend"));
            var friend = friendGo.AddComponent<CuidacochesAI>();
            friend.Configure(75);
            Assert.IsTrue(friend.Logic.ShouldAssistPlayerInFight());

            PhoneMessageReceivedEvent? received = null;
            EventBus.Subscribe<PhoneMessageReceivedEvent>(e => received = e);

            EventBus.Publish(new PoliceAlertChangedEvent(true, 1, false));
            Assert.IsTrue(received.HasValue, "Friendly cuidacoches (>=70) should warn the player via phone.");
            Assert.AreEqual("msg_friend_police_warning", received.Value.MessageKey);
        }

        [Test]
        public void Hito20_TentUpgrades_ExpandStashReduceTheftAndHealOnSleep()
        {
            var playerGo = Track(new GameObject("H20_Player"));
            var cfg = Track(ScriptableObject.CreateInstance<SurvivalConfigSO>());
            var survival = playerGo.AddComponent<SurvivalRuntime>();
            survival.ConfigureRuntime(cfg, null, null);

            var bootGo = Track(new GameObject("H20_Boot"));
            var boot = bootGo.AddComponent<GameBootstrap>();
            boot.ConfigureHito3(survival);
            boot.SetSaveManager(null);
            var stash = boot.TentStash;

            Assert.AreEqual(12, stash.Items.TotalSlots);
            Assert.IsTrue(stash.ApplyUpgrade("tent_extra_stash"));
            Assert.AreEqual(24, stash.Items.TotalSlots);

            stash.SetStoredCashRaw(100);
            Assert.IsTrue(stash.ApplyUpgrade("tent_padlock"));
            int stolen = stash.StealCashUpTo(50);
            Assert.AreEqual(10, stolen, "Padlock should cut theft to 20% of maxAmount.");

            Assert.IsTrue(stash.ApplyUpgrade("tent_mattress"));

            survival.Survival.ApplyDeltas(0f, 0f, -40f, 0f, 0f, 0f);
            float hpBefore = survival.Survival.Health;

            var sleepGo = Track(new GameObject("H20_Tent"));
            var sleep = sleepGo.AddComponent<SleepSpotInteractable>();
            sleep.Configure(isCardboardFallback: false, TentState.Pitched);
            Assert.IsTrue(sleep.TrySleep(survival));
            Assert.Greater(survival.Survival.Health, hpBefore, "Mattress upgrade should heal player on tent sleep.");
        }
    }
}
