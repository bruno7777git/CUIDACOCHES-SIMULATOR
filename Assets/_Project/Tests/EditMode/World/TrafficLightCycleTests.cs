using NUnit.Framework;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.World
{
    public class TrafficLightCycleTests
    {
        [Test]
        public void Cycle_TransitionsRedToGreenToYellowToRed_WithAccurateRemainingTime()
        {
            var cycle = new TrafficLightCycle(redSeconds: 13f, greenSeconds: 10f, yellowSeconds: 3f);
            Assert.AreEqual(TrafficLightPhase.Red, cycle.Phase);
            Assert.AreEqual(13f, cycle.RemainingSeconds, 0.001f);

            // Large dt crossing Red -> Green
            Assert.IsTrue(cycle.Tick(14f));
            Assert.AreEqual(TrafficLightPhase.Green, cycle.Phase);
            Assert.AreEqual(9f, cycle.RemainingSeconds, 0.001f);

            // Green -> Yellow
            Assert.IsTrue(cycle.Tick(9.5f));
            Assert.AreEqual(TrafficLightPhase.Yellow, cycle.Phase);
            Assert.AreEqual(2.5f, cycle.RemainingSeconds, 0.001f);

            // Yellow -> Red
            Assert.IsTrue(cycle.Tick(2.5f));
            Assert.AreEqual(TrafficLightPhase.Red, cycle.Phase);
            Assert.AreEqual(13f, cycle.RemainingSeconds, 0.001f);
        }

        [Test]
        public void Cycle_DoesNotReportChange_WithinSamePhase()
        {
            var cycle = new TrafficLightCycle(13f, 10f, 3f);
            Assert.IsFalse(cycle.Tick(5f));
            Assert.AreEqual(TrafficLightPhase.Red, cycle.Phase);
            Assert.AreEqual(8f, cycle.RemainingSeconds, 0.001f);
        }
    }
}
