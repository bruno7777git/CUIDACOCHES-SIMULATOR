using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Data.World;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Hito8
{
    public class WorldMapAndPhoneTests
    {
        private sealed class FakeLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _data = new();
            public void Add(string loc, string tbl, string key, string val) => _data[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string val) => _data.TryGetValue((loc, tbl, key), out val);
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        [Test]
        public void PhoneMap_SummarizesFourNeighborhoodsNineZonesOwnershipAndStadiumDay()
        {
            var lookup = new FakeLookup();
            string t = "UI_Strings";
            lookup.Add("es", t, "map_header", "MAPA — 4 BARRIOS");
            lookup.Add("es", t, "neighborhood_urbano", "Barrio Urbano");
            lookup.Add("es", t, "neighborhood_estadio", "Barrio del Estadio");
            lookup.Add("es", t, "neighborhood_peligroso", "Barrio Peligroso");
            lookup.Add("es", t, "neighborhood_ricos", "Barrio de los Ricos");
            lookup.Add("es", t, "map_zone_mine", "Tuya");
            lookup.Add("es", t, "map_zone_leader", "Rival — Líder");
            lookup.Add("es", t, "map_zone_for_sale", "En venta (${0})");
            lookup.Add("es", t, "map_stadium_match_day", "¡Hoy es Día de Estadio!");
            lookup.Add("es", t, "zone_cuadra_1", "Cuadra 1");
            lookup.Add("es", t, "zone_cuadra_2", "Cuadra 2");
            lookup.Add("es", t, "zone_cuadra_3", "Cuadra 3");
            lookup.Add("es", t, "zone_estadio_01", "Estadio 1");
            lookup.Add("es", t, "zone_estadio_02", "Estadio 2");
            lookup.Add("es", t, "zone_peligroso_01", "Peligroso 1");
            lookup.Add("es", t, "zone_peligroso_02", "Peligroso 2");
            lookup.Add("es", t, "zone_ricos_01", "Ricos 1");
            lookup.Add("es", t, "zone_ricos_02", "Ricos 2");
            CoreServices.SetLocaleService(new LocaleService(lookup));

            string[] zoneAssetNames =
            {
                "Zone_Cuadra_01", "Zone_Cuadra_02", "Zone_Cuadra_03",
                "Zone_Estadio_01", "Zone_Estadio_02",
                "Zone_Peligroso_01", "Zone_Peligroso_02",
                "Zone_Ricos_01", "Zone_Ricos_02"
            };
            var zoneObjects = new List<GameObject>();
            var phoneGo = new GameObject("PhoneUI");
            var panel = new GameObject("Panel");
            var header = new GameObject("Header").AddComponent<Text>();
            var content = new GameObject("Content").AddComponent<Text>();
            try
            {
                var zones = new List<StreetZone>();
                for (int i = 0; i < zoneAssetNames.Length; i++)
                {
                    var cfg = AssetDatabase.LoadAssetAtPath<StreetZoneConfigSO>("Assets/_Project/ScriptableObjects/Zones/" + zoneAssetNames[i] + ".asset");
                    Assert.IsNotNull(cfg, zoneAssetNames[i]);
                    var go = new GameObject("Zone_" + i);
                    zoneObjects.Add(go);
                    var zone = go.AddComponent<StreetZone>();
                    zone.ConfigureForSetup(cfg, go.transform, 36f, new List<CurbSegmentDef>());
                    zones.Add(zone);
                }
                Assert.AreEqual(9, zones.Count);

                var ui = phoneGo.AddComponent<BurnerPhoneUI>();
                ui.Configure(null, null, null, null, null, panel, header, content);
                ui.RefreshNeighborhoodMap(zones, 2);

                string map = content.text;
                Assert.IsTrue(map.Contains("Barrio Urbano"));
                Assert.IsTrue(map.Contains("Barrio del Estadio"));
                Assert.IsTrue(map.Contains("Barrio Peligroso"));
                Assert.IsTrue(map.Contains("Barrio de los Ricos"));
                Assert.IsTrue(map.Contains("Tuya"));
                Assert.IsTrue(map.Contains("Rival — Líder"));
                Assert.IsTrue(map.Contains("$600"));
                Assert.IsTrue(map.Contains("$1400"));
                Assert.IsTrue(map.Contains("$2200"));
                Assert.IsTrue(map.Contains("Día de Estadio"));
                foreach (var zoneName in new[] { "Cuadra 1", "Cuadra 2", "Cuadra 3", "Estadio 1", "Estadio 2", "Peligroso 1", "Peligroso 2", "Ricos 1", "Ricos 2" })
                {
                    Assert.IsTrue(map.Contains(zoneName), "Falta la cuadra " + zoneName);
                }

                ui.RefreshNeighborhoodMap(zones, 3);
                Assert.IsFalse(content.text.Contains("Día de Estadio"));
            }
            finally
            {
                foreach (var go in zoneObjects) Object.DestroyImmediate(go);
                Object.DestroyImmediate(content.gameObject);
                Object.DestroyImmediate(header.gameObject);
                Object.DestroyImmediate(panel);
                Object.DestroyImmediate(phoneGo);
            }
        }
    }
}
