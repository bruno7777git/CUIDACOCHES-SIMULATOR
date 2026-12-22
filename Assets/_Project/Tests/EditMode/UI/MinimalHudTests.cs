using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.UI
{
    public class MinimalHudTests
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
        public void Hud_UpdatesMoneyAndLocalizedPromptViaEventBus_AndReactsToLocaleSwitch()
        {
            var lookup = new FakeLookup();
            lookup.Add("es", "UI_Strings", "prompt_call_car", "Llamar auto");
            lookup.Add("en", "UI_Strings", "prompt_call_car", "Call car");
            lookup.Add("es", "UI_Strings", "hud_day_morning", "Día {0} · Mañana");
            lookup.Add("en", "UI_Strings", "hud_day_morning", "Day {0} · Morning");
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

            try
            {
                var hud = root.AddComponent<MinimalHudController>();
                hud.BindUi(locale, moneyText, promptText, dayText, toastText);

                EventBus.Publish(new MoneyChangedEvent(120, 45, TransactionSource.ParkingTip));
                Assert.AreEqual("$120", moneyText.text);

                EventBus.Publish(new InteractionPromptEvent(true, "UI_Strings", "prompt_call_car", "E"));
                Assert.IsTrue(promptText.gameObject.activeSelf);
                Assert.AreEqual("[E] Llamar auto", promptText.text);

                locale.SetLocale("en");
                Assert.AreEqual("[E] Call car", promptText.text);
                Assert.AreEqual("Day 1 · Morning", dayText.text);

                EventBus.Publish(new InteractionPromptEvent(false, string.Empty, string.Empty, string.Empty));
                Assert.IsFalse(promptText.gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
