using NUnit.Framework;
using UnityEngine;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Parking
{
    public class ParkingAimFilterTests
    {
        [Test]
        public void IsStreetSurface_OnlyAcceptsRoadAndSidewalkColliders()
        {
            var road = new GameObject("Road_Cuadra2");
            var sidewalk = new GameObject("Sidewalk_Estadio_N");
            var npc = new GameObject("Homeless_Urbano_1");
            var building = new GameObject("Building_Left_0");
            var callejon = new GameObject("Callejon_Trasero_Garito");
            try
            {
                var roadCol = road.AddComponent<BoxCollider>();
                var sidewalkCol = sidewalk.AddComponent<BoxCollider>();
                var npcCol = npc.AddComponent<CapsuleCollider>();
                var buildingCol = building.AddComponent<BoxCollider>();
                var callejonCol = callejon.AddComponent<BoxCollider>();

                Assert.IsTrue(ParkingAimFilter.IsStreetSurface(roadCol));
                Assert.IsTrue(ParkingAimFilter.IsStreetSurface(sidewalkCol));
                Assert.IsFalse(ParkingAimFilter.IsStreetSurface(npcCol));
                Assert.IsFalse(ParkingAimFilter.IsStreetSurface(buildingCol));
                Assert.IsFalse(ParkingAimFilter.IsStreetSurface(callejonCol));
                Assert.IsFalse(ParkingAimFilter.IsStreetSurface(null));
            }
            finally
            {
                Object.DestroyImmediate(road);
                Object.DestroyImmediate(sidewalk);
                Object.DestroyImmediate(npc);
                Object.DestroyImmediate(building);
                Object.DestroyImmediate(callejon);
            }
        }
    }
}
