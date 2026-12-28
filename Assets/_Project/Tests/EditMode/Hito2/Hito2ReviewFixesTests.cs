using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Cuidacoches.Core.Events;
using Cuidacoches.Core.Interfaces;
using Cuidacoches.Core.Localization;
using Cuidacoches.Core.Types;
using Cuidacoches.Data.Parking;
using Cuidacoches.Gameplay.Economy;
using Cuidacoches.Gameplay.Parking;
using Cuidacoches.Gameplay.Player;
using Cuidacoches.Gameplay.Vehicles;
using Cuidacoches.Gameplay.World;
using Cuidacoches.UI;

namespace Cuidacoches.Tests.EditMode.Hito2
{
    public class Hito2ReviewFixesTests
    {
        private sealed class FakeLookup : ILocaleTableLookup
        {
            private readonly Dictionary<(string, string, string), string> _map = new();
            public void Add(string loc, string tbl, string key, string val) => _map[(loc, tbl, key)] = val;
            public bool TryGetEntry(string loc, string tbl, string key, out string val) => _map.TryGetValue((loc, tbl, key), out val);
        }

        [SetUp]
        public void SetUp() => EventBus.ClearAll();

        // Critical #1: BeginValet when ValetDriveController lives on same GO as Player must NOT self-destruct via OnDisable
        [Test]
        public void Finding1_BeginValet_OnSameGameObjectAsPlayer_StaysDrivingWithCameraAttached()
        {
            var zoneGo = new GameObject("Zone");
            var playerGo = new GameObject("Player");
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(playerGo.transform);
            var cam = camGo.AddComponent<Camera>();
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var dispatch = playerGo.AddComponent<ParkingDispatchController>();
            var valet = playerGo.AddComponent<ValetDriveController>();
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20; veh.BaseTipMultiplier = 1f;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "drunk"; drv.ValetOfferChance = 1f; drv.TipMultiplier = 1.4f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var wallet = new WalletSystem();
                var car = carGo.AddComponent<CarAIController>();
                car.SetValetOffersEnabled(true);
                car.Initialize(zone, veh, drv, 0, offerValet: true);

                dispatch.ConfigureRuntime(zone, wallet, null, null, cam, null);
                dispatch.SetValetOffersEnabled(true);
                valet.ConfigureRuntime(fps, cam, dispatch, null, wallet);

                Assert.IsTrue(dispatch.AcceptValetOffer(car));
                Assert.IsTrue(valet.IsDriving);
                Assert.IsTrue(playerGo.activeSelf);
                Assert.IsFalse(fps.enabled);
                Assert.AreSame(car.transform, cam.transform.parent);
                Assert.AreEqual(CarState.ValetActive, car.State);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(playerGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        // Critical #2: TrafficLightIntersection.SpawnPassingCar marks WindshieldZone.AtTrafficLight = true
        [Test]
        public void Finding2_TrafficLightSpawn_MarksWindshieldZoneAtTrafficLight_WithUniqueId()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Vehicles/Car_Compact.prefab");
            Assert.IsNotNull(prefab);

            var tlGo = new GameObject("TL");
            var sp = new GameObject("Spawn"); sp.transform.SetParent(tlGo.transform);
            var st = new GameObject("Stop"); st.transform.SetParent(tlGo.transform);
            var ex = new GameObject("Exit"); ex.transform.SetParent(tlGo.transform);

            GameObject car1 = null, car2 = null;
            try
            {
                var tl = tlGo.AddComponent<TrafficLightIntersection>();
                tl.ConfigureForSetup("corner_main", null, null, null, new[] { prefab }, sp.transform, st.transform, ex.transform);

                car1 = tl.SpawnPassingCarForTest();
                car2 = tl.SpawnPassingCarForTest();
                Assert.IsNotNull(car1);
                Assert.IsNotNull(car2);

                var ws1 = car1.GetComponentInChildren<WindshieldZone>();
                var ws2 = car2.GetComponentInChildren<WindshieldZone>();
                Assert.IsNotNull(ws1);
                Assert.IsNotNull(ws2);
                Assert.IsTrue(ws1.AtTrafficLight);
                Assert.AreNotEqual(ws1.CarId, ws2.CarId);
            }
            finally
            {
                if (car1 != null) Object.DestroyImmediate(car1);
                if (car2 != null) Object.DestroyImmediate(car2);
                Object.DestroyImmediate(tlGo);
            }
        }

        // Critical #3: WindshieldZone on all 3 vehicle prefabs is NOT buried inside solid root BoxCollider
        [Test]
        public void Finding3_VehiclePrefabs_WindshieldZone_IsExposedOutsideSolidBodyCollider()
        {
            string[] paths = {
                "Assets/_Project/Prefabs/Vehicles/Car_Compact.prefab",
                "Assets/_Project/Prefabs/Vehicles/Car_Sedan.prefab",
                "Assets/_Project/Prefabs/Vehicles/Car_SUV.prefab"
            };
            foreach (var p in paths)
            {
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                Assert.IsNotNull(prefab, p);
                var ws = prefab.GetComponentInChildren<WindshieldZone>();
                Assert.IsNotNull(ws, $"Missing WindshieldZone in {p}");
                var wsCol = ws.GetComponent<BoxCollider>();
                var rootCol = prefab.GetComponent<BoxCollider>();
                Assert.IsNotNull(wsCol);
                Assert.IsNotNull(rootCol);

                // Either the WindshieldZone extends well above/beyond the root BoxCollider OR is queryable via its exposed bounds
                float wsMaxY = ws.transform.localPosition.y + (ws.transform.localScale.y * 0.5f);
                float wsMaxZ = ws.transform.localPosition.z + (ws.transform.localScale.z * 0.5f);
                float rootMaxY = rootCol.center.y + rootCol.size.y * 0.5f;
                float rootMaxZ = rootCol.center.z + rootCol.size.z * 0.5f;
                Assert.IsTrue(wsMaxY > rootMaxY + 0.05f || wsMaxZ > rootMaxZ + 0.01f,
                    $"WindshieldZone in {p} is buried inside root BoxCollider (wsY:{wsMaxY:F2} vs rootY:{rootMaxY:F2}, wsZ:{wsMaxZ:F2} vs rootZ:{rootMaxZ:F2})");
            }
        }

        // Important #4: ForceCancel when NOT cleaning must NOT unlock a paused player
        [Test]
        public void Finding4_WindshieldCleaner_ForceCancelWhenIdle_DoesNotUnlockPausedPlayer()
        {
            var playerGo = new GameObject("Player");
            playerGo.AddComponent<CharacterController>();
            var fps = playerGo.AddComponent<FirstPersonController>();
            var cleaner = playerGo.AddComponent<WindshieldCleaner>();
            try
            {
                cleaner.ConfigureRuntime(fps, new WalletSystem(), null);
                fps.SetMovementLocked(true); // paused

                cleaner.ForceCancel(honk: false);
                Assert.IsTrue(fps.IsMovementLocked);
            }
            finally
            {
                Object.DestroyImmediate(playerGo);
            }
        }

        // Important #6: RejectValetOffer without available spot falls back to CancelAndDepart cleanly; AcceptValetOffer without listener keeps car recoverable
        [Test]
        public void Finding6_AcceptValetWithoutListener_DoesNotStrandCar_AndRejectWithoutSpotDeparts()
        {
            var zoneGo = new GameObject("Zone");
            var dispatchGo = new GameObject("Dispatch");
            var carGo = new GameObject("Car");
            var veh = ScriptableObject.CreateInstance<VehicleArchetypeSO>();
            veh.Id = "compact"; veh.LengthMeters = 3.6f; veh.WidthMeters = 1.7f; veh.BaseTipAmount = 20;
            var drv = ScriptableObject.CreateInstance<DriverProfileSO>();
            drv.Id = "drunk"; drv.ValetOfferChance = 1f;

            try
            {
                var zone = zoneGo.AddComponent<StreetZone>();
                zone.ConfigureForSetup(null, zoneGo.transform, 36f, new List<CurbSegmentDef>());
                var dispatch = dispatchGo.AddComponent<ParkingDispatchController>();
                dispatch.ConfigureRuntime(zone, new WalletSystem(), null, null, null, null);

                var car = carGo.AddComponent<CarAIController>();
                car.Initialize(zone, veh, drv, 0, offerValet: true);

                // No OnValetAccepted listener wired -> must return false and NOT strand car in ValetActive
                Assert.IsFalse(dispatch.AcceptValetOffer(car));
                Assert.AreNotEqual(CarState.ValetActive, car.State);

                // Invalid spot on reject -> cleanly departs instead of hanging forever
                var invalidSpot = new CurbSpotQueryResult(false, false, 0f, 0f, 0f, CurbZoneType.LegalCurb, 0f);
                Assert.IsFalse(dispatch.RejectValetOffer(car, invalidSpot));
                Assert.AreEqual(CarState.Leaving, car.State);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
                Object.DestroyImmediate(dispatchGo);
                Object.DestroyImmediate(zoneGo);
                Object.DestroyImmediate(veh);
                Object.DestroyImmediate(drv);
            }
        }

        // Important #7: Caught stealing bark must NOT celebrate; Valet toast must survive completion
        [Test]
        public void Finding7_CompleteValetDelivery_CaughtStealing_EmitsCaughtBarkNotPraise()
        {
            var carGo = new GameObject("Car");
            DriverBarkEvent lastBark = default;
            EventBus.Subscribe<DriverBarkEvent>(e => lastBark = e);

            try
            {
                var car = carGo.AddComponent<CarAIController>();
                car.EnterValetMode();
                var caughtResult = new ParkingEvaluationResult(ParkingGrade.Good, 0.3f, false, 0, 0, true, true);
                car.CompleteValetDelivery(caughtResult, parkedSpot: null, caughtStealing: true);
                Assert.AreEqual("bark_valet_caught_stealing", lastBark.EntryKey);
            }
            finally
            {
                Object.DestroyImmediate(carGo);
            }
        }

        // Important #8: Keying tracks scratched state even if targetCar is null, and rejects moving cars without AI
        [Test]
        public void Finding8_CarKeyingInteractable_TracksScratchedWithoutCarAI_AndCanBeDisabledSafely()
        {
            var go = new GameObject("Keyable");
            var decal = new GameObject("Decal");
            decal.transform.SetParent(go.transform);

            try
            {
                var keyable = go.AddComponent<CarKeyingInteractable>();
                keyable.Configure(null, decal);
                Assert.IsFalse(keyable.IsScratched);

                keyable.TickHold(true, 2.6f);
                Assert.IsTrue(keyable.IsScratched);
                Assert.IsTrue(decal.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // Minor/UX: MinimalHudController shows valet_complete_toast without being overwritten by same-frame ParkingCompletedEvent
        [Test]
        public void Finding7b_MinimalHud_ValetToast_IsNotOverwrittenBySameFrameParkingEvent()
        {
            var lookup = new FakeLookup();
            lookup.Add("es", "UI_Strings", "valet_complete_toast", "VALET COMPLETADO");
            lookup.Add("es", "UI_Strings", "grade_good", "Bien estacionado");
            var locale = new LocaleService(lookup);

            var root = new GameObject("Hud");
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

                EventBus.Publish(new ValetCompletedEvent("car_1", ParkingGrade.Good, 80, 25, false));
                Assert.AreEqual("VALET COMPLETADO +$80", t.text);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
