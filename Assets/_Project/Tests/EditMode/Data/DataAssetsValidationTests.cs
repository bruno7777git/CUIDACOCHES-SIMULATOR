using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using Cuidacoches.Data.AI;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Parking;
using Cuidacoches.Data.Progression;
using Cuidacoches.Data.World;

namespace Cuidacoches.Tests.EditMode.Data
{
    public class DataAssetsValidationTests
    {
        [Test]
        public void AllProjectScriptableObjects_HaveValidUniqueIdsAndNoNullEntries()
        {
            var itemGuids = AssetDatabase.FindAssets("t:ItemSO", new[] { "Assets/_Project/ScriptableObjects" });
            Assert.Greater(itemGuids.Length, 0, "Expected ItemSO assets");
            var itemIds = new HashSet<string>();
            foreach (var guid in itemGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var item = AssetDatabase.LoadAssetAtPath<ItemSO>(path);
                Assert.IsNotNull(item, path);
                Assert.IsFalse(string.IsNullOrWhiteSpace(item.Id), $"Empty ItemSO.Id at {path}");
                Assert.IsTrue(itemIds.Add(item.Id), $"Duplicate ItemSO.Id '{item.Id}' at {path}");
            }

            var skillGuids = AssetDatabase.FindAssets("t:SkillNodeSO", new[] { "Assets/_Project/ScriptableObjects" });
            Assert.GreaterOrEqual(skillGuids.Length, 19);
            var skillIds = new HashSet<string>();
            foreach (var guid in skillGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var skill = AssetDatabase.LoadAssetAtPath<SkillNodeSO>(path);
                Assert.IsNotNull(skill, path);
                Assert.IsFalse(string.IsNullOrWhiteSpace(skill.SkillId), $"Empty SkillId at {path}");
                Assert.IsTrue(skillIds.Add(skill.SkillId), $"Duplicate SkillId '{skill.SkillId}' at {path}");
            }

            var zoneGuids = AssetDatabase.FindAssets("t:StreetZoneConfigSO", new[] { "Assets/_Project/ScriptableObjects" });
            Assert.Greater(zoneGuids.Length, 0);
            var zoneIds = new HashSet<string>();
            foreach (var guid in zoneGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var zone = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>(path);
                Assert.IsNotNull(zone, path);
                Assert.IsFalse(string.IsNullOrWhiteSpace(zone.ZoneId), $"Empty ZoneId at {path}");
                Assert.IsTrue(zoneIds.Add(zone.ZoneId), $"Duplicate ZoneId '{zone.ZoneId}' at {path}");
            }

            var shopGuids = AssetDatabase.FindAssets("t:ShopInventorySO", new[] { "Assets/_Project/ScriptableObjects" });
            Assert.Greater(shopGuids.Length, 0);
            foreach (var guid in shopGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var shop = AssetDatabase.LoadAssetAtPath<ShopInventorySO>(path);
                Assert.IsNotNull(shop, path);
                Assert.IsNotNull(shop.Items, $"Null Items array in {path}");
                Assert.IsTrue(shop.Items.All(i => i != null), $"Null item entry in {path}");
            }

            var npcGuids = AssetDatabase.FindAssets("t:NpcArchetypeSO", new[] { "Assets/_Project/ScriptableObjects" });
            Assert.Greater(npcGuids.Length, 0);
            var npcIds = new HashSet<string>();
            foreach (var guid in npcGuids)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var npc = AssetDatabase.LoadAssetAtPath<NpcArchetypeSO>(path);
                Assert.IsNotNull(npc, path);
                Assert.IsFalse(string.IsNullOrWhiteSpace(npc.Id), $"Empty NpcArchetypeSO.Id at {path}");
                Assert.IsTrue(npcIds.Add(npc.Id), $"Duplicate NpcArchetypeSO.Id '{npc.Id}' at {path}");
            }
        }

        [Test]
        public void VehicleArchetypeAssets_ExistWithIncreasingLengthsAndValidTips()
        {
            var compact = AssetDatabase.LoadAssetAtPath<VehicleArchetypeSO>("Assets/_Project/ScriptableObjects/Vehicles/Vehicle_Compact.asset");
            var sedan = AssetDatabase.LoadAssetAtPath<VehicleArchetypeSO>("Assets/_Project/ScriptableObjects/Vehicles/Vehicle_Sedan.asset");
            var suv = AssetDatabase.LoadAssetAtPath<VehicleArchetypeSO>("Assets/_Project/ScriptableObjects/Vehicles/Vehicle_SUV.asset");
            var fiorino = AssetDatabase.LoadAssetAtPath<VehicleArchetypeSO>("Assets/_Project/ScriptableObjects/Vehicles/Vehicle_Fiorino.asset");

            Assert.IsNotNull(compact);
            Assert.IsNotNull(sedan);
            Assert.IsNotNull(suv);
            Assert.IsNotNull(fiorino);
            Assert.IsNotNull(fiorino.Prefab);

            Assert.Less(compact.LengthMeters, sedan.LengthMeters);
            Assert.Less(sedan.LengthMeters, suv.LengthMeters);
            Assert.Less(suv.LengthMeters, fiorino.LengthMeters);
            Assert.Greater(compact.BaseTipAmount, 0);
            Assert.Greater(sedan.BaseTipAmount, 0);
            Assert.Greater(suv.BaseTipAmount, 0);
            Assert.Greater(fiorino.BaseTipAmount, 0);
            Assert.IsFalse(compact.DisplayName.IsEmpty);
            Assert.IsFalse(sedan.DisplayName.IsEmpty);
            Assert.IsFalse(suv.DisplayName.IsEmpty);
            Assert.IsFalse(fiorino.DisplayName.IsEmpty);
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
            Assert.AreEqual(4, zone.VehiclePool.Length);
            Assert.IsTrue(zone.DriverPool.All(d => d != null));
            Assert.IsTrue(zone.VehiclePool.All(v => v != null));
        }
    }
}
