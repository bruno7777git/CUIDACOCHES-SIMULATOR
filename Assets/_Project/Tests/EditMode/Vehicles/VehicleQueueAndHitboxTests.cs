using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Data.Parking;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Vehicles
{
    public class VehicleQueueAndHitboxTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        private static VehicleArchetypeSO CreateVehicle(string id, float length, float width)
        {
            var so = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            so.Id = id;
            so.LengthMeters = length;
            so.WidthMeters = width;
            so.BaseTipAmount = 25;
            so.BaseTipMultiplier = 1f;
            return so;
        }

        private static DriverProfileSO CreateDriver(string id, float patience = 30f)
        {
            var so = ScriptableObject.CreateInstance<DriverProfileSO>();
            so.Id = id;
            so.PatienceSeconds = patience;
            so.ReverseSpeed = 2.2f;
            so.BrakeDelaySeconds = 0.15f;
            return so;
        }

        [Test]
        public void TrafficSpawner_WhenFrontCarLeaves_NewCarDoesNotStackOnSecondCar()
        {
            var zoneGo = new GameObject("TestZone");
            var spawnerGo = new GameObject("TestSpawner");
            var veh = CreateVehicle("sedan", 4.5f, 1.85f);
            var drv = CreateDriver("normal");
            var zoneCfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            zoneCfg.ZoneId = "test_cuadra";
            zoneCfg.VehiclePool = new[] { veh };
            zoneCfg.DriverPool = new[] { drv };

            var spawned = new List<CarAIController>();
            try
            {
                zoneGo.transform.position = new Vector3(5000f, 500f, 5000f);
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(zoneCfg, zoneGo.transform, 30f, new List<CurbSegmentDef>());

                var spawner = spawnerGo.AddComponent<TrafficSpawner>();
                spawner.ConfigureForSetup(zone);
                spawner.ConfigureLimits(4f, maxWaiting: 3, maxActive: 8);

                var car1 = spawner.SpawnRandomCar();
                Assert.IsNotNull(car1);
                spawned.Add(car1);
                for (int i = 0; i < 80; i++) car1.TickMovement(0.05f);
                Assert.AreEqual(CarState.WaitingForSpot, car1.State);

                var car2 = spawner.SpawnRandomCar();
                Assert.IsNotNull(car2);
                spawned.Add(car2);
                for (int i = 0; i < 80; i++) car2.TickMovement(0.05f);
                Assert.AreEqual(CarState.WaitingForSpot, car2.State);

                // El primer auto se estaciona -> queda solo car2 esperando
                var spot = zone.CurbSolver.EvaluateSpot(22f, veh.LengthMeters);
                Assert.IsTrue(spot.Fits);
                Assert.IsTrue(car1.AssignParkingSpot(spot));

                // Al spawnear car3, antes recibía waitQueueIndex=1 igual que car2 y se montaba encima
                var car3 = spawner.SpawnRandomCar();
                Assert.IsNotNull(car3);
                spawned.Add(car3);

                // Avanzamos ambos autos en la cola
                for (int i = 0; i < 120; i++)
                {
                    spawner.RefreshWaitingQueuePositions();
                    car2.TickMovement(0.05f);
                    car3.TickMovement(0.05f);
                }

                float targetDist = Vector3.Distance(car2.WaitTargetPosition, car3.WaitTargetPosition);
                float actualDist = Vector3.Distance(car2.transform.position, car3.transform.position);
                float minExpected = veh.LengthMeters + CarAIController.MinQueueBumperGapMeters - 0.25f;

                Assert.GreaterOrEqual(targetDist, minExpected,
                    $"Wait targets must not overlap (targetDist={targetDist:F2}m, minExpected={minExpected:F2}m).");
                Assert.GreaterOrEqual(actualDist, veh.LengthMeters + 1.0f,
                    $"Actual car positions must not overlap (actualDist={actualDist:F2}m).");
            }
            finally
            {
                for (int i = 0; i < spawned.Count; i++)
                {
                    if (spawned[i] != null) Object.DestroyImmediate(spawned[i].gameObject);
                }
                Object.DestroyImmediate(spawnerGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(zoneCfg);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void TrafficSpawner_ThreeSUVsInQueue_KeepSafeBumperSpacingWithoutOverlap()
        {
            var zoneGo = new GameObject("TestZone");
            var spawnerGo = new GameObject("TestSpawner");
            var suv = CreateVehicle("suv", 5.3f, 2.05f);
            var drv = CreateDriver("normal");
            var zoneCfg = ScriptableObject.CreateInstance<StreetZoneConfigSO>();
            zoneCfg.ZoneId = "test_event_cuadra";
            zoneCfg.VehiclePool = new[] { suv };
            zoneCfg.DriverPool = new[] { drv };

            var spawned = new List<CarAIController>();
            try
            {
                zoneGo.transform.position = new Vector3(5000f, 500f, 5000f);
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(zoneCfg, zoneGo.transform, 30f, new List<CurbSegmentDef>());

                var spawner = spawnerGo.AddComponent<TrafficSpawner>();
                spawner.ConfigureForSetup(zone);
                spawner.ConfigureLimits(4f, maxWaiting: 3, maxActive: 8);

                for (int c = 0; c < 3; c++)
                {
                    var car = spawner.SpawnRandomCar();
                    Assert.IsNotNull(car, $"SUV #{c + 1} should fit in 30m curb queue.");
                    spawned.Add(car);
                    for (int step = 0; step < 100; step++)
                    {
                        spawner.RefreshWaitingQueuePositions();
                        for (int k = 0; k < spawned.Count; k++) spawned[k].TickMovement(0.05f);
                    }
                }

                float minRequired = suv.LengthMeters + CarAIController.MinQueueBumperGapMeters - 0.3f;
                for (int i = 0; i < spawned.Count; i++)
                {
                    for (int j = i + 1; j < spawned.Count; j++)
                    {
                        float dist = Vector3.Distance(spawned[i].transform.position, spawned[j].transform.position);
                        Assert.GreaterOrEqual(dist, minRequired,
                            $"SUV {i} and SUV {j} are too close or overlapping (dist={dist:F2}m, min={minRequired:F2}m).");
                    }
                }
            }
            finally
            {
                for (int i = 0; i < spawned.Count; i++)
                {
                    if (spawned[i] != null) Object.DestroyImmediate(spawned[i].gameObject);
                }
                Object.DestroyImmediate(spawnerGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(zoneCfg);
                Object.DestroyImmediate(suv);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void CarAIController_ApproachingCar_BrakesBehindStoppedCarAhead()
        {
            var zoneGo = new GameObject("TestZone");
            var car1Go = new GameObject("FrontCar");
            var car2Go = new GameObject("RearCar");
            var veh = CreateVehicle("sedan", 4.5f, 1.85f);
            var drv = CreateDriver("normal");

            try
            {
                zoneGo.transform.position = new Vector3(5000f, 500f, 5000f);
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 30f, new List<CurbSegmentDef>());

                var car1 = car1Go.AddComponent<CarAIController>();
                var car2 = car2Go.AddComponent<CarAIController>();
                var peers = new List<CarAIController> { car1, car2 };
                car1.SetPeerCarsProvider(peers);
                car2.SetPeerCarsProvider(peers);

                car1.Initialize(zone, veh, drv, waitQueueIndex: 0);
                car1.SetWaitTargetMeters(14f);
                car1.SetInitialSpawnMeters(14f);
                car1.ForceWaitingForSpotForTest();

                // Car2 intenta avanzar más allá de car1 (target=20m) empezando detrás (z=2m)
                car2.Initialize(zone, veh, drv, waitQueueIndex: 0);
                car2.SetWaitTargetMeters(20f);
                car2.SetInitialSpawnMeters(2f);

                for (int i = 0; i < 120; i++)
                {
                    car2.TickMovement(0.05f);
                }

                float z1 = car1.GetCurrentCurbMetersUnclamped();
                float z2 = car2.GetCurrentCurbMetersUnclamped();
                Assert.Less(z2, z1, "Rear car must stay behind front car.");
                Assert.GreaterOrEqual(z1 - z2, veh.LengthMeters + CarAIController.ApproachStopBumperGapMeters - 0.35f,
                    $"Rear car must stop with bumper clearance (z1={z1:F2}, z2={z2:F2}).");
            }
            finally
            {
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        [Test]
        public void VehicleHitboxUtility_OrientedBoxCheck_DetectsBumperContactAtFullLength()
        {
            var car1Go = new GameObject("MoverSedan");
            var car2Go = new GameObject("BlockerSedan");
            var veh = CreateVehicle("sedan", 4.5f, 1.85f);
            var drv = CreateDriver("normal");

            try
            {
                var car1 = car1Go.AddComponent<CarAIController>();
                var car2 = car2Go.AddComponent<CarAIController>();
                car1.Initialize(null, veh, drv);
                car2.Initialize(null, veh, drv);

                Vector3 origin = new Vector3(5000f, 500f, 5000f);
                car1Go.transform.position = origin;
                car1Go.transform.rotation = Quaternion.identity;

                // Dos sedanes de 4.5m de largo -> paragolpes a 2.25m del centro -> tocan a 4.5m entre centros.
                // Colocamos el bloqueador a 5.0m (0.5m de luz entre paragolpes).
                car2Go.transform.position = origin + new Vector3(0f, 0f, 5.0f);
                car2Go.transform.rotation = Quaternion.identity;
                Physics.SyncTransforms();

                // Mover 0.15m hacia adelante (queda 0.35m de luz) -> permitido
                bool smallMoveBlocked = VehicleHitboxUtility.IsMoveBlockedByWorld(
                    car1,
                    car1Go.transform.position,
                    car1Go.transform.rotation,
                    origin + new Vector3(0f, 0f, 0.15f),
                    car1Go.transform.rotation,
                    ~0);
                Assert.IsFalse(smallMoveBlocked, "Small move with bumper clearance should not be blocked.");

                // Mover 0.70m hacia adelante (centros a 4.3m < 4.5m) -> DEBE bloquear por hitbox de paragolpes
                bool overlapMoveBlocked = VehicleHitboxUtility.IsMoveBlockedByWorld(
                    car1,
                    car1Go.transform.position,
                    car1Go.transform.rotation,
                    origin + new Vector3(0f, 0f, 0.70f),
                    car1Go.transform.rotation,
                    ~0);
                Assert.IsTrue(overlapMoveBlocked, "Move causing bumper penetration must be blocked by oriented hitbox.");
            }
            finally
            {
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }
    }
}
