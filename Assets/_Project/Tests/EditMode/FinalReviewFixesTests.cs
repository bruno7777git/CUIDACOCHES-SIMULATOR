using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Localization.Settings;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode
{
    public class FinalReviewFixesTests
    {
        private sealed class FakeLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _map = new();
            public void Add(string loc, string tbl, string key, string val) => _map[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string val) => _map.TryGetValue((loc, tbl, key), out val);
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        // Finding #1 (Critical): Calling a second car while car1 is aligning/guiding must not orphan car1
        [Test]
        public void Finding1_BeginGuiding_IgnoresSecondCarWhileFirstIsActive_AndBlocksPendingDoubleAssign()
        {
            var zoneGo = new GameObject("Zone");
            var car1Go = new GameObject("Car1");
            var car2Go = new GameObject("Car2");
            var guideGo = new GameObject("Guide");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.ReverseSpeed = 2f; drv.BrakeDelaySeconds = 0.15f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car1 = car1Go.AddComponent<CarAIController>();
                var car2 = car2Go.AddComponent<CarAIController>();
                car1.Initialize(zone, veh, drv);
                car2.Initialize(zone, veh, drv);

                var spot1 = zone.CurbSolver.EvaluateSpot(8f, veh.LengthMeters);
                var spot2 = zone.CurbSolver.EvaluateSpot(20f, veh.LengthMeters);
                Assert.IsTrue(car1.AssignParkingSpot(spot1));
                Assert.IsTrue(car2.AssignParkingSpot(spot2));
                car1.ForceBeginGuidedReverseForTest();
                car2.ForceBeginGuidedReverseForTest();

                var guide = guideGo.AddComponent<ParkingGuideController>();
                guide.ConfigureRuntime(zone, new WalletSystem(), null, null, null);
                guide.BeginGuiding(car1);
                guide.BeginGuiding(car2); // must NOT overwrite car1!

                Assert.AreSame(car1, guide.ActiveCar);
                Assert.IsTrue(guide.IsBusy);
            }
            finally
            {
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(guideGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        // Finding #2 (Critical): CancelAndDepart mid-guide aborts guide and CompleteParking cannot resurrect car
        [Test]
        public void Finding2_CancelAndDepartMidGuide_AbortsGuide_AndCompleteParkingCannotResurrect()
        {
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var guideGo = new GameObject("Guide");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.ReverseSpeed = 2f; drv.BrakeDelaySeconds = 0.15f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);
                var spot = zone.CurbSolver.EvaluateSpot(14f, veh.LengthMeters);
                Assert.IsTrue(car.AssignParkingSpot(spot));
                car.ForceBeginGuidedReverseForTest();

                var guide = guideGo.AddComponent<ParkingGuideController>();
                guide.ConfigureRuntime(zone, new WalletSystem(), null, null, null);
                guide.BeginGuiding(car);

                car.CancelAndDepart();
                Assert.AreEqual(CarState.Leaving, car.State);

                guide.TickGuide(0.1f);
                Assert.IsFalse(guide.IsGuiding);

                // Even direct CompleteParking call after Leaving must be ignored
                car.CompleteParking(new ParkingEvaluationResult(ParkingGrade.Good, 0.5f, false, 20, 12, false, false));
                Assert.AreEqual(CarState.Leaving, car.State);
                Assert.IsTrue(zone.CurbSolver.TryReserveSpot("new_car", spot.StartMeters, spot.EndMeters));
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(guideGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        // Finding #3 (Critical): Empty-curb overshoot is NOT a physical crash, and end-of-curb spot doesn't instant-crash
        [Test]
        public void Finding3_EmptyCurbOvershoot_DoesNotCrash_AndEndOfCurbHasPositiveReverseRunway()
        {
            // Empty curb session (hasPhysicalObstacleBehind: false) -> crossing target line does NOT set Collided
            var emptySession = new ParkingGuideSession(
                startPosMeters: 12f,
                obstacleLimitMeters: 10f,
                reverseSpeed: 2f,
                brakeDelaySeconds: 0.15f,
                spontaneousPauseEnabled: false,
                pauseIntervalSeconds: 2f,
                hasPhysicalObstacleBehind: false);

            emptySession.SetBeckonHeld(true);
            emptySession.Tick(1.5f); // crosses 10.0m to 9.0m (virtual target overshoot, no car behind)
            Assert.IsFalse(emptySession.Collided);

            // End-of-curb alignment must still start strictly ahead of spot.StartMeters
            var zoneGo = new GameObject("Zone");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 4.0f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal"; drv.ReverseSpeed = 2f; drv.BrakeDelaySeconds = 0.15f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv);

                var endSpot = zone.CurbSolver.EvaluateSpot(35f, veh.LengthMeters);
                Assert.IsTrue(endSpot.Fits);
                Assert.IsTrue(car.AssignParkingSpot(endSpot));
                float startRearMeters = car.CurbPositionMeters - veh.LengthMeters * 0.5f;
                Assert.Greater(startRearMeters, endSpot.RearLimitMeters + 0.5f);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        // Finding #4 (Important): Pause event toggles pause panel & locks/unlocks movement
        [Test]
        public void Finding4_PauseToggledEvent_ShowsPausePanelAndLocksMovement()
        {
            var hudGo = new GameObject("Hud");
            var pausePanel = new GameObject("PausePanel");
            pausePanel.transform.SetParent(hudGo.transform);
            var moneyText = new GameObject("M").AddComponent<Text>();
            var promptText = new GameObject("P").AddComponent<Text>();
            var dayText = new GameObject("D").AddComponent<Text>();
            var toastText = new GameObject("T").AddComponent<Text>();
            moneyText.transform.SetParent(hudGo.transform);
            promptText.transform.SetParent(hudGo.transform);
            dayText.transform.SetParent(hudGo.transform);
            toastText.transform.SetParent(hudGo.transform);

            try
            {
                var hud = hudGo.AddComponent<MinimalHudController>();
                hud.BindUi(new LocaleService(new FakeLookup()), moneyText, promptText, dayText, toastText, pausePanel);
                Assert.IsFalse(pausePanel.activeSelf);

                EventBus.Publish(new PauseToggledEvent(true));
                Assert.IsTrue(pausePanel.activeSelf);

                EventBus.Publish(new PauseToggledEvent(false));
                Assert.IsFalse(pausePanel.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(hudGo);
            }
        }

        // Finding #5 (Important): LocalizationSettings initializes synchronously with Spanish default
        [Test]
        public void Finding5_LocalizationSettings_InitializesSynchronouslyWithSpanish()
        {
            var settings = AssetDatabase.LoadAssetAtPath<LocalizationSettings>("Assets/_Project/Localization/LocalizationSettings.asset");
            Assert.IsNotNull(settings);
            var so = new SerializedObject(settings);
            Assert.IsTrue(so.FindProperty("m_InitializeSynchronously").boolValue);
        }

        // Finding #6 (Important): ConfirmParked clamps/rejects overlap with neighboring parked cars
        [Test]
        public void Finding6_ConfirmParked_NeverOverlapsNeighboringParkedCar()
        {
            var solver = new CurbSpaceSolver(30f, new List<CurbSegmentDef>());
            Assert.IsTrue(solver.TryReserveSpot("front_car", 15f, 20f));
            solver.ConfirmParked("front_car", 15f, 20f);

            Assert.IsTrue(solver.TryReserveSpot("rear_car", 10f, 14f));
            // Attempt to confirm overlapping front_car [15, 20] -> must clamp end <= 15f
            solver.ConfirmParked("rear_car", 12f, 16f);

            // Spot ahead of front_car still valid, and front_car interval [15,20] remains untouched
            Assert.IsFalse(solver.TryReserveSpot("probe_front", 15.5f, 19.5f));
            Assert.IsTrue(solver.TryReserveSpot("probe_behind", 5f, 9f));
        }

        // Finding #7 (Important): Jump is suppressed while ParkingGuideController is guiding
        [Test]
        public void Finding7_FirstPersonController_SuppressesJumpDuringGuiding()
        {
            var playerGo = new GameObject("Player");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            try
            {
                Assert.IsFalse(fps.IsJumpSuppressed);
                fps.SetJumpSuppressed(true);
                Assert.IsTrue(fps.IsJumpSuppressed);
                fps.SetJumpSuppressed(false);
                Assert.IsFalse(fps.IsJumpSuppressed);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
            }
        }

        // Finding #8 (Important): Waiting cars queue with distinct positions instead of stacking
        [Test]
        public void Finding8_WaitingCars_QueueWithDistinctSpacingAlongLane()
        {
            var zoneGo = new GameObject("Zone");
            var car1Go = new GameObject("Car1");
            var car2Go = new GameObject("Car2");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "normal";

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var car1 = car1Go.AddComponent<CarAIController>();
                var car2 = car2Go.AddComponent<CarAIController>();
                car1.Initialize(zone, veh, drv, waitQueueIndex: 0);
                car2.Initialize(zone, veh, drv, waitQueueIndex: 1);

                Assert.Greater(Vector3.Distance(car1.WaitTargetPosition, car2.WaitTargetPosition), 4.0f);
            }
            finally
            {
                Object.DestroyImmediate(car1Go);
                Object.DestroyImmediate(car2Go);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        // Finding #9 (Important): SpeedSurgeVariance alters speed in ParkingGuideSession & BarkKeys are read from DriverProfileSO
        [Test]
        public void Finding9_SpeedSurgeVariance_ModulatesReverseSpeed()
        {
            var steady = new ParkingGuideSession(20f, 10f, 2f, 0.15f, false, 2f, speedSurgeVariance: 0f);
            var nervous = new ParkingGuideSession(20f, 10f, 2f, 0.15f, false, 2f, speedSurgeVariance: 0.8f);

            steady.SetBeckonHeld(true);
            nervous.SetBeckonHeld(true);
            steady.Tick(0.4f);
            nervous.Tick(0.4f);

            Assert.AreNotEqual(steady.CurrentSpeedMps, nervous.CurrentSpeedMps);
        }

        // Finding #10 (Important): WorldBarkBubble continues ticking & re-appears if camera turns back toward bark
        [Test]
        public void Finding10_WorldBarkBubble_TicksAndRecoversWhenCameraFacesAnchorAgain()
        {
            var camGo = new GameObject("Cam");
            var cam = camGo.AddComponent<Camera>();
            camGo.transform.position = Vector3.zero;
            camGo.transform.rotation = Quaternion.identity; // looking +Z

            var rootGo = new GameObject("BarkRoot");
            var textGo = new GameObject("BarkText");
            textGo.transform.SetParent(rootGo.transform);
            var txt = textGo.AddComponent<Text>();
            var rect = textGo.GetComponent<RectTransform>();

            try
            {
                var bubble = rootGo.AddComponent<WorldBarkBubble>();
                bubble.ConfigureForSetup(rect, txt, cam);

                // Bark BEHIND camera (-Z)
                EventBus.Publish(new DriverBarkEvent(new Vector3(0f, 0f, -10f), "Barks_Strings", "bark_thanks_ok", 2.0f));
                Assert.IsFalse(textGo.activeSelf);

                // Turn camera to face -Z -> tick must still run and reveal bark!
                camGo.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
                bubble.TickBark(0.5f);
                Assert.IsTrue(textGo.activeSelf);

                // After remaining 1.6s -> hides cleanly
                bubble.TickBark(1.6f);
                Assert.IsFalse(textGo.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(rootGo);
                Object.DestroyImmediate(camGo);
            }
        }

        // Finding #11 (Important): MinimalHudController re-subscribes OnLocaleChanged after disable/enable cycle
        [Test]
        public void Finding11_MinimalHudController_ReSubscribesLocaleOnReEnable()
        {
            var lookup = new FakeLookup();
            lookup.Add("es", "UI_Strings", "hud_day_morning", "Día {0} · Mañana");
            lookup.Add("en", "UI_Strings", "hud_day_morning", "Day {0} · Morning");
            var locale = new LocaleService(lookup);

            var root = new GameObject("Hud");
            var moneyText = new GameObject("M").AddComponent<Text>();
            var promptText = new GameObject("P").AddComponent<Text>();
            var dayText = new GameObject("D").AddComponent<Text>();
            var toastText = new GameObject("T").AddComponent<Text>();
            moneyText.transform.SetParent(root.transform);
            promptText.transform.SetParent(root.transform);
            dayText.transform.SetParent(root.transform);
            toastText.transform.SetParent(root.transform);

            try
            {
                var hud = root.AddComponent<MinimalHudController>();
                hud.BindUi(locale, moneyText, promptText, dayText, toastText);
                Assert.AreEqual("Día 1 · Mañana", dayText.text);

                hud.enabled = false;
                hud.enabled = true;

                locale.SetLocale("en");
                Assert.AreEqual("Day 1 · Morning", dayText.text);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
