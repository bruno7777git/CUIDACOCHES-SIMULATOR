using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class WindshieldDirtGridTests
    {
        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void CleanAt_RaisesCleanRatio_AndMarksCompleteAt80Percent()
        {
            var grid = new WindshieldDirtGrid(cols: 8, rows: 4, initialDirt: 1f);
            Assert.AreEqual(0f, grid.CleanRatio, 0.001f);
            Assert.IsFalse(grid.IsCleanComplete);

            // Scrub systematically across the windshield
            for (int r = 0; r < 4; r++)
            {
                for (int c = 0; c < 8; c++)
                {
                    float u = (c + 0.5f) / 8f;
                    float v = (r + 0.5f) / 4f;
                    grid.CleanAt(u, v, radius: 0.2f, strength: 1f);
                }
            }

            Assert.GreaterOrEqual(grid.CleanRatio, 0.80f);
            Assert.IsTrue(grid.IsCleanComplete);
        }

        [Test]
        public void WindshieldCleaner_ExitsCleanlyOnGreenLight_RestoringPlayerControl()
        {
            var playerGo = new GameObject("Player");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var carGo = new GameObject("TrafficCar");
            var cleanerGo = new GameObject("Cleaner");

            try
            {
                var cleaner = cleanerGo.AddComponent<WindshieldCleaner>();
                cleaner.ConfigureRuntime(fps, new WalletSystem(), null);
                var zone = carGo.AddComponent<WindshieldZone>();
                zone.Configure(id: "traffic_1", isAtTrafficLight: true, tipAmount: 15, dirtRenderer: null);

                cleaner.BeginCleaning(zone);
                Assert.IsTrue(cleaner.IsCleaning);
                Assert.IsFalse(fps.enabled);

                // Traffic light turns Green -> must abort cleanly and unlock FPS (Review Focus #2)
                EventBus.Publish(new TrafficLightChangedEvent("corner_main", TrafficLightPhase.Green, 10f));
                Assert.IsFalse(cleaner.IsCleaning);
                Assert.IsTrue(fps.enabled);
                Assert.IsFalse(fps.IsMovementLocked);
            }
            finally
            {
                Object.DestroyImmediate(cleanerGo);
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(playerGo);
            }
        }
    }
}
