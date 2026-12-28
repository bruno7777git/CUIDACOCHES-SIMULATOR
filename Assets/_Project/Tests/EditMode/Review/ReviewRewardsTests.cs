using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Progression;
using Cuidacoches.Gameplay.Progression;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Review
{
    public class ReviewRewardsTests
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
        public void ProgressionRuntime_ValetCompleted_UsesEventXpAwardedByGradeAndFallsBackWhenZero()
        {
            var cfg = ScriptableObject.CreateInstance<ProgressionConfigSO>();
            cfg.XpValet = 40;
            var go = new GameObject("ReviewValetXpRuntime");
            try
            {
                var runtime = go.AddComponent<ProgressionRuntime>();
                runtime.Configure(cfg);

                // Millimetric (40 XP)
                EventBus.Publish(new ValetCompletedEvent("c1", ParkingGrade.Millimetric, 100, 40, false));
                Assert.AreEqual(40, runtime.State.Xp);

                // Good (25 XP)
                EventBus.Publish(new ValetCompletedEvent("c2", ParkingGrade.Good, 60, 25, false));
                Assert.AreEqual(65, runtime.State.Xp);

                // Poor (5 XP)
                EventBus.Publish(new ValetCompletedEvent("c3", ParkingGrade.Poor, 20, 5, false));
                Assert.AreEqual(70, runtime.State.Xp);

                // Crashed / CaughtStealing (0 XP)
                EventBus.Publish(new ValetCompletedEvent("c4", ParkingGrade.Crashed, 0, 50, false));
                EventBus.Publish(new ValetCompletedEvent("c5", ParkingGrade.Good, 0, 50, true));
                Assert.AreEqual(70, runtime.State.Xp);

                // Fallback to config.XpValet when event carries 0 XP (legacy publishers)
                EventBus.Publish(new ValetCompletedEvent("c6", ParkingGrade.Good, 50, 0, false));
                // 70 + 40 = 110 -> Lv 2, 10 XP
                Assert.AreEqual(2, runtime.State.Level);
                Assert.AreEqual(10, runtime.State.Xp);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(cfg);
            }
        }

        [Test]
        public void MinimalHud_ParkingCompleted_ShowsStingyOwnerRefusedPaymentToast()
        {
            var lookup = new FakeLookup();
            lookup.Add("es", "UI_Strings", "grade_good", "Bien estacionado");
            lookup.Add("en", "UI_Strings", "grade_good", "Good park");
            lookup.Add("es", "UI_Strings", "grade_crashed", "Choque");
            lookup.Add("en", "UI_Strings", "grade_crashed", "Crashed");
            lookup.Add("es", "UI_Strings", "toast_parking_refused_pay", "No te quiso pagar");
            lookup.Add("en", "UI_Strings", "toast_parking_refused_pay", "Refused to pay");
            var locale = new LocaleService(lookup);

            var root = new GameObject("HudRefusedTest");
            var m = new GameObject("M").AddComponent<Text>();
            var p = new GameObject("P").AddComponent<Text>();
            var d = new GameObject("D").AddComponent<Text>();
            var t = new GameObject("T").AddComponent<Text>();
            m.transform.SetParent(root.transform);
            p.transform.SetParent(root.transform);
            d.transform.SetParent(root.transform);
            t.transform.SetParent(root.transform);

            try
            {
                var hud = root.AddComponent<MinimalHudController>();
                hud.BindUi(locale, m, p, d, t);

                EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Good, 0, 12, false, refusedPayment: true));
                Assert.AreEqual("Bien estacionado · No te quiso pagar ($0)", t.text);

                locale.SetLocale("en");
                EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Good, 0, 12, false, refusedPayment: true));
                Assert.AreEqual("Good park · Refused to pay ($0)", t.text);

                // Crashed must NOT show refused payment message.
                EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Crashed, 0, 0, false, refusedPayment: true));
                Assert.AreEqual("Crashed", t.text);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void MinimalHud_ParkingCompleted_ShowsTipMultiplierBreakdownOnlyWhenModifiersActive()
        {
            var lookup = new FakeLookup();
            lookup.Add("es", "UI_Strings", "grade_millimetric", "Milimétrico");
            lookup.Add("en", "UI_Strings", "grade_millimetric", "Millimetric");
            lookup.Add("es", "UI_Strings", "toast_tip_mod_vest", "Chaleco ×1.2");
            lookup.Add("en", "UI_Strings", "toast_tip_mod_vest", "Vest ×1.2");
            lookup.Add("es", "UI_Strings", "toast_tip_mod_skill", "Hab. ×{0}");
            lookup.Add("en", "UI_Strings", "toast_tip_mod_skill", "Skill ×{0}");
            lookup.Add("es", "UI_Strings", "toast_tip_mod_event", "Evento ×{0}");
            lookup.Add("en", "UI_Strings", "toast_tip_mod_event", "Event ×{0}");
            lookup.Add("es", "UI_Strings", "toast_tip_mod_double_park", "Doble fila");
            lookup.Add("en", "UI_Strings", "toast_tip_mod_double_park", "Double-park");
            var locale = new LocaleService(lookup);

            var root = new GameObject("HudBreakdownTest");
            var m = new GameObject("M").AddComponent<Text>();
            var p = new GameObject("P").AddComponent<Text>();
            var d = new GameObject("D").AddComponent<Text>();
            var t = new GameObject("T").AddComponent<Text>();
            m.transform.SetParent(root.transform);
            p.transform.SetParent(root.transform);
            d.transform.SetParent(root.transform);
            t.transform.SetParent(root.transform);

            try
            {
                var hud = root.AddComponent<MinimalHudController>();
                hud.BindUi(locale, m, p, d, t);

                // Plain parking has no parentheses.
                EventBus.Publish(new ParkingCompletedEvent("z1", ParkingGrade.Millimetric, 50, 25, false));
                Assert.AreEqual("Milimétrico +$50", t.text);

                // Active modifiers show breakdown in ES.
                EventBus.Publish(new ParkingCompletedEvent(
                    "z1",
                    ParkingGrade.Millimetric,
                    120,
                    25,
                    isIllegalZone: true,
                    refusedPayment: false,
                    vestBonusApplied: true,
                    skillTipMultiplier: 1.25f,
                    eventTipMultiplier: 1.5f));
                Assert.AreEqual("Milimétrico +$120 (Chaleco ×1.2 · Hab. ×1.25 · Evento ×1.5 · Doble fila)", t.text);

                // Active modifiers show breakdown in EN.
                locale.SetLocale("en");
                EventBus.Publish(new ParkingCompletedEvent(
                    "z1",
                    ParkingGrade.Millimetric,
                    120,
                    25,
                    isIllegalZone: true,
                    refusedPayment: false,
                    vestBonusApplied: true,
                    skillTipMultiplier: 1.25f,
                    eventTipMultiplier: 1.5f));
                Assert.AreEqual("Millimetric +$120 (Vest ×1.2 · Skill ×1.25 · Event ×1.5 · Double-park)", t.text);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
