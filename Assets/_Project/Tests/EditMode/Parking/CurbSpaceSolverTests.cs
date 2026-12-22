using System.Collections.Generic;
using NUnit.Framework;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class CurbSpaceSolverTests
    {
        [Test]
        public void EvaluateSpot_FitsCompactButRejectsSuvInTightGap()
        {
            var solver = new CurbSpaceSolver(30f, new List<CurbSegmentDef>());
            Assert.IsTrue(solver.TryReserveSpot("car_a", 0f, 5f));
            solver.ConfirmParked("car_a", 0f, 5f);
            Assert.IsTrue(solver.TryReserveSpot("car_b", 9.6f, 14.6f));
            solver.ConfirmParked("car_b", 9.6f, 14.6f);

            // Hueco libre = 4.6m (entre 5.0 y 9.6)
            Assert.IsTrue(solver.EvaluateSpot(7.3f, 3.8f).Fits);
            Assert.IsFalse(solver.EvaluateSpot(7.3f, 5.2f).Fits);
        }

        [Test]
        public void TryReserveSpot_RejectsSecondCarTargetingAlreadyReservedInterval()
        {
            var solver = new CurbSpaceSolver(25f, new List<CurbSegmentDef>());
            Assert.IsTrue(solver.TryReserveSpot("car_1", 10f, 14.5f));
            Assert.IsFalse(solver.TryReserveSpot("car_2", 11f, 15.5f));
        }

        [Test]
        public void EvaluateSpot_OnDrivewayOrNoParking_MarksIllegalZone()
        {
            var zones = new List<CurbSegmentDef>
            {
                new CurbSegmentDef(8f, 12f, CurbZoneType.Driveway),
                new CurbSegmentDef(20f, 25f, CurbZoneType.NoParking)
            };
            var solver = new CurbSpaceSolver(30f, zones);

            var drivewayRes = solver.EvaluateSpot(10f, 4f);
            Assert.IsTrue(drivewayRes.Fits);
            Assert.IsTrue(drivewayRes.IsIllegalZone);
            Assert.AreEqual(CurbZoneType.Driveway, drivewayRes.ZoneType);

            var noParkRes = solver.EvaluateSpot(22.5f, 4f);
            Assert.IsTrue(noParkRes.Fits);
            Assert.IsTrue(noParkRes.IsIllegalZone);
            Assert.AreEqual(CurbZoneType.NoParking, noParkRes.ZoneType);
        }

        [Test]
        public void ComputeRearGapMeters_UsesParkedCarBehind_OrSilhouetteRearLimitWhenEmpty()
        {
            var solver = new CurbSpaceSolver(30f, new List<CurbSegmentDef>());
            Assert.AreEqual(0.25f, solver.ComputeRearGapMeters("car_1", 10.25f, 10.0f), 0.001f);

            solver.TryReserveSpot("car_back", 5.0f, 9.5f);
            solver.ConfirmParked("car_back", 5.0f, 9.5f);
            Assert.AreEqual(0.30f, solver.ComputeRearGapMeters("car_1", 9.80f, 10.0f), 0.001f);
        }

        [Test]
        public void ReleaseCar_FreesReservedAndParkedIntervals_AndRejectsInvalidVehicleLength()
        {
            var solver = new CurbSpaceSolver(20f, new List<CurbSegmentDef>());
            Assert.IsFalse(solver.EvaluateSpot(5f, 0f).Fits);
            Assert.IsFalse(solver.EvaluateSpot(5f, -2f).Fits);

            Assert.IsTrue(solver.TryReserveSpot("car_1", 4f, 8f));
            Assert.IsTrue(solver.ReleaseCar("car_1"));
            Assert.IsTrue(solver.TryReserveSpot("car_2", 4f, 8f));
        }
    }
}
