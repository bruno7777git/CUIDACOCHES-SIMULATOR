using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.World;

namespace Cuidacoches.Tests.EditMode.Hito8
{
    public class NeighborhoodAndStadiumTests
    {
        [Test]
        public void StadiumCalendar_MatchDays_Apply26xTrafficAnd15xTips()
        {
            var estadio = ScriptableObject.CreateInstance<NeighborhoodConfigSO>();
            estadio.NeighborhoodId = "estadio";
            estadio.HasStadium = true;
            estadio.TrafficMultiplier = 0.55f;
            estadio.StadiumMatchDayTrafficMultiplier = 2.6f;
            estadio.StadiumMatchDayTipMultiplier = 1.5f;
            try
            {
                Assert.IsTrue(StadiumEventCalendar.IsStadiumMatchDay(2));
                Assert.IsTrue(StadiumEventCalendar.IsStadiumMatchDay(5));
                Assert.IsTrue(StadiumEventCalendar.IsStadiumMatchDay(7));
                Assert.IsFalse(StadiumEventCalendar.IsStadiumMatchDay(1));
                Assert.IsFalse(StadiumEventCalendar.IsStadiumMatchDay(3));
                Assert.IsFalse(StadiumEventCalendar.IsStadiumMatchDay(4));

                Assert.AreEqual(2.6f, StadiumEventCalendar.GetEffectiveTrafficMultiplier(estadio, 2, TimeBlock.Morning), 0.001f);
                Assert.AreEqual(2.6f, StadiumEventCalendar.GetEffectiveTrafficMultiplier(estadio, 5, TimeBlock.Night), 0.001f);
                Assert.AreEqual(0.55f, StadiumEventCalendar.GetEffectiveTrafficMultiplier(estadio, 3, TimeBlock.Afternoon), 0.001f);
                Assert.AreEqual(1.5f, StadiumEventCalendar.GetEffectiveTipMultiplier(estadio, 2), 0.001f);
                Assert.AreEqual(1f, StadiumEventCalendar.GetEffectiveTipMultiplier(estadio, 3), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(estadio);
            }
        }

        [Test]
        public void BarrioPeligroso_NightTrafficMultiplier_AppliesAlwaysOpenClubs()
        {
            var peligroso = ScriptableObject.CreateInstance<NeighborhoodConfigSO>();
            peligroso.NeighborhoodId = "peligroso";
            peligroso.HasAlwaysOpenClubs = true;
            peligroso.TrafficMultiplier = 1f;
            try
            {
                Assert.AreEqual(1.4f, StadiumEventCalendar.GetEffectiveTrafficMultiplier(peligroso, 3, TimeBlock.Night), 0.001f);
                Assert.AreEqual(1f, StadiumEventCalendar.GetEffectiveTrafficMultiplier(peligroso, 3, TimeBlock.Morning), 0.001f);
            }
            finally
            {
                Object.DestroyImmediate(peligroso);
            }
        }

        [Test]
        public void BarrioRicos_TipMultiplier_Is22x()
        {
            var ricos = AssetDatabase.LoadAssetAtPath<NeighborhoodConfigSO>("Assets/_Project/ScriptableObjects/World/Neighborhood_Ricos.asset");
            Assert.IsNotNull(ricos);
            Assert.AreEqual("ricos", ricos.NeighborhoodId);
            Assert.AreEqual(2.2f, ricos.TipMultiplier, 0.001f);
        }

        [Test]
        public void NeighborhoodAndZoneAssets_ExistWithExpectedDistribution()
        {
            var urbano = AssetDatabase.LoadAssetAtPath<NeighborhoodConfigSO>("Assets/_Project/ScriptableObjects/World/Neighborhood_Urbano.asset");
            var estadio = AssetDatabase.LoadAssetAtPath<NeighborhoodConfigSO>("Assets/_Project/ScriptableObjects/World/Neighborhood_Estadio.asset");
            var peligroso = AssetDatabase.LoadAssetAtPath<NeighborhoodConfigSO>("Assets/_Project/ScriptableObjects/World/Neighborhood_Peligroso.asset");
            var ricos = AssetDatabase.LoadAssetAtPath<NeighborhoodConfigSO>("Assets/_Project/ScriptableObjects/World/Neighborhood_Ricos.asset");
            Assert.IsNotNull(urbano);
            Assert.IsNotNull(estadio);
            Assert.IsNotNull(peligroso);
            Assert.IsNotNull(ricos);
            Assert.AreEqual(0.55f, estadio.TrafficMultiplier, 0.001f);
            Assert.IsTrue(estadio.HasStadium);
            Assert.IsTrue(peligroso.HasAlwaysOpenClubs);
            Assert.AreEqual(2.2f, ricos.TipMultiplier, 0.001f);

            var guids = AssetDatabase.FindAssets("t:StreetZoneConfigSO", new[] { "Assets/_Project/ScriptableObjects/Zones" });
            Assert.AreEqual(9, guids.Length);
            int urbanoCount = 0, estadioCount = 0, peligrosoCount = 0, ricosCount = 0;
            foreach (var guid in guids)
            {
                var z = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsNotNull(z);
                if (z.NeighborhoodId == "urbano") urbanoCount++;
                else if (z.NeighborhoodId == "estadio") estadioCount++;
                else if (z.NeighborhoodId == "peligroso") peligrosoCount++;
                else if (z.NeighborhoodId == "ricos") ricosCount++;
            }
            Assert.AreEqual(3, urbanoCount);
            Assert.AreEqual(2, estadioCount);
            Assert.AreEqual(2, peligrosoCount);
            Assert.AreEqual(2, ricosCount);

            var estadioCash = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Estadio_02.asset");
            Assert.IsNotNull(estadioCash);
            Assert.AreEqual(ZoneAcquisitionMode.CashPurchase, estadioCash.AcquisitionMode);
            Assert.AreEqual(600, estadioCash.PurchasePrice);
            var ricos1 = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Ricos_01.asset");
            var ricos2 = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Ricos_02.asset");
            Assert.IsNotNull(ricos1);
            Assert.IsNotNull(ricos2);
            Assert.AreEqual(ZoneAcquisitionMode.CashPurchase, ricos1.AcquisitionMode);
            Assert.AreEqual(1400, ricos1.PurchasePrice);
            Assert.AreEqual(2200, ricos2.PurchasePrice);
            var pel1 = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Peligroso_01.asset");
            Assert.IsNotNull(pel1);
            Assert.AreEqual(ZoneAcquisitionMode.ViolentLeader, pel1.AcquisitionMode);
        }
    }
}
