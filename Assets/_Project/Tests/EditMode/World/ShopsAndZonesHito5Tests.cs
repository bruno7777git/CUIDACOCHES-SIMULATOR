using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Economy;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.AI;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.World;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.World
{
    public class ShopsAndZonesHito5Tests
    {
        private readonly List<Object> _cleanup = new List<Object>();

        private sealed class FakeLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _map = new Dictionary<(string, string, string), string>();
            public void Add(string loc, string tbl, string key, string val) => _map[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string val) => _map.TryGetValue((loc, tbl, key), out val);
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [TearDown]
        public void TearDown()
        {
            for (int i = _cleanup.Count - 1; i >= 0; i--)
            {
                if (_cleanup[i] != null) Object.DestroyImmediate(_cleanup[i]);
            }
            _cleanup.Clear();
        }

        private ItemSO MakeItem(string id, int price)
        {
            var item = ScriptableObject.CreateInstance<ItemSO>();
            item.Id = id;
            item.Price = price;
            item.MaxStack = 5;
            _cleanup.Add(item);
            return item;
        }

        private ShopInventorySO MakeInventory(params ItemSO[] items)
        {
            var inv = ScriptableObject.CreateInstance<ShopInventorySO>();
            inv.ShopId = "test";
            inv.Items = items;
            _cleanup.Add(inv);
            return inv;
        }

        private TimeConfigSO MakeConfig()
        {
            var cfg = ScriptableObject.CreateInstance<TimeConfigSO>();
            cfg.RealSecondsPerGameDay = 1000f;
            cfg.MorningStartHour = 7f; cfg.AfternoonStartHour = 13f; cfg.NightStartHour = 20f; cfg.DayEndHour = 28f;
            _cleanup.Add(cfg);
            return cfg;
        }

        [Test]
        public void Contacto_RejectsDaytimePurchasesAndAllowsNightOnly()
        {
            var item = MakeItem("stim", 30);
            var inv = MakeInventory(item);
            var shopGo = new GameObject("Shop_Contacto");
            _cleanup.Add(shopGo);
            var shop = shopGo.AddComponent<ShopInteractable>();
            shop.Configure(inv, nightOnly: true);
            var wallet = new WalletSystem(100);
            var bag = new InventoryBag(6);

            shop.SetTimeBlock(TimeBlock.Morning);
            Assert.IsTrue(shop.IsScheduleClosed);
            Assert.IsFalse(shop.CanInteract);
            Assert.IsFalse(shop.TryBuyItem(item, wallet, bag));
            Assert.AreEqual(100, wallet.Balance);
            Assert.AreEqual(0, bag.GetCount("stim"));

            shop.SetTimeBlock(TimeBlock.Afternoon);
            Assert.IsFalse(shop.CanInteract);

            shop.SetTimeBlock(TimeBlock.Night);
            Assert.IsFalse(shop.IsScheduleClosed);
            Assert.IsTrue(shop.CanInteract);
            Assert.IsTrue(shop.TryBuyItem(item, wallet, bag));
            Assert.AreEqual(70, wallet.Balance);
            Assert.AreEqual(1, bag.GetCount("stim"));
        }

        [Test]
        public void DiscountPersistsUntilExpiryWhileScheduleFollowsClock()
        {
            var item = MakeItem("water", 50);
            var inv = MakeInventory(item);
            var cfg = MakeConfig();
            var systemGo = new GameObject("TimeOfDaySystem");
            var shopGo = new GameObject("Shop_Contacto");
            _cleanup.Add(systemGo);
            _cleanup.Add(shopGo);

            var shop = shopGo.AddComponent<ShopInteractable>();
            shop.Configure(inv, nightOnly: true);
            var system = systemGo.AddComponent<TimeOfDaySystem>();
            system.Configure(cfg, null, null);

            shop.SetTimeBlock(TimeBlock.Night);
            shop.ApplyTemporaryDiscount(0.8f, 300f);
            Assert.Less(shop.GetPriceMultiplier(false), 1f);

            float secPerHour = cfg.RealSecondsPerGameDay / (cfg.DayEndHour - cfg.MorningStartHour);
            system.TickTime(secPerHour * 6.1f); // Morning -> Afternoon
            Assert.AreEqual(TimeBlock.Afternoon, shop.CurrentTimeBlock);
            Assert.IsFalse(shop.CanInteract);
            Assert.IsTrue(shop.HasActiveDiscount);
            Assert.Less(shop.GetPriceMultiplier(false), 1f);

            shop.ReopenShop();
            Assert.IsTrue(shop.HasActiveDiscount);

            shop.TickDiscount(301f);
            Assert.AreEqual(1f, shop.GetPriceMultiplier(false), 0.001f);

            system.TickTime(secPerHour * 7.1f); // Afternoon -> Night
            Assert.AreEqual(TimeBlock.Night, shop.CurrentTimeBlock);
            Assert.IsTrue(shop.CanInteract);
        }

        [Test]
        public void ZonesCuadra02And03_StartOwnedByRivalsAndTransferToPlayerOnDefeat()
        {
            var cfg2 = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Cuadra_02.asset");
            var cfg3 = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/Zone_Cuadra_03.asset");
            Assert.IsNotNull(cfg2);
            Assert.IsNotNull(cfg3);

            foreach (var cfg in new[] { cfg2, cfg3 })
            {
                var go = new GameObject("Zone_" + cfg.ZoneId);
                _cleanup.Add(go);
                var zone = go.AddComponent<StreetZone>();
                zone.ConfigureForSetup(cfg, go.transform, 36f, new List<CurbSegmentDef>());
                Assert.AreNotEqual("Player", zone.OwnerId, $"{cfg.ZoneId} debe arrancar de rivales");

                var defender = new CuidacochesBrainState("defender_" + cfg.ZoneId, -50);
                Assert.IsTrue(defender.TryTransferZoneOwnership(zone, "Player"));
                Assert.AreEqual("Player", zone.OwnerId);
            }
            Assert.IsNotNull(typeof(StreetZone).GetProperty("AssignedWorkerIds"));
        }

        [Test]
        public void Hud_ShowsWeatherBlockAndEventToasts()
        {
            var lookup = new FakeLookup();
            lookup.Add("es", "UI_Strings", "hud_day_morning", "Día {0} · Mañana");
            lookup.Add("es", "UI_Strings", "hud_day_afternoon", "Día {0} · Tarde");
            lookup.Add("es", "UI_Strings", "hud_day_night", "Día {0} · Noche");
            lookup.Add("es", "UI_Strings", "weather_rain", "Lluvia");
            lookup.Add("es", "UI_Strings", "weather_clear", "Despejado");
            lookup.Add("es", "UI_Strings", "toast_weather_changed", "Cambió el clima");
            lookup.Add("es", "UI_Strings", "toast_event_started", "¡Arrancó el evento!");
            lookup.Add("es", "UI_Strings", "toast_time_night", "Llegó la noche");
            lookup.Add("es", "UI_Strings", "toast_vehicle_no_fuel", "Sin nafta...");
            var locale = new LocaleService(lookup);

            var root = new GameObject("HudRoot");
            var moneyText = new GameObject("Money").AddComponent<Text>();
            var promptText = new GameObject("Prompt").AddComponent<Text>();
            var dayText = new GameObject("Day").AddComponent<Text>();
            var toastText = new GameObject("Toast").AddComponent<Text>();
            moneyText.transform.SetParent(root.transform);
            promptText.transform.SetParent(root.transform);
            dayText.transform.SetParent(root.transform);
            toastText.transform.SetParent(root.transform);
            _cleanup.Add(root);

            var hud = root.AddComponent<MinimalHudController>();
            hud.BindUi(locale, moneyText, promptText, dayText, toastText);

            EventBus.Publish(new WeatherChangedEvent(WeatherType.Rain));
            Assert.IsTrue(dayText.text.Contains("Lluvia"), dayText.text);
            Assert.AreEqual("Cambió el clima", toastText.text);

            EventBus.Publish(new CityEventStartedEvent("event_nightclub", "cuadra_2"));
            Assert.AreEqual("¡Arrancó el evento!", toastText.text);

            EventBus.Publish(new TimeBlockChangedEvent(2, TimeBlock.Night));
            Assert.IsTrue(dayText.text.Contains("Día 2"), dayText.text);
            Assert.IsTrue(dayText.text.Contains("Noche"), dayText.text);
            Assert.IsTrue(dayText.text.Contains("Lluvia"), dayText.text);
            Assert.AreEqual("Llegó la noche", toastText.text);

            EventBus.Publish(new PoorVehicleStateEvent("poor_moto", PoorVehicleType.Moped, 0f, "toast_vehicle_no_fuel"));
            Assert.AreEqual("Sin nafta...", toastText.text);
        }
    }
}
