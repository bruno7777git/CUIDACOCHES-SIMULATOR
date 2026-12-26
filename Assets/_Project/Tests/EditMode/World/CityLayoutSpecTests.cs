using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.World
{
    public class CityLayoutSpecTests
    {
        private const float Epsilon = 0.001f;

        private static bool RectsStrictlyOverlap(Rect a, Rect b)
        {
            return a.xMin < b.xMax - Epsilon
                && a.xMax > b.xMin + Epsilon
                && a.yMin < b.yMax - Epsilon
                && a.yMax > b.yMin + Epsilon;
        }

        [Test]
        public void Blocks_DoNotOverlapAvenuesInternalStreetsOrRing()
        {
            var blocks = CityLayoutSpec.GetAllBlocks();
            var roads = CityLayoutSpec.GetAllRoads();

            Assert.GreaterOrEqual(blocks.Count, 18, "Expected all 4 quadrants' blocks including P_NE and Estadio.");
            Assert.IsTrue(blocks.Any(b => b.Name == "P_NE"), "Block P_NE must be defined (no empty lot next to roundabout).");
            Assert.IsTrue(blocks.Any(b => b.Name == "P_SW" && Mathf.Approximately(b.WidthX, 33.5f) && Mathf.Approximately(b.DepthZ, 39.0f)),
                "Block P_SW must measure exactly 33.5 x 39.0 m for Garito + Reducidor.");

            foreach (var block in blocks)
            {
                Rect bRect = block.BoundsXZ;
                foreach (var road in roads)
                {
                    // La Dársena VIP está tallada intencionalmente dentro del lote de R_NC.
                    if (road.Kind == RoadKind.VipBay && block.Name == "R_NC") continue;

                    Assert.IsFalse(
                        RectsStrictlyOverlap(bRect, road.BoundsXZ),
                        $"Block '{block.Name}' ({bRect}) overlaps road '{road.Name}' ({road.BoundsXZ}).");
                }
            }
        }

        [Test]
        public void StreetZones_AreAllNineStraightInsideTheirRoadWithoutCrossingCorners()
        {
            var zones = CityLayoutSpec.GetAllStreetZones();
            Assert.AreEqual(9, zones.Count, "Expected exactly 9 StreetZone specs.");

            foreach (var z in zones)
            {
                Assert.IsTrue(CityLayoutSpec.TryGetRoad(z.RoadName, out var road),
                    $"StreetZone '{z.ZoneId}' references unknown road '{z.RoadName}'.");

                Vector3 start = z.CurbOriginPos;
                Vector3 end = z.EndPos;
                float minX = Mathf.Min(start.x, end.x);
                float maxX = Mathf.Max(start.x, end.x);
                float minZ = Mathf.Min(start.z, end.z);
                float maxZ = Mathf.Max(start.z, end.z);

                Assert.GreaterOrEqual(minX, road.MinX - Epsilon, $"Zone '{z.ZoneId}' exits road '{road.Name}' west edge.");
                Assert.LessOrEqual(maxX, road.MaxX + Epsilon, $"Zone '{z.ZoneId}' exits road '{road.Name}' east edge.");
                Assert.GreaterOrEqual(minZ, road.MinZ - Epsilon, $"Zone '{z.ZoneId}' exits road '{road.Name}' south edge.");
                Assert.LessOrEqual(maxZ, road.MaxZ + Epsilon, $"Zone '{z.ZoneId}' exits road '{road.Name}' north edge.");

                // Verificar que ninguno de los extremos pise la rotonda central (R = 15.0 m)
                Assert.Greater(new Vector2(start.x, start.z).magnitude, CityLayoutSpec.RoundaboutOuterRadius,
                    $"Zone '{z.ZoneId}' start enters central roundabout.");
                Assert.Greater(new Vector2(end.x, end.z).magnitude, CityLayoutSpec.RoundaboutOuterRadius,
                    $"Zone '{z.ZoneId}' end enters central roundabout.");

                // Verificar que el carril de espera también caiga dentro del asfalto
                Vector3 waitMid = z.CurbMetersToWorld(z.CurbLengthMeters * 0.5f, z.LaneOffsetX);
                Assert.IsTrue(
                    waitMid.x >= road.MinX && waitMid.x <= road.MaxX && waitMid.z >= road.MinZ && waitMid.z <= road.MaxZ,
                    $"Zone '{z.ZoneId}' waiting lane midpoint {waitMid} falls outside road '{road.Name}'.");
            }
        }

        [Test]
        public void ParkingMargin_StandardSedanMeetsMinimumCurbClearance()
        {
            float aveMargin = CityLayoutSpec.GetCurbMarginMeters(CityLayoutSpec.StandardSedanWidth, isInternalStreet: false);
            float intMargin = CityLayoutSpec.GetCurbMarginMeters(CityLayoutSpec.StandardSedanWidth, isInternalStreet: true);

            Assert.GreaterOrEqual(aveMargin, CityLayoutSpec.MinCurbMarginMeters,
                $"Avenue curb margin ({aveMargin:F3} m) must be >= {CityLayoutSpec.MinCurbMarginMeters} m.");
            Assert.GreaterOrEqual(intMargin, CityLayoutSpec.MinCurbMarginMeters,
                $"Internal street curb margin ({intMargin:F3} m) must be >= {CityLayoutSpec.MinCurbMarginMeters} m.");
        }

        [Test]
        public void CurbSegmentDefs_StayWithinBoundsAndLeaveAtLeast14MetersLegal()
        {
            var zones = CityLayoutSpec.GetAllStreetZones();
            foreach (var z in zones)
            {
                float nonLegalLength = 0f;
                foreach (var seg in z.SpecialZones)
                {
                    Assert.GreaterOrEqual(seg.StartMeters, 0f, $"Zone '{z.ZoneId}' segment starts before 0.");
                    Assert.LessOrEqual(seg.EndMeters, z.CurbLengthMeters, $"Zone '{z.ZoneId}' segment ends beyond curb length.");
                    Assert.Greater(seg.EndMeters, seg.StartMeters, $"Zone '{z.ZoneId}' segment has non-positive length.");

                    if (seg.ZoneType == CurbZoneType.NoParking || seg.ZoneType == CurbZoneType.Driveway)
                    {
                        nonLegalLength += (seg.EndMeters - seg.StartMeters);
                    }
                }

                float legalLength = z.CurbLengthMeters - nonLegalLength;
                Assert.GreaterOrEqual(legalLength, 14.0f,
                    $"Zone '{z.ZoneId}' leaves only {legalLength:F1} m legal curb (must be >= 14.0 m).");
            }
        }

        [Test]
        public void DistrictCenters_Cuadra1IsWithin40MetersOfComercial()
        {
            var districts = CityLayoutSpec.GetAllDistricts();
            Assert.AreEqual(4, districts.Count);
            var comercial = districts.First(d => d.NeighborhoodId == "urbano");
            Assert.AreEqual(new Vector3(-50.25f, 0f, 49.5f), comercial.Center);
            Assert.IsTrue(CityLayoutSpec.TryGetStreetZone("cuadra_1", out var cuadra1));

            float dist = Vector3.Distance(cuadra1.MidPos, comercial.Center);
            Assert.Less(dist, 40.0f, $"cuadra_1 must be < 40 m from Comercial district center (got {dist:F2} m).");
        }

        [Test]
        public void TrafficSpawner_ComputeBaseIntervalFromRate_ClampsCorrectly()
        {
            Assert.AreEqual(5.0f, TrafficSpawner.ComputeBaseIntervalFromRate(12f), 0.001f);
            Assert.AreEqual(6.0f, TrafficSpawner.ComputeBaseIntervalFromRate(10f), 0.001f);
            Assert.AreEqual(60f / 14f, TrafficSpawner.ComputeBaseIntervalFromRate(14f), 0.001f);
            Assert.AreEqual(2.5f, TrafficSpawner.ComputeBaseIntervalFromRate(60f), 0.001f);
            Assert.AreEqual(8.0f, TrafficSpawner.ComputeBaseIntervalFromRate(2f), 0.001f);
            Assert.AreEqual(4.5f, TrafficSpawner.ComputeBaseIntervalFromRate(0f), 0.001f);
        }

        [Test]
        public void CarAIController_WaitQueueOffset_ClampsWithinStraightCurb()
        {
            Assert.AreEqual(14.0f, CarAIController.ComputeWaitQueueOffsetMeters(30f, 0), 0.001f);
            Assert.AreEqual(7.5f, CarAIController.ComputeWaitQueueOffsetMeters(30f, 1), 0.001f);
            Assert.AreEqual(3.0f, CarAIController.ComputeWaitQueueOffsetMeters(30f, 2), 0.001f);
            Assert.AreEqual(3.0f, CarAIController.ComputeWaitQueueOffsetMeters(30f, 5), 0.001f);
            Assert.AreEqual(10.0f, CarAIController.ComputeWaitQueueOffsetMeters(14f, 0), 0.001f);
            Assert.AreEqual(3.0f, CarAIController.ComputeWaitQueueOffsetMeters(5f, 0), 0.001f);
        }

        [Test]
        public void ParkingAimFilter_AcceptsRoadSidewalkAndCurb()
        {
            var goRoad = new GameObject("Road_Urb_NS_East");
            var goSidewalk = new GameObject("Sidewalk_Block_U_SC");
            var goCurb = new GameObject("Curb_cuadra_1_Red_0");
            var goOther = new GameObject("Bld3D_U_SC_E_0");
            try
            {
                var cRoad = goRoad.AddComponent<BoxCollider>();
                var cSidewalk = goSidewalk.AddComponent<BoxCollider>();
                var cCurb = goCurb.AddComponent<BoxCollider>();
                var cOther = goOther.AddComponent<BoxCollider>();

                Assert.IsTrue(ParkingAimFilter.IsStreetSurface(cRoad));
                Assert.IsTrue(ParkingAimFilter.IsStreetSurface(cSidewalk));
                Assert.IsTrue(ParkingAimFilter.IsStreetSurface(cCurb));
                Assert.IsFalse(ParkingAimFilter.IsStreetSurface(cOther));
            }
            finally
            {
                Object.DestroyImmediate(goRoad);
                Object.DestroyImmediate(goSidewalk);
                Object.DestroyImmediate(goCurb);
                Object.DestroyImmediate(goOther);
            }
        }
    }
}
