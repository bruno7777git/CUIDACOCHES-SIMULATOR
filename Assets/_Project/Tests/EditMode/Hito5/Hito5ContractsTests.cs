using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.Vehicles;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Parking;

namespace Cuidacoches.Tests.EditMode.Hito5
{
    public class Hito5ContractsTests
    {
        [Test]
        public void Phase2Hooks_RemainIntactAndUnchanged()
        {
            Assert.AreEqual(GearSlot.FaceMask, GearSlot.FaceMask);
            Assert.AreEqual(TransactionSource.Gambling, TransactionSource.Gambling);

            var crime = new CrimeCommittedEvent(CrimeType.Vandalism, Vector3.zero, "Player", 10f, culpritMasked: true);
            Assert.IsTrue(crime.CulpritMasked);
            Assert.IsTrue(typeof(IVehicleLockpickMinigame).IsInterface);
            Assert.IsNotNull(typeof(StreetZone).GetProperty("AssignedWorkerIds"));
        }

        [Test]
        public void Hito5EnumsAndEvents_ExistAndCarryExpectedValues()
        {
            Assert.AreEqual(WeatherType.Heatwave, WeatherType.Heatwave);
            Assert.AreEqual(WeatherType.Snow, WeatherType.Snow);
            Assert.AreEqual(CityEventKind.Emergent, CityEventKind.Emergent);
            Assert.AreEqual(PoorVehicleType.Moped, PoorVehicleType.Moped);
            Assert.AreEqual(StoreRobberyAction.RobberStopped, StoreRobberyAction.RobberStopped);

            var block = new TimeBlockChangedEvent(3, TimeBlock.Night);
            Assert.AreEqual(3, block.DayNumber);
            Assert.AreEqual(TimeBlock.Night, block.TimeBlock);

            var weather = new WeatherChangedEvent(WeatherType.Rain);
            Assert.AreEqual(WeatherType.Rain, weather.WeatherType);

            var started = new CityEventStartedEvent("event_nightclub", "cuadra_2");
            Assert.AreEqual("cuadra_2", started.ZoneId);

            var ended = new CityEventEndedEvent("event_nightclub", "cuadra_2");
            Assert.AreEqual("event_nightclub", ended.EventId);

            var robbery = new StoreRobberyResolvedEvent(StoreRobberyAction.LootGrabbed, committedCrime: true, cashGained: 30, shopDiscountGranted: false);
            Assert.AreEqual(30, robbery.CashGained);
            Assert.IsTrue(robbery.CommittedCrime);

            var vehicle = new PoorVehicleStateEvent("moto", PoorVehicleType.Moped, 0.5f, "toast_vehicle_no_fuel");
            Assert.AreEqual(PoorVehicleType.Moped, vehicle.VehicleType);
            Assert.AreEqual("toast_vehicle_no_fuel", vehicle.ToastKey);
        }

        [Test]
        public void ScriptableObjectAssets_ExistAndMatchSpec()
        {
            var time = AssetDatabase.LoadAssetAtPath<TimeConfigSO>("Assets/_Project/ScriptableObjects/World/TimeConfig.asset");
            Assert.IsNotNull(time);
            Assert.Greater(time.RealSecondsPerGameDay, 60f);
            Assert.AreEqual(7f, time.MorningStartHour, 0.01f);
            Assert.AreEqual(13f, time.AfternoonStartHour, 0.01f);
            Assert.AreEqual(20f, time.NightStartHour, 0.01f);
            Assert.AreEqual(28f, time.DayEndHour, 0.01f);

            var heat = AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Heatwave.asset");
            Assert.IsNotNull(heat);
            Assert.AreEqual(WeatherType.Heatwave, heat.WeatherType);
            Assert.AreEqual(2f, heat.ThirstDrainMult, 0.01f);

            var rain = AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Rain.asset");
            Assert.IsNotNull(rain);
            Assert.AreEqual(WeatherType.Rain, rain.WeatherType);
            Assert.Less(rain.NpcVisionMult, 1f);
            Assert.AreEqual(1.25f, rain.CarBrakeDistanceMult, 0.01f);

            var snow = AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Snow.asset");
            Assert.IsNotNull(snow);
            Assert.AreEqual(1.5f, snow.CarBrakeDistanceMult, 0.01f);

            var cold = AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Cold.asset");
            Assert.IsNotNull(cold);
            Assert.Greater(cold.EnergyDrainMult, 1f);

            var clear = AssetDatabase.LoadAssetAtPath<WeatherProfileSO>("Assets/_Project/ScriptableObjects/World/Weather_Clear.asset");
            Assert.IsNotNull(clear);
            Assert.AreEqual(1f, clear.ThirstDrainMult, 0.01f);

            var nightclub = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_Nightclub.asset");
            Assert.IsNotNull(nightclub);
            Assert.AreEqual("cuadra_2", nightclub.TargetZoneId);
            Assert.AreEqual(CityEventKind.Scheduled, nightclub.EventKind);
            CollectionAssert.Contains(nightclub.ValidTimeBlocks, TimeBlock.Night);

            var match = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_MatchDay.asset");
            Assert.IsNotNull(match);
            Assert.AreEqual("cuadra_3", match.TargetZoneId);
            CollectionAssert.Contains(match.ValidTimeBlocks, TimeBlock.Afternoon);

            var concert = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_Concert.asset");
            Assert.IsNotNull(concert);
            Assert.AreEqual("cuadra_3", concert.TargetZoneId);
            CollectionAssert.Contains(concert.ValidTimeBlocks, TimeBlock.Night);

            var robbery = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_StoreRobbery.asset");
            Assert.IsNotNull(robbery);
            Assert.AreEqual(CityEventKind.Emergent, robbery.EventKind);

            var raid = AssetDatabase.LoadAssetAtPath<CityEventSO>("Assets/_Project/ScriptableObjects/World/Event_PoliceRaid.asset");
            Assert.IsNotNull(raid);
            Assert.AreEqual(CityEventKind.Emergent, raid.EventKind);

            var cart = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Cart.asset");
            Assert.IsNotNull(cart);
            Assert.AreEqual(PoorVehicleType.ShoppingCart, cart.VehicleType);
            Assert.Greater(cart.StorageSlots, 0);
            Assert.IsFalse(cart.UsesFuel);

            var skate = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Skateboard.asset");
            Assert.IsNotNull(skate);
            Assert.AreEqual(PoorVehicleType.Skateboard, skate.VehicleType);

            var bike = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Bike.asset");
            Assert.IsNotNull(bike);
            Assert.AreEqual(PoorVehicleType.Bike, bike.VehicleType);
            Assert.IsFalse(bike.UsesFuel);

            var moto = AssetDatabase.LoadAssetAtPath<PlayerVehicleSO>("Assets/_Project/ScriptableObjects/Vehicles/PoorVehicle_Moto.asset");
            Assert.IsNotNull(moto);
            Assert.AreEqual(PoorVehicleType.Moped, moto.VehicleType);
            Assert.IsTrue(moto.UsesFuel);
            Assert.Greater(moto.FuelBurnPerSecond, 0f);
            Assert.Greater(moto.FailStartChance, 0f);

            var z2 = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Cuadra_02.asset");
            Assert.IsNotNull(z2);
            Assert.AreEqual("cuadra_2", z2.ZoneId);
            Assert.AreNotEqual("Player", z2.DefaultOwnerId);

            var z3 = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Cuadra_03.asset");
            Assert.IsNotNull(z3);
            Assert.AreEqual("cuadra_3", z3.ZoneId);
            Assert.AreNotEqual("Player", z3.DefaultOwnerId);

            var feria = AssetDatabase.LoadAssetAtPath<ShopInventorySO>("Assets/_Project/ScriptableObjects/Shops/Shop_Feria.asset");
            Assert.IsNotNull(feria);
            Assert.AreEqual("feria", feria.ShopId);
            Assert.Greater(feria.Items.Length, 0);

            var contacto = AssetDatabase.LoadAssetAtPath<ShopInventorySO>("Assets/_Project/ScriptableObjects/Shops/Shop_Contacto.asset");
            Assert.IsNotNull(contacto);
            Assert.AreEqual("contacto", contacto.ShopId);
            Assert.Greater(contacto.Items.Length, 0);
            bool hasIllegal = false;
            foreach (var item in contacto.Items)
            {
                if (item != null && item.IsIllegal) { hasIllegal = true; break; }
            }
            Assert.IsTrue(hasIllegal);
        }

        [Test]
        public void LocalizationTables_ContainHito5KeysInSpanishAndEnglish()
        {
            var expected = new Dictionary<string, string[]>
            {
                ["UI_Strings"] = new[]
                {
                    "weather_clear", "weather_heatwave", "weather_cold", "weather_rain", "weather_snow",
                    "event_nightclub", "event_match_day", "event_concert", "event_store_robbery", "event_police_raid",
                    "shop_title_feria", "shop_title_contacto", "zone_cuadra_2", "zone_cuadra_3",
                    "toast_time_morning", "toast_time_afternoon", "toast_time_night",
                    "toast_weather_changed", "toast_event_started", "toast_event_ended",
                    "toast_vehicle_no_fuel", "toast_vehicle_fuel_refilled", "toast_vehicle_recovered",
                    "toast_vehicle_tripped", "toast_contacto_closed", "toast_shop_discount",
                    "toast_robbery_ignored", "toast_robbery_resolved", "prompt_mount_vehicle", "hud_day_weather"
                },
                ["Items_Strings"] = new[]
                {
                    "poor_vehicle_cart", "poor_vehicle_skateboard", "poor_vehicle_bike", "poor_vehicle_moto"
                },
                ["Barks_Strings"] = new[]
                {
                    "bark_robbery_alert", "bark_event_hype"
                }
            };

            foreach (var kv in expected)
            {
                var col = LocalizationEditorSettings.GetStringTableCollection(kv.Key);
                Assert.IsNotNull(col, $"Missing collection {kv.Key}");
                var es = col.GetTable(new LocaleIdentifier("es")) as StringTable;
                var en = col.GetTable(new LocaleIdentifier("en")) as StringTable;
                Assert.IsNotNull(es);
                Assert.IsNotNull(en);
                foreach (var key in kv.Value)
                {
                    Assert.IsNotNull(es.GetEntry(key), $"Missing es {kv.Key}.{key}");
                    Assert.IsNotNull(en.GetEntry(key), $"Missing en {kv.Key}.{key}");
                }
            }
        }
    }
}
