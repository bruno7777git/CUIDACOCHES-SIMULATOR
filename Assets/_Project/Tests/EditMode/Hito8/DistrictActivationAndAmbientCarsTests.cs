using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Hito8
{
    public class DistrictActivationAndAmbientCarsTests
    {
        [Test]
        public void DistrictActivation_UsesHysteresisBand_PreventingThrashing()
        {
            Assert.IsTrue(DistrictActivationEvaluator.ShouldBeActive(false, 94f));
            Assert.IsFalse(DistrictActivationEvaluator.ShouldBeActive(false, 96f));
            Assert.IsTrue(DistrictActivationEvaluator.ShouldBeActive(true, 100f));
            Assert.IsTrue(DistrictActivationEvaluator.ShouldBeActive(true, 108f));
            Assert.IsFalse(DistrictActivationEvaluator.ShouldBeActive(true, 109f));
            Assert.IsFalse(DistrictActivationEvaluator.ShouldBeActive(false, 109f));
        }

        [Test]
        public void AmbientParkedCar_PausedWhenBeingLootedOrAttacked()
        {
            var spawnerGo = new GameObject("AmbientSpawner");
            var carGo = new GameObject("AmbientCar");
            try
            {
                var spawner = spawnerGo.AddComponent<AmbientParkedCarSpawner>();
                var car = carGo.AddComponent<CarAIController>();
                car.MarkAmbientParked();

                Assert.IsTrue(spawner.CanDespawn(car));
                car.IsBeingLooted = true;
                Assert.IsFalse(spawner.CanDespawn(car));
                car.IsBeingLooted = false;
                car.IsUnderTheftAttack = true;
                Assert.IsFalse(spawner.CanDespawn(car));
                car.IsUnderTheftAttack = false;
                Assert.IsTrue(spawner.CanDespawn(car));
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(spawnerGo);
            }
        }

        [Test]
        public void AmbientParkedCar_DoesNotConsumeActiveCurbSlots()
        {
            var spawnerGo = new GameObject("AmbientSpawner");
            var zoneGo = new GameObject("StreetZoneTest");
            var slotGo = new GameObject("AmbientSlot");
            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                var spawner = spawnerGo.AddComponent<AmbientParkedCarSpawner>();
                slotGo.transform.position = new Vector3(8f, 0f, 5f);

                var car = spawner.SpawnAmbientAtSlot(slotGo.transform);
                Assert.IsNotNull(car);
                Assert.IsTrue(car.IsAmbient);
                Assert.AreEqual(slotGo.transform.position, car.transform.position);

                var spot = zone.CurbSolver.EvaluateSpot(18f, 4f);
                Assert.IsTrue(spot.Fits, "El auto ambiental no debe ocupar el CurbSpaceSolver de la cuadra");
                Assert.IsTrue(zone.CurbSolver.TryReserveSpot("player_car", 16f, 20f));
            }
            finally
            {
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(slotGo);
                Object.DestroyImmediate(spawnerGo);
            }
        }

        [Test]
        public void AmbientParkedCar_TimerPausesWhileBeingLooted()
        {
            var spawnerGo = new GameObject("AmbientSpawnerPause");
            var slotGo = new GameObject("AmbientSlotPause");
            try
            {
                var spawner = spawnerGo.AddComponent<AmbientParkedCarSpawner>();
                spawner.Configure("urbano", new[] { slotGo.transform }, null, null, 10f);
                var car = spawner.SpawnAmbientAtSlot(slotGo.transform);
                Assert.IsNotNull(car);
                Assert.AreEqual(1, spawner.SpawnedCount);

                car.IsBeingLooted = true;
                spawner.TickAmbient(20f);
                Assert.AreEqual(1, spawner.SpawnedCount);

                car.IsBeingLooted = false;
                spawner.TickAmbient(4f);
                Assert.AreEqual(1, spawner.SpawnedCount);
                spawner.TickAmbient(7f);
                Assert.AreEqual(0, spawner.SpawnedCount);
            }
            finally
            {
                Object.DestroyImmediate(slotGo);
                Object.DestroyImmediate(spawnerGo);
            }
        }

        [Test]
        public void AmbientParkedCar_TargetCountStaysWithin2To4ForEveryBarrio()
        {
            var spawnerGo = new GameObject("AmbientSpawner");
            try
            {
                var spawner = spawnerGo.AddComponent<AmbientParkedCarSpawner>();
                foreach (var id in new[] { "urbano", "estadio", "peligroso", "ricos" })
                {
                    int count = spawner.TargetAmbientCountForBarrio(id);
                    Assert.GreaterOrEqual(count, 2);
                    Assert.LessOrEqual(count, 4);
                }
                Assert.AreEqual(4, spawner.TargetAmbientCountForBarrio("peligroso"));
                Assert.AreEqual(2, spawner.TargetAmbientCountForBarrio("urbano"));
            }
            finally
            {
                Object.DestroyImmediate(spawnerGo);
            }
        }
    }
}
