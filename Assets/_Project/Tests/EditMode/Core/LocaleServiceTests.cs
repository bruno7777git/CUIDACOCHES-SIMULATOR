using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor.Localization;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using Cuidacoches.Core.Localization;

namespace Cuidacoches.Tests.EditMode.Core
{
    public class LocaleServiceTests
    {
        private sealed class InMemoryLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _map = new();
            public void Add(string loc, string tbl, string key, string val) => _map[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string value) => _map.TryGetValue((loc, tbl, key), out value);
        }

        [Test]
        public void SetLocale_SwitchesBetweenSpanishAndEnglish_AndNotifiesListeners()
        {
            var lookup = new InMemoryLookup();
            lookup.Add("es", "UI_Strings", "prompt_call_car", "Llamar auto");
            lookup.Add("en", "UI_Strings", "prompt_call_car", "Call car");
            var svc = new LocaleService(lookup);
            string notified = null;
            svc.OnLocaleChanged += code => notified = code;

            Assert.AreEqual("Llamar auto", svc.GetString("UI_Strings", "prompt_call_car"));
            Assert.IsTrue(svc.SetLocale("en"));
            Assert.AreEqual("en", notified);
            Assert.AreEqual("Call car", svc.GetString("UI_Strings", "prompt_call_car"));
        }

        [Test]
        public void GetString_MissingKeyOrInvalidLocale_FallsBackSafelyWithoutThrowing()
        {
            var lookup = new InMemoryLookup();
            lookup.Add("es", "Barks_Strings", "bark_crash_insult", "¡Me chocaste, animal!");
            var svc = new LocaleService(lookup);

            Assert.IsFalse(svc.SetLocale("fr"));
            Assert.AreEqual("es", svc.CurrentLocaleCode);

            svc.SetLocale("en");
            Assert.AreEqual("¡Me chocaste, animal!", svc.GetString("Barks_Strings", "bark_crash_insult"));
            Assert.AreEqual("[Barks_Strings:missing_key]", svc.GetString("Barks_Strings", "missing_key"));
        }

        [Test]
        public void UnityLocalizationTables_ContainAllHito1KeysInSpanishAndEnglish()
        {
            var expected = new Dictionary<string, string[]>
            {
                ["UI_Strings"] = new[] { "hud_day_morning", "hud_day_afternoon", "hud_day_night", "prompt_call_car", "prompt_beckon_hint", "prompt_stop_hint", "grade_millimetric", "grade_good", "grade_poor", "grade_crashed" },
                ["Parking_Strings"] = new[] { "zone_cuadra_1", "vehicle_compact", "vehicle_sedan", "vehicle_suv", "driver_normal", "driver_rushed", "driver_drunk", "driver_grandma", "driver_nervous", "driver_stingy" },
                ["Barks_Strings"] = new[] { "bark_thanks_big", "bark_thanks_ok", "bark_poor_park", "bark_crash_insult", "bark_stingy_refuse" }
            };

            foreach (var kv in expected)
            {
                var col = LocalizationEditorSettings.GetStringTableCollection(kv.Key);
                Assert.IsNotNull(col, $"Missing StringTableCollection {kv.Key}");
                var es = col.GetTable(new LocaleIdentifier("es")) as StringTable;
                var en = col.GetTable(new LocaleIdentifier("en")) as StringTable;
                Assert.IsNotNull(es, $"Missing es table in {kv.Key}");
                Assert.IsNotNull(en, $"Missing en table in {kv.Key}");

                foreach (var key in kv.Value)
                {
                    Assert.IsNotNull(es.GetEntry(key), $"Missing es key {kv.Key}.{key}");
                    Assert.IsNotNull(en.GetEntry(key), $"Missing en key {kv.Key}.{key}");
                }
            }
        }
    }
}
