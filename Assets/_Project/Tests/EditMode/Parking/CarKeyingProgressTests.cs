using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class CarKeyingProgressTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void ReleasingBeforeHoldDuration_ResetsProgressWithoutCompleting()
        {
            var keying = new CarKeyingProgress(requiredHoldSeconds: 2.5f);

            Assert.IsFalse(keying.Tick(held: true, 2.4f));
            Assert.Greater(keying.Progress01, 0.9f);
            Assert.IsFalse(keying.IsComplete);

            // Release resets cleanly to 0 (Review Focus #4)
            Assert.IsFalse(keying.Tick(held: false, 0.05f));
            Assert.AreEqual(0f, keying.Progress01, 0.001f);
            Assert.IsFalse(keying.IsComplete);

            // Full 2.5s continuous hold completes
            Assert.IsTrue(keying.Tick(held: true, 2.5f));
            Assert.IsTrue(keying.IsComplete);
        }

        [Test]
        public void CarKeyingInteractable_EmitsCrimeAndScratchedEventsOnce_OnlyOnFullHold()
        {
            var carGo = new GameObject("Car");
            var decalGo = new GameObject("ScratchDecal");
            decalGo.transform.SetParent(carGo.transform);

            int crimeCount = 0;
            CrimeCommittedEvent lastCrime = default;
            int scratchCount = 0;
            EventBus.Subscribe<CrimeCommittedEvent>(e => { crimeCount++; lastCrime = e; });
            EventBus.Subscribe<CarScratchedEvent>(_ => scratchCount++);

            try
            {
                var car = carGo.AddComponent<CarAIController>();
                var keyable = carGo.AddComponent<CarKeyingInteractable>();
                keyable.Configure(car, decalGo);

                // Partial hold then release -> zero events
                keyable.TickHold(held: true, 1.5f);
                keyable.TickHold(held: false, 0.1f);
                Assert.AreEqual(0, crimeCount);
                Assert.AreEqual(0, scratchCount);
                Assert.IsFalse(decalGo.activeSelf);

                // Complete hold -> decal on + events emitted once
                keyable.TickHold(held: true, 2.6f);
                Assert.AreEqual(1, crimeCount);
                Assert.AreEqual(CrimeType.Vandalism, lastCrime.CrimeType);
                Assert.IsFalse(lastCrime.CulpritMasked);
                Assert.AreEqual(1, scratchCount);
                Assert.IsTrue(decalGo.activeSelf);
                Assert.IsTrue(car.IsScratched);

                // Further hold does not duplicate events
                keyable.TickHold(held: true, 3.0f);
                Assert.AreEqual(1, crimeCount);
                Assert.AreEqual(1, scratchCount);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
            }
        }
    }
}
