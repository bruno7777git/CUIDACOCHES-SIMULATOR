using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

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

        [Test]
        public void RoadTrafficAgent_EnablesWindshieldCleaningWhenStoppedAtRedLight_AndQueuedBehind()
        {
            var lightGo = new GameObject("TL_Red");
            var startGo = new GameObject("Node_Start");
            var stopGo = new GameObject("Node_Stop");
            var car1Go = new GameObject("FlowCar_1");
            var car2Go = new GameObject("FlowCar_2");
            try
            {
                var light = lightGo.AddComponent<TrafficLightIntersection>();
                // Awake initializes _cycle to Red; invoke via ConfigureForSetup
                light.ConfigureForSetup("test_tl", null, null, null, null, null, null, null);
                Assert.AreEqual(TrafficLightPhase.Red, light.CurrentPhase);

                startGo.transform.position = new Vector3(0f, 0f, 0f);
                stopGo.transform.position = new Vector3(0f, 0f, 6f);
                var startNode = startGo.AddComponent<RoadWaypointNode>();
                var stopNode = stopGo.AddComponent<RoadWaypointNode>();
                startNode.Configure("start", 8f, stopLine: false);
                stopNode.Configure("stop", 8f, stopLine: true, roundabout: false, light: light);
                startNode.AddNextNode(stopNode);

                var ws1Go = new GameObject("Windshield");
                ws1Go.transform.SetParent(car1Go.transform, false);
                var ws1 = ws1Go.AddComponent<WindshieldZone>();
                var agent1 = car1Go.AddComponent<RoadTrafficAgent>();

                var ws2Go = new GameObject("Windshield");
                ws2Go.transform.SetParent(car2Go.transform, false);
                var ws2 = ws2Go.AddComponent<WindshieldZone>();
                var agent2 = car2Go.AddComponent<RoadTrafficAgent>();

                var peers = new System.Collections.Generic.List<RoadTrafficAgent> { agent1, agent2 };
                agent1.Initialize(startNode, 4f, peers);
                agent2.Initialize(startNode, 4f, peers);
                car1Go.transform.position = new Vector3(0f, 0.02f, 3.5f);
                car2Go.transform.position = new Vector3(0f, 0.02f, -1.5f);

                Assert.IsFalse(ws1.CanInteract, "En movimiento no debe habilitar limpieza.");

                for (int i = 0; i < 40; i++)
                {
                    agent1.TickMovement(0.05f);
                    agent2.TickMovement(0.05f);
                }

                Assert.IsTrue(agent1.IsStoppedAtTrafficLight, "El primer auto frenado en rojo debe marcarse detenido en semáforo.");
                Assert.IsTrue(ws1.CanInteract, "El parabrisas del auto frenado en rojo debe ser interactuable.");
                Assert.IsTrue(agent2.IsStoppedAtTrafficLight, "El segundo auto en cola detrás del rojo también debe habilitar limpieza.");
                Assert.IsTrue(ws2.CanInteract, "El parabrisas del auto en cola detrás del rojo debe ser interactuable.");
            }
            finally
            {
                Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(stopGo);
                Object.DestroyImmediate(startGo);
                Object.DestroyImmediate(lightGo);
            }
        }
    }
}
