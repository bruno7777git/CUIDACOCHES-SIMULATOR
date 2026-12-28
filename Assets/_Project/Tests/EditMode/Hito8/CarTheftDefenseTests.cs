using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.AI;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Combat;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Hito8
{
    public class CarTheftDefenseTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static StreetZoneConfigSO MakeConfig(string zoneId)
        {
            var cfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            cfg.ZoneId = zoneId;
            cfg.NeighborhoodId = "peligroso";
            cfg.DefaultOwnerId = "Player";
            cfg.AcquisitionMode = ZoneAcquisitionMode.ViolentLeader;
            cfg.LeaderHealth = 100f;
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
        public void CarThief_WindowRespects10To14Seconds_AndPenalizesOnExpire()
        {
            var cfg = MakeConfig("zone_peligroso_01");
            var zone = MakeZone(cfg);
            var systemGo = new GameObject("CarTheftSystem");
            var carGo = new GameObject("CarTest");
            var carGo2 = new GameObject("CarTest2");
            try
            {
                var system = systemGo.AddComponent<CarTheftDefenseSystem>();
                var car = carGo.AddComponent<CarAIController>();
                var car2 = carGo2.AddComponent<CarAIController>();
                var resolved = new List<CarTheftAttemptResolvedEvent>();
                EventBus.Subscribe<CarTheftAttemptResolvedEvent>(resolved.Add);

                Assert.IsTrue(system.StartTheftAttempt(car, zone, 12f));
                Assert.IsTrue(system.TryGetSession(car.CarId, out var session));
                Assert.AreEqual(12f, session.DurationSeconds, 0.001f);
                Assert.IsTrue(session.IsActive);
                Assert.IsTrue(car.IsUnderTheftAttack);

                Assert.IsTrue(system.StartTheftAttempt(car2, zone, 99f));
                Assert.IsTrue(system.TryGetSession(car2.CarId, out var clampedHigh));
                Assert.AreEqual(14f, clampedHigh.DurationSeconds, 0.001f);

                system.Tick(12f);
                Assert.AreEqual(-15f, zone.StreetReputation, 0.001f);
                Assert.IsFalse(car.IsUnderTheftAttack);
                Assert.AreEqual(1, resolved.Count);
                Assert.AreEqual(car.CarId, resolved[0].CarId);
                Assert.IsFalse(resolved[0].PreventedByPlayer);
                Assert.IsFalse(resolved[0].PreventedByWorker);
                EventBus.Unsubscribe<CarTheftAttemptResolvedEvent>(resolved.Add);
            }
            finally
            {
                Object.DestroyImmediate(systemGo);
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(carGo2);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void CarTheft_InterruptedByPlayer_AwardsBonusTipAndReputation()
        {
            var cfg = MakeConfig("zone_peligroso_02");
            var zone = MakeZone(cfg);
            var systemGo = new GameObject("CarTheftSystem");
            var carGo = new GameObject("CarTest");
            try
            {
                var system = systemGo.AddComponent<CarTheftDefenseSystem>();
                var car = carGo.AddComponent<CarAIController>();
                var wallet = new WalletSystem(0);
                var resolved = new List<CarTheftAttemptResolvedEvent>();
                EventBus.Subscribe<CarTheftAttemptResolvedEvent>(resolved.Add);

                Assert.IsTrue(system.StartTheftAttempt(car, zone, 12f));
                Assert.IsTrue(system.InterruptByPlayer(car.CarId, wallet));

                Assert.AreEqual(0, wallet.Balance);
                Assert.IsTrue(car.PendingPayment.WasDefendedByPlayer);
                Assert.GreaterOrEqual(car.PendingPayment.DefenseBonusAmount, 30);
                Assert.LessOrEqual(car.PendingPayment.DefenseBonusAmount, 80);
                Assert.Greater(zone.StreetReputation, 0f);
                Assert.AreEqual(1, resolved.Count);
                Assert.IsTrue(resolved[0].PreventedByPlayer);
                Assert.IsFalse(resolved[0].PreventedByWorker);

                system.Tick(30f);
                Assert.AreEqual(0, wallet.Balance);
                Assert.AreEqual(1, resolved.Count);
                EventBus.Unsubscribe<CarTheftAttemptResolvedEvent>(resolved.Add);
            }
            finally
            {
                Object.DestroyImmediate(systemGo);
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void CarTheft_HittingActiveCarThief_DoesNotPublishCivilianAssault()
        {
            var cfg = MakeConfig("zone_peligroso_01");
            var zone = MakeZone(cfg);
            var systemGo = new GameObject("CarTheftSystem");
            var carGo = new GameObject("CarTest");
            var camGo = new GameObject("TestCamera");
            var controllerGo = new GameObject("MeleeController");
            var thiefGo = new GameObject("CarThief");
            try
            {
                var system = systemGo.AddComponent<CarTheftDefenseSystem>();
                var car = carGo.AddComponent<CarAIController>();
                var cam = camGo.AddComponent<Camera>();
                cam.transform.position = new Vector3(0f, 1f, 0f);
                cam.transform.rotation = Quaternion.identity;
                var controller = controllerGo.AddComponent<MeleeCombatController>();
                controller.Configure(cam, null, null);

                thiefGo.transform.position = new Vector3(0f, 1f, 2.5f);
                var collider = thiefGo.AddComponent<BoxCollider>();
                collider.size = new Vector3(1f, 2f, 1f);
                var damageable = thiefGo.AddComponent<Damageable>();
                damageable.Configure("thief_1", NpcRole.CarThief, 45f);
                var brain = thiefGo.AddComponent<NpcBrain>();
                var thief = thiefGo.AddComponent<CarThiefAI>();

                Assert.IsTrue(system.StartTheftAttempt(car, zone, 12f));
                thief.BeginRobbery(car, zone, system);
                Assert.IsTrue(thief.IsActivelyRobbing);
                Assert.IsTrue(system.IsLegitimateDefenseTarget(brain));

                var crimes = new List<CrimeCommittedEvent>();
                EventBus.Subscribe<CrimeCommittedEvent>(crimes.Add);
                Physics.SyncTransforms();

                Assert.IsTrue(controller.TryStrike(false, false));
                Assert.Less(damageable.State.Health, 45f);
                Assert.IsTrue(thief.IsDefenseTarget, "El ladrón sigue siendo blanco de defensa legítima tras el primer golpe");
                Assert.IsTrue(crimes.Count == 0, "Defender un auto robado no debe publicar CivilianAssault");
                EventBus.Unsubscribe<CrimeCommittedEvent>(crimes.Add);
            }
            finally
            {
                Object.DestroyImmediate(thiefGo);
                Object.DestroyImmediate(controllerGo);
                Object.DestroyImmediate(camGo);
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(systemGo);
                Object.DestroyImmediate(zone.gameObject);
                Object.DestroyImmediate(cfg);
            }
        }
    }
}
