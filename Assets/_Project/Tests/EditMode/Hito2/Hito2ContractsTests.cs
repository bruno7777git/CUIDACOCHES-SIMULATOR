using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.Localization;
using UnityEngine.InputSystem;
using UnityEngine.Localization;
using UnityEngine.Localization.Tables;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;

namespace Cuidacoches.Tests.EditMode.Hito2
{
    public class Hito2ContractsTests
    {
        [Test]
        public void EventsAndEnums_AndPhase2LockpickHook_ExistWithExpectedFields()
        {
            var phase = TrafficLightPhase.Red;
            Assert.AreEqual(TrafficLightPhase.Red, phase);

            var tlEvt = new TrafficLightChangedEvent("corner_1", TrafficLightPhase.Green, 10f);
            Assert.AreEqual(TrafficLightPhase.Green, tlEvt.Phase);
            Assert.AreEqual(10f, tlEvt.DurationSeconds);

            var vsEvt = new ValetStartedEvent("car_1", 60);
            Assert.AreEqual("car_1", vsEvt.CarId);

            var vcEvt = new ValetCompletedEvent("car_1", ParkingGrade.Millimetric, 90, 40, false);
            Assert.AreEqual(90, vcEvt.TipAmount);

            var wcEvt = new WindshieldCleanedEvent("car_1", 15, false, true);
            Assert.IsTrue(wcEvt.AtTrafficLight);

            var csEvt = new CarScratchedEvent("car_1", UnityEngine.Vector3.zero);
            Assert.AreEqual("car_1", csEvt.CarId);

            Assert.IsTrue(typeof(IVehicleLockpickMinigame).IsInterface);
        }

        [Test]
        public void InputActions_ContainDrivingAndWindshieldCleanMaps_AndRejectAndCrimeKeys()
        {
            var asset = AssetDatabase.LoadAssetAtPath<InputActionAsset>("Assets/InputSystem_Actions.inputactions");
            Assert.IsNotNull(asset);

            var onFoot = asset.FindActionMap("OnFoot", false);
            Assert.IsNotNull(onFoot);
            Assert.IsNotNull(onFoot.FindAction("RejectOffer", false));
            Assert.IsNotNull(onFoot.FindAction("ContextCrime", false));

            var driving = asset.FindActionMap("Driving", false);
            Assert.IsNotNull(driving);
            Assert.IsNotNull(driving.FindAction("ThrottleBrake", false));
            Assert.IsNotNull(driving.FindAction("Steer", false));
            Assert.IsNotNull(driving.FindAction("Handbrake", false));
            Assert.IsNotNull(driving.FindAction("StealAshtray", false));
            Assert.IsNotNull(driving.FindAction("ExitVehicle", false));

            var clean = asset.FindActionMap("WindshieldClean", false);
            Assert.IsNotNull(clean);
            Assert.IsNotNull(clean.FindAction("ScrubMove", false));
            Assert.IsNotNull(clean.FindAction("ExitClean", false));
        }

        [Test]
        public void LocalizationTables_ContainHito2KeysInSpanishAndEnglish()
        {
            var expected = new Dictionary<string, string[]>
            {
                ["UI_Strings"] = new[]
                {
                    "prompt_autopark_car",
                    "prompt_accept_valet",
                    "prompt_reject_valet",
                    "prompt_valet_controls",
                    "prompt_clean_windshield",
                    "prompt_scratch_car",
                    "prompt_return_keys",
                    "valet_complete_toast",
                    "valet_theft_alert",
                    "windshield_done_toast",
                    "car_scratched_toast"
                },
                ["Barks_Strings"] = new[]
                {
                    "bark_valet_offer",
                    "bark_valet_caught_stealing",
                    "bark_valet_great",
                    "bark_windshield_tip",
                    "bark_windshield_insult",
                    "bark_green_light_honk",
                    "bark_car_stolen"
                }
            };

            foreach (var kv in expected)
            {
                var col = LocalizationEditorSettings.GetStringTableCollection(kv.Key);
                Assert.IsNotNull(col, $"Missing collection {kv.Key}");
                var es = col.GetTable(new LocaleIdentifier("es")) as StringTable;
                var en = col.GetTable(new LocaleIdentifier("en")) as StringTable;
                foreach (var key in kv.Value)
                {
                    Assert.IsNotNull(es.GetEntry(key), $"Missing es {kv.Key}.{key}");
                    Assert.IsNotNull(en.GetEntry(key), $"Missing en {kv.Key}.{key}");
                }
            }
        }

        [Test]
        public void DriverProfiles_ReflectPivot1Plus3ValetOfferRates()
        {
            string[] names = { "Driver_Normal", "Driver_Rushed", "Driver_Drunk", "Driver_Grandma", "Driver_Nervous", "Driver_Stingy" };
            var drivers = names
                .Select(n => AssetDatabase.LoadAssetAtPath<DriverProfileSO>($"Assets/_Project/ScriptableObjects/Drivers/{n}.asset"))
                .ToArray();
            Assert.IsTrue(drivers.All(d => d != null));

            float avg = drivers.Average(d => d.ValetOfferChance);
            Assert.GreaterOrEqual(avg, 0.50f);

            var drunk = drivers.First(d => d.Id == "drunk");
            var rushed = drivers.First(d => d.Id == "rushed");
            Assert.GreaterOrEqual(drunk.ValetOfferChance, 0.75f);
            Assert.GreaterOrEqual(rushed.ValetOfferChance, 0.75f);
        }
    }
}
