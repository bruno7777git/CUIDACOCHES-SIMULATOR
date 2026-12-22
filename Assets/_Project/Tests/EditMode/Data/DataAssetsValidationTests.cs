using System.Linq;
using NUnit.Framework;
using UnityEditor;
using Cuidacoches.Data.Parking;
using Cuidacoches.Data.World;

namespace Cuidacoches.Tests.EditMode.Data
{
    public class DataAssetsValidationTests
    {
        [Test]
        public void VehicleArchetypeAssets_ExistWithIncreasingLengthsAndValidTips()
        {
            var compact = AssetDatabase.LoadAssetAtPath<VehicleArchetypeSO>("Assets/_Project/ScriptableObjects/Vehicles/Vehicle_Compact.asset");
            var sedan = AssetDatabase.LoadAssetAtPath<VehicleArchetypeSO>("Assets/_Project/ScriptableObjects/Vehicles/Vehicle_Sedan.asset");
            var suv = AssetDatabase.LoadAssetAtPath<VehicleArchetypeSO>("Assets/_Project/ScriptableObjects/Vehicles/Vehicle_SUV.asset");

            Assert.IsNotNull(compact);
            Assert.IsNotNull(sedan);
            Assert.IsNotNull(suv);

            Assert.Less(compact.LengthMeters, sedan.LengthMeters);
            Assert.Less(sedan.LengthMeters, suv.LengthMeters);
            Assert.Greater(compact.BaseTipAmount, 0);
            Assert.Greater(sedan.BaseTipAmount, 0);
            Assert.Greater(suv.BaseTipAmount, 0);
            Assert.IsFalse(compact.DisplayName.IsEmpty);
            Assert.IsFalse(sedan.DisplayName.IsEmpty);
            Assert.IsFalse(suv.DisplayName.IsEmpty);
        }

        [Test]
        public void DriverProfileAssets_ExistAndMatchSpecBehaviors()
        {
            var normal = AssetDatabase.LoadAssetAtPath<DriverProfileSO>("Assets/_Project/ScriptableObjects/Drivers/Driver_Normal.asset");
            var rushed = AssetDatabase.LoadAssetAtPath<DriverProfileSO>("Assets/_Project/ScriptableObjects/Drivers/Driver_Rushed.asset");
            var drunk = AssetDatabase.LoadAssetAtPath<DriverProfileSO>("Assets/_Project/ScriptableObjects/Drivers/Driver_Drunk.asset");
            var grandma = AssetDatabase.LoadAssetAtPath<DriverProfileSO>("Assets/_Project/ScriptableObjects/Drivers/Driver_Grandma.asset");
            var nervous = AssetDatabase.LoadAssetAtPath<DriverProfileSO>("Assets/_Project/ScriptableObjects/Drivers/Driver_Nervous.asset");
            var stingy = AssetDatabase.LoadAssetAtPath<DriverProfileSO>("Assets/_Project/ScriptableObjects/Drivers/Driver_Stingy.asset");

            Assert.IsNotNull(normal);
            Assert.IsNotNull(rushed);
            Assert.IsNotNull(drunk);
            Assert.IsNotNull(grandma);
            Assert.IsNotNull(nervous);
            Assert.IsNotNull(stingy);

            Assert.AreEqual(0.15f, normal.BrakeDelaySeconds, 0.001f);
            Assert.GreaterOrEqual(drunk.BrakeDelaySeconds, 0.45f);
            Assert.IsTrue(grandma.SpontaneousPauseEnabled);
            Assert.GreaterOrEqual(stingy.RefusePayChance, 0.5f);
            Assert.Greater(nervous.SpeedSurgeVariance, 0f);
            Assert.Greater(rushed.ReverseSpeed, normal.ReverseSpeed);
        }

        [Test]
        public void StreetZoneConfig_Cuadra1_DefaultsToPlayerAndReferencesAllPools()
        {
            var zone = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Cuadra_01.asset");

            Assert.IsNotNull(zone);
            Assert.AreEqual("cuadra_1", zone.ZoneId);
            Assert.AreEqual("Player", zone.DefaultOwnerId);
            Assert.AreEqual(6, zone.DriverPool.Length);
            Assert.AreEqual(3, zone.VehiclePool.Length);
            Assert.IsTrue(zone.DriverPool.All(d => d != null));
            Assert.IsTrue(zone.VehiclePool.All(v => v != null));
        }
    }
}
