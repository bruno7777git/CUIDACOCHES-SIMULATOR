using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Fase4
{
    public class Hito22RoadGraphTests
    {
        [Test]
        public void RoadWaypointNode_PickNextNode_ReturnsConnectedNode()
        {
            var goA = new GameObject("NodeA");
            var goB = new GameObject("NodeB");
            try
            {
                var nodeA = goA.AddComponent<RoadWaypointNode>();
                var nodeB = goB.AddComponent<RoadWaypointNode>();
                nodeA.Configure("A", 9f);
                nodeB.Configure("B", 9f);
                nodeA.AddNextNode(nodeB);

                Assert.AreEqual(1, nodeA.NextNodes.Count);
                Assert.AreSame(nodeB, nodeA.PickNextNode());
                Assert.IsTrue(nodeA.CanProceed());
            }
            finally
            {
                Object.DestroyImmediate(goA);
                Object.DestroyImmediate(goB);
            }
        }

        [Test]
        public void RoadTrafficAgent_AdvancesAlongNodesAndReachesNextWaypoint()
        {
            var goA = new GameObject("NodeA");
            var goB = new GameObject("NodeB");
            var goC = new GameObject("NodeC");
            var carGo = new GameObject("TestCar");
            try
            {
                goA.transform.position = Vector3.zero;
                goB.transform.position = new Vector3(0f, 0f, 10f);
                goC.transform.position = new Vector3(10f, 0f, 10f);

                var nodeA = goA.AddComponent<RoadWaypointNode>();
                var nodeB = goB.AddComponent<RoadWaypointNode>();
                var nodeC = goC.AddComponent<RoadWaypointNode>();
                nodeA.Configure("A", 10f);
                nodeB.Configure("B", 10f);
                nodeC.Configure("C", 10f);
                nodeA.AddNextNode(nodeB);
                nodeB.AddNextNode(nodeC);

                var agent = carGo.AddComponent<RoadTrafficAgent>();
                agent.Initialize(nodeA, 6f);

                for (int i = 0; i < 60; i++)
                {
                    agent.TickMovement(0.05f);
                }

                Assert.Greater(carGo.transform.position.z, 7.5f, "Agent should advance forward along the road graph.");
                Assert.Greater(carGo.transform.position.x, 7.5f, "Agent should turn smoothly at NodeB and drive toward NodeC.");
                Assert.AreSame(nodeC, agent.CurrentNode, "Agent should reach NodeC along the chain.");
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(goA);
                Object.DestroyImmediate(goB);
                Object.DestroyImmediate(goC);
            }
        }

        [Test]
        public void RoadTrafficAgent_BrakesBehindStoppedCarAheadInSameLane()
        {
            var goA = new GameObject("NodeA");
            var goB = new GameObject("NodeB");
            var leadGo = new GameObject("LeadCar");
            var rearGo = new GameObject("RearCar");
            try
            {
                goA.transform.position = Vector3.zero;
                goB.transform.position = new Vector3(0f, 0f, 40f);

                var nodeA = goA.AddComponent<RoadWaypointNode>();
                var nodeB = goB.AddComponent<RoadWaypointNode>();
                nodeA.Configure("A", 10f);
                nodeB.Configure("B", 10f);
                nodeA.AddNextNode(nodeB);

                var lead = leadGo.AddComponent<RoadTrafficAgent>();
                var rear = rearGo.AddComponent<RoadTrafficAgent>();
                var peers = new System.Collections.Generic.List<RoadTrafficAgent> { lead, rear };

                lead.Initialize(nodeA, 0f, peers);
                leadGo.transform.position = new Vector3(0f, 0f, 5f);

                rear.Initialize(nodeA, 8f, peers);
                rearGo.transform.position = Vector3.zero;

                for (int i = 0; i < 30; i++)
                {
                    rear.TickMovement(0.05f);
                }

                Assert.Less(rear.CurrentSpeed, 0.5f, "Rear car should brake cleanly behind lead car.");
                Assert.Less(rearGo.transform.position.z, leadGo.transform.position.z - 1.5f, "Rear car must not overlap lead car.");
            }
            finally
            {
                Object.DestroyImmediate(rearGo);
                Object.DestroyImmediate(leadGo);
                Object.DestroyImmediate(goA);
                Object.DestroyImmediate(goB);
            }
        }
    }
}
